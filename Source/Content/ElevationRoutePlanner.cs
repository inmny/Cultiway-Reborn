using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using Cultiway.Utils;

namespace Cultiway.Content;

/// <summary>按路程和海拔变化规划官道和铁路。</summary>
internal static class ElevationRoutePlanner
{
    /// <summary>平台两端每相距十二格，多取一个途中点。</summary>
    private const int SampleSpacing = 12;
    /// <summary>长平地上的每段缓弯约跨四个取样间隔。</summary>
    private const int CurveSpan = SampleSpacing * 4;
    /// <summary>只在路线距直线不足三格时补少量弧度。</summary>
    private const int MaximumCurveOffset = 3;

    /// <summary>先用八向寻路选出沿途平台，再分别用四向最短路串接平台内的取样点。</summary>
    /// <param name="start">调用方需要的起点。</param>
    /// <param name="target">调用方需要的终点。</param>
    /// <param name="result">接收完整路径，搜索失败时为空。</param>
    /// <param name="canUse">该种工程允许经过的地块。</param>
    /// <param name="slopeCost">相邻地块相差一档海拔时的额外选线代价。</param>
    /// <param name="splitAcrossFrames">是否将搜索拆到多个画面帧。</param>
    /// <param name="canStep">四向单步的附加限制，例如只能从站台左右进出。</param>
    /// <param name="roadCost">官道每格的铺设代价，最小为一。铁路和返程寻路沿用原有计费。</param>
    internal static IEnumerable Plan(WorldTile start, WorldTile target, List<WorldTile> result,
        Func<WorldTile, bool> canUse, int slopeCost, bool splitAcrossFrames = false,
        Func<WorldTile, WorldTile, bool> canStep = null, Func<WorldTile, double> roadCost = null)
    {
        result.Clear();
        var search = new Search(canUse, slopeCost, splitAcrossFrames, canStep, roadCost);
        int startLevel = search.Level(start), targetLevel = search.Level(target);
        if (startLevel == 0 || targetLevel == 0) yield break;

        // 路线能双向使用。规划统一从高处出发，最后恢复调用方的起终点顺序。
        bool reverse = startLevel < targetLevel || startLevel == targetLevel && start.tile_id > target.tile_id;
        if (reverse) (start, target) = (target, start);
        var guide = new List<WorldTile>();
        foreach (object _ in search.Find(start, target, guide, eightDirections: true)) yield return null;
        if (guide.Count == 0) yield break;

        // 斜走用到的拐角已经加回引导路线，所以相邻平台的交界也能四向接通。
        var path = new List<WorldTile>();
        var indices = new Dictionary<int, int>();
        var segment = new List<WorldTile>();
        var random = new Random(unchecked(start.tile_id * 397 ^ target.tile_id));
        for (int first = 0; first < guide.Count;)
        {
            int last = first;
            int level = search.Level(guide[first]);
            while (last + 1 < guide.Count && search.Level(guide[last + 1]) == level) last++;

            double span = Distance(guide[first], guide[last]);
            int samples = (int)(span / SampleSpacing);
            // 长平地分成几段缓弯，不把整片平地一次拉成一条直线。每次从相同端点出发都走同一侧。
            int arcs = Math.Max(1, (int)Math.Round(span / CurveSpan));
            double curve = roadCost != null && samples >= 2
                ? (random.Next(2) == 0 ? -1 : 1) * Math.Min(MaximumCurveOffset, span / arcs / 22)
                : 0;
            double normalX = curve == 0 ? 0 : (guide[first].y - guide[last].y) / span;
            double normalY = curve == 0 ? 0 : (guide[last].x - guide[first].x) / span;
            WorldTile previous = guide[first];
            for (int sample = 1; sample <= samples + 1; sample++)
            {
                // 在原平台上略微拨动取样位置，偏移量由两端的地块编号决定。
                int next = sample <= samples
                    ? first + (int)((long)(last - first) * sample / (samples + 1)) + random.Next(-2, 3)
                    : last;
                WorldTile waypoint = guide[next];
                if (curve != 0 && sample <= samples && !waypoint.main_type.liquid && !waypoint.Type.road)
                {
                    // 已经沿地形绕行时逐渐收掉额外的弯幅，避免在天然弯道上再拐一次。
                    double deviation = Math.Abs((waypoint.x - guide[first].x) * normalX +
                                                (waypoint.y - guide[first].y) * normalY);
                    double offset = curve * Math.Sin(Math.PI * arcs * (next - first) / (last - first)) *
                                    Math.Max(0, 1 - deviation / MaximumCurveOffset);
                    waypoint = search.OffsetOnPlatform(waypoint,
                        (int)Math.Round(normalX * offset), (int)Math.Round(normalY * offset));
                }
                foreach (object _ in search.Find(previous, waypoint, segment, eightDirections: false,
                             followLine: roadCost != null))
                    yield return null;
                if (segment.Count == 0) yield break;
                AppendSegment(path, indices, segment);
                previous = waypoint;
            }
            first = last + 1;
        }

        // 分帧期间地形可能变化，施工前重新核对地块和相邻格的通行条件。
        WorldTile previousTile = null;
        foreach (WorldTile tile in path)
        {
            if (!canUse(tile) || previousTile != null && !search.CanStep(previousTile, tile)) yield break;
            previousTile = tile;
        }
        if (reverse) path.Reverse();
        result.AddRange(path);
    }

