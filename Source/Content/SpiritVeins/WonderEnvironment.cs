using System;
using Cultiway.Core.SubWorlds.Generation;
using UnityEngine;

namespace Cultiway.Content.SpiritVeins;

/// <summary>局部条件随供养变化。查询不消耗原料，付款仍由对应服务执行。</summary>
internal readonly struct WonderEnvironment
{
    /// <summary>热量用正负号区分地火与寒气，其他数值归一化。</summary>
    internal readonly float Heat, Water, Light, Wind, Growth, Mineral, Storm, Poison, Stability, Lift, Spirit;

    /// <summary>天然边界和地貌需要分开评价。相容的水源、岩层或悬浮支撑能提供部分承载。</summary>
    internal float Support(TileTypeBase tile, WonderField.Profile profile)
    {
        if (tile.lava) return Mathf.Clamp01(Heat);
        if (tile.ground && !tile.damage_units) return 1;
        if (tile.liquid)
        {
            float wet = Mathf.Max(Mathf.Max(Water, Growth), profile.Forest > 0 ? .62f : 0);
            return Mathf.Clamp01(Mathf.Max(Lift, wet * (1 - Mathf.Max(0, Heat))));
        }
        if (tile.rocks || tile.mountains) return Mathf.Max(Mineral, Lift);
        return 0;
    }

    /// <summary>按分区查询环境，供内外景、植株和工艺共用。</summary>
    internal WonderEnvironment(RegionComposition plan, int region, float dirty = 0)
    {
        var feature = plan.Features[region];
        var node = plan.Nodes[feature.Source];
        float alive = feature.Life * node.Integrity;
        float Supply(RegionSource kind) => node.Kind == kind ? alive : 0;
        Water = Mathf.Clamp01(plan.Moisture + Supply(RegionSource.Spring) +
            (plan.Space == RegionSpace.Submerged ? .8f : .12f));
        Wind = Mathf.Clamp01(plan.Exposure + Supply(RegionSource.Wind));
        Light = plan.Space is RegionSpace.Cavern or RegionSpace.Living ? .26f : plan.Space == RegionSpace.Submerged ? .45f : .94f;
        Heat = Supply(RegionSource.Furnace) - Supply(RegionSource.Frost);
        Storm = Supply(RegionSource.Storm);
        Lift = Mathf.Clamp01(Wind + (plan.Space == RegionSpace.Floating ? .55f * alive : 0));
        Poison = Mathf.Clamp01(dirty * .05f + Supply(RegionSource.Blight));
        Stability = Mathf.Clamp01(.75f + .25f * alive - .6f * Supply(RegionSource.Passage));
        Spirit = Mathf.Clamp01(alive * (.35f + .65f * plan.Purity) + .3f * Supply(RegionSource.Relic));
        Growth = Mathf.Clamp01(Supply(RegionSource.Heart) + Water * Light * .6f + Spirit * .22f) * (1 - .75f * Poison);
        Mineral = Mathf.Clamp01(Supply(RegionSource.Crystal) + .45f * Mathf.Abs(Heat) + .4f * Storm);
    }

    /// <summary>由实际用途读取场强。</summary>
    internal float Value(SiteBenefit use) => use switch
    {
        SiteBenefit.Heat => Mathf.Max(0, Heat),
        SiteBenefit.Growth => Growth,
        _ => Mathf.Max(Lift, Spirit)
    };
}

internal sealed partial class WonderField
{
    /// <summary>外部查询和内景找到同一个分区，外围按最近部件归属。</summary>
    internal static int Nearest(RegionLayout plan, float x, float y)
    {
        int index = 0;
        float best = float.MaxValue;
        for (int i = 0; i < plan.Parts.Length; i++)
        {
            var part = plan.Parts[i];
            float dx = part.X - x, dy = part.Y - y;
            float distance = (dx * dx + dy * dy) / (part.Radius * part.Radius);
            if (distance >= best) continue;
            best = distance;
            index = i;
        }
        return index;
    }

    /// <summary>地面着火、失去支撑后损坏所属节点。重新获得维持费且周围安全才会缓慢修复。</summary>
    private static bool Sustain(RegionLayout layout, WorldTile center, float funded, float dirty)
    {
        var plan = layout.Composition;
        bool changed = false;
        foreach (var node in plan.Nodes)
        {
            if (node.Removed) continue;
            var part = layout.Parts[node.Part];
            var cell = World.world.GetTile(center.x + Mathf.RoundToInt(part.X * layout.Radius),
                center.y + Mathf.RoundToInt(part.Y * layout.Radius));
            bool damaged = cell == null || cell.isOnFire() || cell.Type.lava;
            node.Integrity = Mathf.Clamp01(node.Integrity + (damaged ? -.18f : .026f * funded));
        }
        foreach (var feature in plan.Features)
        {
            var source = plan.Nodes[feature.Source];
            float desired = source.Integrity * funded / (1 + dirty * .05f);
            feature.Life = Mathf.MoveTowards(feature.Life, desired, desired < feature.Life ? .065f : .035f);
            int stage = feature.Life < .24f ? 2 : feature.Life < .6f ? 1 : 0;
            changed |= feature.Stage != stage;
            feature.Stage = stage;
        }
        return changed;
    }
}
