using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从掌前送出低飞的沙石锥，只在碰到第一名接地敌人时排一次土伤。</summary>
/// <param name="order">本次施放的瞄准、伤害倍率和地块许可。</param>
/// <param name="appearance">螺壳的巨相大小和增长时长。</param>
internal sealed partial class SandSpindleCast(ActiveAbilityTarget order, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SandSpindle", "element_root/earth",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanAim(caster, target),
        Pattern = new("#e5c398")
        {
            Release = ReleaseAt, Power = true, AimAtEnemies = true, VisualScale = true, VisualGrowth = true,
            Create = (input, aim, _, look, _) => CanAim(input.Source, aim) ? new SandSpindleCast(aim, look) : null,
            Results = [SpellResultKind.Damage, SpellResultKind.Arrived],
        },
    };

    /// <summary>共用登记所用的编号、灵力费用、从脚下量起的射程和基础土伤。</summary>
    internal const string AbilityId = "basic.sand_spindle";
    internal const float Cost = 5f, Range = 6.5f, BaseDamage = 24f;

    /// <summary>掌前送出的距离、飞速及聚砂、成锥和碎屑散尽的世界秒数。</summary>
    internal const float HandLead = .42f, Speed = 15.5f, FormAt = ReleaseAt + .092f,
        ReachAt = ReleaseAt + (Range - HandLead) / Speed, DebrisTime = .36f;

    /// <summary>从聚砂开始到实际离手的世界秒数。</summary>
    internal const float ReleaseAt = .13f;

    /// <summary>起手所选方向、离手位置和已经确定的接触面。</summary>
    private Vector2 aim, forward;
    private Vector3 hand, contact;
    private Vector2 rebound;

    /// <summary>世界时钟、上一帧和实际停点，及是否已离手或正在等回执。</summary>
    private double started;
    private float time, stoppedAt = -1f;
    private bool released, waitingForDamage, cancelled;

    /// <summary>冻结的敌我条件、本次土伤和专属画层。</summary>
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;
    private SandSpindleDrawing drawing;

    /// <summary>离手后的砂锥沿实际方向自行飞完。</summary>
    protected override bool SurvivesSource => released;

    /// <summary>可朝范围内的人物或地点出手，包括墙后的落点。</summary>
    /// <param name="source">准备出手的原版人物。</param>
    /// <param name="target">选定方向和地块许可。</param>
    internal static bool CanAim(Actor source, in ActiveAbilityTarget target)
    {
        if (World.world is not { } map || source?.data == null || !source.isAlive() ||
            target.WorldScope?.IsValid() == false || !WallSparkContact.IsGrounded(map, source) ||
            target.WorldScope?.Allows(AbilityId, WallSparkContact.TileAt(map, source.current_position)) == false) return false;

        Vector2 point = target.Object?.current_position ?? (Vector2)target.Position;
        float distance = (point - source.current_position).sqrMagnitude;
        return distance > .000001f && distance <= Range * Range &&
            WallSparkContact.TileAt(map, point) is { } tile && target.WorldScope?.Allows(AbilityId, tile) != false;
    }

    /// <summary>共用入口核对瞄准后建立一次施放。</summary>
    /// <param name="input">施术者和实际瞄准位置。</param>
    /// <param name="target">正式受理的选点和许可。</param>
    internal static SandSpindleCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanAim(input.Source, target) ? new SandSpindleCast(target) : null;

    /// <summary>取得世界时间与土伤参数，在掌前聚起沙石。</summary>
    /// <param name="input">实际来源、瞄准点和攻击阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        aim = input.Target;
        forward = (aim - Source.current_position).normalized;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? order.AttackKingdom ?? Source.kingdom,
            order.Object?.getID() ?? 0L);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Earth, damageOrigin: order.RuntimeData.DamageOrigin);
        started = Map.getCurWorldTime();
        drawing = Own(new SandSpindleDrawing(Root, unchecked((int)Id), appearance));
        hand = ReadHand(0f);
        CaptureBodies();
        RememberBodies();
        Report("砂螺聚砂", hand, 0f, forward, kind: EffectEventKind.Preparing, height: hand.z);
    }

    /// <summary>先更新掌前位置，再分段扫掠真实飞行，停下后只播放碎屑并等回执。</summary>
    /// <param name="elapsed">施放以来经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (stoppedAt < 0f)
        {
            if (order.WorldScope?.IsValid() == false || !released && !WallSparkContact.IsGrounded(Map, Source))
            {
                Cancel();
                return;
            }

            CaptureBodies();
            if (!released)
            {
                hand = ReadHand(elapsed);
                if (elapsed >= ReleaseAt) Release();
            }

            if (released && stoppedAt < 0f)
            {
                float from = Mathf.Max(time, ReleaseAt);
                float to = Mathf.Min(elapsed, ReachAt);
                if (from < FormAt && to > from) Sweep(from, Mathf.Min(to, FormAt), elapsed);
                if (stoppedAt < 0f && to > FormAt) Sweep(Mathf.Max(from, FormAt), to, elapsed);
                if (stoppedAt < 0f && to >= ReachAt)
                {
                    Vector3 end = PoseAt(ReachAt).Tip;
                    Stop(ReachAt, end, "砂螺力尽", EffectEventKind.Recovering);
                    ReportResult(SpellResultKind.Arrived, end, forward, height: end.z);
                }
            }
            RememberBodies();
        }

        time = elapsed;
        float debrisDuration = appearance.Target > 1f ? .62f : DebrisTime;
        if (stoppedAt < 0f)
        {
            if (released) drawing.Fly(PoseAt(elapsed), forward, elapsed - ReleaseAt);
            else drawing.Gather(hand, forward, elapsed / ReleaseAt);
        }
        else if (elapsed >= stoppedAt + debrisDuration && !waitingForDamage)
        {
            Report("砂螺散尽", contact, elapsed, forward, kind: EffectEventKind.Completed, height: contact.z);
            Complete();
        }
        else drawing.Break(PoseAt(stoppedAt), contact, forward, rebound, elapsed - stoppedAt, debrisDuration, stoppedAt);
    }

    /// <summary>用原版手部位置从靠身收砂过渡到向前甩出。</summary>
    /// <param name="at">用于取样手势的世界秒数。</param>
    private Vector3 ReadHand(float at)
    {
        Vector2 delta = aim - Source.current_position;
        if (delta.sqrMagnitude > .000001f) forward = delta.normalized;
        return HandAt(Source, forward, at);
    }

    internal static Vector3 HandAt(Actor source, Vector2 forward, float at)
    {
        float drive = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.045f, ReleaseAt, at));
        Vector3 point = SpatialActorPose.Hand(source, forward, Mathf.Lerp(.08f, HandLead, drive));
        point.z = Mathf.Clamp(point.z, .32f, .65f);
        return point;
    }

    /// <summary>固定飞行方向。墙紧挨身前时，先将实际出手点截在墙面。</summary>
    private void Release()
    {
        released = true;
        SandSpindlePose pose = PoseAt(ReleaseAt);
        var atHand = Solid(pose);
        Vector2 foot = Source.current_position;
        var atFoot = Solid(new SandSpindlePose(new Vector3(foot.x, foot.y, hand.z), pose.Size));
        WallStop wall = FirstBlock(atFoot, atHand, AbilityContactIndex.Swept(atFoot, atHand));
        if (wall.Fraction <= 1f) hand = wall.Point;
        Report("砂螺离手", hand, ReleaseAt, forward, kind: EffectEventKind.Released, height: hand.z);
        if (wall.Fraction <= 1f) Block(ReleaseAt, wall);
    }

    /// <summary>实际锥尖、离地高度和成形量同时交给扫掠与作画。</summary>
    /// <param name="at">本次施放内要取样的世界秒数。</param>
    private SandSpindlePose PoseAt(float at)
    {
        float form = Mathf.InverseLerp(ReleaseAt, FormAt, at);
        Vector3 tip = hand + (Vector3)(forward * (Speed * (at - ReleaseAt)));
        tip.z = Mathf.Lerp(hand.z, SandSpindlePose.FlightHeight, form);
        return new SandSpindlePose(tip, Mathf.Lerp(.14f, 1f, form));
    }

    /// <summary>锁住第一次触点，后续帧只画碎屑。</summary>
    /// <param name="at">实际停止的世界秒数。</param>
    /// <param name="point">实际相碰面或飞行终点。</param>
    /// <param name="phase">用来辨认停止原因的事件名。</param>
    /// <param name="kind">共用实录里的事件种类。</param>
    /// <param name="target">实际碰到的人物编号。</param>
    private void Stop(float at, Vector3 point, string phase, EffectEventKind kind, long target = 0)
    {
        stoppedAt = at;
        contact = point;
        Report(phase, point, at, forward, target, kind: kind, height: point.z);
    }

    /// <summary>从实际挡面向外碎开，墙与地块只参与接触判断。</summary>
    /// <param name="at">实际碰到挡面的时点。</param>
    /// <param name="wall">已经确认的挡格和接触点。</param>
    private void Block(float at, in WallStop wall)
    {
        rebound = wall.Away;
        Stop(at, wall.Point, WallSparkContact.IsIron(wall.Tile) ? "砂螺撞铁墙" : "砂螺受阻", EffectEventKind.Clash);
    }

    /// <summary>只把第一名敌人的触点送入受击队列，再记录真正的结算结果。</summary>
    /// <param name="target">扫掠碰到的敌人编号。</param>
    /// <param name="at">实际碰到的时点。</param>
    /// <param name="point">敌人和锥体的实际触点。</param>
    private void Strike(long target, float at, Vector3 point)
    {
        Stop(at, point, "砂螺触敌", EffectEventKind.Contact, target);
        waitingForDamage = CombatDamageEffects.QueueContact(damage, target, point, 1f, result =>
        {
            waitingForDamage = false;
            if (cancelled || Map != World.world || result.SettledCount == 0) return;
            bool hurt = result.HealthLost > 0;
            if (hurt) ReportResult(SpellResultKind.Damage, point, forward, target, result.HealthLost, height: point.z);
            Report("砂螺受击回执", point, (float)(Map.getCurWorldTime() - started), forward, target,
                result.HealthLost, result.ShieldAbsorbed, hurt ? EffectEventKind.Damage : EffectEventKind.WorldResult,
                strength: hurt ? result.HealthLost : result.ShieldAbsorbed, height: point.z);
        });
    }

    /// <summary>施放退出后忽略迟到的回执，画层由共用入口回收。</summary>
    protected override void OnCancel() => cancelled = true;
}

/// <summary>锥尖所在的地图点和从掌前小团到完整砂锥的大小。</summary>
/// <param name="tip">锥尖的实际位置和高度。</param>
/// <param name="size">相对完整砂锥的尺寸。</param>
internal readonly struct SandSpindlePose(Vector3 tip, float size)
{
    /// <summary>完整锥体的长度、最宽处半径和低飞高度，单位为地块。</summary>
    internal const float Length = 1.66f, Width = .49f, Depth = .39f, FlightHeight = .41f;

    /// <summary>锥尖及当前成形大小。</summary>
    internal readonly Vector3 Tip = tip;
    internal readonly float Size = size;
}
