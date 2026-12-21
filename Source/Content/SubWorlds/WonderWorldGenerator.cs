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

    internal override SubWorldGeneratedScene Generate(SubWorldTemplateAsset template, int seed, SubWorldAnchor anchor,
        SubWorldCreationParameters parameters)
    {
        var profile = WonderField.Profiles.First(p => p.Interior() == template);
        var plan = parameters.Layout ?? RegionLayout.Plan(seed, (int)profile.Benefit,
            Enumerable.Repeat(1f, WonderField.Profiles.Length).ToArray(), 0, 1,
            parameters.Width > 0 ? parameters.Width : Size, true);
        plan.Validate(WonderField.Profiles.Length);
        WonderField.PopulateShapes(plan);
        int size = plan.Size, center = size / 2, scale = center - 4;
        int Index(int x, int y) => y * size + x;
        var terrain = new WonderTerrain(profile.Benefit, seed, 2, plan);
        var sources = new Dictionary<int, RegionPart>();
        var random = new Random(seed);
        var tiles = new SubWorldTile[size * size];
        var buildings = new List<SubWorldBuildingPlacement>();
        var reserved = new bool[tiles.Length];
        var route = new bool[tiles.Length];
        var surfaces = new SiteBenefit[tiles.Length];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = (x - center) / (float)scale, v = (y - center) / (float)scale;
            var cover = terrain.Sample(u, v, out string barrier, out surfaces[Index(x, y)]);
            float r = Mathf.Sqrt(u * u + v * v) + .18f * Mathf.PerlinNoise(u * 5 + (seed & 7), v * 5 + 9);
            if (cover == null && barrier == null) barrier = plan.Composition?.Space switch
            {
                RegionSpace.Floating => "sky",
                RegionSpace.Submerged => "shallow_waters",
                RegionSpace.Cavern or RegionSpace.Living or RegionSpace.Rift => "mountains",
                _ => r > 1 ? "mountains" : "hills"
            };
            if (plan.Composition == null && cover == null) barrier = profile.Boundary(r);
            if (barrier == "sky")
            {
                // 云下是无法落脚的深谷。数层低频云带提供深度，和峰顶的实水分开。
                float bank = Mathf.PerlinNoise(12 + u * 2.5f, (seed & 63) + 5 * v + .8f * u) +
                    .22f * Mathf.PerlinNoise(15 + u * 9, 21 + v * 9);
                var cloud = bank < .56f ? TopTileTypes.SkyDepth : bank < .73f ? TopTileTypes.SkyMist : TopTileTypes.SkyFoam;
                // 同一台地向下投射短岩壁，较远的云层接住偏移的阴影。
                if (Island(u, v + .078f)) cloud = TopTileTypes.CloudCliff;
                else if (Island(u - .06f, v + .17f)) cloud = TopTileTypes.CloudChasm;
                tiles[Index(x, y)] = new SubWorldTile("mountains", cloud.id) { AirOnly = true };
                continue;
            }
            tiles[Index(x, y)] = barrier == null ? Soil(cover) : new SubWorldTile(barrier);
        }

        // 先按同一张连接表铺路，再按编号放置资源。入口沿两个分区之间的空隙落脚。
        int entry = Index(center + Mathf.RoundToInt(Mathf.Cos(plan.Entry) * scale * .76f),
            center + Mathf.RoundToInt(Mathf.Sin(plan.Entry) * scale * .76f));
        var paths = plan.Paths(entry);
        for (int i = 0; i < paths.Length; i++)
        {
            var material = i > 0 && i <= plan.Parts.Length ? WonderField.Profiles[plan.Parts[i - 1].Surface] : profile;
            foreach (int tile in paths[i])
            {
                route[tile] = true;
                if (tiles[tile].MainAssetId != "soil_high") tiles[tile] = Soil(material.Bridge());
            }
        }
        for (int i = 0; i < plan.Parts.Length; i++)
        {
            var part = plan.Parts[i];
            int x = center + Mathf.RoundToInt(part.X * scale), y = center + Mathf.RoundToInt(part.Y * scale);
            // 工位邻格在悬崖上也须连通，不能先选中隔着深渊的一小片可走地。
            for (int row = y - 2; row <= y + 2; row++)
            for (int col = x - 2; col <= x + 2; col++)
            {
                int cell = Index(col, row);
                if (tiles[cell].MainAssetId != "soil_high") tiles[cell] = Soil(WonderField.Profiles[part.Surface].Bridge());
                route[cell] = true;
            }
            Place(x, y, part.Deposit, 4);
            sources.Add(buildings.Count, part);
        }
        // 成熟矿脉或繁茂林床可在路边形成第二处产物，按建筑号单独记账。
        if (plan.Composition != null)
        for (int i = 0; i < plan.Parts.Length; i++)
        {
            var part = plan.Parts[i];
            var habitat = new WonderEnvironment(plan.Composition, i);
            bool mineral = new Crafting.NaturalForm(part.Form).Ore;
            if ((mineral ? habitat.Mineral : habitat.Growth) < .85f) continue;
            int px = center + Mathf.RoundToInt(part.X * scale), py = center + Mathf.RoundToInt(part.Y * scale);
            for (int n = 0; n < 28; n++)
            {
                float angle = n * 2.4f;
                int x = px + Mathf.RoundToInt(Mathf.Cos(angle) * 6), y = py + Mathf.RoundToInt(Mathf.Sin(angle) * 6);
                if (x < 3 || y < 3 || x >= size - 3 || y >= size - 3) continue;
                int cell = Index(x,y);
                if (reserved[cell] || route[cell] || tiles[cell].MainAssetId != "soil_high" ||
                    x >= center && x <= center + 10 && y >= center - 8 && y <= center + 1) continue;
                // 采收从建筑下缘开始。副产物也要让该格直接接到已铺的通路。
                if (!route[cell - size]) continue;
                Place(x, y, part.Deposit);
                sources.Add(buildings.Count, part);
                break;
            }
        }
        // 入口附近保留营地。若有前人遗存，给出确切的旧址供后来者修复。
        int camp = Index(center + 5, center - 4);
        for (int y = center - 8; y <= center + 1; y++)
        for (int x = center; x <= center + 10; x++)
        {
            int tile = Index(x, y);
            if (tiles[tile].MainAssetId != "soil_high") tiles[tile] = Soil(profile.Bridge());
            reserved[tile] = true;
        }
        int relic = 0;
        if (plan.Relic && !route[camp])
        {
            string tower = $"watch_tower_{Actors.EasternHuman.id}";
            var bounds = SubWorldBuildingGeometry.GetBounds(center + 5, center - 4, AssetManager.buildings.get(tower).fundament);
            bool open = true;
            for (int y = bounds.MinY - 1; y <= bounds.MaxY; y++)
            for (int x = bounds.MinX; x <= bounds.MaxX; x++)
                open &= !route[Index(x, y)];
            if (open)
            {
                relic = buildings.Count + 1;
                buildings.Add(new SubWorldBuildingPlacement(new LocalObjectId(relic), tower, camp, 0, SubWorldVisualState.Ruin));
            }
        }
        // 沿岸林带和矿簇保留间隙，出入口及桥面始终空出。
        for (int n = 0; n < size * size / 5; n++)
        {
            int x = random.Next(3, size - 3), y = random.Next(3, size - 3);
            int tile = Index(x, y);
            if (reserved[tile] || route[tile] || tiles[tile].MainAssetId != "soil_high" ||
                tiles[tile].TopAssetId == TopTileTypes.Heartwood.id) continue;
            if (Mathf.PerlinNoise(x * .12f, y * .12f + (seed & 31)) < .43f) continue;
            var area = WonderField.Profiles[(int)surfaces[tile]];
            string asset = random.Next(5) == 0 ? area.Tree : area.Scenery[random.Next(area.Scenery.Length)];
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
                Width = size, Height = size, Tiles = tiles, EntryTileIndices = [entry], ExitTileIndices = [entry]
            },
            [new SubWorldSpawnPoint(SubWorldSpawnPointNames.Entry, entry),
                new SubWorldSpawnPoint(SubWorldSpawnPointNames.Exit, entry),
                new SubWorldSpawnPoint(SubWorldSpawnPointNames.Spring, Index(center, center))],
                buildingPlacements: buildings.ToArray()) { ResourceRegions = sources, Relic = relic };

        bool Island(float u, float v)
        {
            var ground = terrain.Sample(u, v, out string barrier, out _);
            return ground != null && barrier != "sky";
        }

        void Place(int x, int y, string asset, int reach = 2)
        {
            for (int j = -reach; j <= reach; j++)
            for (int i = -reach; i <= reach; i++) reserved[Index(x + i, y + j)] = true;
            var model = AssetManager.buildings.get(asset);
            model.checkSpritesAreLoaded();
            int variants = model.building_sprites.animation_data.Count;
            int variant = variants > 1 ? random.Next(variants) : 0;
            buildings.Add(new SubWorldBuildingPlacement(new LocalObjectId(buildings.Count + 1), asset, Index(x, y), variant));
        }

    }

    private static SubWorldTile Soil(TopTileType top) => new("soil_high", top.id);
}
