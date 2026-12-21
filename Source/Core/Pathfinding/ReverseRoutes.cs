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

    /// <summary>同一目标的几何下界和少量已按个人条件算完的路线，随网格版本一同淘汰。</summary>
    internal sealed class Entry(int goal, long revision, bool boat, int startTile)
    {
        /// <summary>终点和通行图共同标识一组请求。</summary>
        internal readonly int Goal = goal;
        internal readonly long Revision = revision;
        internal readonly bool Boat = boat;
        /// <summary>同一个起点反复出发时直接复用完整解。</summary>
        internal readonly int FirstStart = startTile;
        /// <summary>仅在登记终点的锁内递增，到达门槛后封顶。</summary>
        private int requests;
        /// <summary>同一时刻只允许一个线程建表。</summary>
        internal int Building;
        internal int[] Next;

        /// <summary>每个起点只查一个槽位。碰撞只会多算一次，发布后不再改动格号数组。</summary>
        private Solution[] solutions;

        /// <summary>只留影响选路的数值和最终格号，不持有人物、任务和流。</summary>
        private sealed class Solution(int start, PathTraversalProfile profile, GroundTravel ground, int[] tiles)
        {
            internal readonly int Start = start;
            internal readonly PathTraversalProfile Profile = profile;
            internal readonly int[] Tiles = tiles;
            internal readonly GroundTravel Ground = ground;
        }

        /// <summary>同一格的普通过河、疲惫和善泳者可以同时保留结果。</summary>
        private int Slot(PathRequest request)
        {
            int hash = request.StartTileId;
            hash ^= hash >> 6;
            hash = hash * 397 ^ (int)request.ActorCurrentStamina;
            if (request.ActorHasFastSwimming) hash ^= 31;
            return (hash & int.MaxValue) % solutions.Length;
        }

        /// <summary>达到门槛前一轮就可保存完整解。计数和分配都由终点登记锁保护。</summary>
        internal bool Register(out Entry pending)
        {
            if (requests < Threshold)
            {
                requests++;
                if (requests == Threshold - 1) solutions = new Solution[64];
            }
            pending = solutions != null ? this : null;
            return requests == Threshold;
        }

        /// <summary>槽位相同还须精确匹配能力与资源。</summary>
        internal int[] Read(PathRequest request)
        {
            var solution = Volatile.Read(ref solutions[Slot(request)]);
            if (solution == null || solution.Start != request.StartTileId ||
                !solution.Profile.SameCosts(request.Profile) || !solution.Ground.Matches(request.Ground)) return null;
            return solution.Tiles;
        }

        /// <summary>只保留本版网格上算到终点的短路线。</summary>
        internal void Store(PathRequest request, PathStep[] steps)
        {
            if (steps.Length > Radius * 2 || steps[steps.Length - 1].TileId != Goal ||
                request.NavigationGrid.Revision != Revision) return;
            var tiles = new int[steps.Length];
            for (int i = 0; i < steps.Length; i++) tiles[i] = steps[i].TileId;
            Volatile.Write(ref solutions[Slot(request)], new Solution(request.StartTileId, request.Profile, request.Ground, tiles));
        }
    }

    /// <summary>先找已验证的完整解，再查几何捷径。涉及个体取舍时由正向搜索填写完整解。</summary>
    internal bool TryRead(PathRequest request, CancellationToken token, out int[] path, out int expanded,
        out Entry pending, out bool priced)
    {
        pending = null;
        priced = false;
        path = null;
        expanded = 0;
        var grid = request.NavigationGrid;
        int goal = request.TargetTileId;
        if (request.ActorIsFlying || request.WalkOnBlocks || request.ActorIgnoresBlocks ||
            request.ActorIsWaterCreature && !request.ActorIsBoat || request.PathOnWater && !request.ActorIsBoat ||
            request.ActorIsFireImmune || request.WalkOnLava || request.BlockedEdges != null ||
            grid.OctileDistance(request.StartTileId, goal) > Radius) return false;
        var window = new Window(grid, goal, request.Access);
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
                entry = new Entry(goal, revision, request.ActorIsBoat, request.StartTileId);
                entries[cursor] = entry;
                cursor = (cursor + 1) % Capacity;
            }
            if (!entry.Register(out pending)) return false;
        }
        path = entry.Read(request);
        if (path != null)
        {
            priced = true;
            return grid.Revision == revision;
        }
        // 善泳者的水路可能快于平地。单一起点重复请求也无需构建整张表。
        if (request.ActorHasFastSwimming) return false;
        var next = Volatile.Read(ref entry.Next);
        if (next == null)
        {
            if (entry.FirstStart == request.StartTileId || Interlocked.CompareExchange(ref entry.Building, 1, 0) != 0)
                return false;
            try
            {
                if (Volatile.Read(ref entry.Next) != null) return false;
                window.Prepare();
                next = ReverseRoutes.Build(window, new[] {window.Local(goal)}, token, out expanded);
                if (grid.Revision != revision) return false;
                Volatile.Write(ref entry.Next, next);
            }
            finally
            {
                Volatile.Write(ref entry.Building, 0);
            }
        }

        // 窗口外的路径至少要先走到最近的开放边界外，再折返终点。
        int count = 0;
        int end = window.Local(goal);
        float distance = 0;
        for (int at = start; at != end; at = next[at] - 1)
        {
            if (next[at] == 0 || ++count > Radius * 2) return false;
            distance += window.StepDistance(at, next[at] - 1);
        }
        if (distance >= window.OutsideBound(start)) return false;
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
        private readonly PathAccess access;
        /// <summary>可通过的危险格仍允许斜向擦边，是否实际踏入交给个人搜索。</summary>
        private enum Cell : byte { Closed, Hazard, Open }
        private Cell[] cells;
        private readonly int x0, y0, width, height;
        internal Window(PathNavigationGrid grid, int goal, PathAccess access)
        {
            this.grid = grid;
            this.access = access;
            int x = grid.XOf(goal), y = grid.YOf(goal);
            x0 = Math.Max(0, x - Radius);
            y0 = Math.Max(0, y - Radius);
            width = Math.Min(grid.Width, x + Radius + 1) - x0;
            height = Math.Min(grid.Height, y + Radius + 1) - y0;
        }
        public int Count => width * height;
        public int Directions => 8;
        // 在窗口容许的步数内更接近真实斜距，避免长对角误差积累。
        public int MaxCost => 239;
        internal int Global(int node) => (y0 + node / width) * grid.Width + x0 + node % width;
        internal int Local(int tile) => (grid.YOf(tile) - y0) * width + grid.XOf(tile) - x0;
        /// <summary>窗口中的相邻格只可能正走或斜走。</summary>
        internal float StepDistance(int from, int to)
        {
            int offset = Math.Abs(from - to);
            return offset == 1 || offset == width ? 1f : PathNavigationGrid.DiagonalDistance;
        }

        /// <summary>地图本身的边缘没有出口，只有裁剪过的一侧才存在绕路可能。</summary>
        internal int OutsideBound(int start)
        {
            int x = start % width, y = start / width;
            int nearest = width + height;
            if (x0 > 0) nearest = Math.Min(nearest, x + 1);
            if (y0 > 0) nearest = Math.Min(nearest, y + 1);
            if (x0 + width < grid.Width) nearest = Math.Min(nearest, width - x);
            if (y0 + height < grid.Height) nearest = Math.Min(nearest, height - y);
            return nearest + Radius + 1;
        }

        /// <summary>按通行许可取图，水面保留为候选。</summary>
        internal void Prepare()
        {
            cells = new Cell[Count];
            for (int i = 0; i < cells.Length; i++)
            {
                if (!grid.TryGetTile(Global(i), out var tile) || !access.Allows(tile)) continue;
                cells[i] = tile.IsOnFire ? Cell.Hazard : Cell.Open;
            }
        }

        internal bool Open(int node) => grid.TryGetTile(Global(node), out var tile) && access.Allows(tile);

        public int Incoming(int node, int direction, out int cost)
        {
            int offset = direction >= 4 ? direction + 1 : direction;
            int dx = offset % 3 - 1, dy = offset / 3 - 1;
            int x = node % width + dx, y = node / width + dy;
            bool diagonal = dx != 0 && dy != 0;
            cost = diagonal ? MaxCost : 169;
            if ((uint)x >= (uint)width || (uint)y >= (uint)height) return -1;
            int from = y * width + x;
            if (cells[node] != Cell.Open || cells[from] == Cell.Closed) return -1;
            if (diagonal && (cells[node + dx] == Cell.Closed || cells[from - dx] == Cell.Closed)) return -1;
            return from;
        }
    }
}