    /// <summary>从原版底层地形取得沙地、低地、高地、丘陵的等级，铺路后等级也保持一致。</summary>
    /// <param name="tile">已确认可用于工程的地块。</param>
    private static int Elevation(WorldTile tile)
    {
        int height = tile.main_type.height_min;
        if (height < 0) height = tile.Height;
        if (height >= TileLibrary.hills.height_min) return 4;
        if (height >= TileLibrary.soil_high.height_min) return 3;
        return height >= TileLibrary.soil_low.height_min ? 2 : 1;
    }

    /// <summary>接入下一段，去掉重复经过同一格时形成的回头路。</summary>
    /// <param name="path">当前接好的路线。</param>
    /// <param name="indices">已接入的格子及其位置。</param>
    /// <param name="segment">同一海拔平台上的一段最短路。</param>
    private static void AppendSegment(List<WorldTile> path, Dictionary<int, int> indices, List<WorldTile> segment)
    {
        foreach (WorldTile tile in segment)
        {
            if (indices.TryGetValue(tile.tile_id, out int index))
            {
                while (path.Count > index + 1)
                {
                    indices.Remove(path[path.Count - 1].tile_id);
                    path.RemoveAt(path.Count - 1);
                }
            }
            else
            {
                indices.Add(tile.tile_id, path.Count);
                path.Add(tile);
            }
        }
    }

    /// <summary>计算地块之间的直线距离。</summary>
    /// <param name="a">一端。</param>
    /// <param name="b">另一端。</param>
    private static double Distance(WorldTile a, WorldTile b)
    {
        double x = a.x - b.x, y = a.y - b.y;
        return Math.Sqrt(x * x + y * y);
    }

    /// <summary>一条路线的各段搜索共用地块检查结果和画面帧预算。</summary>
    private sealed class Search
    {
        /// <summary>基础路线斜走时，由两个相邻地块各承担一半的斜线距离。</summary>
        private static readonly double HalfDiagonalDistance = Math.Sqrt(2) / 2;

        /// <summary>先比较预计总代价，再比较偏离路段直线的程度和离终点的距离。</summary>
        private static readonly IComparer<(WorldTile tile, double cost, double estimate, long lineOffset, double remaining, bool road)>
            queueOrder = Comparer<(WorldTile tile, double cost, double estimate, long lineOffset, double remaining, bool road)>.Create((a, b) =>
            {
                int order = a.estimate.CompareTo(b.estimate);
                if (order == 0) order = a.lineOffset.CompareTo(b.lineOffset);
                if (order == 0) order = a.remaining.CompareTo(b.remaining);
                if (order == 0) order = b.road.CompareTo(a.road);
                return order != 0 ? order : a.tile.tile_id.CompareTo(b.tile.tile_id);
            });

        /// <summary>工程对地块的使用条件。</summary>
        private readonly Func<WorldTile, bool> canUse;
        /// <summary>工程对上下坡增加的选线代价。</summary>
        private readonly int slopeCost;
        /// <summary>工程对相邻地块之间单步的附加条件。</summary>
        private readonly Func<WorldTile, WorldTile, bool> canStep;
        /// <summary>仅官道按沿途地表选线。</summary>
        private readonly Func<WorldTile, double> roadCost;
        /// <summary>是否按画面帧切分搜索。</summary>
        private readonly bool splitAcrossFrames;
        /// <summary>本次已检查的地块，零表示无法经过。</summary>
        private readonly Dictionary<int, int> levels = new();
        /// <summary>当前画面帧结束前的时间上限。</summary>
        private long deadline;
        /// <summary>当前画面帧已展开或回溯的格数。</summary>
        private int steps;

