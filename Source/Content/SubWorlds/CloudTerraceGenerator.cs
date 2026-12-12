using System;
using Cultiway.Core.SubWorlds.Generation;
using Cultiway.Core.SubWorlds.Model;
using Cultiway.Core.SubWorlds.Objects;

namespace Cultiway.Content.SubWorlds;

/// <summary>按种子生成松崖、泉谷与可步行的云台，殿舍由宗门后来建成。</summary>
internal sealed class CloudTerraceGenerator : SubWorldGeneratorAsset
{
    /// <summary>洞天首期大小。</summary>
    internal const int Size = 64;

    /// <summary>门两侧沿用同一个原版石碑的占地与外观。</summary>
    internal const string GateAsset = "monolith";

    /// <summary>生成环谷、沿崖或双台地形，并预留门和泉边的落脚位置。</summary>
    internal override SubWorldGeneratedScene Generate(SubWorldTemplateAsset template, int seed, SubWorldAnchor anchor,
        SubWorldCreationParameters parameters)
    {
        var random = new Random(seed);
        int layout = random.Next(3);
        bool mirror = random.Next(2) == 1;
        int gateX = (mirror ? 44 : 19) + random.Next(-4, 5);
        int springX = (mirror ? 43 : 20) + random.Next(-3, 4);
        int springY = 34 + random.Next(-4, 5);
        var tiles = new SubWorldTile[Size * Size];
        var grass = AssetManager.biome_library.get("biome_grass");
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            int localX = mirror ? Size - 1 - x : x;
            double ripple = Math.Sin(y * 0.23 + (seed & 31)) * 2.4 + Math.Cos(x * 0.36) * 1.8;
            double rim = Math.Pow((x - 31.5) / 29, 2) + Math.Pow((y - 31.5) / 30, 2);
            bool cliff = rim > 1.18 + ripple * 0.025 || layout == 1 && localX > 42 + ripple && y > 12 ||
                         layout == 2 && Math.Abs(x - 32 + ripple) < 3 && (y < 24 || y > 32);
            bool water = Math.Pow((x - springX) / (5.0 + ripple * .2), 2) +
                         Math.Pow((y - springY) / 7.0, 2) < 1;
            bool stream = layout == 1 && y == springY && localX > (mirror ? Size - 1 - springX : springX);
            if (cliff) tiles[Index(x, y)] = new SubWorldTile("mountains");
            else if (water || stream) tiles[Index(x, y)] = new SubWorldTile("shallow_waters");
            else if (rim > .90 + ripple * .02 && (y > 39 || localX < 14))
                tiles[Index(x, y)] = new SubWorldTile("hills");
            else if (rim < .8 && y >= 20)
                tiles[Index(x, y)] = new SubWorldTile("soil_high", grass?.tile_high);
            else tiles[Index(x, y)] = new SubWorldTile("soil_low", grass?.tile_low);
        }

        const int gateY = 9;
        // 台阶沿南侧临崖，门后保留充足的首期施工区域。
        for (int y = gateY - 3; y <= gateY + 4; y++)
        for (int x = gateX - 4; x <= gateX + 4; x++)
            tiles[Index(x, y)] = new SubWorldTile("soil_high");
        int entry = Index(gateX, gateY - 1);
        int spring = Index(springX, springY - 8);
        tiles[spring] = new SubWorldTile("soil_high");

        var placements = new System.Collections.Generic.List<SubWorldBuildingPlacement>
        {
            new(new LocalObjectId(1), GateAsset, Index(gateX, gateY), 0, SubWorldVisualState.Special)
        };
        int treeGap = random.Next(4, 6);
        int treeId = 2;
        for (int y = 15; y < 60; y += treeGap)
        for (int x = 6; x < 58; x += treeGap)
        {
            int tx = x + random.Next(2), ty = y + random.Next(2);
            if (Math.Abs(tx - gateX) < 6 && ty < 21 || Math.Abs(tx - springX) < 7 && Math.Abs(ty - springY) < 9 ||
                tiles[Index(tx, ty)].MainAssetId != "soil_high" ||
                tiles[Index(tx - 2, ty)].MainAssetId != "mountains" &&
                tiles[Index(tx + 2, ty)].MainAssetId != "mountains" &&
                tiles[Index(tx, ty + 2)].MainAssetId != "mountains") continue;
            placements.Add(new SubWorldBuildingPlacement(new LocalObjectId(treeId++), "pine_tree", Index(tx, ty), 0));
        }

        return new SubWorldGeneratedScene(new SubWorldMapData
            {
                Width = Size, Height = Size, Tiles = tiles, EntryTileIndices = [entry], ExitTileIndices = [entry]
            },
            [
                new SubWorldSpawnPoint(SubWorldSpawnPointNames.Entry, entry),
                new SubWorldSpawnPoint(SubWorldSpawnPointNames.Exit, entry),
                new SubWorldSpawnPoint(SubWorldSpawnPointNames.Spring, spring)
            ], buildingPlacements: placements.ToArray());
    }

    /// <summary>把横纵坐标换成本地地格编号。</summary>
    private static int Index(int x, int y) => y * Size + x;
}
