using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>点选近处的实地，出水时从一名贴地敌人的脚下送出一次竖直受力。</summary>
/// <param name="order">本次的点选、敌我关系和地块许可。</param>
/// <param name="spread">水根宽度倍数。收窄水根会把水势向上集中。</param>
/// <param name="appearance">泉冠的可见体积与长成时间。</param>
/// <param name="targets">整阵共用的已托起人物记录。</param>
internal sealed class GeyserLiftCast(ActiveAbilityTarget order, float spread = 1f,
    SpellAppearance appearance = default, SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.GeyserLift", "element_root/water",
        Cost, Range, Radius,
        Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanPlace(caster, target),
        Role = BasicSpellRole.Control,
        Pattern = new("#6bd4ed")
        {
            Release = Windup,
            Scale = true,
            Once = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.GroundContact],
            Create = (input, target, part, look, shared) => CanPlaceAt(input.Source, input.Target, target)
                ? new GeyserLiftCast(target, part.Slot.Scale, look, shared) : null,
        },
    };

    /// <summary>供基础法术登记使用的编号。</summary>
    internal const string AbilityId = "basic.geyser_lift";

    /// <summary>建议灵力费用、点选最远距离及实际选人半径。</summary>
    internal const float Cost = 5f, Range = 4.2f, Radius = .72f;

    /// <summary>普通受术者的预定峰值及允许成功托起的最低高度。</summary>
    internal const float Lift = .72f, MinimumLift = .60f;

    /// <summary>起势、空涌起落、开始退水与水滴收尽的世界秒数。</summary>
    internal const float Windup = .18f, EmptyFlight = .44f, FoldAt = .19f, DrainTime = .46f;

    /// <summary>收窄时泉顶更高、退水略迟，宽度放大时仍保持原来的竖直力度。</summary>
    private float SelectRadius => Radius * spread;
    private float LiftGain => Gain(spread);
    internal static float Gain(float spread) => 1f + (1f - Mathf.Clamp01(spread)) * 1.1f;
    private float FlightTimeScale => Mathf.Sqrt(LiftGain);

    /// <summary>点选不动。出水前固定一拍，命中后从那一拍的真实足点出水。</summary>
    private Vector2 aim, foot, forward;
    private CombatTargeting.CastEnemies enemies;
    private GeyserLiftDrawing drawing;
    /// <summary>远景泉冠及其实际长成标记。</summary>
    private GeyserLiftGrandDrawing grand;
    private bool grandCrowned;

    /// <summary>只观察确实收到本次竖直受力的人物，保存身份及读到的最高脚位。</summary>
    private Actor lifted;
    private ActorData liftedData;
    private long liftedId;
    private float peak, previousSpeed;
    private bool peaked;

    /// <summary>本次经过的世界时间和实际出水时点。</summary>
    private float time, releasedAt = -1f;
    private bool draining;

    /// <summary>水离手后自行退尽，竖直受力由共用入口走完。</summary>
    protected override bool SurvivesSource => releasedAt >= 0f;

    /// <summary>供正式登记在支付前校验近处可站地面，允许点选空地。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">正式入口送来的点选及许可。</param>
    internal static bool CanPlace(Actor source, in ActiveAbilityTarget target) =>
        CanPlaceAt(source, target.Position, target);

    /// <summary>用正式入口的真实点选建立施放。</summary>
    /// <param name="input">来源与实际瞄准点。</param>
    /// <param name="target">本次的目标资料。</param>
    internal static GeyserLiftCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanPlaceAt(input.Source, input.Target, target) ? new GeyserLiftCast(target) : null;

    /// <summary>核对来源、距离和点选所在的实地。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="point">供绘制及范围结算的地图点。</param>
    /// <param name="target">正式点选及许可。</param>
    private static bool CanPlaceAt(Actor source, Vector2 point, in ActiveAbilityTarget target) =>
        source?.data != null && source.isAlive() && target.Object == null &&
        (point - source.current_position).sqrMagnitude <= Range * Range &&
        target.WorldScope?.IsValid() != false && AllowsGround(World.world, point, target);

    /// <summary>记录点选和真实阵营，在点选处压出短促的水根预兆。</summary>
    /// <param name="input">共用施放入口送来的来源、位置和阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        aim = foot = input.Target;
        forward = (aim - Source.current_position).normalized;
        if (forward == Vector2.zero) forward = input.Right ? Vector2.right : Vector2.left;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? order.AttackKingdom ?? Source.kingdom);
        drawing = Own(new GeyserLiftDrawing(Root, Id % 2 == 0));
        if (appearance.Target > 1f)
            grand = Own(new GeyserLiftGrandDrawing(Root, appearance, Id % 2 == 0));
        drawing.Gather(aim, SelectRadius, 0f);
        grand?.Gather(aim, forward, SelectRadius, 0f);
        Note("泉涌起势", EffectEventKind.Preparing, strength: SelectRadius);
    }

    /// <summary>到点只结算一次，随后收水并读出原版人物的实际落地结果。</summary>
    /// <param name="elapsed">施放以来经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (releasedAt < 0f)
        {
            if (order.WorldScope?.IsValid() == false || !AllowsGround(Map, aim, order))
            {
                Cancel();
                return;
            }
            if (time < Windup)
            {
                drawing.Gather(aim, SelectRadius, time / Windup);
                grand?.Gather(aim, forward, SelectRadius, time / Windup);
                return;
            }
            Release();
        }

        float releasedAge = time - releasedAt;
        float age = releasedAge / FlightTimeScale;
        float height = lifted != null ? ObserveHeight() : 0f;
        if (!draining && age >= FoldAt)
        {
            draining = true;
            Note("泉涌退水", EffectEventKind.Recovering, height);
        }
        if (age < DrainTime)
        {
            float flight = Mathf.Clamp01(age / EmptyFlight);
            float waterHeight = liftedId == 0 ? Lift * LiftGain * 4f * flight * (1f - flight) : height;
            drawing.Burst(foot, age, waterHeight, FoldAt, DrainTime, spread);
        }
        else drawing.Clear();

        if (grand != null && releasedAge < GeyserLiftGrandDrawing.Duration)
        {
            float crown = grand.Burst(foot, forward, SelectRadius, releasedAge, height);
            if (!grandCrowned && releasedAge >= GeyserLiftGrandDrawing.CrownAt)
            {
                grandCrowned = true;
                Note("泉涌巨相翻冠", EffectEventKind.Active, crown);
            }
            return;
        }
        if (lifted == null && age >= DrainTime)
        {
            Note("泉涌退尽", EffectEventKind.Completed);
            Complete();
        }
        else grand?.Clear();
    }

    /// <summary>出水这一拍按脚点距离选一人，同距取较小编号，空场从原点出水。</summary>
    private void Release()
    {
        releasedAt = time;
        Actor chosen = null;
        float nearest = float.PositiveInfinity;
        float speed = 0f;
        foreach (Actor actor in CombatTargeting.EnemiesAround(aim, SelectRadius, enemies))
        {
            Vector2 point = SpatialActorPose.Foot(actor);
            float distance = (point - aim).sqrMagnitude;
            if (distance > nearest || distance == nearest && actor.id >= chosen.id ||
                targets?.CanAffect(actor.id) == false ||
                !TryLiftSpeed(actor, point, out float candidateSpeed)) continue;
            chosen = actor;
            nearest = distance;
            speed = candidateSpeed;
        }

        if (chosen != null)
        {
            ConstructedActorImpulse.BeginDirected(chosen, Vector3.forward * speed, 0f,
                ConstructedAbilityService.BodyTerrain);
            if (ConstructedActorImpulse.Owns(chosen))
            {
                lifted = chosen;
                liftedData = chosen.data;
                liftedId = chosen.id;
                targets?.Mark(liftedId);
                previousSpeed = speed;
                foot = SpatialActorPose.Foot(chosen);
            }
        }

        Note("泉涌出水", EffectEventKind.Released);
        Note(lifted != null ? "泉涌顶起" : "泉涌空涌",
            lifted != null ? EffectEventKind.Contact : EffectEventKind.WorldResult);
    }

    /// <summary>只托稳贴地面的人，用共用受力的重力与抗力求向上的初速。</summary>
    /// <param name="actor">当前圈内的敌人。</param>
    /// <param name="point">当前真实脚点。</param>
    /// <param name="speed">交给定向受力入口的世界竖直速度。</param>
    private bool TryLiftSpeed(Actor actor, Vector2 point, out float speed) =>
        TryLiftSpeed(Map, Source, actor, point, order, LiftGain, out speed);

    internal static bool TryLiftSpeed(MapBox map, Actor caster, Actor actor, Vector2 point,
        in ActiveAbilityTarget order, float gain, out float speed)
    {
        speed = 0f;
        if (actor.under_forces || actor.position_height != 0f || actor.move_jump_offset.y != 0f ||
            actor.isInAir() || actor.is_unconscious || actor.isImmovable() || actor.mustAvoidGround() ||
            actor.asset.is_boat || !actor.asset.can_be_moved_by_powers ||
            actor.stats.hasTag(ActorControlTags.Staggered) || BodyControlState.IsBusy(actor.id, BodyOccupancy.Stance) ||
            !AllowsGround(map, point, order)) return false;

        float massGravity = Mathf.Min(actor.stats["mass"] * SimGlobals.m.gravity, 20f);
        float lift = Lift * Mathf.Clamp01(actor.GetExtend().ForceResponseScale(caster));
        if (!(massGravity > 0f && lift >= MinimumLift)) return false;
        lift *= gain;

        float ground = ConstructedAbilityService.BodyTerrain?.Sample(point.x, point.y) ?? 0f;
        float bodyHeight = SpatialActorPose.Height(actor);
        float top = ground + bodyHeight * 1.04f;
        if (BodyLocomotion.CeilingHeight?.Invoke(new Vector3(point.x, point.y, ground),
                bodyHeight * .16f, top) < top + lift) return false;

        speed = massGravity * Mathf.Sqrt(.6f * lift);
        return true;
    }

    /// <summary>逐拍读取真正的脚高，不写人物位置。别的动作接手时停止观察。</summary>
    /// <returns>这拍仍属于本次受力的高度。</returns>
    private float ObserveHeight()
    {
        if (lifted.data == liftedData && lifted.isAlive() && !lifted.isInAir() &&
            (lifted.current_position - foot).sqrMagnitude <= .000001f)
        {
            float height = lifted.position_height;
            if (ConstructedActorImpulse.Owns(lifted))
            {
                Vector3 speed = ConstructedActorImpulse.Velocity(lifted);
                if ((Vector2)speed == Vector2.zero && speed.z <= previousSpeed + .001f)
                {
                    previousSpeed = speed.z;
                    if (height > 0f && peak == 0f) Note("泉涌离地", EffectEventKind.WorldResult, height);
                    if (!peaked && height < peak)
                    {
                        peaked = true;
                        Note("泉涌最高", EffectEventKind.WorldResult, peak);
                    }
                    peak = Mathf.Max(peak, height);
                    return height;
                }
            }
            else if (!lifted.under_forces && height == 0f && peak > 0f)
            {
                if (!peaked) Note("泉涌最高", EffectEventKind.WorldResult, peak);
                Note("泉涌落地", EffectEventKind.WorldResult, strength: peak);
                ReportResult(SpellResultKind.GroundContact, SpatialActorPose.Foot(lifted), forward, liftedId, peak);
            }
        }
        lifted = null;
        return 0f;
    }

    /// <summary>从真实地图点取可站立的安全地面，检查本次施放是否获准触及。</summary>
    /// <param name="map">本次所属的原版世界。</param>
    /// <param name="point">点选或实际脚下。</param>
    /// <param name="target">本次任务许可。</param>
    internal static bool AllowsGround(MapBox map, Vector2 point, in ActiveAbilityTarget target)
    {
        WorldTile tile = map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile?.Type is { ground: true, block: false, wall: false, mountains: false, liquid: false,
            lava: false, damage_units: false, walk_multiplier: > 0f } &&
            tile.top_type?.wall != true && tile.building?.isAlive() != true && !tile.isOnFire() &&
            target.WorldScope?.Allows(AbilityId, tile) != false;
    }

    /// <summary>观察事件使用已经确认的脚点和脚高，落地时可附上实测峰值。</summary>
    /// <param name="phase">实录中的阶段名。</param>
    /// <param name="kind">阶段对应的事件类别。</param>
    /// <param name="height">读到的脚高。</param>
    /// <param name="strength">可选的范围或实测峰值。</param>
    private void Note(string phase, EffectEventKind kind, float height = 0f, float? strength = null) =>
        Report(phase, foot, time, Vector2.zero, liftedId, kind: kind, strength: strength, height: height);
}
