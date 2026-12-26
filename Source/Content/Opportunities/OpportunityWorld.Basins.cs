using System;
using System.Collections.Generic;
using Cultiway.Core;
using Cultiway.Core.Performance;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    /// <summary>仅在蓄势足够时提取。线程只看到独立的地貌、余势和账户数值。</summary>
    internal struct SkyRegion
    {
        public int Tile, Cell, Element;
        public double Water, Rock, Wood, Heat, Taint, Spirit, Wild, Rift, Study, Society, Land, Stock, Exhaustion;
        public double Merit;
        public long Seed;
        public bool Ready;

        internal double Potential()
        {
            if (!Ready) return -1;
            var chance = new FortuneSample(Seed, 0, Tile, Cell, 193, Land * 2 - 1);
            return chance.Range(0, 1, 1, 1, out _) + Land * .45 +
                .32 * Math.Min(2, Rift + Taint + Study + Wild + Society + Spirit) - .6 * Exhaustion;
        }
    }

    private static double Level(double value) => Math.Max(0, Math.Min(1, value));

    /// <summary>中心周围的四十九个地形样本，不穿透边界，不以当前摄像机为输入。</summary>
    internal SkyRegion InspectSky(WorldTile tile, FortuneWorld world)
    {
        var land = world.Land(tile);
        var b = new SkyRegion { Tile = tile.tile_id, Cell = Cell(tile), Element = land?.Element ?? -1,
            Land = land?.Full ?? 0, Stock = land?.Stock.Value ?? 0,
            Seed = FortuneSample.Mix(World.world.map_stats.life_dna, world.Month, tile.tile_id) };
        b.Ready = b.Stock >= 1 && tile.Type.ground && !tile.Type.block && !tile.Type.damage_units;
        int total = 0;
        for (int y = -12; y <= 12; y += 4)
            for (int x = -12; x <= 12; x += 4)
            {
                var t = World.world.GetTile(tile.x + x, tile.y + y);
                if (t == null) continue;
                total++;
                var surface = t.Type;
                if (surface.liquid && !surface.lava) b.Water++;
                if (surface.mountains || surface.rocks || surface.edge_mountains) b.Rock++;
                if (surface.lava || t.isOnFire()) b.Heat++;
                if (t.building?.asset.flora == true) b.Wood++;
                if (t.zone?.city is { } city && world.Cities.TryGetValue(city.id, out var local))
                {
                    double social = local.Full;
                    if (city.kingdom != null && world.Nations.TryGetValue(city.kingdom.id, out var realm))
                        social = .75 * social + .25 * realm.Full;
                    b.Society = Math.Max(b.Society, social);
                }
            }
        b.Water /= total;
        b.Rock /= total;
        b.Wood /= total;
        b.Heat /= total;
        double clean = WorldWakanService.GetClean(tile), dirty = WorldWakanService.GetDirty(tile);
        b.Taint = dirty / (1 + clean + dirty);
        b.Spirit = clean / (8 + clean);
        if (WorldboxGame.I.SpiritVeins.GetSectionAtTile(tile.tile_id) is { } vein)
        {
            b.Spirit = Level(b.Spirit + .5 * vein.Purity * vein.CurrentAmount / Math.Max(1, vein.Capacity));
            b.Taint = Level(b.Taint + .5 * (1 - vein.Purity));
        }
        if (Regions.TryGetValue(b.Cell, out var tide))
        {
            b.Wild = Level(tide.Wild / 20);
            b.Study = Level(tide.Cultivation / 12);
            b.Taint = Level(b.Taint + tide.Loss / 30);
            b.Spirit = Level(b.Spirit + tide.Bloom / 40);
            b.Exhaustion = Level(tide.Exhaustion);
            b.Heat = Level(b.Heat + tide.Dry / 40);
            b.Rift = Level(tide.Scar / 30);
        }
        return b;
    }

    /// <summary>普通地形始终有机会。每类来源在固定槽内按月抽样，避免候选数量随地区增长。</summary>
    internal SkyRegion[] Prospects(FortuneWorld world, bool parallel)
    {
        var proposals = new List<WorldTile>(48);
        long seed = World.world.map_stats.life_dna;
        for (int i = 0; i < 30; i++)
            proposals.Add(World.world.tiles_list[(int)(FortuneSample.Mix(seed, world.Month, 52 + i) % (uint)(MapBox.width * MapBox.height))]);
        void Offer(WorldTile t, int start, int limit, int ordinal)
        {
            if (t == null) return;
            if (proposals.Count - start < limit) proposals.Add(t);
            else
            {
                int slot = (int)(FortuneSample.Mix(seed, world.Month, ordinal + start) % ordinal);
                if (slot < limit) proposals[start + slot] = t;
            }
        }
        int begin = proposals.Count, n = 0;
        foreach (var entry in Regions.Values)
            if (entry.Peak > 1 || entry.Scar > 0) Offer(World.world.tiles_list[entry.Tile], begin, 5, ++n);
        begin = proposals.Count; n = 0;
        foreach (var vein in WorldboxGame.I.SpiritVeins.Sections)
            Offer(World.world.tiles_list[vein.CenterTileId], begin, 4, ++n);
        begin = proposals.Count; n = 0;
        var pressure = new Dictionary<int, double>();
        foreach (var room in ModClass.I.SubWorldManager.Worlds)
        {
            var t = World.world.GetTile(room.Anchor.X, room.Anchor.Y);
            if (t == null) continue;
            Offer(t, begin, 5, ++n);
            pressure.TryGetValue(Cell(t), out var old);
            pressure[Cell(t)] = Math.Max(old, Lifetimes.TryGetValue(room.InstanceId, out var life)
                ? Level(.16 + .3 * life.Stage + .5 * (1 - life.Health)) : .16);
        }
        begin = proposals.Count; n = 0;
        var schools = new Dictionary<int, double>();
        foreach (var sect in WorldboxGame.I.Sects.list)
            if (sect.GetResidenceTile() is { } home && world.Sects.TryGetValue(sect.getID(), out var pool))
            {
                Offer(home, begin, 4, ++n);
                schools.TryGetValue(Cell(home), out var old);
                schools[Cell(home)] = Math.Max(old, pool.Full);
            }
        var basins = new SkyRegion[proposals.Count];
        for (int i = 0; i < basins.Length; i++)
        {
            var b = InspectSky(proposals[i], world);
            if (pressure.TryGetValue(b.Cell, out var stress)) b.Rift = Math.Max(b.Rift, stress);
            if (schools.TryGetValue(b.Cell, out var school)) b.Study = Math.Max(b.Study, school);
            basins[i] = b;
        }
        void Rank(int i) => basins[i].Merit = basins[i].Potential();
        var workers = SimulationWorkerPool.Instance;
        if (parallel && !workers.Busy) workers.RunIndexed(0, basins.Length, Rank);
        else for (int i = 0; i < basins.Length; i++) Rank(i);
        return basins;
    }
}
