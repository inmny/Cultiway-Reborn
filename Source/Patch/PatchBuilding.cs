using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Content;
using Cultiway.Content.Const;
using Cultiway.Content.Systems.Logic;
using Cultiway.Core.BuildingComponents;
using Cultiway.Utils.Extension;
using HarmonyLib;
using strings;
using UnityEngine;

namespace Cultiway.Patch;

internal static class PatchBuilding
{
    /// <summary>建筑贴图引用失效时保留原始贴图，避免原版染色流程持续抛空引用异常。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Building), nameof(Building.calculateColoredSprite))]
    private static bool calculateColoredSprite_guard_prefix(Building __instance, Sprite pMainSprite, ref Sprite __result)
    {
        if (__instance == null || pMainSprite == null || pMainSprite.texture == null ||
            __instance.asset == null || __instance.kingdom == null)
        {
            __result = pMainSprite;
            return false;
        }

        var atlas = __instance.asset.atlas_asset;
        // 首次染色或清空图集后，原版会在 checkBounds 中创建第一张纹理。
        if (atlas == null || atlas._dictionary_sprites == null || atlas._atlas == null ||
            (atlas._atlas.textures.Count > 0 && atlas._atlas.texture == null))
        {
            __result = pMainSprite;
            return false;
        }

        return true;
    }

    /// <summary>东方人族大厅只有在所属文化选择现代风格后，才能从第 3 级升到第 4 级（内部编号 2→3）。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Building), nameof(Building.canBeUpgraded))]
    private static bool canBeUpgraded_eastern_hall_modern_prefix(Building __instance, ref bool __result)
    {
        string hall2Id = $"hall_{Actors.EasternHuman.id}_2";
        if (__instance?.asset?.id != hall2Id) return true;
        if (EasternHumanSkinStyles.IsSelected(__instance.city?.culture, "modern")) return true;

        __result = false;
        return false;
    }

