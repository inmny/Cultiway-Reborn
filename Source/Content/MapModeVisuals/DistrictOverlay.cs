using System.Collections.Generic;
using System.Threading;
using System.Linq;
using Cultiway.Content.Territories;
using Cultiway.Content.VillageMilitary;
using UnityEngine;

namespace Cultiway.Content.MapModeVisuals;

/// <summary>主线程按实际村界合并出上级范围，绘图线程只读取已完成的颜色表。</summary>
internal static class DistrictOverlay
{
    private static TerritoryMapOverlay.Snapshot view = new(0, true);
    private static int publishedLevel = -1;
    private static float nextCheck;
    private static int Level => AssetManager.options_library.get(MapModes.Districts.toggle_name).data.intVal;
    /// <summary>只在主线程保存本级名牌，与绘图线程使用的颜色表分开。</summary>
    private static readonly List<(City city, Vector2 position, string name, int population)> labels = new();
    /// <summary>只在原版生成这一块名牌的文字时替换地名和人口。</summary>
    internal static (NameplateText plate, string name, int population) Current { get; private set; }

    /// <summary>复用原版村庄名牌的对象池、旗帜、缩放和避让，离开行政图层后沿用原回调。</summary>
    internal static void BindNameplates()
    {
        var asset = AssetManager.nameplates_library._plate_city;
        var original = asset.action_main;
        asset.action_main = (manager, plateAsset) =>
        {
            if (Zones.hasPowerForceMapMode() || ModClass.I.CustomMapModeManager.CurrMapMode != MapModes.Districts)
            {
                original(manager, plateAsset);
                return;
            }
            if (publishedLevel != Level) return;
            int shown = 0;
            foreach (var entry in labels)
            {
                if (shown >= plateAsset.max_nameplate_count) break;
                var city = entry.city;
                if (city.data == null || !city.isAlive() || city.kingdom == null ||
                    !AssetManager.nameplates_library.isWithinCamera(entry.position)) continue;
                var plate = manager.prepareNext(plateAsset, city);
                Current = (plate, entry.name, entry.population);
                try
                {
                    plate.showTextCity(city, entry.position);
                    plate.setPriority(entry.population);
                }
                finally { Current = default; }
                shown++;
            }
        };
    }

    /// <summary>切层时立即更新，平时每两秒检查归属、人口和国色。</summary>
    /// <param name="active">是否正在查看三级行政图层。</param>
    internal static void Refresh(bool active)
    {
        if (!active)
        {
            if (publishedLevel >= 0) Clear();
            return;
        }
        int level = Level;
        if (publishedLevel == level && Time.unscaledTime < nextCheck) return;
        Publish(level);
        publishedLevel = level;
        nextCheck = Time.unscaledTime + 2;
    }

    /// <summary>每个辖区使用本次显示专用的编号，避免相邻两县的一号村合成一片。</summary>
    /// <param name="level">要绘制的行政级别。</param>
    private static void Publish(int level)
    {
        labels.Clear();
        var next = new TerritoryMapOverlay.Snapshot(World.world.zone_calculator.zones.Count, true);
        int index = 0;
        foreach (var city in World.world.cities.list)
        {
            if (!city.isAlive() || city.kingdom == null) continue;
            // 邻村尚未升镇、升县时，那一侧仍是本国土地。
            foreach (var zone in city.zones)
                if ((uint)zone.id < (uint)next.Ids.Length) next.Kingdoms[zone.id] = city.kingdom.id;
            var state = VillageMilitaryService.FindCachedState(city.id);
            if (state?.Policy.Administration.Enabled != true || state.Districts.Applied?.Enabled != true) continue;
            var map = state.Districts;
            var palette = city.kingdom.getColor();
            var fill = palette.getColorBorderInsideAlpha32();
            var border = palette.getColorMainSecond32();
            foreach (var (area, name, villages) in map.MapRegions(city.name, level))
            {
                int id = 0, population = 0;
                WorldTile anchor = null;
                foreach (var village in villages)
                {
                    // 村域保留每个原村的边界，镇域和县域才按上级统一描边。
                    if (level == 0 || id == 0) id = ++index;
                    state.Local.Population.TryGetValue(village.Id, out int residents);
                    population += residents;
                    foreach (int zone in village.Parts)
                    {
                        if ((uint)zone >= (uint)next.Ids.Length) continue;
                        var block = World.world.zone_calculator.getZoneByID(zone);
                        if (block.city != city) continue;
                        next.Ids[zone] = id;
                        next.Colors[zone] = fill;
                        next.Borders[zone] = border;
                        if (anchor == null || zone == area.Center) anchor = block.centerTile;
                    }
                }
                if (anchor != null && name != null) labels.Add((city, anchor.posV3, name, population));
            }
        }
        labels.Sort((a, b) => b.population.CompareTo(a.population));
        if (view.Ids.Length == next.Ids.Length && view.Ids.SequenceEqual(next.Ids) &&
            view.Colors.SequenceEqual(next.Colors) && view.Borders.SequenceEqual(next.Borders) &&
            view.Kingdoms.SequenceEqual(next.Kingdoms)) return;
        Volatile.Write(ref view, next);
        ModClass.I.CustomMapModeManager.InvalidateCurrentMapMode();
    }

    /// <summary>绘制辖区及边界。</summary>
    internal static void Render(WorldTile tile, ref Color32 color) =>
        TerritoryMapOverlay.Paint(Volatile.Read(ref view), tile, ref color);

    /// <summary>卸载世界后释放旧区块。</summary>
    internal static void Clear()
    {
        publishedLevel = -1;
        labels.Clear();
        Volatile.Write(ref view, new TerritoryMapOverlay.Snapshot(0, true));
    }
}
