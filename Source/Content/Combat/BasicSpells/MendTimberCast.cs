using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>点选同国的原版木造建筑，在木楔嵌入时修补一次。</summary>
internal static class MendTimberCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.MendTimber", "element_root/wood",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>基础法术登记及实录共用的编号。</summary>
    internal const string AbilityId = "basic.mend_timber";

    /// <summary>灵力消耗、点选距离及每次最多修回的建筑血量。</summary>
    internal const float Cost = 4f, Range = 5f;
    internal const int RepairLimit = 30;
    internal const float GrandSettleTime = .94f;

    /// <summary>正式入口在支付前调用，供点选预览和实际受理共用。</summary>
    /// <param name="source">正在点选的施术者。</param>
    /// <param name="target">地图点及本次行动许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) => RepairTile(source, target) != null;

    /// <summary>从点中的占地格取现有建筑，屋子的主格与边缘格都可点选。</summary>
    /// <param name="source">要求在场且存活的施术者。</param>
    /// <param name="target">只接受地块点选。</param>
    private static WorldTile RepairTile(Actor source, in ActiveAbilityTarget target)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null) return null;

        Vector2 point = target.Position;
        WorldTile tile = World.world?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return CanRepair(source, tile, target.WorldScope) ? tile : null;
    }

    /// <summary>支付前和嵌入时共用同一套建筑、阵营、距离及世界许可检查。</summary>
    /// <param name="source">用当前位置量距离的施术者。</param>
    /// <param name="tile">本次点中的建筑占地格。</param>
    /// <param name="scope">本次行动的动态许可。</param>
    internal static bool CanRepair(Actor source, WorldTile tile, ConstructionWorldScope scope) =>
        CanReachTimber(source, tile, scope) && tile.building.getHealth() < tile.building.getMaxHealth();

    internal static bool CanReachTimber(Actor source, WorldTile tile, ConstructionWorldScope scope)
    {
        Building candidate = tile?.building;
        if (candidate?.data == null || candidate.kingdom == null || candidate.kingdom != source.kingdom ||
            !candidate.isCiv() || !candidate.isUsable() || !candidate.isNormal() ||
            !candidate.isAnimationState(BuildingAnimationState.Normal) || candidate.isUnderConstruction())
            return false;

        return IsWoodenBuilding(candidate.asset) &&
               candidate.getHealth() > 0 &&
               ((Vector2)tile.posV3 - source.current_position).sqrMagnitude <= Range * Range &&
               (scope == null || scope.IsValid() && scope.Allows(AbilityId, tile) &&
                   (candidate.current_tile == tile || scope.Allows(AbilityId, candidate.current_tile)));
    }

    /// <summary>按原版造价和音效认木造。部分原版住宅和大厅换了材质贴图，仍沿用人类木屋的造价和音效。</summary>
    /// <param name="asset">建筑当前的原版类型资料。</param>
    private static bool IsWoodenBuilding(BuildingAsset asset) =>
        asset.city_building && asset.cost?.wood > 0 &&
        asset.sound_built == "event:/SFX/BUILDINGS/SpawnBuildingWood" &&
        asset.sound_destroyed == "event:/SFX/BUILDINGS/DestroyBuildingWood" &&
        asset.id is not (
            "house_civ_crystal_golem_0" or "hall_civ_crystal_golem_0" or
            "house_civ_snowman_0" or "hall_civ_snowman_0" or
            "house_civ_cold_one_0" or "hall_civ_cold_one_0" or
            "house_civ_ghost_0" or "hall_civ_ghost_0" or
            "house_civ_bee_0" or "hall_civ_bee_0" or
            "house_civ_candy_man_0" or "hall_civ_candy_man_0" or
            "house_civ_demon_0" or "hall_civ_demon_0" or
            "house_civ_alien_0" or "hall_civ_alien_0");

    /// <summary>从原版建筑回读本次实际修回的生命。</summary>
    /// <param name="limit">本次最多修回的生命。</param>
    internal static int Repair(Building building, int limit)
    {
        int before = building.getHealth();
        building.changeHealth(Mathf.Min(limit, building.getMaxHealth() - before));
        return building.getHealth() - before;
    }
}
