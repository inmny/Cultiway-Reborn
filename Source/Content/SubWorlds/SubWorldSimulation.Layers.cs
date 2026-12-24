using System;
using System.Linq;
using Cultiway.Content.SpiritVeins;
using Cultiway.Core.ActorAI;
using Cultiway.Core.SubWorlds;
using Cultiway.Core.SubWorlds.Generation;
using Cultiway.Core.SubWorlds.Model;
using Cultiway.Core.SubWorlds.Runtime;

namespace Cultiway.Content.SubWorlds;

internal sealed partial class SubWorldSimulation
{
    /// <summary>沿可通行地形选择远离入口的空地。两个不同的门可以通向同一处深层。</summary>
    internal static void PrepareConnections(SubWorldRuntime space)
    {
        if (space.Layer == null) return;
        var layer = space.Layer;
        var plan = layer.Layout.Composition;
        int depth = plan.Depth;
        if (depth >= 3 || depth > 0 && !layer.Layout.Loop && plan.Nodes.Length - 1 <= depth) return;
        int entry = space.SpawnPoints.GetRequired(SubWorldSpawnPointNames.Entry);
        var tiles = space.ReachableGround(entry);
        int width = space.Grid.Width;
        int seed = RegionLayout.Fork(space.Seed, 386);
        int number = layer.Layout.Loop || depth == 0 ? 2 : 1;
        for (int i = 0; i < number; i++)
        {
            int best = -1;
            float high = 0;
            foreach (int tile in tiles)
            {
                if (space.Buildings.TryGetAtTile(tile, out _) || space.IsProtectedLocalTile(tile)) continue;
                float dx = tile % width - width * .5f, dy = tile / width - width * .5f;
                float score = (i == 0 ? dx : -dx) - Math.Abs(dy) * .66f - Math.Abs(Math.Abs(dx) - width * .28f) * 2;
                if (score <= high) continue;
                high = score;
                best = tile;
            }
            if (best < 0) continue;
            layer.Doors.Add(new SubWorldPassage { Tile = best, Seed = seed });
        }
    }

    /// <summary>只在有人观察或实际抵达时展开，按结构种子还原内景。</summary>
    internal static bool Unfold(SubWorldManager manager, SubWorldRuntime source, SubWorldPassage door)
    {
        if (door.Sealed || source.Layer?.Doors.Contains(door) != true) return false;
        if (door.Destination > 0) return true;
        if (source.Layer.Neighbour > 0 && source.Layer.Neighbour < source.InstanceId)
        {
            var primary = manager.Worlds.FirstOrDefault(w => w.InstanceId == source.Layer.Neighbour);
            var first = primary?.Layer?.Doors.FirstOrDefault(d => !d.Sealed);
            if (first != null) return Unfold(manager, primary, first) && door.Destination != 0;
        }
        var parent = source.Layer.Layout;
        var climate = parent.Composition;
        int depth = climate.Depth + 1;
        if (source.Evacuating || !OpportunityWorld.Current.CanExpand(manager, parent.Size) || depth > 3 || manager.Worlds.Count(w => w.Layer?.Parent > 0) >= 36) return false;
        int seed = door.Seed;
        var origin = parent.Parts[seed % parent.Parts.Length];
        var weights = WonderField.Profiles.Select(p => 1f + parent.Parts.Count(b => b.Surface == (int)p.Benefit)).ToArray();
        var layout = RegionLayout.Plan(seed, origin.Surface, weights, parent.Heading + .7f,
            seed % 3, Math.Max(64, parent.Size - 16), true);
        layout.Composition = RegionComposition.Plan(layout, seed, RegionLayout.Fork(seed, 43) % 3,
            climate.Moisture, climate.Purity, climate.Exposure * .5f, depth);
        WonderField.PopulateShapes(layout);
        long id = manager.Create(WonderField.Profiles[origin.Surface].Interior().id, source.Anchor, seed,
            new SubWorldCreationParameters(layout.Size, layout.Size) { Layout = layout }, SubWorldPurpose.Ruins, automatic: true);
        var target = manager.Get(id);
        target.Layer.Parent = source.InstanceId;
        target.Layer.Months = source.Layer.DormantMonths;
        target.Layer.Forage = new float[layout.Parts.Length];
        for (int i = 0; i < target.Layer.Forage.Length; i++)
            target.Layer.Forage[i] = source.Layer.DormantReserve / layout.Parts.Length;
        source.Layer.DormantReserve = 0;
        int entry = target.SpawnPoints.GetRequired(SubWorldSpawnPointNames.Entry);
        // 上下行端点按世界和局部格成对安装。邻近两处裂隙只付一次建图成本。
        var landings = target.ReachableGround(entry, 7);
        landings.RemoveAll(t => t != entry && (target.Buildings.TryGetAtTile(t, out _) ||
            target.Layer.Doors.Any(other => other.Tile == t)));
        int offset = 0;
        void Join(SubWorldRuntime exterior, int branch)
        {
            foreach (var link in exterior.Layer.Doors.Where(d => d.Seed == branch && d.Destination == 0))
            {
                if (landings.Count == 0) break;
                int landing = offset++ == 0 ? entry : landings[landings.Count - 1];
                landings.Remove(landing);
                link.Destination = id;
                link.Arrival = landing;
                target.Layer.Doors.Add(new SubWorldPassage
                {
                    Tile = landing,
                    Destination = exterior.InstanceId,
                    Arrival = link.Tile,
                    Seed = branch,
                    Ascending = true
                });
            }
        }
        Join(source, seed);
        var peer = manager.Worlds.FirstOrDefault(w => w.InstanceId == source.Layer.Neighbour &&
            w.Layer?.Neighbour == source.InstanceId);
        if (peer != null) Join(peer, RegionLayout.Fork(peer.Seed, 386));
        return true;
    }

