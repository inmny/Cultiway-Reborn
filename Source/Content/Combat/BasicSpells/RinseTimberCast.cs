using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把一片水送到点中的住宅，只结束这座屋子的原版燃烧。</summary>
internal static class RinseTimberCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.RinseTimber", "element_root/water",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>供基础法术登记使用的编号、灵力消耗和点选距离。</summary>
    internal const string AbilityId = "basic.rinse_timber";
    internal const float Cost = 4f, Range = 4.5f;

    /// <summary>原版房屋的燃烧编号，以及聚水、飞行和收势的世界秒数。</summary>
    private const string Burning = "burning";
    internal const float GatherTime = .11f, TravelTime = .23f, SettleTime = .30f, EmptyTime = .12f;

    /// <summary>正式受理在支付前核对点选。</summary>
    /// <param name="source">准备施法的原版人物。</param>
    /// <param name="target">实际点中的地图位置及世界许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) => TargetTile(source, target) != null;

    /// <summary>从建筑占地格取原版住宅，并检查此刻是否符合施放条件。</summary>
    /// <param name="source">准备施法的原版人物。</param>
    /// <param name="target">只接受地图点选。</param>
    private static WorldTile TargetTile(Actor source, in ActiveAbilityTarget target)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null) return null;
        Vector2 point = target.Position;
        WorldTile tile = World.world?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return CanReach(source, tile, tile?.building, target.WorldScope) && ActiveBurn(tile.building) != null
            ? tile : null;
    }

    /// <summary>受理和飞行共用住宅、竣工、距离和世界许可检查。</summary>
    /// <param name="source">从当前位置量距离的施术者。</param>
    /// <param name="tile">当前世界里的原点选格。</param>
    /// <param name="house">受理时要求的建筑。</param>
    /// <param name="scope">本次行动的动态许可。</param>
    internal static bool CanReach(Actor source, WorldTile tile, Building house, ConstructionWorldScope scope) =>
        house?.data != null && tile?.building == house && house.current_tile is { } baseTile &&
        house.asset is { city_building: true, building_type: BuildingType.Building_Civ, type: "type_house", flora: false } &&
        house.isUsable() && house.isNormal() && !house.isUnderConstruction() &&
        ((Vector2)tile.posV3 - source.current_position).sqrMagnitude <= Range * Range &&
        (scope == null || scope.IsValid() && scope.Allows(AbilityId, tile) &&
            (baseTile == tile || scope.Allows(AbilityId, baseTile)));

    /// <summary>原版会暂时保留已结束的状态记录，只认仍在燃烧的那一条。</summary>
    /// <param name="house">要读取燃烧状态的原版建筑。</param>
    internal static Status ActiveBurn(Building house) =>
        house.getStatusesDict().TryGetValue(Burning, out Status status) &&
        !status.is_finished && status.getRemainingTime() > 0d ? status : null;

    internal static bool Extinguish(Building house, Status burn)
    {
        house.stopFire();
        return burn.is_finished && ActiveBurn(house) == null;
    }
}
