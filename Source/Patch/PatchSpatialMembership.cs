using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Core.Performance;
using HarmonyLib;

namespace Cultiway.Patch;

/// <summary>沿用原版分布时钟。按上次的槽位覆盖变化，保留原来的列表实例和顺序。</summary>
internal static class PatchSpatialMembership
{
    /// <summary>一张地块表独占一份游标，不持有已经卸载的地图。</summary>
    private static readonly ConditionalWeakTable<WorldTile[], Distribution> maps = new();

    [HarmonyPrefix, HarmonyPatch(typeof(SimObjectsZones), "recalc")]
    private static bool Rebuild(SimObjectsZones __instance)
    {
        MapBox map = World.world;
        if (map.units.getSimpleList().Count < 512 || map.tiles_list == null) return true;
        maps.GetValue(map.tiles_list, static tiles => new Distribution(tiles.Length)).Fill(map, __instance);
        return false;
    }

    /// <summary>本轮只对有人经过的地块写入，空地图和重载由原版 fullClear 处理。</summary>
    private sealed class Distribution(int size)
    {
        private readonly int[] counts = new int[size];
        private readonly List<WorldTile> previous = new();

        internal void Fill(MapBox map, SimObjectsZones zones)
        {
            using var timing = FrameWorkTrace.Measure("world", "space.members");
            List<WorldTile> occupied = zones._to_clear_tiles;
            previous.AddRange(occupied);
            occupied.Clear();
            zones.clearChunkObjects(false);
            zones.clearIslandsDocks();
            zones.clearCaptureAndDangerZones();
            zones.clearAllDisposed();
            var islands = map.islands_calculator.islands;
            for (int i = 0; i < islands.Count; i++) islands[i].actors.Clear();
            List<Actor> actors = map.units.getSimpleList();
            int changed = 0;
            for (int i = 0; i < actors.Count; i++)
            {
                Actor actor = actors[i];
                if (!actor.isAlive()) continue;
                WorldTile tile = actor.current_tile;
                tile.region.island.actors.Add(actor);
                int index = counts[tile.data.tile_id]++;
                if (index == 0) occupied.Add(tile);
                List<Actor> units = tile._units;
                if (index == units.Count) { units.Add(actor); changed++; }
                else if (!ReferenceEquals(units[index], actor)) { units[index] = actor; changed++; }
                UpdateControl(actor, tile);
                tile.chunk.objects.addActor(actor);
            }
            foreach (WorldTile tile in previous)
            {
                int keep = counts[tile.data.tile_id];
                if (tile._units.Count > keep) tile._units.RemoveRange(keep, tile._units.Count - keep);
            }
            previous.Clear();
            foreach (WorldTile tile in occupied) counts[tile.data.tile_id] = 0;
            FrameWorkTrace.Count("space.changed", changed);
            if (!zones._buildings_dirty) return;
            zones.checkBuildings();
            zones._buildings_dirty = false;
            foreach (MapChunk chunk in zones._dirty_building_chunks) chunk.finishBuildingsCheck();
            zones._dirty_building_chunks.Clear();
        }
    }

    /// <summary>驻足时也可能发生宣战、易主或进屋。每轮重算原版占领与危险贡献。</summary>
    private static void UpdateControl(Actor actor, WorldTile tile)
    {
        City city = tile.zone_city;
        if (city == null || actor.isInsideSomething()) return;
        Kingdom kingdom = actor.kingdom;
        if (actor.profession_asset.can_capture) city.updateConquest(actor);
        else if (kingdom.isCiv()) return;
        if (kingdom == city.kingdom || !kingdom.asset.count_as_danger || city.danger_zones.Contains(tile.zone)) return;
        if ((!kingdom.isMobs() || !WorldLawLibrary.world_law_peaceful_monsters.isEnabled()) && kingdom.isEnemy(city.kingdom))
            city.danger_zones.Add(tile.zone);
    }
}