        /// <summary>开始一条路线的搜索。</summary>
        /// <param name="canUse">地块使用条件。</param>
        /// <param name="slopeCost">相邻地块的一档海拔差所增加的选线代价。</param>
        /// <param name="splitAcrossFrames">是否限制每帧计算量。</param>
        /// <param name="canStep">四向单步的附加条件。</param>
        /// <param name="roadCost">官道施工代价，其他路线传空。</param>
        internal Search(Func<WorldTile, bool> canUse, int slopeCost, bool splitAcrossFrames,
            Func<WorldTile, WorldTile, bool> canStep, Func<WorldTile, double> roadCost)
        {
            this.canUse = canUse;
            this.slopeCost = slopeCost;
            this.canStep = canStep;
            this.roadCost = roadCost;
            this.splitAcrossFrames = splitAcrossFrames;
            StartFrame();
        }

        /// <summary>返回地块的海拔等级，不可用的地块返回零。</summary>
        /// <param name="tile">待检查地块。</param>
        internal int Level(WorldTile tile)
        {
            if (tile == null) return 0;
            if (levels.TryGetValue(tile.tile_id, out int level)) return level;
            level = canUse(tile) ? Elevation(tile) : 0;
            levels.Add(tile.tile_id, level);
            return level;
        }

        /// <summary>判断两格之间的四向单步是否允许。</summary>
        /// <param name="from">前一格。</param>
        /// <param name="to">后一格。</param>
        internal bool CanStep(WorldTile from, WorldTile to) => canStep == null || canStep(from, to);

        /// <summary>沿同高的可通行格侧移，遇到建筑或平台边缘时就近停下。</summary>
        /// <param name="tile">原取样点。</param>
        /// <param name="dx">目标横向偏移格数。</param>
        /// <param name="dy">目标纵向偏移格数。</param>
        internal WorldTile OffsetOnPlatform(WorldTile tile, int dx, int dy)
        {
            // 取样点只向相同或更易施工的陆地移动，避开农田和建筑。
            double original = roadCost(tile);
            int x = tile.x + dx, y = tile.y + dy, level = Level(tile);
            while (tile.x != x || tile.y != y)
            {
                int remainingX = x - tile.x, remainingY = y - tile.y;
                WorldTile horizontal = remainingX == 0 ? null : remainingX > 0 ? tile.tile_right : tile.tile_left;
                WorldTile vertical = remainingY == 0 ? null : remainingY > 0 ? tile.tile_up : tile.tile_down;
                if (Math.Abs(remainingX) < Math.Abs(remainingY)) (horizontal, vertical) = (vertical, horizontal);
                if (CanShift(horizontal)) tile = horizontal;
                else if (CanShift(vertical)) tile = vertical;
                else break;
            }
            return tile;

            bool CanShift(WorldTile next) => Level(next) == level && !next.main_type.liquid &&
                !next.Type.farm_field && roadCost(next) <= original &&
                (next.building == null || next.building.asset.flora) && CanStep(tile, next) && CanStep(next, tile);
        }

