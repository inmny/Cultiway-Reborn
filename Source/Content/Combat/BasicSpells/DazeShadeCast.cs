using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把短影带折向点选的敌人，仅在首次实际接触时交给原版迷乱。</summary>
internal static partial class DazeShadeCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.DazeShade", "element_root/neg",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Control,
    };

    /// <summary>登记和实录共用的稳定编号。</summary>
    internal const string AbilityId = "basic.daze_shade";

    /// <summary>每次灵力消耗与点选距离。</summary>
    internal const float Cost = 4f, Range = 3.6f;

    /// <summary>原版迷乱编号与覆盖本次新状态的世界秒数。</summary>
    internal const string ConfusedId = "confused";
    internal const float ConfusedTime = .90f;

    /// <summary>起影、最长行进和回折的世界秒数。</summary>
    internal const float PrepareTime = .14f, FlightLimit = .45f, FoldTime = .19f;

    /// <summary>影带前端的速度与接触半径。</summary>
    internal const float Speed = 10f, TipRadius = .065f;

    /// <summary>支付前检查距离、敌我、接地和原版迷乱免疫。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="order">点选的人物及本次许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget order)
    {
        if (order.Object is not Actor actor || !CanReach(source, actor, order) || actor.hasStatus(ConfusedId))
            return false;

        StatusAsset status = AssetManager.status.get(ConfusedId);
        if (status == null || actor.asset.allowed_status_tiers < status.tier ||
            (status.affects_mind && actor.hasTag("strong_mind"))) return false;
        if (status.opposite_status != null)
            foreach (string opposite in status.opposite_status)
                if (actor.hasStatus(opposite)) return false;
        return true;
    }

    internal static bool CanReach(Actor source, Actor actor, in ActiveAbilityTarget order) =>
        World.world is { } map && source?.data != null && actor?.data != null &&
        SkillTargetRelationResolver.IsHostile(source, actor, order.AttackKingdom) &&
        (actor.current_position - source.current_position).sqrMagnitude <= Range * Range &&
        WallSparkContact.IsGrounded(map, actor) && order.WorldScope?.IsValid() != false &&
        order.WorldScope?.Allows(AbilityId, WallSparkContact.TileAt(map, actor.current_position)) != false;

    internal static bool Confuse(Actor actor) => actor.addStatusEffect(ConfusedId, ConfusedTime, false) &&
        actor.hasStatus(ConfusedId);

    internal static float FirstStop(MapBox map, Actor source, in ActiveAbilityTarget order, string ability,
        in AbilityCapsule from, in AbilityCapsule to, out Vector3 point, out string reason)
    {
        var wall = WallSparkContact.First(map, from.A, to.A, from.Radius, null,
            null, order.AttackKingdom ?? source.kingdom, source.id);
        float first = wall.Fraction;
        point = wall.Point;
        reason = "晃影受挡";
        if (order.WorldScope == null) return first;

        Bounds swept = AbilityContactIndex.Swept(from, to);
        for (int row = Mathf.CeilToInt(swept.min.y) - 1; row <= Mathf.FloorToInt(swept.max.y); row++)
        for (int column = Mathf.CeilToInt(swept.min.x) - 1; column <= Mathf.FloorToInt(swept.max.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (tile == null || order.WorldScope.Allows(ability, tile)) continue;
            Vector3 centre = new(column + .5f, row + .5f, from.A.z);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, 1f));
            if (!AbilityPairSweep.Find(from, to, cell, cell, out float fraction, out Vector3 surface, out _) ||
                fraction >= first) continue;
            first = fraction;
            point = surface;
            reason = "晃影失许";
        }
        return first;
    }
}
