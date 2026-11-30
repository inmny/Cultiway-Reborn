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

/// <summary>掌前短凝一枚冰棱，离手后沿固定方向飞行，在首次接触敌人时碎裂。</summary>
/// <param name="order">正式入口交给本次施放的瞄准、倍率和任务边界。</param>
/// <param name="appearance">本阵位的巨相尺寸及成形时间。</param>
internal sealed partial class IceLanceCast(ActiveAbilityTarget order, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.ice_lance", "Cultiway.BasicSpell.IceLance", "skill_modifiers/freeze",
        6f, Range, 0f, target => new IceLanceCast(target))
    {
        Pattern = new("#ACE3F5")
        {
            Release = ReleaseAt,
            Power = true,
            AimAtEnemies = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Damage],
            Create = (_, aim, _, look, _) => new IceLanceCast(aim, look),
        },
    };

    /// <summary>正式入口的瞄准距离，也是棱尖到出手处的最大前向距离，单位为地块。</summary>
    internal const float Range = 10f;

    private IceLanceDrawing drawing;

    /// <summary>凝晶结束、身姿回正的时间，单位为世界秒。</summary>
    internal const float ReleaseAt = .34f, RecoverAt = .66f;

    /// <summary>冰棱离手后的速度、晶体尺寸和出手时棱尖的前伸距离。</summary>
    internal const float Speed = 12f, Length = 1.4f, HalfWidth = .24f, LaunchLead = 1.16f;

    /// <summary>棱尖走完整段路径的时间，以及命中和掠空各自的收尾时间。</summary>
    internal const float ReachAt = ReleaseAt + (Range - LaunchLead) / Speed, ShatterTime = .89f, MissTime = .31f;

    /// <summary>一次命中的基础冰伤害，仍经过正常减伤和护盾。</summary>
    internal const float BaseDamage = 28f;

    /// <summary>按原有规则采集人物，保留上一帧边界以计算同时移动的接触。</summary>
    private readonly List<CombatTargeting.TargetBody> bodies = new();
    private readonly Dictionary<long, AbilityCapsule> previousBodies = new();
    private readonly HashSet<long> excluded = new();

    /// <summary>实际出手、碰撞和结算都沿用本次受理的归属。</summary>
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;

    /// <summary>瞄准点和出手方向，以及最后一次持晶、离手、收尾的位置。</summary>
    private Vector2 aim, forward;
    private Vector3 heldTip, launchTip, endPoint;

    /// <summary>上一帧的时间、本次飞行结束时间，以及是否撞到人物。</summary>
    private float time, endAt = -1f;
    private bool released, shattered, waitingForDamage, stopped;

    /// <summary>离手后的冰棱和碎片可在施术者离场后走完。</summary>
    protected override bool SurvivesSource => released;

    /// <summary>受理时确定瞄准点并采集第一帧人物边界。</summary>
    /// <param name="input">实际来源、瞄准点与阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        aim = input.Target;
        forward = Source.flip ? Vector2.right : Vector2.left;
        FaceAim();
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom,
            order.Object?.getID() ?? 0L);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Ice, damageOrigin: order.RuntimeData.DamageOrigin);
        CaptureBodies(Source.current_position);
        RememberBodies();
        drawing = Own(new IceLanceDrawing(Root, (int)Id, appearance, Allows, TipAt));
        heldTip = IceLanceDrawing.ChargeTip(Source, forward, 0f);
        Report("冰棱短凝", heldTip, 0f, forward, kind: EffectEventKind.Preparing, height: heldTip.z);
        Draw(0f);
    }

    /// <summary>先跟随凝晶，再扫过离手后的真实路径，最后按碰撞或掠空的时点收尾。</summary>
    /// <param name="elapsed">受理以来实际经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (endAt < 0f)
        {
            if (order.WorldScope?.IsValid() == false)
            {
                Cancel();
                return;
            }

            if (!released)
            {
                FaceAim();
                if (elapsed >= ReleaseAt)
                {
                    launchTip = IceLanceDrawing.ChargeTip(Source, forward, ReleaseAt);
                    released = true;
                    Report("冰棱离手", launchTip, ReleaseAt, forward, kind: EffectEventKind.Released, height: launchTip.z);
                }
            }

            CaptureBodies(released ? (Vector2)launchTip : Source.current_position);
            if (released) Sweep(Mathf.Max(time, ReleaseAt), Mathf.Min(elapsed, ReachAt), elapsed);
            if (endAt < 0f) RememberBodies();
        }

        time = elapsed;
        if (endAt >= 0f && elapsed >= endAt + (shattered ? ShatterTime : MissTime) && !waitingForDamage)
        {
            Report("冰棱散尽", endPoint, elapsed, forward, kind: EffectEventKind.Completed, height: endPoint.z);
            Complete();
            return;
        }
        Draw(elapsed);
    }

    protected override bool Paint(Actor actor, SpriteRenderer renderer) =>
        actor == Source && SourceAlive && IceLanceDrawing.PaintCaster(actor, renderer, forward, time);

    private void Draw(float elapsed)
    {
        bool gathering = elapsed < ReleaseAt;
        if (gathering) heldTip = IceLanceDrawing.ChargeTip(Source, forward, elapsed);
        Vector3 point = gathering ? heldTip : endAt >= 0f ? endPoint : TipAt(elapsed);
        Vector2 line = gathering ? Source.current_position : (Vector2)launchTip - forward * LaunchLead;
        drawing.Draw(elapsed, point, forward, line, Range, Vector2.one, endAt, shattered);
    }

    /// <summary>固定瞄准点仍在正前方，离手后不再调整方向。</summary>
    private void FaceAim()
    {
        Vector2 offset = aim - Source.current_position;
        if (offset.sqrMagnitude > .0001f) forward = offset.normalized;
    }

    /// <summary>沿用共用选敌和立体身体边界。</summary>
    /// <param name="centre">整条短路径附近的查询位置。</param>
    private void CaptureBodies(Vector2 centre) => CombatTargeting.CaptureBodies(centre, Range, enemies, excluded, bodies);

    /// <summary>记下还可能参与下一帧碰撞的人物边界。</summary>
    private void RememberBodies()
    {
        previousBodies.Clear();
        foreach (var body in bodies) previousBodies[body.Id] = body.Boundary;
    }

    /// <summary>沿固定轴线推进尖端，画面和判定读取同一个位置和高度。</summary>
    /// <param name="at">飞行的实际时点。</param>
    private Vector3 TipAt(float at) => launchTip + (Vector3)forward * ((at - ReleaseAt) * Speed);

    /// <summary>较宽的实芯和收尖各用一个小边界，末端接在可见棱尖上。</summary>
    /// <param name="tip">本时点的棱尖。</param>
    /// <param name="pointed">是否取细尖边界。</param>
    private AbilityCapsule Boundary(Vector3 tip, bool pointed) => Boundary(tip, forward, pointed, Vector2.one);

    internal static AbilityCapsule Boundary(Vector3 tip, Vector2 forward, bool pointed, Vector2 scale)
    {
        Vector3 axis = forward;
        float length = Length * scale.y;
        float width = HalfWidth * scale.x;
        return pointed
            ? new AbilityCapsule(0, tip - axis * (length * .54f), tip - axis * (.08f * scale.y), .08f * scale.x, null)
            : new AbilityCapsule(0, tip - axis * (length - HalfWidth * scale.y), tip - axis * (length * .52f), width, null);
    }

    /// <summary>在当前时间段内比较冰棱与敌人同时移动的首次接触，命中即停止飞行。</summary>
    /// <param name="start">受离手时点限制后的扫掠开始。</param>
    /// <param name="end">受飞行尽头限制后的扫掠结束。</param>
    /// <param name="elapsed">本帧时点，用于截取人物同时移动的区间。</param>
    private void Sweep(float start, float end, float elapsed)
    {
        Vector3 firstTip = TipAt(start), lastTip = TipAt(end);
        var firstCore = Boundary(firstTip, false);
        var lastCore = Boundary(lastTip, false);
        var firstPoint = Boundary(firstTip, true);
        var lastPoint = Boundary(lastTip, true);
        float from = Mathf.InverseLerp(time, elapsed, start), to = Mathf.InverseLerp(time, elapsed, end);
        float closest = float.PositiveInfinity;
        Vector3 contact = default;
        long target = 0;

        foreach (var body in bodies)
        {
            AbilityCapsule current = body.Boundary;
            if (!previousBodies.TryGetValue(body.Id, out AbilityCapsule previous)) previous = current;
            var before = previous.At(current, from);
            var after = previous.At(current, to);
            Check(firstCore, lastCore, before, after, body.Id);
            Check(firstPoint, lastPoint, before, after, body.Id);
        }

        if (target != 0)
            Strike(target, contact, Mathf.Lerp(start, end, closest));
        else if (end >= ReachAt)
        {
            endAt = ReachAt;
            endPoint = lastTip;
            Report("冰棱掠空", endPoint, endAt, forward, kind: EffectEventKind.Recovering, height: endPoint.z);
        }

        void Check(AbilityCapsule first, AbilityCapsule last, AbilityCapsule before, AbilityCapsule after, long id)
        {
            if (!AbilityPairSweep.Find(first, last, before, after, out float fraction, out Vector3 point, out _) ||
                fraction > closest || fraction == closest && id >= target ||
                !Allows(Vector3.Lerp(before.A, after.A, fraction)) || !Allows(point)) return;
            closest = fraction;
            contact = point;
            target = id;
        }
    }

    /// <summary>允许作用的地块由地图及正式任务边界确定。</summary>
    /// <param name="point">人物脚下或相碰表面的地面位置。</param>
    private bool Allows(Vector2 point)
    {
        WorldTile tile = Map.GetTileSimple(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile != null && order.WorldScope?.Allows(Definition, tile) != false;
    }

    /// <summary>在碰撞点碎裂，并且只向标准受击队列提交一次。</summary>
    /// <param name="target">最早碰到的人物。</param>
    /// <param name="point">冰晶真实接触的表面位置和高度。</param>
    /// <param name="at">连续扫掠求出的接触时间。</param>
    private void Strike(long target, Vector3 point, float at)
    {
        shattered = true;
        endPoint = point;
        endAt = at;
        Report("冰棱碰撞", point, at, forward, target, kind: EffectEventKind.Contact, height: point.z);
        waitingForDamage = CombatDamageEffects.QueueContact(damage, target, point, 1f, result =>
        {
            waitingForDamage = false;
            if (stopped || Map != World.world || result.SettledCount == 0) return;
            if (result.HealthLost > 0 || result.ShieldAbsorbed > 0f)
                Report("冰棱受击结算", point, at, forward, target, result.HealthLost, result.ShieldAbsorbed,
                    result.HealthLost > 0 ? EffectEventKind.Damage : EffectEventKind.Clash,
                    strength: result.HealthLost > 0 ? result.HealthLost : result.ShieldAbsorbed, height: point.z);
            if (result.HealthLost > 0)
                ReportResult(SpellResultKind.Damage, point, forward, target, result.HealthLost, height: point.z);
        });
    }

    /// <summary>退出时停收伤害回执。同世界里的中断另有记录。</summary>
    protected override void OnCancel()
    {
        stopped = true;
        if (!Finished && Map == World.world)
        {
            Vector3 point = endAt >= 0f ? endPoint : released ? TipAt(time) : heldTip;
            Report("冰棱中止", point, time, forward, kind: EffectEventKind.Interrupted, height: point.z);
        }
    }
}
