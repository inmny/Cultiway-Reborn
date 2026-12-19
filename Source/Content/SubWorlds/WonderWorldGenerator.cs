using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.SpiritVeins;
using Cultiway.Core.SubWorlds.Generation;
using Cultiway.Core.SubWorlds.Model;
using Cultiway.Core.SubWorlds.Objects;
using UnityEngine;
using Random = System.Random;

namespace Cultiway.Content.SubWorlds;

/// <summary>将门外的山形、木脉、断层展开为可探索的内景。沿实际步道安排取材点。</summary>
internal sealed class WonderWorldGenerator : SubWorldGeneratorAsset
{
    internal const int Size = 80;
    private const int Center = Size / 2;

    internal override SubWorldGeneratedScene Generate(SubWorldTemplateAsset template, int seed, SubWorldAnchor anchor,
        SubWorldCreationParameters parameters)
    {
        var profile = WonderField.Profiles.First(p => p.Interior() == template);
        var terrain = new WonderTerrain(profile.Benefit, seed);
        var random = new Random(seed);
        var tiles = new SubWorldTile[Size * Size];
        var buildings = new List<SubWorldBuildingPlacement>();
        var reserved = new bool[tiles.Length];
        var route = new bool[tiles.Length];
        var surfaces = new SiteBenefit[tiles.Length];
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            float u = (x - Center) / 38f, v = (y - Center) / 38f;
            var cover = terrain.Sample(u, v, out string barrier, out surfaces[Index(x, y)]);
            float r = Mathf.Sqrt(u * u + v * v) + .18f * Mathf.PerlinNoise(u * 5 + (seed & 7), v * 5 + 9);
            if (barrier == "sky" || cover == null && profile.Benefit == SiteBenefit.Mountain)
            {
                // 云下是无法落脚的深谷。数层低频云带提供深度，和峰顶的实水分开。
                float bank = Mathf.PerlinNoise(12 + u * 2.5f, (seed & 63) + 5 * v + .8f * u) +
                    .22f * Mathf.PerlinNoise(15 + u * 9, 21 + v * 9);
                var cloud = bank < .56f ? TopTileTypes.SkyDepth : bank < .73f ? TopTileTypes.SkyMist : TopTileTypes.SkyFoam;
                // 同一台地向下投射短岩壁，较远的云层接住偏移的阴影。
                if (Island(u, v + .078f)) cloud = TopTileTypes.CloudCliff;
                else if (Island(u - .06f, v + .17f)) cloud = TopTileTypes.CloudChasm;
                tiles[Index(x, y)] = new SubWorldTile("mountains", cloud.id);
                continue;
            }
            if (cover == null)
            {
                barrier = profile.Benefit switch
                {
                    SiteBenefit.Growth => r > 1.08f ? "mountains" : "shallow_waters",
                    _ => r > .98f ? "summit" : r > .72f ? "mountains" : "hills"
                };
            }
            tiles[Index(x, y)] = barrier == null ? Soil(cover) : new SubWorldTile(barrier);
        }