    /// <summary>有裂隙的地域按距离就近结对。主图保存已确定的两端，展开顺序不影响选定的地貌。</summary>
    internal static void ConnectRifts(SubWorldManager manager, System.Func<SubWorldRuntime, bool> include = null, Action<SubWorldRuntime> paired = null)
    {
        var available = manager.Worlds.Where(s => (include == null || include(s)) && s.Layer is { Parent: 0, Neighbour: 0 } &&
            s.Layer.Doors.Count != 0 && s.Layer.Doors.All(d => d.Destination == 0) &&
            s.Layer.Layout.Composition.Nodes.Any(n => n.Kind == RegionSource.Passage)).OrderBy(w => w.InstanceId).ToList();
        while (available.Count >= 2)
        {
            var source = available[0];
            available.RemoveAt(0);
            var target = available.OrderBy(w => Math.Abs(w.Anchor.X - source.Anchor.X) +
                Math.Abs(w.Anchor.Y - source.Anchor.Y)).First();
            source.Layer.Neighbour = target.InstanceId;
            target.Layer.Neighbour = source.InstanceId;
            paired?.Invoke(source);
            paired?.Invoke(target);
            available.Remove(target);
        }
    }

    /// <summary>产地稀缺时继续沿门寻找，已有采集结果的访客沿原撤离任务归还。</summary>
    private static bool Explore(SubWorldManager manager, SubWorldRuntime space, Actor actor, long local)
    {
        var layer = space.Layer;
        if (layer == null || !space.TryGetActor(local, out var entity)) return false;
        int tile = entity.GetComponent<SubWorldMovement>().CurrentTileIndex;
        var exit = layer.Doors.FirstOrDefault(d => d.Tile == tile && !d.Sealed &&
            !d.Ascending && (d.Destination != layer.Parent || d.Destination == 0));
        if (exit == null || !Unfold(manager, space, exit) || !manager.Cross(actor.id, exit)) return false;
        var target = manager.Get(exit.Destination);
        if (!manager.TryGetVisitor(actor.id, out _, out long id)) return true;
        if (!GatherOrTravel(target, id)) target.TryWithdraw(id);
        return true;
    }

    /// <summary>优先认领最短的可采工位，采空时选择可行的下行通道。</summary>
    private static bool GatherOrTravel(SubWorldRuntime space, long actor)
    {
        foreach (var pair in space.Resources.OrderBy(p => p.Value.EntrySteps))
            if (!pair.Value.Depleted && space.TryGather(actor, pair.Key)) return true;
        return Descend(space, actor);
    }

    private static bool Descend(SubWorldRuntime space, long actor)
    {
        var layer = space.Layer;
        if (layer == null) return false;
        foreach (var door in layer.Doors)
            if (!door.Sealed && !door.Ascending && (door.Destination == 0 || door.Destination != layer.Parent) &&
                space.Navigation.IsTerrainPassable(door.Tile) && space.Tasks.TryStart(ActorTaskPlan.Roam, actor, door.Tile))
                return true;
        return false;
    }
}
