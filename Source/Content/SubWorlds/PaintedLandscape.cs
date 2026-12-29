using System;
using System.Collections.Generic;
using Cultiway.Core.SubWorlds.Generation;
using Cultiway.Core.SubWorlds.Model;
using Cultiway.Core.SubWorlds.Objects;

namespace Cultiway.Content.SubWorlds;

/// <summary>以十六处写生点为骨架，展开一幅山水。画中不带走原地居民、财物或收成。</summary>
internal sealed class PaintedLandscape : SubWorldGeneratorAsset
{
    /// <summary>画卷边长，含四周封山。</summary>
    internal const int Size = 32;

    /// <summary>按近处的山势扭转采样线，让相邻水面和山脊连成一片。</summary>
    private static int Subject(int map, int x, int y)
    {
        int u = Math.Clamp(x + (int)Math.Round(2.3 * Math.Sin(y * .4) + Math.Sin(x * .7 + y)), 0, Size - 1);
        int v = Math.Clamp(y + (int)Math.Round(2.1 * Math.Cos(x * .5) + Math.Sin(y * .8 - x)), 0, Size - 1);
        return (map >> (2 * (v / 8 * 4 + u / 8))) & 3;
    }

    /// <summary>石径从卷口蜿蜒至北山，横路从腰间岔出。拐弯时补上一格，保证步行相通。</summary>
    private static bool Trail(int x, int y)
    {
        static int Bend(int t) => 16 + (int)Math.Round(3 * Math.Sin((t - 3) * .24));
        static bool Between(int point, int a, int b) => point >= Math.Min(a, b) && point <= Math.Max(a, b);
        return y is >= 3 and <= 28 && Between(x, Bend(y), Bend(y + 1)) ||
               x is >= 3 and <= 28 && Between(y, Bend(31 - x), Bend(32 - x));
    }

    /// <summary>先定山门和可走的小径，再铺水石、栽松。只用卷内种子，重建不会消耗世界随机数。</summary>
    internal override SubWorldGeneratedScene Generate(SubWorldTemplateAsset template, int seed,
        SubWorldAnchor anchor, SubWorldCreationParameters parameters)
    {
        var tiles = new SubWorldTile[Size * Size];
        var trees = new List<SubWorldBuildingPlacement>();
        var random = new Random(seed);
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int index = y * Size + x;
                int site = Subject(seed, x, y);
                int margin = Math.Min(Math.Min(x, 31 - x), Math.Min(y, 31 - y));
                bool path = Trail(x, y);
                bool rock = site == 2 || margin == 0 || margin <= 2 && random.Next(3) >= margin;
                tiles[index] = path ? new SubWorldTile("soil_low", TopTileLibrary.road.id) :
                    rock ? new SubWorldTile("mountains", null) :
                    site == 1 ? new SubWorldTile(TileLibrary.shallow_waters.id, null) :
                    new SubWorldTile("soil_low", "grass_low");
                if (!path && !rock && site == 3 && x % 3 == 1 && y % 3 == 1 && random.Next(3) != 0)
                    trees.Add(new SubWorldBuildingPlacement(new LocalObjectId(trees.Count + 1), "pine_tree", index));
            }
        const int door = 3 * Size + 16;
        return new SubWorldGeneratedScene(new SubWorldMapData
        {
            Width = Size,
            Height = Size,
            Tiles = tiles,
            EntryTileIndices = [door],
            ExitTileIndices = [door]
        }, [new(SubWorldSpawnPointNames.Entry, door), new(SubWorldSpawnPointNames.Exit, door)],
            buildingPlacements: trees.ToArray());
    }
}