        // 入口通往中央平台，支路只在穿过水或熔岩的位置架起石梁、根桥。
        TopTileType bridge = profile.Benefit switch
        {
            SiteBenefit.Mountain => TopTileTypes.MistSlope,
            SiteBenefit.Growth => TopTileTypes.TreeRoot,
            _ => TopTileTypes.Obsidian
        };
        int entry = Index(Center, 10);
        PathTo(Center, 10, 3f);
        for (int i = 0; i < WonderTerrain.BranchCount; i++)
        {
            var branch = terrain.Branch(i);
            int x = Center + Mathf.RoundToInt(branch.x * 38);
            int y = Center + Mathf.RoundToInt(branch.y * 38);
            PathTo(x, y, random.Next(-4, 5));
            var biome = terrain.CompanionIndex == i ? terrain.Companion : profile.Benefit;
            string resource = biome switch
            {
                SiteBenefit.Mountain => i % 2 == 0 ? "mineral_gems" : "pine_tree",
                SiteBenefit.Growth => i % 2 == 0 ? "fruit_bush" : "enchanted_tree",
                _ => i % 2 == 0 ? "mineral_adamantine" : "mineral_mythril"
            };
            Place(x, y, resource);
        }
        // 沿岸林带和矿簇保留间隙，出入口及桥面始终空出。
        for (int n = 0; n < 1250; n++)
        {
            int x = random.Next(3, Size - 3), y = random.Next(3, Size - 3);
            int tile = Index(x, y);
            if (reserved[tile] || route[tile] || tiles[tile].MainAssetId != "soil_high" ||
                tiles[tile].TopAssetId == TopTileTypes.Heartwood.id) continue;
            if (Mathf.PerlinNoise(x * .12f, y * .12f + (seed & 31)) < .43f) continue;
            var area = WonderField.Profiles[(int)surfaces[tile]];
            string asset = random.Next(5) == 0 ? area.Tree : area.Benefit switch
            {
                SiteBenefit.Growth when random.Next(3) != 0 => Buildings.SacredBough.id,
                SiteBenefit.Growth => random.Next(2) == 0 ? "tree_green_2" : "tree_green_3",
                SiteBenefit.Heat => random.Next(3) > 0 ? "mineral_stone" : "mineral_metals",
                _ => random.Next(4) == 0 ? "mineral_stone" : "pine_tree"
            };
            if (asset == Buildings.SacredBough.id)
            {
                // 将树梢投影到下层林床，保留露出的主根和年轮。
                for (int j = -3; j <= 1; j++)
                for (int i = -2; i <= 3; i++)
                {
                    int under = Index(x + i, y + j);
                    string top = tiles[under].TopAssetId;
                    if (i * i + (j + 1) * (j + 1) <= 7 && !route[under] &&
                        (top == TopTileTypes.SpringLeaves.id || top == TopTileTypes.MossFloor.id))
                        tiles[under] = Soil(TopTileTypes.CanopyShade);
                }
            }
            Place(x, y, asset);
        }
        return new SubWorldGeneratedScene(new SubWorldMapData
            {
                Width = Size, Height = Size, Tiles = tiles, EntryTileIndices = [entry], ExitTileIndices = [entry]
            },
            [new SubWorldSpawnPoint(SubWorldSpawnPointNames.Entry, entry),
                new SubWorldSpawnPoint(SubWorldSpawnPointNames.Exit, entry)], buildingPlacements: buildings.ToArray());

        bool Island(float u, float v)
        {
            var ground = terrain.Sample(u, v, out string barrier, out _);
            return ground != null && barrier != "sky";
        }

        void Place(int x, int y, string asset)
        {
            int reach = buildings.Count < WonderTerrain.BranchCount ? 4 : 2;
            for (int j = -reach; j <= reach; j++)
            for (int i = -reach; i <= reach; i++) reserved[Index(x + i, y + j)] = true;
            var model = AssetManager.buildings.get(asset);
            model.checkSpritesAreLoaded();
            int variants = model.building_sprites.animation_data.Count;
            int variant = variants > 1 ? random.Next(variants) : 0;
            buildings.Add(new SubWorldBuildingPlacement(new LocalObjectId(buildings.Count + 1), asset, Index(x, y), variant));
        }

        void PathTo(int x, int y, float bend)
        {
            for (int step = 0; step <= 60; step++)
            {
                float t = step / 60f;
                float curve = Mathf.Sin(t * Mathf.PI) * bend / 20;
                int px = Mathf.RoundToInt(Mathf.Lerp(Center, x, t) - (y - Center) * curve);
                int py = Mathf.RoundToInt(Mathf.Lerp(Center, y, t) + (x - Center) * curve);
                int width = step < 6 || step > 54 ? 2 : 1;
                for (int j = -width; j <= width; j++)
                for (int i = -width; i <= width; i++)
                {
                    int tile = Index(px + i, py + j);
                    route[tile] = true;
                    if (tiles[tile].MainAssetId == "soil_high") continue;
                    bool shelf = step > 54 && profile.Benefit == SiteBenefit.Mountain;
                    tiles[tile] = Soil(shelf ? TopTileTypes.JadeTerrace : bridge);
                }
            }
        }
    }

    private static SubWorldTile Soil(TopTileType top) => new("soil_high", top.id);
    private static int Index(int x, int y) => y * Size + x;
}