    /// <summary>让建筑命中与单位命中共享当前原版攻击的临时伤害倍率。</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(Building), nameof(Building.getHit))]
    private static void getHit_damage_scale_prefix(ref float pDamage)
    {
        pDamage = AttackDamageScaleContext.Apply(pDamage);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(Building), nameof(Building.getHit))]
    private static void getHit_skaven_alert_postfix(Building __instance, float pDamage, BaseSimObject pAttacker)
    {
        if (pDamage > 0f && __instance.asset == Buildings.SkavenBlight &&
            SkavenEvolution.IsHostile(pAttacker, __instance.kingdom))
        {
            SkavenPackService.AlertNest(__instance, pAttacker);
        }
    }

    [HarmonyTranspiler, HarmonyPatch(typeof(Building), nameof(Building.setBuilding))]
    private static IEnumerable<CodeInstruction> setBuilding_transpiler(IEnumerable<CodeInstruction> codes)
    {
        var list = codes.ToList();

        var index = list.FindIndex(x =>
            x.opcode == OpCodes.Ldfld && (x.operand as FieldInfo)?.Name == nameof(BuildingAsset.tower));
        if (index != -1)
        {
            var insert_idx = index - 1;
            var old_instruction = list[insert_idx];
            list.InsertRange(insert_idx, new []
            {
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(PatchBuilding), nameof(checkMoreBuildingComponents)))
            });
            old_instruction.MoveLabelsTo(list[insert_idx]);
        }
        return list;
    }

    private static void checkMoreBuildingComponents(Building building)
    {
        var bae = building.asset.GetExtend<BuildingAssetExtend>();
        if (bae.advanced_unit_spawner)
        {
            building.addComponent<AdvancedUnitSpawner>().Setup(bae.advanced_unit_spawner_config);
        }
        foreach (var portal_asset in ModClass.L.PortalLibrary.list)
        {
            if (portal_asset.Buildings.Contains(building.asset))
            {
                Portal portal = building.GetBuildingComponent<Portal>();
                if (portal == null)
                {
                    portal = building.addComponent<Portal>();
                    portal.Asset = portal_asset;
                }
                portal_asset.RequestRebuildGraph?.Invoke(portal);
                break;
            }
        }
    }
    [HarmonyPrefix, HarmonyPatch(typeof(Building), nameof(Building.startRemove))]
    private static void startRemove_prefix(Building __instance)
    {
        if (__instance.isOnRemove()) return;
        __instance.asset.GetExtend<BuildingAssetExtend>().action_on_removed
            ?.Invoke(__instance, __instance.current_tile);
    }
    [HarmonyPrefix, HarmonyPatch(typeof(Building), nameof(Building.makeRuins))]
    private static void makeRuins_prefix(Building __instance)
    {
        __instance.asset.GetExtend<BuildingAssetExtend>().action_on_ruins?.Invoke(__instance, __instance.current_tile);
    }

    /// <summary>篝火开始被移除时，立即清除所属城市的全部城墙。</summary>
    /// <param name="__instance">正在被移除的建筑。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(Building), nameof(Building.startRemove))]
    private static void startRemove_clear_city_walls_postfix(Building __instance)
    {
        ClearWallsIfBonfire(__instance);
    }

    /// <summary>篝火变成废墟时，立即清除所属城市的全部城墙。</summary>
    /// <param name="__instance">变成废墟的建筑。</param>
    [HarmonyPostfix, HarmonyPatch(typeof(Building), nameof(Building.makeRuins))]
    private static void makeRuins_clear_city_walls_postfix(Building __instance)
    {
        ClearWallsIfBonfire(__instance);
    }

    /// <summary>建筑是篝火时，清除其所属城市的全部城墙和护城河。</summary>
    /// <param name="building">需要检查的建筑。</param>
    private static void ClearWallsIfBonfire(Building building)
    {
        if (building?.asset?.type == "type_bonfire" && building.city != null &&
            Cultiway.Content.Administration.DistrictConstruction.Active(building.city) == null)
            Plots.ClearCityWalls(building.city);
    }

    /// <summary>记下升级时暂时让出的支路和原址，等原版实际落定。</summary>
    /// <param name="origin">升级前的建筑中心格。</param>
    /// <param name="roads">施工前需要腾出的支路。</param>
    /// <param name="clearWalls">升级落定后是否清掉地基下的墙格。</param>
    private sealed class UpgradePreparation(WorldTile origin, List<(WorldTile tile, TopTileType surface)> roads,
        bool clearWalls)
    {
        /// <summary>升级前的建筑中心格。</summary>
        internal readonly WorldTile Origin = origin;
        /// <summary>施工前需要腾出的支路。</summary>
        internal readonly List<(WorldTile tile, TopTileType surface)> Roads = roads;
        /// <summary>升级落定后是否清掉地基下的墙格。</summary>
        internal readonly bool ClearWalls = clearWalls;
    }

    /// <summary>核对完整地基，优先原地扩建，需要时为大厅找新址。</summary>
    /// <param name="__instance">准备升级的建筑。</param>
    /// <param name="__result">升级能否开始。</param>
    /// <param name="__state">本次扩建要暂时腾出的路面和旧址。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(Building), nameof(Building.upgradeBuilding))]
    private static bool PrepareUpgrade(Building __instance, ref bool __result, out UpgradePreparation __state)
    {
        __state = null;
        var city = __instance.city;
        if (__instance.asset.type == S_BuildingType.type_house)
        {
            __result = HouseRenewal.Upgrade(city, __instance);
            return false;
        }
        if (!__instance.asset.city_building || city == null || !__instance.canBeUpgraded()) return true;
        var target = AssetManager.buildings.get(__instance.asset.upgrade_to);
        if (target == null) return true;
        if (!Cultiway.Content.Administration.DistrictConstruction.Allowed(city, target))
        {
            __result = false;
            return false;
        }

        var origin = __instance.current_tile;
        var site = origin;
        var access = new BuildingUpgradeRoads(city);
        var clearance = new BuildingUpgradeClearance(target);
        var roads = new List<(WorldTile tile, TopTileType surface)>();
        var obstacles = new HashSet<Building>();
        bool hall = target.type == S_BuildingType.type_hall;
        if (!CheckUpgradeSite(__instance, origin, target, access, clearance, roads, obstacles))
            site = hall ? FindHallUpgradeSite(__instance, target, access, clearance, roads) : null;
        if (site == null)
        {
            __result = false;
            return false;
        }

        __state = new UpgradePreparation(origin, roads, hall || !HasSameFootprint(__instance.asset, target));
        BuildingUpgradeRoads.Clear(roads);
        __instance.current_tile = site;
        // 建筑到原版填充新地基时才拆除。原版拒绝升级时只需要恢复旧址和支路。
        return true;
    }

    /// <summary>大厅原址被挡住时，优先就近换址，同距离少拆房、少占路。</summary>
    /// <param name="hall">无法原地升级的大厅。</param>
    /// <param name="target">升级后的大厅。</param>
    /// <param name="access">本次升级的道路检查。</param>
    /// <param name="clearance">本次升级允许腾退的建筑。</param>
    /// <param name="roads">返回选中地基要让出的支路。</param>
    private static WorldTile FindHallUpgradeSite(Building hall, BuildingAsset target, BuildingUpgradeRoads access,
        BuildingUpgradeClearance clearance, List<(WorldTile tile, TopTileType surface)> roads)
    {
        var city = hall.city;
        var origin = hall.current_tile;
        WorldTile best = null;
        int bestDistance = int.MaxValue, bestBuildings = int.MaxValue;
        var checkedRoads = new List<(WorldTile tile, TopTileType surface)>();
        var obstacles = new HashSet<Building>();
        foreach (var tile in origin.neighboursAll) Check(tile);
        if (best != null) return best;

        foreach (var zone in city.zones)
        foreach (var tile in zone.tiles) Check(tile);
        return best;

        void Check(WorldTile anchor)
        {
            if (anchor == null || anchor == origin || anchor.zone.city != city || !anchor.isSameIsland(origin)) return;
            int distance = Toolbox.SquaredDistTile(origin, anchor);
            if (distance > bestDistance || !CheckUpgradeSite(hall, anchor, target, access, clearance, checkedRoads, obstacles))
                return;
            int buildings = obstacles.Count(b => !BuildingUpgradeClearance.IsNatural(b.asset));
            if (distance == bestDistance && (buildings > bestBuildings ||
                buildings == bestBuildings && checkedRoads.Count >= roads.Count)) return;
            best = anchor;
            bestDistance = distance;
            bestBuildings = buildings;
            roads.Clear();
            roads.AddRange(checkedRoads);
        }
    }

    /// <summary>先核对道路和建筑，再确认保留的建筑仍能通过现有支路绕行。</summary>
    /// <param name="upgrading">准备升级的原建筑。</param>
    /// <param name="anchor">候选地基的中心格。</param>
    /// <param name="target">升级后的房型。</param>
    /// <param name="access">本轮共用的道路检查。</param>
    /// <param name="clearance">本轮共用的拆除规则。</param>
    /// <param name="roads">候选地基上可腾出的支路。</param>
    /// <param name="obstacles">新地基要腾退的建筑。</param>
    private static bool CheckUpgradeSite(Building upgrading, WorldTile anchor, BuildingAsset target,
        BuildingUpgradeRoads access, BuildingUpgradeClearance clearance, List<(WorldTile tile, TopTileType surface)> roads,
        HashSet<Building> obstacles)
    {
        roads.Clear();
        obstacles.Clear();
        return access.Collect(anchor, target, roads, upgrading) &&
            FitsUpgradeFootprint(upgrading, anchor, target, clearance, obstacles) &&
            (roads.Count == 0 || CityStreetSystem.CanReplaceBranches(upgrading.city, anchor, target.fundament, roads,
                anchor == upgrading.current_tile ? -1L : upgrading.id, obstacles));
    }

    /// <summary>逐格检查新地基的领地、地形与占用建筑，旧建筑的已有占地可继续使用。</summary>
    /// <param name="upgrading">准备升级的原建筑。</param>
    /// <param name="anchor">候选地基的中心格。</param>
    /// <param name="target">升级后的房型。</param>
    /// <param name="clearance">按目标等级比较的拆除规则。</param>
    /// <param name="obstacles">需要记下的腾退建筑。</param>
    private static bool FitsUpgradeFootprint(Building upgrading, WorldTile anchor, BuildingAsset target,
        BuildingUpgradeClearance clearance, HashSet<Building> obstacles = null)
    {
        var city = upgrading.city;
        if (!Cultiway.Content.Administration.DistrictConstruction.Fits(city, target, anchor)) return false;
        bool hall = target.type == S_BuildingType.type_hall;
        bool moving = anchor != upgrading.current_tile;
        bool resized = !HasSameFootprint(upgrading.asset, target);
        if (!hall && resized && Plots.HasHallHearth(city) && !CityBuildingSpacing.Fits(anchor, target)) return false;
        var f = target.fundament;
        for (int y = anchor.y - f.bottom; y <= anchor.y + f.top; y++)
        for (int x = anchor.x - f.left; x <= anchor.x + f.right; x++)
        {
            var tile = World.world.GetTile(x, y);
            if (tile?.zone?.city != city) return false;
            var obstacle = tile.building;
            // 同占地的码头等建筑可以继续占用原来的地形。
            if (!hall && !moving && !resized && obstacle == upgrading) continue;
            bool wall = tile.top_type?.wall == true;
            if ((wall ? tile.main_type : tile.Type).can_build_on != true ||
                hall && (!tile.isSameIsland(anchor) || moving && (wall || Plots.IsReservedWallTile(tile)))) return false;
            if (obstacle == null || obstacle == upgrading) continue;
            if (!clearance.CanRemove(city, obstacle)) return false;
            obstacles?.Add(obstacle);
        }
        return true;
    }

    /// <summary>让原版按已核对的地基升级，并在落定时拆除挡住新地基的建筑。</summary>
    /// <param name="__instance">准备升级的建筑。</param>
    /// <param name="pTile">准备扩建的位置。</param>
    /// <param name="pTemplate">升级后的建筑。</param>
    /// <param name="__result">扩建能否使用该地基。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(Building), nameof(Building.checkTilesForUpgrade))]
    private static bool CheckPreparedFootprint(Building __instance, WorldTile pTile, BuildingAsset pTemplate,
        ref bool __result)
    {
        if (!__instance.asset.city_building || __instance.city == null || pTemplate.type == S_BuildingType.type_house)
            return true;
        __result = !RoadConstruction.OverlapsRoad(pTile, pTemplate) &&
            FitsUpgradeFootprint(__instance, pTile, pTemplate, new BuildingUpgradeClearance(pTemplate));
        return false;
    }

    /// <summary>升级完成后登记占地和新址。未落定时恢复旧址和刚让出的支路。</summary>
    /// <param name="__instance">尝试升级的建筑。</param>
    /// <param name="__result">原版升级是否成功。</param>
    /// <param name="__state">本次施工临时调整的地面和旧址。</param>
    /// <param name="__exception">原版升级的异常。</param>
    [HarmonyFinalizer, HarmonyPatch(typeof(Building), nameof(Building.upgradeBuilding))]
    private static Exception FinishPreparedUpgrade(Building __instance, bool __result, UpgradePreparation __state,
        Exception __exception)
    {
        if (__state == null) return __exception;
        var origin = __state.Origin;
        if (!__result)
        {
            __instance.current_tile = origin;
            BuildingUpgradeRoads.Restore(__state.Roads);
            return __exception;
        }

        var site = __instance.current_tile;
        if (origin != site)
        {
            if (origin.zone != site.zone)
            {
                origin.zone.removeBuildingMain(__instance);
                site.zone.addBuildingMain(__instance);
            }
            __instance.zones.RemoveAll(zone => !__instance.tiles.Any(tile => tile.zone == zone));
            __instance.data.mainX = site.x;
            __instance.data.mainY = site.y;
            __instance.current_position = site.pos;
            __instance.setPositionDirty();
            __instance.updatePosition();
        }
        if (__state.ClearWalls)
            foreach (var tile in __instance.tiles)
                if (tile.top_type?.wall == true) tile.setTopTileType(null);
        CityStreetSystem.KeepBuildingFootprint(__instance);
        return __exception;
    }

    /// <summary>读档时按存档恢复扩建后的大厅占地。</summary>
    /// <param name="pNewBuildingAsset">准备恢复的建筑样式。</param>
    /// <param name="pType">放置建筑的用途。</param>
    /// <param name="__result">是否允许原版恢复这座建筑。</param>
    [HarmonyPrefix, HarmonyPatch(typeof(BuildingManager), nameof(BuildingManager.canBuildFrom))]
    private static bool AllowSavedHallFootprint(BuildingAsset pNewBuildingAsset, BuildPlacingType pType, ref bool __result)
    {
        if (pType != BuildPlacingType.Load || pNewBuildingAsset.type != S_BuildingType.type_hall ||
            pNewBuildingAsset.upgrade_level <= 0) return true;
        __result = true;
        return false;
    }

    /// <summary>判断升级前后的占地是否相同。</summary>
    /// <param name="current">正在使用的房型。</param>
    /// <param name="target">升级后的房型。</param>
    private static bool HasSameFootprint(BuildingAsset current, BuildingAsset target)
    {
        return current.fundament.left == target.fundament.left
               && current.fundament.right == target.fundament.right
               && current.fundament.top == target.fundament.top
               && current.fundament.bottom == target.fundament.bottom;
    }
}
