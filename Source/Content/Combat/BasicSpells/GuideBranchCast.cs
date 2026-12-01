using Cultiway.Core.Visuals.ActorActions;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Usage;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把短木枝搭到一名同阵营人物身侧，只拉一次，随后从真实停点收枝。</summary>
internal static class GuideBranchCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.GuideBranch", "element_root/wood",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Support,
    };

    /// <summary>基础法术表使用的编号、灵力消耗和选取距离。</summary>
    internal const string AbilityId = "basic.guide_branch";
    internal const float Cost = 4f, Range = 3.4f;

    /// <summary>起枝、搭枝、拉动和松枝的时长，单位为世界秒。</summary>
    internal const float PrepareTime = .10f, ReachTime = .20f, PullTime = .17f, RecoverTime = .29f;

    /// <summary>默认作用量的短拉上限、两人留空、挡面留空和能辨认的最小位移，单位为格。</summary>
    internal const float MaxPull = 1f, BodyGap = .55f, StopGap = .04f, MinPull = .02f;

    /// <summary>只接受同国、非自身、近处且能够站稳的单一人物。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">正式入口提交的点选请求。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) =>
        World.world is { } map && target.Object is Actor ally && ally != source &&
        WindStepCast.CanStartGroundStep(source) && WindStepCast.CanStartGroundStep(ally) &&
        !ally.isAiFrozen() && ally.asset.can_be_moved_by_powers && !ConstructedActorImpulse.Owns(ally) &&
        !ActorActionControl.IsBusy(ally.id) && !PixelWorldCast.IsBusy(ally) &&
        SameSide(source, ally) && target.WorldScope?.IsValid() != false &&
        (ally.current_position - source.current_position).sqrMagnitude is > BodyGap * BodyGap and <= Range * Range &&
        Standable(map, ally.current_position, target.WorldScope);

    /// <summary>以实际阵营为准，同时沿用游戏的个人敌意判定。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="ally">点选的友方。</param>
    internal static bool SameSide(Actor source, Actor ally) =>
        source.kingdom == ally.kingdom && SkillTargetRelationResolver.IsFriendly(source, ally);

    internal static Vector3 SidePoint(Actor actor, Vector2 forward)
    {
        Vector2 side = new(forward.y, -forward.x);
        if (side.y > 0f) side = -side;
        return (Vector3)(-forward * .16f + side * .12f) +
            Vector3.forward * Mathf.Clamp(SpatialActorPose.Height(actor) * .32f, .14f, .32f);
    }

    internal static Vector3 CasterHand(Actor actor, Vector2 forward) => SpatialActorPose.Foot(actor) +
        (Vector3)(forward * .23f) + Vector3.forward * Mathf.Clamp(SpatialActorPose.Height(actor) * .45f, .22f, .55f);

    internal static float ClearDistance(Actor actor, MapBox map, Vector2 start, Vector2 direction, float wanted,
        ConstructionWorldScope scope)
    {
        if (PathOpen(actor, map, start, start + direction * wanted, scope)) return wanted;
        float clear = 0f, blockedAt = wanted;
        for (int check = 0; check < 8; check++)
        {
            float probe = (clear + blockedAt) * .5f;
            if (PathOpen(actor, map, start, start + direction * probe, scope)) clear = probe;
            else blockedAt = probe;
        }
        return Mathf.Max(0f, clear - StopGap);
    }

    internal static bool PathOpen(Actor actor, MapBox map, Vector2 from, Vector2 to, ConstructionWorldScope scope)
    {
        if (!Standable(map, from, scope) || !Standable(map, to, scope) ||
            !WindStepCast.GroundStepPathIsOpen(actor, map, from, to, scope, AbilityId))
            return false;
        Vector3 foot = to;
        foot.z = ConstructedAbilityService.NativeBodyGround(foot);
        return BodyLocomotion.DestinationAllowed?.Invoke(foot, SpatialActorPose.Height(actor)) != false;
    }

    /// <summary>过滤水、墙、山、火和其他不能站稳的脚下地块。</summary>
    /// <param name="map">实际施放所在的地图。</param>
    /// <param name="foot">要检查的真实脚点。</param>
    /// <param name="scope">可选的任务地块许可。</param>
    private static bool Standable(MapBox map, Vector2 foot, ConstructionWorldScope scope)
    {
        WorldTile tile = map.GetTile(Mathf.FloorToInt(foot.x), Mathf.FloorToInt(foot.y));
        return tile?.Type is { ground: true, block: false, wall: false, mountains: false, liquid: false,
            lava: false, damage_units: false, walk_multiplier: > 0f } &&
            !tile.isOnFire() && scope?.Allows(AbilityId, tile) != false;
    }
}
