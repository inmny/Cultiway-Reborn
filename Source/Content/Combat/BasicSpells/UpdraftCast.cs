using Cultiway.Core.Visuals.ActorActions;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从点选敌人的实际脚下聚风，只送一次向上的共用受力。</summary>
/// <param name="order">正式入口交付的点选人物、攻击阵营和地块许可。</param>
/// <param name="appearance">仅影响风柱画面的大小和增长时间。</param>
internal static class UpdraftCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.Updraft", "skills/purification_wave",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Control,
    };

    /// <summary>登记编号、灵力消耗和点选距离。</summary>
    internal const string AbilityId = "basic.updraft";
    internal const float Cost = 5f, Range = 3.8f;

    /// <summary>默认作用量的升高上限、最低可见升高及最长起落时间。</summary>
    internal const float Lift = .50f, MinLift = .06f, MaxFlight = .45f;

    /// <summary>聚风和落地余尘的世界秒数，以及风柱开始收口的起落进度。</summary>
    internal const float GatherTime = .12f, DustTime = .12f;

    /// <summary>供公共入口在支付前核对点选人物和实际起跳条件。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="request">指定人物和本次任务许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget request) =>
        TryPlan(source, request, out _, out _);

    /// <summary>先查点选和脚下支撑，再按共用重力与抗力求本次向上初速。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="request">指定人物和本次任务许可。</param>
    /// <param name="speed">受理后的世界竖直速度。</param>
    /// <param name="airTime">在当前重力下预计起落所需的世界秒数。</param>
    internal static bool TryPlan(Actor source, in ActiveAbilityTarget request, out float speed, out float airTime)
    {
        speed = airTime = 0f;
        if (source?.data == null || request.Object is not Actor { data: not null, asset: not null } actor ||
            actor.isRekt() || actor.under_forces || actor.position_height != 0f || IsOccupied(actor) ||
            actor.isImmovable() || actor.mustAvoidGround() || actor.asset.is_boat ||
            !actor.asset.can_be_moved_by_powers ||
            !((actor.current_position - source.current_position).sqrMagnitude <= Range * Range) ||
            !SkillTargetRelationResolver.IsHostile(source, actor, request.AttackKingdom)) return false;

        Vector2 point = actor.current_position;
        WorldTile tile = TileAt(point);
        if (!HasGround(tile) || request.WorldScope is { } scope &&
            (!scope.IsValid() || !scope.Allows(AbilityId, tile))) return false;

        return TryLift(actor, Lift * Mathf.Clamp01(actor.GetExtend().ForceResponseScale(source)) *
            request.RuntimeData.ResolveEffectScale(), MaxFlight, out speed, out airTime);
    }

    /// <summary>已确认的地面接触共享质量、重力、升空时间和头顶净空限制。</summary>
    internal static bool TryLift(Actor actor, float rise, float duration, out float speed, out float airTime)
    {
        speed = airTime = 0;
        Vector2 point = actor.current_position;
        float massGravity = Mathf.Min(actor.stats["mass"] * SimGlobals.m.gravity, 20f);
        if (!(massGravity > 0f)) return false;
        float gravity = .3f * massGravity * massGravity;
        float lift = Mathf.Min(rise, gravity * duration * duration / 8f);
        if (!(lift >= MinLift)) return false;

        float ground = CombatTerrain.BodyTerrain?.Sample(point.x, point.y) ?? 0f;
        Vector3 root = new(point.x, point.y, ground);
        float bodyHeight = SpatialActorPose.Height(actor);
        float? ceiling = BodyLocomotion.CeilingHeight?.Invoke(root, bodyHeight * .16f, ground + bodyHeight * 1.04f);
        if (ceiling < ground + bodyHeight * 1.04f + lift) return false;

        speed = Mathf.Sqrt(2f * gravity * lift);
        airTime = 2f * speed / gravity;
        return true;
    }

    /// <summary>飞行、昏迷及已有强制身体动作都让当前法术让路。</summary>
    /// <param name="actor">正在检查的受术者。</param>
    internal static bool IsOccupied(Actor actor) =>
        actor.isInAir() || actor.isInsideSomething() || actor.is_unconscious ||
        actor.stats.hasTag(ActorControlTags.Staggered) || ActorActionControl.IsBusy(actor.id);

    /// <summary>从实际脚点所在的世界格读取原版材质。</summary>
    /// <param name="point">人物脚点。</param>
    internal static WorldTile TileAt(Vector2 point) =>
        World.world?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>只使用有支撑、能站立且不会因落地触发地表伤害的格子。</summary>
    /// <param name="tile">脚点所在的地块。</param>
    internal static bool HasGround(WorldTile tile) =>
        tile?.Type is { ground: true, block: false, wall: false, mountains: false, liquid: false,
            lava: false, damage_units: false, walk_multiplier: > 0f } && !tile.isOnFire();
}
