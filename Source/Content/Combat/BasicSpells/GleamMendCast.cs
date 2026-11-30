using System;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Usage;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把一只小光萤送到另一名友人身侧，实际触碰时只恢复一次生命。</summary>
internal static class GleamMendCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.GleamMend", "element_root/pos",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>登记编号、灵力消耗、点选距离及一次最多恢复的生命。</summary>
    internal const string AbilityId = "basic.gleam_mend";
    internal const float Cost = 4f, Range = 4.5f;
    internal const int Heal = 9;

    /// <summary>聚萤、最长飞行各用的世界秒数，以及光萤前端半径。</summary>
    internal const float GatherTime = .12f, FlightTime = .40f, Radius = .11f;

    /// <summary>支付前检查目标是真实在场、尚缺血的另一名近处友人。</summary>
    /// <param name="caster">准备施术的人。</param>
    /// <param name="target">点选对象、阵营和本次许可。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target) =>
        caster?.data != null && caster.isAlive() && !caster.isRekt() &&
        target.Object is Actor receiver && receiver.data != null &&
        World.world?.units.get(receiver.data.id) == receiver && CanReach(caster, receiver, target) &&
        receiver.getHealth() < receiver.getMaxHealth();

    /// <summary>核对现在的敌我、距离和许可，藏在物件里或被抓起的人没有可接触的身位。</summary>
    /// <param name="caster">实际施术者。</param>
    /// <param name="receiver">原版目标人物。</param>
    /// <param name="target">本次使用的阵营和许可。</param>
    /// <param name="ability">用于核对世界许可的法术编号。</param>
    internal static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget target, string ability = AbilityId) =>
        receiver != caster && !receiver.isRekt() && receiver.isAlive() &&
        !receiver.isInsideSomething() && !receiver.isInMagnet() &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        receiver.current_tile is { } tile &&
        (target.WorldScope == null || target.WorldScope.IsValid() && target.WorldScope.Allows(ability, tile));

    /// <summary>从实际脚点和原版体型读这一帧的身体范围。</summary>
    /// <param name="actor">本次点选的人物。</param>
    internal static AbilityCapsule ReadBody(Actor actor) =>
        ActorHitBoundary.Create(SpatialActorPose.Foot(actor), SpatialActorPose.Height(actor), Vector3.zero);

    /// <summary>朝身体中段飞行，去程向一侧拱起一小段。</summary>
    /// <param name="origin">已经固定的离手点。</param>
    /// <param name="body">此刻受术者的身体边界。</param>
    /// <param name="travel">飞行已经完成的比例。</param>
    internal static Vector3 FlightPoint(Vector3 origin, in AbilityCapsule body, float travel)
    {
        Vector3 centre = Vector3.Lerp(body.A, body.B, .54f);
        Vector2 lead = centre - origin;
        Vector3 side = new Vector3(lead.y, -lead.x, 0f).normalized;
        float bend = Mathf.Sin(Mathf.PI * travel) * Mathf.Min(.34f, lead.magnitude * .24f);
        return Vector3.Lerp(origin, centre, travel) + side * bend + Vector3.forward * bend * .44f;
    }

    /// <summary>在飞行扫过的格子内找最早碰到的实墙、建筑或禁止经过的地块。</summary>
    /// <param name="map">本次施放所在的地图。</param>
    /// <param name="from">本步起始萤身。</param>
    /// <param name="to">本步预计到达的萤身。</param>
    /// <param name="allows">本次法术的地块许可。</param>
    /// <param name="point">首次碰到的真实挡面。</param>
    /// <param name="solid">挡住去路的是地物或地图边缘。</param>
    internal static float FirstTileObstruction(MapBox map, in AbilityCapsule from, in AbilityCapsule to,
        Func<WorldTile, bool> allows, out Vector3 point, out bool solid)
    {
        float nearest = float.PositiveInfinity;
        point = default;
        solid = false;
        Bounds area = AbilityContactIndex.Swept(from, to);
        for (int row = Mathf.CeilToInt(area.min.y) - 1; row <= Mathf.FloorToInt(area.max.y); row++)
        for (int column = Mathf.CeilToInt(area.min.x) - 1; column <= Mathf.FloorToInt(area.max.x); column++)
        {
            WorldTile tile = map.GetTileSimple(column, row);
            bool wall = tile?.Type is not { block: false, wall: false, mountains: false } ||
                tile.top_type is { block: true } or { wall: true } || tile.building?.isAlive() == true;
            if (!wall && allows(tile)) continue;

            Vector3 centre = new(column + .5f, row + .5f, area.center.z);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null,
                halfExtents: new Vector3(.5f, .5f, area.extents.z + .01f));
            if (!AbilityPairSweep.Find(from, to, cell, cell, out float at, out _, out _) || at >= nearest) continue;
            nearest = at;
            AbilityBoxContact.Distance(from, to, cell, cell, at, out _, out point);
            solid = wall;
        }
        return nearest;
    }
}
