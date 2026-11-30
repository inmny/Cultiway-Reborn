using System;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>薄影前沿碰到点选敌人的上身时，结束受理时锁定的原版法术增益。</summary>
/// <param name="order">本次点选、敌我关系和世界范围。</param>
/// <param name="recipient">点选的原版人物。</param>
/// <param name="boost">受理时仍有效的原版增益。</param>
/// <param name="bent">主阵位是否让影带向右侧折出再切回。</param>
/// <param name="appearance">影带的外观大小和展开时间。</param>
internal static class SnuffGleamCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SnuffGleam", "element_root/neg",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Control,
    };

    /// <summary>集中登记使用的能力编号、灵力消耗和点选距离。</summary>
    internal const string AbilityId = "basic.snuff_gleam";
    internal const float Cost = 4f, Range = 3.7f;

    /// <summary>原版法术增益的编号。</summary>
    internal const string BoostId = "spell_boost";

    /// <summary>起折、行进和收势的世界秒数，以及影带尖端的半径。</summary>
    internal const float Gather = .11f, Travel = .29f, Recover = .24f, TipRadius = .07f;

    /// <summary>支付前检查点选的人物确有仍有效的原版法术增益。</summary>
    /// <param name="source">将要施法的人物。</param>
    /// <param name="target">正式入口的点选请求。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) => SelectBoost(source, target) != null;

    /// <summary>从人物的原版状态表读取已登记、未结束且未到期的实例。</summary>
    internal static Status SelectBoost(Actor source, in ActiveAbilityTarget target) =>
        target.Object is Actor actor && CanReach(source, actor, target) &&
        actor.getStatusesDict().TryGetValue(BoostId, out Status status) &&
        !status.is_finished && status.getRemainingTime() > 0 &&
        ReferenceEquals(status.asset, AssetManager.status.get(BoostId)) ? status : null;

    /// <summary>人物必须是射程内接地的活敌人，且所在格允许施放。</summary>
    internal static bool CanReach(Actor source, Actor actor, in ActiveAbilityTarget target) =>
        source?.data != null && actor.data != null && !actor.isRekt() && actor.isAlive() &&
        SkillTargetRelationResolver.IsHostile(source, actor, target.AttackKingdom) &&
        (actor.current_position - source.current_position).sqrMagnitude <= Range * Range &&
        !actor.isInAir() && !actor.isFlying() && actor.position_height <= .03f &&
        !actor.isAffectedByLiquid() && !actor.asset.is_boat &&
        actor.current_tile is { Type: { ground: true, liquid: false } } tile &&
        (target.WorldScope is not { } scope || scope.IsValid() && scope.Allows(AbilityId, tile));

    internal static AbilityCapsule UpperBody(Actor actor)
    {
        Vector3 foot = SpatialActorPose.Foot(actor);
        float height = SpatialActorPose.Height(actor);
        return new AbilityCapsule(0, foot + Vector3.forward * (height * .68f),
            foot + Vector3.forward * (height * .86f), height * .15f, null);
    }

    internal static float FirstBlock(MapBox map, Actor source, in ActiveAbilityTarget order, string ability,
        in AbilityCapsule from, in AbilityCapsule to, out Vector3 point, out string reason)
    {
        Bounds swept = AbilityContactIndex.Swept(from, to);
        Vector3 min = swept.min, max = swept.max;
        float first = float.PositiveInfinity;
        point = default;
        reason = null;
        for (int row = Mathf.CeilToInt(min.y) - 1; row <= Mathf.FloorToInt(max.y); row++)
        for (int column = Mathf.CeilToInt(min.x) - 1; column <= Mathf.FloorToInt(max.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            bool outside = tile == null || order.WorldScope?.Allows(ability, tile) == false;
            float low = outside ? min.z - .01f : 0f;
            float high = outside ? max.z + .01f : Mathf.Max(WallHeight(tile.main_type), WallHeight(tile.top_type));
            if (high <= low || high < min.z || low > max.z) continue;

            Vector3 centre = new(column + .5f, row + .5f, (low + high) * .5f);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null,
                halfExtents: new Vector3(.5f, .5f, (high - low) * .5f));
            if (!AbilityPairSweep.Find(from, to, cell, cell, out float at, out _, out _) ||
                at >= first) continue;

            first = at;
            AbilityBoxContact.Distance(from, to, cell, cell, at, out _, out point);
            reason = outside ? "断辉止界" : "断辉墙挡";
        }

        if (!ConstructedAbilityService.TryClipDampenRay(from, to, order.AttackKingdom ?? source.kingdom,
                source.id, out float shieldAt, out Vector3 shield) || shieldAt >= first) return first;
        point = shield;
        reason = "断辉屏障挡";
        return shieldAt;
    }

    /// <summary>只取确实能挡路的原版格层高度。</summary>
    private static float WallHeight(TileTypeBase type) =>
        type is { wall: true } or { block: true } ? type.block_height : 0f;
}
