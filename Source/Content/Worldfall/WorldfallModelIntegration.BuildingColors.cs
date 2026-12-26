#if S3COND2_WORLDFALL
using System;
using System.Linq;
using System.Runtime.CompilerServices;
using Cultiway.Const;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using FirstPerson.Core;
using UnityEngine;

namespace Cultiway.Content.Worldfall;

public sealed partial class WorldfallModelIntegration
{
    /// <summary>外观文件标记可以使用所属方辅色的材质槽。</summary>
    private const string AccentSlotsInfo = "cultiway_accent_slots";

    /// <summary>外观文件标记由玩家设置的墙体材质槽。</summary>
    private const string WallSlotInfo = "cultiway_wall_slot";

    /// <summary>原版渲染器读取文明国家屋顶主色的入口。</summary>
    private static Func<Kingdom, Color> NativeRoofColor;

    /// <summary>保留仍在绘制的实例所使用的独立色表。</summary>
    private static readonly ConditionalWeakTable<MeshInstance, BuildingColorPalette> BuildingColorPalettes = new();

    /// <summary>记录当前模型、原生色表和单独设置的颜色。</summary>
    private sealed class BuildingColorPalette
    {
        /// <summary>本次的建筑外观和距离档。</summary>
        internal MeshModel Model;
        /// <summary>已经填好屋顶色的原生色表。</summary>
        internal uint[] Original;
        /// <summary>本次使用的所属方辅色。</summary>
        internal uint? Accent;
        /// <summary>本次使用的墙色。</summary>
        internal uint? Wall;
        /// <summary>需要在室内补绘的屋瓦主色。</summary>
        internal uint? Roof;
        /// <summary>应用木构辅色、墙色后的独立色表。</summary>
        internal uint[] Result;
    }

