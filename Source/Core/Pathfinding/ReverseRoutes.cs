using System;
using System.Collections.Generic;
using System.Threading;

namespace Cultiway.Core.Pathfinding;

/// <summary>紧凑街网和连续地格都按局部编号扩散。边权是正整数，未访问节点的下一跳为零。</summary>
internal static class ReverseRoutes
{
    internal interface IEdges
    {
        int Count { get; }
        int Directions { get; }
        int MaxCost { get; }
        int Incoming(int node, int direction, out int cost);
    }

    /// <summary>多源反向最短路。环桶数量只取决于最大边权。</summary>
    internal static int[] Build<T>(T graph, IReadOnlyList<int> seeds, CancellationToken token, out int expanded)
        where T : struct, IEdges
    {
        expanded = 0;
        if (seeds.Count == 0) return null;
        var next = new int[graph.Count];
        var distance = new int[graph.Count];
        var buckets = new Queue<int>[graph.MaxCost + 1];
        for (int i = 0; i < buckets.Length; i++) buckets[i] = new Queue<int>();
        for (int i = 0; i < seeds.Count; i++)
        {
            int seed = seeds[i];
            if (next[seed] != 0) continue;
            next[seed] = seed + 1;
            buckets[0].Enqueue(seed);
        }
        int pending = buckets[0].Count;
        for (int value = 0; pending > 0; value++)
        {
            var bucket = buckets[value % buckets.Length];
            while (bucket.Count > 0)
            {
                int at = bucket.Dequeue();
                pending--;
                if (distance[at] != value) continue;
                if ((expanded++ & 127) == 0) token.ThrowIfCancellationRequested();
                for (int side = 0; side < graph.Directions; side++)
                {
                    int from = graph.Incoming(at, side, out int cost);
                    if (from < 0) continue;
                    int candidate = value + cost;
                    if (next[from] != 0 && distance[from] <= candidate) continue;
                    distance[from] = candidate;
                    next[from] = at + 1;
                    buckets[candidate % buckets.Length].Enqueue(from);
                    pending++;
                }
            }
        }
        return next;
    }

    /// <summary>街区沿原有四邻接表和门口顺序，保留已有门流量与行程。</summary>
    internal readonly struct Streets(int[] edges) : IEdges
    {
        public int Count => edges.Length / 4;
        public int Directions => 4;
        public int MaxCost => 1;
        public int Incoming(int node, int direction, out int cost)
        {
            cost = 1;
            return edges[node * 4 + direction] - 1;
        }
    }
}

/// <summary>每个世界单独保有少量热点终点。建表的线程之外，其余线程可继续独立求解。</summary>
internal sealed class SharedApproach
{
    private const int Radius = 96;
    private const int Capacity = 8;
    private const int Threshold = 8;
    private readonly Entry[] entries = new Entry[Capacity];
    private int cursor;

    private sealed class Entry(int goal, long revision, bool boat)
    {
        internal readonly int Goal = goal;
        internal readonly long Revision = revision;
        internal readonly bool Boat = boat;
        internal int Requests;
        internal int[] Next;
    }

    /// <summary>所有共享步都须无危险且无需个体作出体力取舍。能力特殊者继续独立计算。</summary>
    internal bool TryRead(PathRequest request, CancellationToken token, out int[] path, out int expanded)
    {
        path = null;
        expanded = 0;
        var grid = request.NavigationGrid;
        int goal = request.TargetTileId;
        if (request.ActorIsFlying || request.WalkOnBlocks || request.ActorIgnoresBlocks ||
            request.ActorIsWaterCreature && !request.ActorIsBoat || request.PathOnWater && !request.ActorIsBoat ||
            request.ActorIsFireImmune || request.WalkOnLava || request.BlockedEdges != null ||
            grid.OctileDistance(request.StartTileId, goal) > Radius) return false;
        var window = new Window(grid, goal, request.ActorIsBoat);
        int start = window.Local(request.StartTileId);
        if (!window.Open(start) || !window.Open(window.Local(goal))) return false;
        Entry entry = null;
        long revision = grid.Revision;
        lock (entries)
        {
            foreach (var item in entries)
            {
                if (item == null || item.Goal != goal || item.Boat != request.ActorIsBoat || item.Revision != revision) continue;
                entry = item;
                break;
            }
            if (entry == null)
            {
                entry = new Entry(goal, revision, request.ActorIsBoat);
                entries[cursor] = entry;
                cursor = (cursor + 1) % Capacity;
            }
        }
        var next = Volatile.Read(ref entry.Next);
        if (next == null)
        {
            if (Interlocked.Increment(ref entry.Requests) != Threshold) return false;
            try
            {
                window.Prepare();
                next = ReverseRoutes.Build(window, new[] {window.Local(goal)}, token, out expanded);
                if (grid.Revision != revision) return false;
                Volatile.Write(ref entry.Next, next);
            }
            catch (OperationCanceledException)
            {
                Interlocked.Exchange(ref entry.Requests, 0);
                throw;
            }
        }
        int count = 0;
        int end = window.Local(goal);
        for (int at = start; at != end; at = next[at] - 1)
            if (next[at] == 0 || ++count > Radius * 2) return false;
        path = new int[count];
        for (int i = 0, at = start; i < count; i++)
        {
            at = next[at] - 1;
            path[i] = window.Global(at);
        }
        return grid.Revision == revision;
    }

    /// <summary>在终点周围取有限窗口，窗口外和非均匀地面回到个体搜索。</summary>
    private struct Window : ReverseRoutes.IEdges
    {
        private readonly PathNavigationGrid grid;
        private readonly bool boat;
        private bool[] allowed;
        private readonly int x0, y0, width, height;
        internal Window(PathNavigationGrid grid, int goal, bool boat)
        {
            this.grid = grid;
            this.boat = boat;
            int x = grid.XOf(goal), y = grid.YOf(goal);
            x0 = Math.Max(0, x - Radius);
            y0 = Math.Max(0, y - Radius);
            width = Math.Min(grid.Width, x + Radius + 1) - x0;
            height = Math.Min(grid.Height, y + Radius + 1) - y0;
        }
        public int Count => width * height;
        public int Directions => 8;
        public int MaxCost => 14;
        internal int Global(int node) => (y0 + node / width) * grid.Width + x0 + node % width;
        internal int Local(int tile) => (grid.YOf(tile) - y0) * width + grid.XOf(tile) - x0;
        internal void Prepare()
        {
            var cells = new bool[Count];
            for (int i = 0; i < cells.Length; i++) cells[i] = Open(i);
            allowed = cells;
        }
        internal bool Open(int node)
        {
            if (allowed != null) return allowed[node];
            if (!grid.TryGetTile(Global(node), out var tile) || !tile.HasType || tile.Block || tile.IsOnFire ||
                tile.Lava || tile.DamageUnits || (tile.Flags & PathTileFlags.AirOnly) != 0) return false;
            return boat ? (tile.Flags & PathTileFlags.Navigable) != 0 : !tile.Liquid && !tile.Ocean && tile.WalkMultiplier >= .99f;
        }
        public int Incoming(int node, int direction, out int cost)
        {
            int offset = direction >= 4 ? direction + 1 : direction;
            int dx = offset % 3 - 1, dy = offset / 3 - 1;
            int x = node % width + dx, y = node / width + dy;
            bool diagonal = dx != 0 && dy != 0;
            cost = diagonal ? 14 : 10;
            if ((uint)x >= (uint)width || (uint)y >= (uint)height) return -1;
            int from = y * width + x;
            if (!Open(from) || diagonal && (!Open(node + dx) || !Open(from - dx))) return -1;
            return from;
        }
    }
}