        /// <summary>先按预计总代价展开地块，再沿记录的前一格回溯路径。</summary>
        /// <param name="start">本段起点。</param>
        /// <param name="target">本段终点。</param>
        /// <param name="path">接收本段路径。</param>
        /// <param name="eightDirections">八向阶段按海拔和高差选路，四向阶段只走同一高度的地块。</param>
        /// <param name="followLine">同长时优先靠近两端连线，让斜向路段的横竖步子分布更均匀。</param>
        internal IEnumerable Find(WorldTile start, WorldTile target, List<WorldTile> path, bool eightDirections,
            bool followLine = false)
        {
            path.Clear();
            int platformLevel = Level(target);
            long dx = target.x - start.x, dy = target.y - start.y;
            var visited = new Dictionary<int, (double cost, WorldTile previous, WorldTile bend)>();
            var open = new PriorityQueuePreview<(WorldTile tile, double cost, double estimate, long lineOffset, double remaining, bool road)>(64, queueOrder);
            Enqueue(start, 0, null, null);

            while (open.Count > 0)
            {
                if (FrameBudgetReached())
                {
                    yield return null;
                    StartFrame();
                }
                var current = open.Dequeue();
                if (current.cost != visited[current.tile.tile_id].cost) continue;
                if (current.tile == target)
                {
                    for (WorldTile tile = target; tile != null;)
                    {
                        if (FrameBudgetReached())
                        {
                            yield return null;
                            StartFrame();
                        }
                        var visit = visited[tile.tile_id];
                        path.Add(tile);
                        if (visit.bend != null) path.Add(visit.bend);
                        tile = visit.previous;
                    }
                    path.Reverse();
                    yield break;
                }

                int level = Level(current.tile);
                foreach (WorldTile next in eightDirections ? current.tile.neighboursAll : current.tile.neighbours)
                {
                    int nextLevel = Level(next);
                    if (nextLevel == 0 || !eightDirections && nextLevel != platformLevel) continue;

                    WorldTile bend = null;
                    double moveCost = 1;
                    bool diagonal = current.tile.x != next.x && current.tile.y != next.y;
                    if (diagonal)
                    {
                        bend = FindBend(current.tile, next, level, nextLevel, out moveCost);
                        if (bend == null) continue;
                    }
                    else
                    {
                        if (!CanStep(current.tile, next)) continue;
                        if (eightDirections || roadCost != null) moveCost = StepCost(level, nextLevel, 1, next);
                    }
                    double cost = current.cost + moveCost;
                    if (visited.TryGetValue(next.tile_id, out var old) && cost >= old.cost) continue;
                    Enqueue(next, cost, current.tile, bend);
                }
            }

            void Enqueue(WorldTile tile, double cost, WorldTile previous, WorldTile bend)
            {
                double distance = eightDirections ? Distance(tile, target) :
                    Math.Abs(target.x - tile.x) + Math.Abs(target.y - tile.y);
                long lineOffset = followLine ? Math.Abs(dx * (tile.y - start.y) - dy * (tile.x - start.x)) : 0;
                visited[tile.tile_id] = (cost, previous, bend);
                open.Enqueue((tile, cost, cost + distance, lineOffset, distance, tile.Type.road));
            }
        }

        /// <summary>在两个可接通的直角中选代价较低的一个，将经过的高差都计入选线。</summary>
        /// <param name="from">斜走前的地块。</param>
        /// <param name="to">斜走后的地块。</param>
        /// <param name="fromLevel">斜走前的海拔等级。</param>
        /// <param name="toLevel">斜走后的海拔等级。</param>
        /// <param name="cost">包含拐角后，这一步的选线代价。</param>
        private WorldTile FindBend(WorldTile from, WorldTile to, int fromLevel, int toLevel, out double cost)
        {
            WorldTile horizontal = to.x > from.x ? from.tile_right : from.tile_left;
            WorldTile vertical = to.y > from.y ? from.tile_up : from.tile_down;
            double horizontalCost = BendCost(horizontal);
            double verticalCost = BendCost(vertical);
            cost = Math.Min(horizontalCost, verticalCost);
            if (double.IsPositiveInfinity(cost)) return null;
            return horizontalCost <= verticalCost ? horizontal : vertical;

            double BendCost(WorldTile tile)
            {
                int level = Level(tile);
                if (level == 0 || !CanStep(from, tile) || !CanStep(tile, to)) return double.PositiveInfinity;
                return StepCost(fromLevel, level, HalfDiagonalDistance, tile) +
                       StepCost(level, toLevel, HalfDiagonalDistance, to);
            }
        }

        /// <summary>官道按沿途地表计费，其他路线按海拔计费。上下坡另计高差。</summary>
        /// <param name="fromLevel">当前地块的海拔等级。</param>
        /// <param name="toLevel">下一地块的海拔等级。</param>
        /// <param name="distance">这一步所占的直线距离。</param>
        /// <param name="to">本步实际经过的地块，包括斜走时的转角。</param>
        private double StepCost(int fromLevel, int toLevel, double distance, WorldTile to)
        {
            int change = toLevel - fromLevel;
            return distance * (roadCost?.Invoke(to) ?? fromLevel) + slopeCost * change * change;
        }

        /// <summary>官道每帧最多检查约两毫秒或二百五十六格。</summary>
        private bool FrameBudgetReached() => splitAcrossFrames && (++steps > 256 || Stopwatch.GetTimestamp() >= deadline);

        /// <summary>恢复搜索时重新计算当前帧的用量。</summary>
        private void StartFrame()
        {
            deadline = Stopwatch.GetTimestamp() + Stopwatch.Frequency / 500;
            steps = 0;
        }
    }
}