    /// <summary>给已有的独立门、窗框、木柱和木栏材质接入辅色。</summary>
    /// <param name="buildingId">模型所属的建筑资产。</param>
    /// <param name="model">实际外观、施工或废墟模型。</param>
    private static void PrepareBuildingAccentSlots(string buildingId, MeshModel model)
    {
        string declared = model.Info(AccentSlotsInfo);
        if (buildingId == "hall_Cultiway.EasternHuman_1" && model.Info("cultiway_style") == "base" &&
            model.Info("cultiway_frame") == "main_0")
        {
            // 一级方院的门分用普通漆木、细木板，保留原有窗格和门框的辅色。
            string[] doors = ["door_lacquer", "sect_door_lacquer", "sect_door_dark"];
            declared = string.Join(",", (declared ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Union(doors));
            WorldfallMeshes.SetInfo(model, AccentSlotsInfo + "=" + declared);
            return;
        }
        if (declared != null) return;
        string names = string.Join(",", model.SlotNames.Where(static name => name is
            "door" or "door_light" or "door_dark" or "window_frame" or "window_trim" or
            "column" or "columns" or "pillar" or "wood_rail" or "wood_railing"));
        if (names.Length != 0) WorldfallMeshes.SetInfo(model, AccentSlotsInfo + "=" + names);
    }

    /// <summary>从建筑保存的数据读取其所属宗门。</summary>
    /// <param name="building">当前建筑。</param>
    private static Sect BuildingSect(Building building)
    {
        if (building.data == null) return null;
        building.data.get(BuildingDataKeys.SectID_Long, out long sectId, -1);
        return sectId >= 0 ? WorldboxGame.I?.Sects?.get(sectId) : null;
    }

    /// <summary>读取建筑所属的文明国家，优先使用建筑本身的归属。</summary>
    /// <param name="building">当前建筑。</param>
    private static Kingdom BuildingCivilKingdom(Building building)
    {
        Kingdom kingdom = building.kingdom;
        if (kingdom?.isCiv() == true) return kingdom;
        kingdom = building.city?.kingdom;
        return kingdom?.isCiv() == true ? kingdom : null;
    }

    /// <summary>按原生屋顶入口的方式将游戏主色换成渲染器色值。</summary>
    /// <param name="color">所属方的主色。</param>
    private static uint PackRoofColor(Color color) =>
        TerrainCache.Rgb((int)(color.r * 255f), (int)(color.g * 255f), (int)(color.b * 255f));

    /// <summary>屋顶取色后，给外观标明的木构和墙体应用各自的颜色。</summary>
    /// <param name="building">持有国家或宗门归属的建筑。</param>
    /// <param name="body">本帧绘制的模型实例。</param>
    internal static void ApplyBuildingColors(Building building, MeshInstance body) =>
        ApplyMappedBuildingColors(building, body, null);

    /// <summary>从房间内看向檐下时，沿用外模的木构和屋瓦颜色。</summary>
    /// <param name="building">实际进入的建筑。</param><param name="shell">正在绘制的内模。</param>
    internal static void ApplyBuildingRoomColors(Building building, MeshInstance shell)
    {
        Kingdom kingdom = BuildingCivilKingdom(building);
        uint? roof = kingdom == null ? null : PackRoofColor(NativeRoofColor(kingdom));
        ApplyMappedBuildingColors(building, shell, roof);
    }

    /// <summary>在实际模型的独立色表上写入需要的颜色。</summary>
    /// <param name="building">颜色所属的建筑。</param><param name="body">正在绘制的模型。</param>
    /// <param name="roof">室内需要补上的屋瓦主色。</param>
    private static void ApplyMappedBuildingColors(Building building, MeshInstance body, uint? roof)
    {
        MeshModel model = body.Model;
        string accentSlots = model.Info(AccentSlotsInfo);
        string wallSlot = model.Info(WallSlotInfo);
        if (string.IsNullOrEmpty(accentSlots) && wallSlot == null && !roof.HasValue) return;
        uint? accent = string.IsNullOrEmpty(accentSlots) ? null : AccentColorOf(building);
        Color32 wall = BuildingVisualSettings.HallWallColor;
        uint? wallColor = wallSlot == null ? null : TerrainCache.Rgb(wall.r, wall.g, wall.b);
        if (!accent.HasValue && !wallColor.HasValue && !roof.HasValue) return;

        BuildingColorPalette cache = BuildingColorPalettes.GetValue(body, static _ => new BuildingColorPalette());
        uint[] original = body.Palette;
        if (cache.Model == model && ReferenceEquals(original, cache.Result)) original = cache.Original;
        if (cache.Model != model || cache.Accent != accent || cache.Wall != wallColor || cache.Roof != roof ||
            !ReferenceEquals(cache.Original, original))
        {
            cache.Model = model;
            cache.Original = original;
            cache.Accent = accent;
            cache.Wall = wallColor;
            cache.Roof = roof;
            cache.Result = (uint[])original.Clone();
            if (roof is uint tiles) PaintRoofSlots(model, tiles, cache.Result);
            if (accent is uint wood) PaintAccentParts(model, cache.Result, accentSlots, wood);
            if (wallColor is uint paint)
            {
                int slot = model.SlotIndex(wallSlot);
                if (slot >= 0) cache.Result[slot] = paint;
            }
        }
        body.Palette = cache.Result;
    }

    /// <summary>用所属方的主色给指定瓦片和旗帜填色。</summary>
    /// <param name="model">记录颜色分区的模型。</param><param name="kingdom">所属方主色。</param>
    /// <param name="palette">本次绘制的色表。</param>
    private static void PaintRoofSlots(MeshModel model, uint kingdom, uint[] palette)
    {
        foreach (string name in model.Info("kingdom_slots").Split(','))
        {
            int slot = model.SlotIndex(name);
            if (slot < 0) continue;
            float shade = name switch { "roof_dark" => 0.51f, "banner" => 0f, _ => 0.13f };
            palette[slot] = TerrainCache.Lerp(kingdom, TerrainCache.Rgb(30, 30, 30), shade);
        }
    }

    /// <summary>读取建筑所属方的木构辅色。</summary>
    /// <param name="building">持有国家或宗门归属的建筑。</param>
    private static uint? AccentColorOf(Building building)
    {
        ColorAsset owner = building.asset.IsSectBuilding()
            ? BuildingSect(building)?.getColor() : BuildingCivilKingdom(building)?.getColor();
        if (owner == null) return null;
        Color32 color = owner.getColorMainSecond32();
        return TerrainCache.Rgb(color.r, color.g, color.b);
    }

    /// <summary>按各个木构材质保留辅色的明暗变化。</summary>
    /// <param name="model">本次绘制的建筑模型。</param>
    /// <param name="palette">本实例正在生成的独立色表。</param>
    /// <param name="slots">外观文件列出的木构材质槽。</param>
    /// <param name="color">当前归属的辅色。</param>
    private static void PaintAccentParts(MeshModel model, uint[] palette, string slots, uint color)
    {
        foreach (string name in slots.Split(','))
        {
            int slot = model.SlotIndex(name);
            if (slot < 0) continue;
            palette[slot] = name switch
            {
                _ when name.EndsWith("_light", StringComparison.Ordinal) =>
                    TerrainCache.Lerp(color, TerrainCache.Rgb(242, 231, 215), 0.2f),
                _ when name.EndsWith("_dark", StringComparison.Ordinal) || name == "door" =>
                    TerrainCache.Lerp(color, TerrainCache.Rgb(30, 27, 24), 0.4f),
                _ => color
            };
        }
    }
}
#endif
