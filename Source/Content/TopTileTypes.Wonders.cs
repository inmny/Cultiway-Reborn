using System.Collections.Generic;
using Cultiway.Abstract;
using UnityEngine;

namespace Cultiway.Content;

/// <summary>奇观表土与其他群系共用地块图集、远景颜色和原版地形存档。</summary>
public partial class TopTileTypes
{
    /// <summary>经木石铺实的旧渡，交付后由地形系统保存。</summary>
    [CloneSource("grass_low")] public static TopTileType SpiritCauseway { get; private set; }
    [CloneSource("grass_low")] public static TopTileType OathStone { get; private set; }
    [CloneSource("grass_low")] public static TopTileType JadeStep { get; private set; }
    /// <summary>临时承重的叶面。仅覆盖本次选中的普通浅水格。</summary>
    [CloneSource("grass_low")] public static TopTileType LotusLeaf { get; private set; }
    [CloneSource("grass_low")] public static TopTileType MistSlope { get; private set; }
    [CloneSource("grass_high")] public static TopTileType JadeTerrace { get; private set; }
    [CloneSource("grass_high")] public static TopTileType CloudRim { get; private set; }
    [CloneSource("grass_low")] public static TopTileType CloudShadow { get; private set; }
    [CloneSource("grass_low")] public static TopTileType CloudChasm { get; private set; }
    [CloneSource("grass_low")] public static TopTileType CloudCliff { get; private set; }
    [CloneSource("grass_low")] public static TopTileType CanopyShade { get; private set; }
    [CloneSource("grass_low")] public static TopTileType SkyDepth { get; private set; }
    [CloneSource("grass_low")] public static TopTileType SkyMist { get; private set; }
    [CloneSource("grass_low")] public static TopTileType SkyFoam { get; private set; }
    [CloneSource("grass_high")] public static TopTileType Heartwood { get; private set; }
    [CloneSource("grass_low")] public static TopTileType MossFloor { get; private set; }
    [CloneSource("grass_high")] public static TopTileType SpringLeaves { get; private set; }
    [CloneSource("grass_high")] public static TopTileType GoldenShoots { get; private set; }
    [CloneSource("grass_low")] public static TopTileType TreeRoot { get; private set; }
    [CloneSource("grass_low")] public static TopTileType Cinder { get; private set; }
    [CloneSource("grass_high")] public static TopTileType Obsidian { get; private set; }
    [CloneSource("grass_low")] public static TopTileType FireVein { get; private set; }
    [CloneSource("grass_high")] public static TopTileType Ember { get; private set; }

    [CloneSource("grass_low")] public static TopTileType FrostBed { get; private set; }
    [CloneSource("grass_low")] public static TopTileType ThunderSlate { get; private set; }
    [CloneSource("grass_low")] public static TopTileType Mire { get; private set; }
    [CloneSource("grass_low")] public static TopTileType Prism { get; private set; }
    [CloneSource("grass_low")] public static TopTileType NightBed { get; private set; }
    [CloneSource("grass_low")] public static TopTileType BoneBed { get; private set; }
    [CloneSource("grass_low")] public static TopTileType Reef { get; private set; }
    [CloneSource("grass_low")] public static TopTileType SunkenRoot { get; private set; }

