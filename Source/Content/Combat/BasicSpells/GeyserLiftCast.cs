using Cultiway.Core.Visuals.ActorActions;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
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
internal static class GeyserLiftCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.GeyserLift", "element_root/water",
        Cost, Range, Radius,
ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanPlace(caster, target),
        Role = BasicSpellRole.Control,
    };

    /// <summary>供基础法术登记使用的编号。</summary>
    internal const string AbilityId = "basic.geyser_lift";

    /// <summary>建议灵力费用、点选最远距离及实际选人半径。</summary>
    internal const float Cost = 5f, Range = 4.2f, Radius = .72f;

    /// <summary>普通受术者的预定峰值及允许成功托起的最低高度。</summary>
    internal const float Lift = .72f, MinimumLift = .60f;

    /// <summary>起势、空涌起落、开始退水与水滴收尽的世界秒数。</summary>
    internal const float Windup = .18f, EmptyFlight = .44f, FoldAt = .19f, DrainTime = .46f;
    internal static float Gain(float spread) => 1f + (1f - Mathf.Clamp01(spread)) * 1.1f;

    /// <summary>供正式登记在支付前校验近处可站地面，允许点选空地。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">正式入口送来的点选及许可。</param>
    internal static bool CanPlace(Actor source, in ActiveAbilityTarget target) =>
        CanPlaceAt(source, target.Position, target);

    /// <summary>核对来源、距离和点选所在的实地。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="point">供绘制及范围结算的地图点。</param>
    /// <param name="target">正式点选及许可。</param>
    private static bool CanPlaceAt(Actor source, Vector2 point, in ActiveAbilityTarget target) =>
        source?.data != null && source.isAlive() && target.Object == null &&
        (point - source.current_position).sqrMagnitude <= Range * Range &&
        target.WorldScope?.IsValid() != false && AllowsGround(World.world, point, target);

    internal static bool TryLiftSpeed(MapBox map, Actor caster, Actor actor, Vector2 point,
        in ActiveAbilityTarget order, float gain, out float speed)
    {
        speed = 0f;
        if (actor.under_forces || actor.position_height != 0f || actor.move_jump_offset.y != 0f ||
            actor.isInAir() || actor.is_unconscious || actor.isImmovable() || actor.mustAvoidGround() ||
            actor.asset.is_boat || !actor.asset.can_be_moved_by_powers ||
            actor.stats.hasTag(ActorControlTags.Staggered) || ActorActionControl.IsBusy(actor.id) ||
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
}
