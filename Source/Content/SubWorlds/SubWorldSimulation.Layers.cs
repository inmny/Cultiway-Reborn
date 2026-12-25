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
        if (door.Sealed || source.Connections?.Doors.Contains(door) != true) return false;
        if (door.Destination > 0) return true;
        if (source.Layer == null) return false;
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

    /// <summary>空间核心提高亲和，已有门与空间的归属都不占用尚未展开的分支。</summary>
    private static int Affinity(SubWorldRuntime room) =>
        room.Layer?.Layout.Composition.Nodes.Count(n => n.Kind == RegionSource.Passage) ?? 0;

    /// <summary>仅匹配同一作用带内的端点。先尝试新连接，其次延长已有通路，独立门可展开深层。</summary>
    internal static void ConnectRifts(SubWorldManager manager, Func<SubWorldRuntime, bool> include,
        Action<SubWorldRuntime> paired)
    {
        var report = OpportunityWorld.Current.Evolution;
        report.Rifts++;
        var rooms = manager.Worlds.Where(w => w.Automatic && w.Purpose == SubWorldPurpose.Ruins &&
            manager.Available(w) && include(w)).OrderBy(w => w.InstanceId).ToArray();
        report.Candidates += rooms.Length;
        if (rooms.Length == 0) return;
        long month = FortuneWorld.Current.Month;
        if (rooms.Length == 1)
        {
            var single = rooms[0];
            var exit = single.Layer?.Doors.FirstOrDefault(d => !d.Sealed && d.Destination == 0 &&
                single.Navigation.IsTerrainPassable(d.Tile));
            if (exit != null && Unfold(manager, single, exit)) report.Unfolded++;
            return;
        }
        // 同一裂口只建立一条边，避免一轮把所有候选耗尽。最多对受空间容量约束的本地候选评分。
        var options = new System.Collections.Generic.List<(int A, int B, int Cost, int Duration)>();
        for (int i = 0; i < rooms.Length; i++)
        for (int j = i + 1; j < rooms.Length; j++)
        {
            var a = rooms[i];
            var b = rooms[j];
            if (a.Layer?.Parent == b.InstanceId || b.Layer?.Parent == a.InstanceId ||
                a.Anchor.X == b.Anchor.X && a.Anchor.Y == b.Anchor.Y) continue;
            int affinity = Affinity(a) + Affinity(b);
            int distance = Math.Abs(a.Anchor.X - b.Anchor.X) + Math.Abs(a.Anchor.Y - b.Anchor.Y);
            int load = (a.Connections?.Doors.Count(d => d.Horizontal) ?? 0) +
                       (b.Connections?.Doors.Count(d => d.Horizontal) ?? 0);
            options.Add((i, j, distance + load * 32 - affinity * 24, 36 + 12 * Math.Min(4, affinity)));
        }
        var sorted = options.OrderBy(p => p.Cost).ToArray();
        foreach (var candidate in sorted)
        {
            var a = rooms[candidate.A];
            var b = rooms[candidate.B];
            if (!manager.Link(a, b, month + candidate.Duration)) continue;
            report.OpenedLinks++;
            Spread(a);
            Spread(b);
            paired(a);
            paired(b);
            return;
        }
        foreach (var candidate in sorted)
        {
            var a = rooms[candidate.A];
            var b = rooms[candidate.B];
            var door = a.Connections?.Doors.Find(d => d.Horizontal && !d.Sealed && d.Destination == b.InstanceId);
            var other = b.Connections?.Doors.Find(d => d.Horizontal && !d.Sealed && d.Destination == a.InstanceId);
            if (door == null || other == null || door.Until <= month || door.Until >= month + candidate.Duration ||
                !a.Navigation.IsTerrainPassable(door.Tile) || !b.Navigation.IsTerrainPassable(other.Tile)) continue;
            door.Until = other.Until = month + candidate.Duration;
            report.RenewedLinks++;
            Spread(a);
            Spread(b);
            paired(a);
            paired(b);
            return;
        }
    }

    /// <summary>产地稀缺时继续沿门寻找，已有采集结果的访客沿原撤离任务归还。</summary>
    private static bool Explore(SubWorldManager manager, SubWorldRuntime space, Actor actor, long local)
    {
        var layer = space.Connections;
        if (layer == null || !space.TryGetActor(local, out var entity)) return false;
        int tile = entity.GetComponent<SubWorldMovement>().CurrentTileIndex;
        var exit = layer.Doors.FirstOrDefault(d => d.Tile == tile && !d.Sealed &&
            !d.Ascending && (d.Destination != space.Layer?.Parent || d.Destination == 0));
        if (exit == null) return false;
        if (exit.Horizontal)
        {
            // 抵达前订单、占用和开门期限都可能变化。取消上一段意图后重新选择，不盲目穿门。
            if (layer.Travellers.Contains(actor.id)) return false;
            var latest = Choose(manager, space, actor, true);
            if (latest.Via != exit || latest.Value <= 0)
                return ContinueVisit(manager, space, actor, local);
        }
        if (!Unfold(manager, space, exit) || !manager.Cross(actor.id, exit)) return false;
        var target = manager.Get(exit.Destination);
        if (!manager.TryGetVisitor(actor.id, out _, out long id)) return true;
        if (exit.Horizontal) target.Battle.Travellers.Add(actor.id);
        if (!ContinueVisit(manager, target, actor, id)) target.TryWithdraw(id);
        return true;
    }

    /// <summary>已知地点没有可用目标时才尝试未展开的下层，横门统一由供需评估选择。</summary>
    private static bool Descend(SubWorldRuntime space, long actor)
    {
        var layer = space.Connections;
        if (layer == null) return false;
        foreach (var door in layer.Doors)
            if (!door.Horizontal && !door.Sealed && !door.Ascending && (door.Destination == 0 || door.Destination != space.Layer?.Parent) &&
                space.Navigation.IsTerrainPassable(door.Tile) && space.Tasks.TryStart(ActorTaskPlan.Roam, actor, door.Tile))
                return true;
        return false;
    }
}
