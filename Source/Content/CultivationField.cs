using Cultiway.Content.Components;
using Cultiway.Core;
using Cultiway.Core.Testing;
using UnityEngine;

namespace Cultiway.Content;

/// <summary>吐纳与选址共用的有限采样。按境界预制同心层，先取脚下，再取近处。</summary>
internal static partial class CultivationField
{
    private static readonly int[] Radii = { 1, 2, 4, 7, 12, 20 };
    private static readonly Vector2Int[][] Rings = BuildRings();

    internal static int Radius(ActorExtend actor)
    {
        int level = actor.GetCultisys<Xian>().CurrLevel;
        if (level >= Radii.Length - 1) return Radii[Radii.Length - 1];
        float progress = Cultisyses.Xian.GetLevelForSort(actor, level) - level;
        return Mathf.RoundToInt(Mathf.Lerp(Radii[level], Radii[level + 1], progress));
    }

    internal static Vector2Int[] Ring(int radius) => Rings[radius];

    /// <summary>每层取不同的最大轴距，每格只参与一次询量和付款。</summary>
    private static Vector2Int[][] BuildRings()
    {
        var rings = new Vector2Int[Radii[Radii.Length - 1] + 1][];
        for (int r = 1; r < rings.Length; r++)
        {
            int k = r % 2 == 0 ? r / 2 : 0;
            rings[r] = k == 0
                ? [new(r, 0), new(r, r), new(0, r), new(-r, r), new(-r, 0), new(-r, -r), new(0, -r), new(r, -r)]
                : [new(r, k), new(k, r), new(-k, r), new(-r, k), new(-r, -k), new(-k, -r), new(k, -r), new(r, -k)];
        }
        return rings;
    }

    /// <summary>距离越远，可取的比例越小。预估只读余额，付款时逐格复查并以实际扣除为准。</summary>
    internal static float Sample(int x, int y, int radius, bool dirty, float? amount = null)
    {
        int center = WorldWakanService.GetTileId(x, y);
        if (center < 0) return 0;
        float limit = amount ?? float.MaxValue;
        // 调查读取当前发布的同一张前台场，避免内圈重复查找源与计算余额。
        var values = WorldWakanService.CurrentField(dirty);
        float local = amount.HasValue ? Take(center, dirty, 1, limit) : values[center];
        if (radius <= 0 || local >= limit) return local;
        float total = local;
        int start = (center + (int)Core.Performance.SimulationTime.DiagnosticTime) & 7;
        int last = Mathf.Min(radius, Rings.Length - 1);
        for (int r = 1; r <= last && total < limit; r++)
        {
            float weight = 1f / (1 + r);
            for (int i = 0; i < 8 && total < limit; i++)
            {
                Vector2Int offset = Rings[r][(start + i) & 7];
                int tile = WorldWakanService.GetTileId(x + offset.x, y + offset.y);
                if (tile >= 0)
                    total += amount.HasValue ? Take(tile, dirty, weight, limit - total) : values[tile] * weight;
            }
        }
        if (amount.HasValue && total > local)
            ExperimentSession.Current?.Add(dirty ? "meditation.neighborDirty" : "meditation.neighborClean", total - local);
        return total;
    }

    private static float Take(int tile, bool dirty, float weight, float limit)
    {
        float available = (dirty ? WorldWakanService.GetDirty(tile) : WorldWakanService.GetClean(tile)) * weight;
        if (available <= 0) return available;
        float take = Mathf.Min(available, limit);
        return dirty ? Combat.SkillV4.SpiritFlow.Cleanse(tile, take) : Combat.SkillV4.SpiritFlow.Take(tile, take, surplus: false);
    }
}