    /// <summary>原版地面每格四像素，外沿一像素用来和邻格交错咬合。</summary>
    private static void AddWonderTiles(List<TileSpriteSource> sources)
    {
        const string stone = "biome_rocklands", forest = "biome_grass", grove = "biome_enchanted";
        Add(OathStone, null, "5A4950", "B78159", "262336");
        Add(SpiritCauseway, stone, "BC915F", "F1D38F", "604B40");
        SpiritCauseway.walk_multiplier = 1.45f;
        Add(JadeStep, stone, "529A96", "9EEBCA", "224353");
        JadeStep.walk_multiplier = 1.65f;
        foreach (var surface in new[] { OathStone, JadeStep, SpiritCauseway })
        {
            surface.setBiome(null);
            surface.can_be_frozen = surface.can_be_autotested = surface.can_build_on = false;
            surface.grass = surface.can_be_biome = surface.can_errode_to_sand = surface.can_be_farm = false;
            surface.allowed_to_be_finger_copied = surface.burnable = surface.can_be_set_on_fire = false;
            surface.remove_on_freeze = surface.remove_on_heat = false;
        }
        Add(LotusLeaf, grove, "317962", "A7DB78", "143D4B");
        // 叶面是临时支撑，不能向岸边扩散群系，也不能让海岸风化或草地更新接管。
        LotusLeaf.setBiome(null);
        LotusLeaf.grass = LotusLeaf.can_be_farm = LotusLeaf.biome_build_check = false;
        LotusLeaf.can_be_biome = LotusLeaf.can_errode_to_sand = LotusLeaf.allowed_to_be_finger_copied = false;
        LotusLeaf.remove_on_freeze = LotusLeaf.remove_on_heat = LotusLeaf.can_be_set_on_fire_by_burning_feet = false;
        LotusLeaf.nutrition = 0;
        LotusLeaf.can_be_frozen = LotusLeaf.can_be_autotested = LotusLeaf.can_build_on = false;
        LotusLeaf.burnable = LotusLeaf.can_be_set_on_fire = false;
        LotusLeaf.walk_multiplier = 1.35f;
        Add(MistSlope, forest, "69AA9A", "89C2AB", "467B77");
        Add(JadeTerrace, forest, "72B87D", "B3D783", "4D936D");
        Add(CloudRim, stone, "C6E2D9", "F2F8E7", "9ABFBF");
        Add(CloudShadow, stone, "577A83", "72939A", "405867");
        Add(CloudChasm, null, "476089", "536D94", "3D5479");
        Add(CloudCliff, null, "374453", "566278", "303744");
        Add(CanopyShade, forest, "204E40", "336448", "173A37");
        Add(SkyDepth, null, "6995B3", "7EAAC5", "5F8DAD");
        Add(SkyMist, null, "9BBFD0", "B9D5DD", "8EB5CB");
        Add(SkyFoam, null, "D8E9E9", "F1F7F3", "C8DFE5");
        Add(Heartwood, forest, "BF9142", "F5CB66", "A37238");
        Add(MossFloor, forest, "367654", "52945E", "24574D");
        Add(SpringLeaves, grove, "70A93E", "A0C84A", "498744");
        Add(GoldenShoots, grove, "B9CC51", "FFE27C", "85A840");
        Add(TreeRoot, forest, "815732", "BA8547", "583E31");
        Add(Cinder, stone, "99644D", "B78059", "835041");
        Add(Obsidian, stone, "493E46", "65505A", "302C39");
        Add(FireVein, stone, "AD4030", "E66127", "7A302E");
        Add(Ember, stone, "F68E32", "FFDC69", "E35A21");

        Add(FrostBed, stone, "A1CBDA", "DCF9FA", "78A5C5");
        Add(ThunderSlate, stone, "665D92", "B6BAED", "474166");
        Add(Mire, stone, "556D45", "99A44D", "394A43");
        Add(Prism, stone, "387D91", "75D6DA", "275169");
        Add(NightBed, stone, "323758", "656F97", "212539");
        Add(BoneBed, stone, "A79473", "E7D8A7", "6D624E");
        Add(Reef, stone, "398F92", "71C9B3", "276778");
        Add(SunkenRoot, stone, "524043", "956650", "3D3037");

        void Add(TopTileType tile, string biome, string mid, string bright, string dark)
        {
            tile.setBiome(biome);
            tile.setDrawLayer(TileZIndexes.nothing);
            tile.color_hex = "#" + mid;
            tile.edge_color_hex = "#" + dark;
            if (biome == null)
            {
                tile.block = true;
                tile.ground = false;
            }
            if (biome == stone || biome == null)
                tile.burnable = tile.can_be_set_on_fire = tile.can_be_set_on_fire_by_burning_feet = false;
            Color32 ground = Toolbox.makeColor(tile.color_hex);
            Color32 shade = Toolbox.makeColor(tile.edge_color_hex);
            Color32 light = Toolbox.makeColor("#" + bright);
            var random = new System.Random(System.Convert.ToInt32(mid, 16));
            for (int variant = 0; variant < 8; variant++)
            {
                var pixels = new Color32[64];
                for (int y = 1; y <= 6; y++)
                for (int x = 1; x <= 6; x++)
                {
                    bool edge = x == 1 || x == 6 || y == 1 || y == 6;
                    if (edge && (x == 1 || x == 6) && (y == 1 || y == 6)) continue;
                    if (edge && random.Next(5) == 0) continue;
                    pixels[x + 8 * y] = Color32.Lerp(ground, random.Next(2) == 0 ? light : shade, random.Next(4) * .09f);
                }
                if (tile == LotusLeaf)
                {
                    for (int k = 1; k <= 6; k++)
                        pixels[k + 8 * (k < 3 ? 3 : 4)] = Color32.Lerp(light, ground, k * .09f);
                    pixels[3 + 3 * 8] = new Color32(255, 182, 83, 255);
                    pixels[4 + 3 * 8] = new Color32(206, 56, 94, 255);
                }
                int vein = random.Next(2, 5) + random.Next(2, 5) * 8;
                pixels[vein] = variant % 3 == 0 ? shade : light;
                if (variant < 4) pixels[vein + 1] = pixels[vein];
                if (variant < 2) pixels[vein + 9] = light;
                sources.Add(new TileSpriteSource { AssetId = tile.id, Width = 8, Height = 8,
                    Name = $"{tile.id}_{variant}", Pixels = pixels });
            }
        }
    }

    /// <summary>小世界也可以从已装载的群系图集中选择稳定的地块变体。</summary>
    internal static bool TryGetVariants(TopTileType tile, out int count)
    {
        count = _runtimeTileSpritesByAssetId.TryGetValue(tile.id, out var sprites) ? sprites.Length : 0;
        return count > 1;
    }
}
