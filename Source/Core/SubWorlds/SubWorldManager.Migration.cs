using System;
using System.Collections.Generic;
using Cultiway.Content.SubWorlds;
using Cultiway.Core.SubWorlds.Objects;
using Cultiway.Core.SubWorlds.Runtime;
using Friflo.Engine.ECS;

namespace Cultiway.Core.SubWorlds;

internal sealed partial class SubWorldManager
{
    /// <summary>原生动物只有在需要跨界时才领主图身份。失败保留原实体，不反复创建。</summary>
    internal bool PrepareMigration(SubWorldRuntime space)
    {
        if (!space.Evacuating) return false;
        int remaining = 4;
        return PrepareBranch(space, ref remaining, new HashSet<long>());
    }

    /// <summary>同一根下共用本次显化预算。另有出口的子层将由幸存一方接管，不参与撤离。</summary>
    private bool PrepareBranch(SubWorldRuntime space, ref int remaining, HashSet<long> seen)
    {
        if (!seen.Add(space.InstanceId)) return false;
        foreach (var pair in space.Animals)
        {
            if (!space.TryGetActor(pair.Key, out var body) || body.GetComponent<SubWorldActor>().SourceActorId > 0) continue;
            if (remaining == 0 || space.Combat != null ||
                CreateResident(space, body, pair.Value.AgeMonths >= 24) == null) return false;
            remaining--;
        }
        foreach (var child in runtimes.Values)
            if (child.Layer?.Parent == space.InstanceId && Alternate(child, space.InstanceId) == null &&
                !PrepareBranch(child, ref remaining, seen)) return false;
        return true;
    }

    private static bool Native(Visitor visitor) => !visitor.Local.IsNull &&
        visitor.Runtime.Animals.ContainsKey(visitor.Local.GetComponent<SubWorldActor>().LocalId);

    /// <summary>按实际出口周围的陆地取样。大体型要求更宽的领地，不能越海凭空换岛。</summary>
    private static WorldTile HabitatLanding(Actor actor, WorldTile origin, HashSet<int> occupied)
    {
        int cost = Habitat.Cost(actor.asset);
        var best = origin;
        int score = int.MinValue;
        int extent = Math.Min(32, 10 + cost * 3);
        for (int i = 0; i < 96; i++)
        {
            uint key = FortuneSample.Mix(actor.id, origin.tile_id, i);
            int span = extent * 2 + 1;
            int dx = (int)(key % span) - extent;
            int dy = (int)((key >> 16) % span) - extent;
            var tile = World.world.GetTile(origin.x + dx, origin.y + dy);
            if (tile == null || !tile.Type.ground || tile.Type.block || tile.Type.damage_units || tile.isOnFire() ||
                tile.building != null || !tile.isSameIsland(origin) || occupied.Contains(tile.tile_id)) continue;
            int value = (tile.zone?.city == null ? 120 : 0) - Math.Abs(Math.Max(Math.Abs(dx), Math.Abs(dy)) - extent / 2);
            if (tile.Type.biome_asset?.pot_units_spawn?.Contains(actor.asset.id) == true) value += 24;
            // 优先在无居民的连片生境落脚，兼顾最近已安置的同批成员。无处可去时仍保留合法退路。
            foreach (var zone in tile.zone.neighbours_all)
                if (zone?.city != null) value -= 6;
            foreach (var near in tile.neighboursAll)
                if (occupied.Contains(near.tile_id)) value -= 10;
            if (value <= score) continue;
            best = tile;
            score = value;
        }
        occupied.Add(best.tile_id);
        return best;
    }
}
