using System;
using Cultiway.Utils.Extension;
using Cultiway.Core.SubWorlds.Runtime;

namespace Cultiway.Content;

/// <summary>自然来源和施术脚点分开。特征只提供质量，不授予通行、免伤或免费资源。</summary>
[Flags]
internal enum SiteAspect : byte
{
    Water = 1, Vegetation = 2, Rock = 4, Heat = 8, Cold = 16
}

internal static partial class CultivationField
{
    /// <summary>邻近峰值代表距离，覆盖度使连续林带和水面优于孤立来源。可由数值快照并行调用。</summary>
    internal static float Blend(float local, float strongest, float sum, int count)
    {
        if (count <= 0) return local;
        return Math.Max(local, .7f * strongest + .3f * sum / count);
    }

    /// <summary>只读附近八格。当下火焰、冻结、砍伐都能立即改变收益，无须等待区域重新取样。</summary>
    internal static float Quality(WorldTile tile, SiteAspect features) => Inspect(features, tile, null, 0);

    /// <summary>洞天只读取自己的地表，不按相同编号反查主图。</summary>
    internal static float LocalQuality(SubWorldGrid grid, int index, SiteAspect features) =>
        grid == null || (uint)index >= (uint)grid.TileCount ? 0 : Inspect(features, null, grid, index);

    private static float Inspect(SiteAspect features, WorldTile tile, SubWorldGrid grid, int index)
    {
        float combined = 0;
        int count = 0;
        for (int bits = (int)features; bits != 0; bits &= bits - 1)
        {
            var part = (SiteAspect)(bits & -bits);
            float center = grid == null ? Source(tile, part) : LocalSource(grid, index, part);
            float peak = 0, sum = 0;
            int size = 0;
            void Add(float value)
            {
                sum += value;
                peak = Math.Max(peak, value);
                size++;
            }
            if (center < 1)
            {
                if (grid == null)
                {
                    foreach (var near in tile.neighboursAll) Add(Source(near, part));
                }
                else
                {
                    foreach (var offset in Ring(1))
                    {
                        int x = index % grid.Width + offset.x;
                        int y = index / grid.Width + offset.y;
                        if (grid.Contains(x, y)) Add(LocalSource(grid, grid.GetIndex(x, y), part));
                    }
                }
            }
            combined += Blend(center, peak, sum, size);
            count++;
        }
        return count == 0 ? 0 : combined / count;
    }

    private static float LocalSource(SubWorldGrid grid, int index, SiteAspect part)
    {
        var type = grid.GetTerrainType(index);
        return Strength(part, type, grid.GetMainType(index)?.id, type?.biome_asset, false, false, false);
    }

    private static float Source(WorldTile tile, SiteAspect part)
    {
        if (tile?.Type == null) return 0;
        return Strength(part, tile.Type, tile.main_type.id,
            part is SiteAspect.Vegetation or SiteAspect.Cold ? tile.getBiome() : null,
            part == SiteAspect.Vegetation && tile.building?.asset?.flora == true && tile.building.isUsable(),
            part == SiteAspect.Heat && tile.isOnFire(), part == SiteAspect.Cold && tile.isFrozen());
    }

    /// <summary>地表特征仅取实际存在的来源。本地没有登记的火势与植物不作推测。</summary>
    private static float Strength(SiteAspect part, TileTypeBase type, string terrain, BiomeAsset biome,
        bool plant, bool burning, bool frozen)
    {
        if (type == null) return 0;
        return part switch
        {
            SiteAspect.Water => TileTools.IsWaterTerrain(terrain) ? 1 : 0,
            SiteAspect.Vegetation => plant ? 1 : biome?.grow_vegetation_auto == true ? .46f : 0,
            SiteAspect.Rock => type.summit ? 1 : type.mountains ? .85f :
                type.edge_mountains || type.edge_hills || type.rocks ? .65f : 0,
            SiteAspect.Heat => type.lava ? 1 : burning ? .8f : 0,
            SiteAspect.Cold => type.summit && frozen ? 1 :
                frozen || biome?.id == "biome_permafrost" ? .8f :
                type.id.StartsWith("snow_", StringComparison.Ordinal) ? .65f : 0,
            _ => 0
        };
    }
}
