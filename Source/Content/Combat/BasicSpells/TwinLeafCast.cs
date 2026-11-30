using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>一次施放沿同一方向先后送出两枚木叶，每枚只在自己的第一个触点停下。</summary>
/// <param name="order">本次受理提供的攻击归属、倍率与地块许可。</param>
/// <param name="appearance">木叶折面的目标大小与展开时间。</param>
internal sealed partial class TwinLeafCast(ActiveAbilityTarget order, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.TwinLeaf", "element_root/wood",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        Pattern = new("#a8cf70")
        {
            Release = FirstRelease,
            Sequential = true,
            Power = true,
            AimAtEnemies = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Damage],
            Create = (input, aim, _, look, _) => Create(input, aim, look),
        },
    };

    /// <summary>登记编号、一次施放的灵力、从脚下量到叶尖的最大距离和每叶基础木伤。</summary>
    internal const string AbilityId = "basic.twin_leaf";
    internal const float Cost = 4f, Range = 7.2f, BaseDamage = 12f;

    /// <summary>两次离手和回身时点，叶心离手位置、飞行速度及叶身大小。</summary>
    internal const float FirstRelease = .12f, SecondRelease = FirstRelease + .20f, RecoverAt = .45f;
    internal const float LaunchLead = .64f, Speed = 12f, HalfLength = .60f, Radius = .15f;
    internal const float FlightTime = (Range - LaunchLead - HalfLength) / Speed;

    /// <summary>两拍共用站位和朝向，各自保存唯一的停止结果。</summary>
    private readonly Leaf first = new("连叶首拍", FirstRelease);
    private readonly Leaf second = new("连叶次拍", SecondRelease);

    /// <summary>施术时锁定的位置、来向、身体控制与攻击资料。</summary>
    private Vector3 origin;
    private Vector2 forward;
    private bool facingRight, closed;
    private BodyControlLease stance;
    private Kingdom kingdom;
    private long casterId;
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;

    /// <summary>前后帧的敌人边界，不因首拍受伤而将人物排除在次拍之外。</summary>
    private readonly List<CombatTargeting.TargetBody> bodies = new();
    private readonly Dictionary<long, AbilityCapsule> previousBodies = new();
    private readonly HashSet<long> noExclusions = new();

    /// <summary>上一帧时点和已提交、仍待回执的伤害数。</summary>
    private float time;
    private int pending;

    /// <summary>第一拍已经离手后，受理的双拍可在同一世界自行结束。</summary>
    protected override bool SurvivesSource => time >= FirstRelease;

    /// <summary>供基础法术登记，身体已被占用时让受理入口退回支付。</summary>
    /// <param name="input">实际来源和瞄准点。</param>
    /// <param name="order">正式施放请求。</param>
    internal static TwinLeafCast Create(PixelWorldCastInput input, ActiveAbilityTarget order) =>
        Create(input, order, default);

    /// <summary>沿用普通连叶的身体限制，把阵位外观交给两叶共用。</summary>
    /// <param name="input">实际来源和瞄准点。</param>
    /// <param name="order">正式施放请求。</param>
    /// <param name="look">木叶折面的目标大小与展开时间。</param>
    private static TwinLeafCast Create(PixelWorldCastInput input, ActiveAbilityTarget order, SpellAppearance look) =>
        BodyControlState.IsBusy(input.Source.id, BodyOccupancy.Stance) ? null : new TwinLeafCast(order, look);

    /// <summary>保留普通叶的画布和画法，仅在配方指定大小后展开巨相。</summary>
    private bool HasLeafCanopy => appearance.Target > 1f;

    /// <summary>锁定这次的站位和方向，准备两枚独立飞行的木叶。</summary>
    /// <param name="input">正式入口交来的来源、瞄准点与攻击阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        origin = SpatialActorPose.Foot(Source);
        forward = (input.Target - (Vector2)origin).normalized;
        if (forward == Vector2.zero) forward = input.Right ? Vector2.right : Vector2.left;
        facingRight = Mathf.Abs(forward.x) > .01f ? forward.x > 0f : Source.flip;
        stance = Own(BodyControlState.TryAcquire(Source.id, BodyOccupancy.Stance, forward));
        Source.stopMovement();
        origin.z += Mathf.Clamp(SpatialActorPose.Height(Source) * .54f, .25f, .82f);

        casterId = Source.id;
        kingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(casterId, kingdom, order.Object?.getID() ?? 0L);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Wood, damageOrigin: order.RuntimeData.DamageOrigin);
        CaptureBodies();
        RememberBodies();
        CreateDrawing();
        Note("连叶收势蓄力", LaunchPoint, 0f, EffectEventKind.Preparing);
    }

    /// <summary>按离手时点分段扫过两条路，再更新整身回正和各自的余屑。</summary>
    /// <param name="elapsed">从受理以来经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (order.WorldScope?.IsValid() == false)
        {
            Cancel();
            return;
        }
        if (elapsed <= time) return;

        if (first.Stop == null || second.Stop == null)
        {
            CaptureBodies();
            if (time < FirstRelease && elapsed >= FirstRelease)
                Note(first.Name + "出手", LaunchPoint, FirstRelease, EffectEventKind.Released);

            if (time < SecondRelease && elapsed >= FirstRelease)
            {
                if (FindStop(first, time, Mathf.Min(elapsed, SecondRelease), elapsed) is { } early)
                    Stop(first, early);
                if (elapsed >= SecondRelease)
                    Note(second.Name + "出手", LaunchPoint, SecondRelease, EffectEventKind.Released);
            }

            if (elapsed >= SecondRelease)
            {
                float afterRelease = Mathf.Max(time, SecondRelease);
                StopPair(FindStop(first, afterRelease, elapsed, elapsed),
                    FindStop(second, afterRelease, elapsed, elapsed));
            }
            RememberBodies();
        }

        if (time < RecoverAt && elapsed >= RecoverAt)
        {
            stance.Dispose();
            Note("连叶回身", origin, RecoverAt, EffectEventKind.Recovering);
        }
        time = elapsed;
        if (first.Stop is { } front && second.Stop is { } rear && pending == 0)
        {
            float finish = Mathf.Max(RecoverAt, Mathf.Max(front.Time + LeafFade(front), rear.Time + LeafFade(rear)));
            if (elapsed >= finish)
            {
                Note("连叶散尽", rear.Time >= front.Time ? rear.Point : front.Point, finish, EffectEventKind.Completed);
                Complete();
                return;
            }
        }
        Draw(elapsed);
    }

    /// <summary>两枚若在同一帧停下，按实际触点的时间处理。</summary>
    /// <param name="front">首拍在本段的停止结果。</param>
    /// <param name="rear">次拍在本段的停止结果。</param>
    private void StopPair(Meeting? front, Meeting? rear)
    {
        if (rear is { } earlier && front is { } later && earlier.Time < later.Time)
        {
            Stop(second, earlier);
            Stop(first, later);
            return;
        }
        if (front is { } firstStop) Stop(first, firstStop);
        if (rear is { } secondStop) Stop(second, secondStop);
    }

    /// <summary>每枚只记录一个停点，触敌时向正常木伤队列提交一次。</summary>
    /// <param name="leaf">停下的这一枚木叶。</param>
    /// <param name="meeting">本枚实际停止的原因、时间和表面位置。</param>
    private void Stop(Leaf leaf, Meeting meeting)
    {
        leaf.Stop = meeting;
        string action = meeting.Kind switch
        {
            EffectEventKind.Contact => "触敌",
            EffectEventKind.Clash => "撞墙",
            _ => "飞尽"
        };
        Note(leaf.Name + action, meeting.Point, meeting.Time, meeting.Kind, meeting.Target);
        if (meeting.Target != 0 && CombatDamageEffects.QueueContact(damage, meeting.Target, meeting.Point, 1f, result =>
            {
                pending--;
                if (closed || Map != World.world) return;
                bool hurt = result.HealthLost > 0, shielded = result.ShieldAbsorbed > 0f;
                if (hurt)
                    ReportResult(SpellResultKind.Damage, meeting.Point, forward, meeting.Target, result.HealthLost,
                        height: meeting.Point.z);
                string outcome = hurt ? "木伤结算" : shielded ? "护盾吸收" : "未扣血";
                Report(leaf.Name + outcome, meeting.Point, meeting.Time, forward, meeting.Target,
                    result.HealthLost, result.ShieldAbsorbed,
                    hurt ? EffectEventKind.Damage : shielded ? EffectEventKind.Clash : EffectEventKind.WorldResult,
                    height: meeting.Point.z);
            }))
            pending++;
    }

    /// <summary>换世界或退出后不再写入本次的伤害回执。</summary>
    protected override void OnCancel() => closed = true;

    /// <summary>两枚从同一脚位的前方、同一离地高度送出。</summary>
    private Vector3 LaunchPoint => origin + (Vector3)(forward * LaunchLead);

    /// <summary>由该枚实际离手时点取得沿直线飞行的中心。</summary>
    /// <param name="leaf">所查的木叶。</param>
    /// <param name="at">从受理以来的时间。</param>
    private Vector3 CentreAt(Leaf leaf, float at) =>
        LaunchPoint + (Vector3)(forward * (Speed * Mathf.Clamp(at - leaf.Release, 0f, FlightTime)));

    /// <summary>记录真实动作点，同时保存来向和高度供实机核对。</summary>
    /// <param name="phase">动作或结果名称。</param>
    /// <param name="point">世界位置及离地高度。</param>
    /// <param name="at">从受理以来的时间。</param>
    /// <param name="kind">动作或结果的类别。</param>
    /// <param name="target">被碰到的敌人编号，其他情况为零。</param>
    private void Note(string phase, Vector3 point, float at, EffectEventKind kind, long target = 0) =>
        Report(phase, point, at, forward, target, kind: kind, height: point.z);

    /// <summary>其中一枚木叶的时间表和实际停止点。</summary>
    /// <param name="name">该拍的固定事件前缀。</param>
    /// <param name="release">这枚叶的离手时间。</param>
    private sealed class Leaf(string name, float release)
    {
        /// <summary>记录使用的拍号和离手时间。</summary>
        internal readonly string Name = name;
        internal readonly float Release = release;

        /// <summary>已经确认的第一个停点。</summary>
        internal Meeting? Stop;
    }
}
