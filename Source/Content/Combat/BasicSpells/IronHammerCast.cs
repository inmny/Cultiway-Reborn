using System.Linq;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>沿瞄准方向举起一柄临时铁槌，只在槌脚落地时结算一次。</summary>
/// <param name="order">正式受理交来的目标、倍率和任务边界。</param>
/// <param name="headScale">槌头及真实落击范围的尺寸倍率。</param>
/// <param name="appearance">铁槌巨相的尺寸和成形速度。</param>
/// <param name="targets">同一阵中已经受击的人。</param>
internal sealed class IronHammerCast(ActiveAbilityTarget order, float headScale = 1f,
    SpellAppearance appearance = default, SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.IronHammer", "element_root/iron",
        Cost, Range, 0f, target => new IronHammerCast(target))
    {
        AimRule = (caster, target) => CanAim(caster, target),
        AlsoCheckDefaultAim = true,
        Pattern = new("#c4ceda")
        {
            Release = ReleaseAt,
            Scale = true,
            Power = true,
            Once = true,
            VisualScale = true,
            VisualGrowth = true,
            AimAtEnemies = true,
            Sequential = true,
            Results = [SpellResultKind.Damage],
            Create = (_, target, part, look, affected) => new IronHammerCast(target, part.Slot.Scale, look, affected),
        },
    };

    /// <summary>正式登记编号、受理灵力和可选方向的最远瞄准距离。</summary>
    internal const string AbilityId = "basic.iron_hammer";
    internal const float Cost = 6f, Range = 2.5f;

    /// <summary>槌脚中心离施术者的距离，及椭圆沿出手方向与横向的半径。</summary>
    internal const float Reach = 1.8f, HalfDepth = .46f, HalfWidth = .72f;

    /// <summary>本次槌头的地面半径和半高，预警、落击与槌头画法共用。</summary>
    private readonly float halfDepth = HalfDepth * headScale, halfWidth = HalfWidth * headScale,
        headHeight = HeadHeight * headScale;

    /// <summary>向下发力和触地的时点，以及触地后还身与散尽的时长。</summary>
    internal const float ReleaseAt = .20f, LandAt = .32f, RecoverAfter = .17f, FinishAfter = .31f;
    internal const float GrandReleaseAt = .74f, GrandLandAt = 1.22f, GrandFinishAfter = .68f;
    internal const float HeadHeight = .33f;

    /// <summary>巨相要在远景留出成形、沉落和看清碎铁散尽的时间。</summary>
    private bool Grand => appearance.Target > 1f;
    private float ReleaseTime => Grand ? GrandReleaseAt : ReleaseAt;
    private float LandTime => Grand ? GrandLandAt : LandAt;
    private float FinishTime => Grand ? GrandFinishAfter : FinishAfter;

    /// <summary>槌脚够得到的离地高度，以及交给普通减伤和屏障的基础铁伤。</summary>
    internal const float GroundReach = .30f, BaseDamage = 28f;

    /// <summary>受理瞬间的脚下、朝向和真实落点。</summary>
    private Vector3 foot;
    private Vector2 forward, side, impact;

    /// <summary>共用站姿凭据、敌我判断和一次施放的普通铁伤。</summary>
    private BodyControlLease stance;
    private CombatTargeting.CastEnemies enemies;
    private Kingdom kingdom;
    private GetHitEvent damage;

    /// <summary>世界起始时钟、实际落击停止时点和回身状态。</summary>
    private double started;
    private float time, impactAt = -1f;
    private bool right, recovering, stopped;

    /// <summary>遇阻时冻结槌的途中姿态，受阻点和槌头中心各取共同拦截回报。</summary>
    private Vector3 stopPoint;
    private IronHammerDrawing drawing;

    /// <summary>等待通常伤害队列返回的受击数。</summary>
    private int pending;

    /// <summary>受理前核对真正要砸的地块，地图边缘或任务禁区内的落点可以提前拒绝。</summary>
    /// <param name="source">准备施放的原版人物。</param>
    /// <param name="target">公共入口已确认过的目标请求。</param>
    internal static bool CanAim(Actor source, in ActiveAbilityTarget target)
    {
        Vector2 aim = target.Object?.current_position ?? (Vector2)target.Position;
        Vector2 point = (Vector2)source.current_position + AimDirection(source, aim) * Reach;
        return Allows(World.world, target.WorldScope, point);
    }

    /// <summary>停在原版脚下朝向目标，锁定一槌的方向和落点。</summary>
    /// <param name="input">正式受理的来源、瞄准点与攻击阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        started = Map.getCurWorldTime();
        foot = SpatialActorPose.Foot(Source);
        forward = AimDirection(Source, input.Target);
        side = new Vector2(-forward.y, forward.x);
        impact = (Vector2)foot + forward * Reach;
        stopPoint = (Vector3)impact;
        right = Mathf.Abs(forward.x) > .01f ? forward.x > 0f : Source.flip;
        if (!Allows(impact)) return;

        stance = BodyControlState.TryAcquire(Source.id, BodyOccupancy.Stance, forward);
        if (stance == null) return;
        Own(stance);
        Source.stopMovement();
        kingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(Source.id, kingdom, order.Object?.getID() ?? 0L);
        damage = CombatDamageEffects.PrepareDamage(Source,
            BaseDamage * order.RuntimeData.ResolveEffectScale(), ElementComposition.Static.Iron,
            damageOrigin: order.RuntimeData.DamageOrigin);
        drawing = Own(new IronHammerDrawing(Root, SpatialActorPose.Height(Source), unchecked((int)Id), appearance));
        drawing.Place(foot, impact, forward, halfDepth, halfWidth, headHeight);
        Report("铁槌凝成", impact, 0f, forward, kind: EffectEventKind.Preparing, strength: halfWidth);
    }

    /// <summary>确认仍能落击，只在到达触地时点时选敌，最后归还身体并收完余屑。</summary>
    /// <param name="elapsed">施放后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (impactAt < 0f && !CanLand())
        {
            Cancel();
            return;
        }
        if (elapsed <= time) return;
        if (time < ReleaseTime && elapsed >= ReleaseTime)
        {
            Vector3 head = drawing.HammerAt(ReleaseTime, -1f).Head;
            if (Grand)
                Report("铁槌巨相合模", head, ReleaseTime, forward,
                    kind: EffectEventKind.Active, strength: drawing.GrandScale(ReleaseTime), height: head.z);
            Report("铁槌下砸", head, ReleaseTime, forward, kind: EffectEventKind.Released, height: head.z);
        }
        if (impactAt < 0f && elapsed >= ReleaseTime)
        {
            CheckBarriers(Mathf.Max(time, ReleaseTime), Mathf.Min(elapsed, LandTime), elapsed);
            if (impactAt < 0f && elapsed >= LandTime)
            {
                impactAt = elapsed;
                Strike();
            }
        }
        time = elapsed;

        float after = impactAt < 0f ? -1f : elapsed - impactAt;
        if (!recovering && after >= RecoverAfter)
        {
            recovering = true;
            stance.Dispose();
            Report("铁槌回身", stopPoint, elapsed, forward, kind: EffectEventKind.Recovering, height: stopPoint.z);
        }
        if (after >= FinishTime && pending == 0)
        {
            Report("铁槌散尽", stopPoint, elapsed, forward, kind: EffectEventKind.Completed, height: stopPoint.z);
            Complete();
            return;
        }
        drawing.Draw(elapsed, after);
    }

    /// <summary>触地前失去原站姿、离开原位置或失去落点许可时收招。</summary>
    private bool CanLand() => stance?.IsHeld == true && order.WorldScope?.IsValid() != false &&
        (SpatialActorPose.Foot(Source) - foot).sqrMagnitude <= .12f * .12f && Allows(impact);

    /// <summary>沿下砸弧分小段交给共用屏障入口，命中后在该处收槌。</summary>
    /// <param name="start">本帧有效下砸的开始时点。</param>
    /// <param name="end">本帧有效下砸的结束时点。</param>
    /// <param name="elapsed">当前实际确认结果的时点。</param>
    private void CheckBarriers(float start, float end, float elapsed)
    {
        Vector3 from = drawing.HammerAt(start, -1f).Head;
        while (start < end)
        {
            float next = Mathf.Min(start + .025f, end);
            Vector3 to = drawing.HammerAt(next, -1f).Head;
            if (ConstructedAbilityService.InterceptFireOrb(from, to, headHeight, kingdom, Source.id, damage.Damage,
                    false, out var barrier, out Vector3 orbit))
            {
                Vector3 blockedHead = barrier?.Centre ?? orbit;
                stopPoint = barrier?.Point ?? orbit;
                Vector3 step = to - from;
                float fraction = Mathf.InverseLerp(0f, step.sqrMagnitude, Vector3.Dot(blockedHead - from, step));
                drawing.Stop(Mathf.Lerp(start, next, fraction), blockedHead, stopPoint);
                impactAt = elapsed;
                Report(barrier != null ? "铁槌撞屏障" : "铁槌遭环火拦截", stopPoint, elapsed, forward,
                    kind: EffectEventKind.Clash, height: stopPoint.z);
                return;
            }
            start = next;
            from = to;
        }
    }

    /// <summary>取实际瞄准方向，原地选点时沿用人物当前朝向。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="aim">地图上指向的位置。</param>
    internal static Vector2 AimDirection(Actor source, Vector2 aim)
    {
        Vector2 direction = (aim - (Vector2)source.current_position).normalized;
        return direction != Vector2.zero ? direction : source.flip ? Vector2.right : Vector2.left;
    }

    /// <summary>用和公共入口相同的规则核对触地与敌人脚下。</summary>
    /// <param name="point">接触点或敌人脚下。</param>
    private bool Allows(Vector2 point) => Allows(Map, order.WorldScope, point);

    /// <summary>核对地块存在且仍在世界任务允许的范围内。</summary>
    /// <param name="map">本次施放所属的世界。</param>
    /// <param name="scope">可选的世界任务边界。</param>
    /// <param name="point">要核对的地图坐标。</param>
    private static bool Allows(MapBox map, ConstructionWorldScope scope, Vector2 point)
    {
        WorldTile tile = map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile != null && scope?.Allows(AbilityId, tile) != false;
    }

    /// <summary>用槌脚的长宽判断一个脚点是否位于击中区内。</summary>
    /// <param name="offset">从槌脚中心到脚点的地面偏移。</param>
    internal static bool InFootprint(Vector2 offset, Vector2 forward, Vector2 side, float halfDepth, float halfWidth)
    {
        float depth = Vector2.Dot(offset, forward) / halfDepth;
        float across = Vector2.Dot(offset, side) / halfWidth;
        return depth * depth + across * across <= 1f;
    }

    /// <summary>在真实触地的一拍快照敌人，每个合格的脚点进一次普通受击队列。</summary>
    private void Strike()
    {
        Report("铁槌触地", impact, impactAt, forward, kind: EffectEventKind.Active, strength: halfWidth);
        var feet = CombatTargeting.EnemiesAround(impact, halfWidth, enemies)
            .Where(actor => actor.position_height <= GroundReach &&
                InFootprint(actor.current_position - impact, forward, side, halfDepth, halfWidth) &&
                Allows(actor.current_position) && targets?.CanAffect(actor.id) != false)
            .Select(actor => (actor.id, Point: SpatialActorPose.Foot(actor)))
            .Distinct().OrderBy(target => target.id).ToArray();
        foreach (var (target, point) in feet)
        {
            if (!CombatDamageEffects.QueueContact(damage, target, point, 1f, result =>
            {
                pending--;
                if (stopped || Map != World.world || result.SettledCount == 0) return;
                if (result.HealthLost > 0 || result.ShieldAbsorbed > 0f)
                    targets?.Mark(target);
                if (result.HealthLost > 0)
                {
                    Report("铁槌受伤", point, impactAt, forward, target, result.HealthLost, result.ShieldAbsorbed,
                        EffectEventKind.Damage, height: point.z);
                    ReportResult(SpellResultKind.Damage, point, forward, target, result.HealthLost, height: point.z);
                }
                else if (result.ShieldAbsorbed > 0f)
                    Report("铁槌屏障吸收", point, impactAt, forward, target, shield: result.ShieldAbsorbed,
                        kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed, height: point.z);
            })) continue;

            pending++;
            Report("铁槌触敌", point, impactAt, forward, target, kind: EffectEventKind.Contact, height: point.z);
        }

        if (pending == 0)
            Report("铁槌落空", impact, impactAt, forward);
    }

    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        if (actor != Source || !SourceAlive || stance?.IsHeld != true) return false;
        float age = (float)(Map.getCurWorldTime() - started);
        return drawing.PaintCaster(renderer, age, impactAt < 0f ? -1f : age - impactAt, right);
    }

    /// <summary>停止接收迟到的回执，站姿和画布由共同施放入口回收。</summary>
    protected override void OnCancel()
    {
        stopped = true;
        if (!Finished && Map == World.world)
            Report("铁槌中断", impact, (float)(Map.getCurWorldTime() - started), forward, kind: EffectEventKind.Interrupted);
    }
}
