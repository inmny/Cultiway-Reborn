using System;
using System.Collections.Generic;
using UnityEngine;

namespace Cultiway.Core.Skills;

/// <summary>按实际扫过的空间筛选形状；巨大区域回查全体，避免按格展开产生无界开销。</summary>
internal sealed class AbilityContactIndex
{
    /// <summary>普通空间格的边长。</summary>
    private readonly float cellSize;
    /// <summary>单个覆盖允许展开的格数，超过时进入大形状集合。</summary>
    private const int MaxCells = 4096;
    /// <summary>普通格与实际条目索引。</summary>
    private readonly Dictionary<(int, int, int), List<int>> cells = new();
    /// <summary>回收普通格列表，步间不反复分配。</summary>
    private readonly Stack<List<int>> pool = new();
    /// <summary>每个条目的实际包围范围。</summary>
    private readonly List<(Vector3 Min, Vector3 Max)> bounds = new();
    /// <summary>覆盖过大的条目，不插入数百万普通格。</summary>
    private readonly List<int> large = new();
    // 写入只在采集阶段发生，读阶段每条查询通道独占游标。
    private long version;
    private readonly Cursor serial;
    internal sealed class Cursor(bool reuse = true)
    {
        internal int[] visited = Array.Empty<int>();
        internal int stamp;
        internal readonly List<int> cellCandidates = reuse ? new() : null;
        internal (Vector3Int Min, Vector3Int Max, int First) previousCells;
        internal bool candidatesReady;
        internal long version = -1;
        internal AbilityContactIndex owner;
    }

    /// <summary>更新已有条目会把旧编号追加到新格，之后不能假定每一格仍按编号排列。</summary>
    private bool movedEntries;
    /// <summary>本轮实际登记的高度范围，平面查询只覆盖真实高度，不展开任意大空区。</summary>
    private float minimumZ = float.PositiveInfinity, maximumZ = float.NegativeInfinity;
    /// <summary>人物形状沿用八格，模型三角面采用更细的共同索引。</summary>
    /// <param name="cellSize">实际格边长。</param>
    internal AbilityContactIndex(float cellSize = 8f) : this(false, cellSize) { }

    /// <summary>按实际格大小建立索引，可按同组格保存相邻形状查得的条目。</summary>
    /// <param name="reuseCellCandidates">只在相邻形状常用同组空间格的索引上收集可重用条目。</param>
    /// <param name="cellSize">实际格边长。</param>
    internal AbilityContactIndex(bool reuseCellCandidates, float cellSize = 8f)
    {
        this.cellSize = cellSize;
        serial = new Cursor(reuseCellCandidates);
    }

    /// <summary>人多而攻击稀疏时，按查询触及的列展开。只在串行阶段延迟构建。</summary>
    private readonly HashSet<int> populatedColumns = new();
    private bool local;

    /// <summary>只记录本轮的数值边界，真实扫过范围决定需要建哪些格。</summary>
    internal void BeginLocal()
    {
        Clear();
        local = true;
    }

    /// <summary>首次并行读或中途改动前补齐索引，确保各通道只读。</summary>
    internal void Publish()
    {
        if (!local) return;
        ClearCells();
        local = false;
        for (int i = 0; i < bounds.Count; i++) Insert(i, bounds[i]);
    }

    /// <summary>仅展开被询问的列，保留原来的格内顺序和超大形状处理。</summary>
    private void Populate(int left, int right)
    {
        if ((long)right - left > 8 || populatedColumns.Count > 12)
        {
            Publish();
            return;
        }
        for (int x = left; x <= right; x++)
        {
            bool firstColumn = populatedColumns.Count == 0;
            if (!populatedColumns.Add(x)) continue;
            for (int id = 0; id < bounds.Count; id++)
            {
                var b = bounds[id];
                if (!firstColumn && (Mathf.FloorToInt(b.Min.x / cellSize) > x || Mathf.FloorToInt(b.Max.x / cellSize) < x)) continue;
                if (!Cells(b, out var min, out var max))
                {
                    if (firstColumn) large.Add(id);
                    continue;
                }
                if (min.x > x || max.x < x) continue;
                for (int y = min.y; y <= max.y; y++)
                for (int z = min.z; z <= max.z; z++) AddToCell((x, y, z), id);
            }
        }
    }

    private void AddToCell((int, int, int) key, int id)
    {
        if (!cells.TryGetValue(key, out var list)) cells.Add(key, list = pool.Count > 0 ? pool.Pop() : new List<int>());
        list.Add(id);
    }

    private void ClearCells()
    {
        foreach (List<int> list in cells.Values) { list.Clear(); pool.Push(list); }
        cells.Clear();
        large.Clear();
        populatedColumns.Clear();
    }

    /// <summary>清除本轮索引并复用分配，不保留人物或形体对象。</summary>
    internal void Clear()
    {
        ClearCells();
        local = false;
        bounds.Clear();
        version++;
        movedEntries = false;
        minimumZ = float.PositiveInfinity; maximumZ = float.NegativeInfinity;
    }

    /// <summary>新一轮按照相同编号顺序覆盖。上轮追加过跨格条目时先还原格内顺序。</summary>
    internal void BeginRefit()
    {
        if (movedEntries || local) Clear();
        minimumZ = float.PositiveInfinity;
        maximumZ = float.NegativeInfinity;
        version++;
    }

    /// <summary>每个编号只写一次。未跨格时仅替换精确边界，跨格则按编号重插。</summary>
    /// <param name="id">本轮按顺序采集的编号。</param><param name="value">完整运动包围。</param>
    internal void Refit(int id, Bounds value)
    {
        if (local)
        {
            var minPoint = value.min;
            var maxPoint = value.max;
            minimumZ = Mathf.Min(minimumZ, minPoint.z);
            maximumZ = Mathf.Max(maximumZ, maxPoint.z);
            bounds.Add((minPoint, maxPoint));
            return;
        }
        if (id == bounds.Count)
        {
            Add(value);
            return;
        }
        var old = bounds[id];
        var next = (Min: value.min, Max: value.max);
        bounds[id] = next;
        minimumZ = Mathf.Min(minimumZ, next.Min.z);
        maximumZ = Mathf.Max(maximumZ, next.Max.z);
        bool regular = Cells(next, out var min, out var max);
        bool prior = Cells(old, out var oldMin, out var oldMax);
        if (prior == regular && (!regular || min == oldMin && max == oldMax)) return;
        RemoveCells(id, old);
        if (!regular) InsertOrdered(large, id);
        else
            for (int x = min.x; x <= max.x; x++)
            for (int y = min.y; y <= max.y; y++)
            for (int z = min.z; z <= max.z; z++)
            {
                var key = (x, y, z);
                if (!cells.TryGetValue(key, out var list))
                    cells.Add(key, list = pool.Count == 0 ? new List<int>() : pool.Pop());
                InsertOrdered(list, id);
            }
    }

    /// <summary>移除尾部消失的对象。在此之前不能发起并行查询。</summary>
    /// <param name="count">新一轮实际条目数。</param>
    internal void EndRefit(int count)
    {
        for (int i = bounds.Count - 1; i >= count; i--) RemoveCells(i, bounds[i]);
        if (count < bounds.Count) bounds.RemoveRange(count, bounds.Count - count);
    }

    /// <summary>保持与整轮重建相同的发现顺序。</summary>
    /// <param name="list">当前格。</param><param name="id">新编号。</param>
    private static void InsertOrdered(List<int> list, int id) => list.Insert(~list.BinarySearch(id), id);

    /// <summary>退回旧覆盖的所有格，空格立即归池。</summary>
    /// <param name="id">原编号。</param><param name="limits">原包围。</param>
    private void RemoveCells(int id, (Vector3 Min, Vector3 Max) limits)
    {
        if (!Cells(limits, out var min, out var max))
        {
            large.Remove(id);
            return;
        }
        for (int x = min.x; x <= max.x; x++)
        for (int y = min.y; y <= max.y; y++)
        for (int z = min.z; z <= max.z; z++)
        {
            var key = (x, y, z);
            var list = cells[key];
            list.RemoveAt(list.BinarySearch(id));
            if (list.Count != 0) continue;
            cells.Remove(key);
            pool.Push(list);
        }
    }

    /// <summary>插入实际扫掠范围；返回值与本轮插入顺序一致。</summary>
    /// <param name="value">真实空间包围范围。</param>
    internal int Add(Bounds value)
    {
        Publish();
        int id = bounds.Count;
        var limits = (value.min, value.max);
        bounds.Add(limits);
        version++;
        Insert(id, limits);
        return id;
    }

    /// <summary>更新本轮已登记对象，新范围立即可查；旧格引用按当前范围过滤并在轮末回收。</summary>
    /// <param name="id">本轮稳定的条目。</param>
    /// <param name="value">改变后的实际范围。</param>
    internal void Update(int id, Bounds value)
    {
        Publish();
        var previous = bounds[id];
        var limits = (value.min, value.max);
        if (previous.Equals(limits)) return;
        bounds[id] = limits;
        version++;
        movedEntries = true;
        Insert(id, limits, previous);
    }

    /// <summary>将当前范围写入覆盖格，查询去重不会因同一轮多次更新而重复返回。</summary>
    /// <param name="id">稳定条目。</param>
    /// <param name="value">当前范围。</param>
    /// <param name="previous">更新前已登记的范围；第一次登记时为空。</param>
    private void Insert(int id, (Vector3 Min, Vector3 Max) value, (Vector3 Min, Vector3 Max)? previous = null)
    {
        minimumZ = Mathf.Min(minimumZ, value.Min.z);
        maximumZ = Mathf.Max(maximumZ, value.Max.z);
        bool regular = Cells(value, out Vector3Int min, out Vector3Int max);
        Vector3Int oldMin = default, oldMax = default;
        bool hadRegular = previous.HasValue && Cells(previous.Value, out oldMin, out oldMax);
        if (!regular)
        {
            if (!previous.HasValue || hadRegular) large.Add(id);
            return;
        }
        if (hadRegular && min == oldMin && max == oldMax) return;
        for (int x = min.x; x <= max.x; x++) for (int y = min.y; y <= max.y; y++) for (int z = min.z; z <= max.z; z++)
                {
                    // 原格中的第一次登记继续决定发现顺序，只补到本次新增的格子。
                    if (hadRegular && x >= oldMin.x && x <= oldMax.x &&
                        y >= oldMin.y && y <= oldMax.y && z >= oldMin.z && z <= oldMax.z) continue;
                    AddToCell((x, y, z), id);
                }
    }

    /// <summary>取得实际范围相交的候选，每个条目只返回一次。</summary>
    /// <param name="value">查询范围。</param>
    /// <param name="output">由调用方复用的结果集合。</param>
    internal void Query(Bounds value, List<int> output) => QueryFrom(value, output, 0);

    /// <summary>只查找指定编号起的相交候选，保留普通查询的发现顺序。</summary>
    /// <param name="value">实际查询范围。</param><param name="output">复用结果。</param>
    /// <param name="first">第一个允许的条目编号，包含该编号。</param>
    internal void QueryFrom(Bounds value, List<int> output, int first) => QueryRange(value, output, first, serial);

    /// <summary>串行施放各留一份小范围候选，整张人物去重表只按查询通道分配。</summary>
    internal void QuerySerial(Bounds value, List<int> output, Cursor cache) =>
        QueryCells(value, output, 0, cache, serial);

    internal void QueryRange(Bounds value, List<int> output, int first, Cursor cursor) =>
        QueryCells(value, output, first, cursor, cursor);

    private void QueryCells(Bounds value, List<int> output, int first, Cursor cursor, Cursor marks)
    {
        output.Clear();
        if (first >= bounds.Count) return;
        var limits = (Min: value.min, Max: value.max);
        bool regular = Cells(limits, out Vector3Int min, out Vector3Int max);
        bool collectCandidates = false;
        if (regular && cursor.cellCandidates != null)
        {
            if (cursor.owner == this && cursor.version == version && cursor.previousCells.First == first && cursor.previousCells.Min == min && cursor.previousCells.Max == max)
            {
                if (cursor.candidatesReady)
                {
                    foreach (int id in cursor.cellCandidates) IncludeIfOverlaps(id);
                    return;
                }
                // 第一次查询保持直接筛选。第二次相同格范围才收集，供后续相邻形状使用。
                collectCandidates = cursor.candidatesReady = true;
                cursor.cellCandidates.Clear();
            }
            else
            {
                cursor.previousCells = (min, max, first);
                cursor.owner = this;
                cursor.version = version;
                cursor.candidatesReady = false;
            }
        }

        if (!regular)
        {
            for (int id = first; id < bounds.Count; id++) IncludeIfOverlaps(id);
            return;
        }
        if (local) Populate(min.x, max.x);
        if (marks.visited.Length < bounds.Count) Array.Resize(ref marks.visited, Math.Max(bounds.Count, marks.visited.Length * 2));
        if (marks.stamp == int.MaxValue) { Array.Clear(marks.visited, 0, marks.visited.Length); marks.stamp = 0; }
        marks.stamp++;
        for (int x = min.x; x <= max.x; x++) for (int y = min.y; y <= max.y; y++) for (int z = min.z; z <= max.z; z++)
                    if (cells.TryGetValue((x, y, z), out List<int> list)) IncludeCell(list);
        IncludeCell(large);

        void IncludeCell(List<int> ids)
        {
            if (first == 0)
            {
                foreach (int id in ids) Include(id);
            }
            else if (movedEntries)
            {
                // 发生过位置更新时，仍按原登记顺序读完整格，只跳过不符合的编号。
                foreach (int id in ids)
                    if (id >= first) Include(id);
            }
            else if (ids.Count > 0 && ids[ids.Count - 1] >= first)
            {
                int lo = 0, hi = ids.Count - 1;
                if (ids[0] < first)
                    while (lo < hi)
                    {
                        int mid = lo + (hi - lo) / 2;
                        if (ids[mid] < first) lo = mid + 1;
                        else hi = mid;
                    }

                for (int i = lo; i < ids.Count; i++) Include(ids[i]);
            }
        }

        void Include(int id)
        {
            if (marks.visited[id] == marks.stamp) return;
            marks.visited[id] = marks.stamp;
            if (collectCandidates) cursor.cellCandidates.Add(id);
            IncludeIfOverlaps(id);
        }

        void IncludeIfOverlaps(int id)
        {
            var candidate = bounds[id];
            if (candidate.Min.x <= limits.Max.x && candidate.Max.x >= limits.Min.x &&
                candidate.Min.y <= limits.Max.y && candidate.Max.y >= limits.Min.y &&
                candidate.Min.z <= limits.Max.z && candidate.Max.z >= limits.Min.z) output.Add(id);
        }
    }

    /// <summary>按地图平面搜索，实际登记的高度决定查询范围，复用同一空间格和去重记录。</summary>
    /// <param name="centre">地图平面中心。</param><param name="radius">平面搜索半径。</param><param name="output">复用结果。</param>
    internal void QueryPlane(Vector2 centre, float radius, List<int> output)
    {
        if (bounds.Count == 0) { output.Clear(); return; }
        Query(new Bounds(new Vector3(centre.x, centre.y, (minimumZ + maximumZ) * .5f),
            new Vector3(radius * 2f, radius * 2f, maximumZ - minimumZ)), output);
    }

    /// <summary>实际双端胶囊扫过的包围范围，保留接触距离计算的微小数值容差。</summary>
    /// <param name="from">前态。</param>
    /// <param name="to">后态。</param>
    internal static Bounds Swept(in AbilityCapsule from, in AbilityCapsule to) => MeasureSweep(from, to, out _);

    /// <summary>扫掠范围已经使用旋转路径时，保留同次计算得到的速度上界供完整路径求交。</summary>
    internal static Bounds MeasureSweep(in AbilityCapsule from, in AbilityCapsule to, out float speed) =>
        MeasurePath(from, to, false, out speed, out _);

    /// <summary>共用扫掠范围的端点及弧偏差，按需保留前后包围范围供同刻筛选。</summary>
    internal static Bounds MeasurePath(in AbilityCapsule from, in AbilityCapsule to, bool retainRange,
        out float speed, out AbilitySweepRange range)
    {
        range = default;
        var turn = new AbilitySweepTurn(from.SweepPose, to.SweepPose);
        float padding = 0f;
        bool matchingPrism = from.Prism?.SharesOutline(to.Prism) == true;
        if (to.Prism != null)
        {
            Bounds swept, end;
            if (turn.Active && matchingPrism)
            {
                from.Prism.MeasureEndpoints(to.Prism, turn, out swept, out end, out speed, out padding);
                speed += Mathf.Abs(to.Radius - from.Radius);
            }
            else
            {
                speed = turn.Active ? from.TravelTo(to, turn, out padding) : float.NaN;
                swept = from.Prism.Pose.Bounds();
                end = to.Prism.Pose.Bounds();
            }
            if (retainRange && matchingPrism)
            {
                Vector3 startRadius = Vector3.one * from.Radius, endRadius = Vector3.one * to.Radius;
                range = new AbilitySweepRange(swept.min - startRadius, swept.max + startRadius,
                    end.min - endRadius, end.max + endRadius, padding, speed);
            }
            swept.Encapsulate(end);
            swept.Expand(2f * padding + .00004f);
            return swept;
        }
        speed = turn.Active ? from.TravelTo(to, turn, out padding) : float.NaN;
        if (retainRange && from.Prism == null && from.IsBox == to.IsBox)
            range = AbilitySweepRange.FromAxes(from, to, padding, speed);
        Vector3 radius = Vector3.one * (Mathf.Max(from.Radius, to.Radius) + padding + .00002f);
        radius += Vector3.Max(from.HalfExtents, to.HalfExtents);
        var value = new Bounds();
        value.SetMinMax(Vector3.Min(Vector3.Min(from.A, from.B), Vector3.Min(to.A, to.B)) - radius,
            Vector3.Max(Vector3.Max(from.A, from.B), Vector3.Max(to.A, to.B)) + radius);
        return value;
    }

    /// <summary>计算有限格范围，巨大形体使用明确的大范围查询路径。</summary>
    /// <param name="value">实际空间范围。</param>
    /// <param name="min">最低格。</param>
    /// <param name="max">最高格。</param>
    private bool Cells((Vector3 Min, Vector3 Max) value, out Vector3Int min, out Vector3Int max)
    {
        min = Vector3Int.FloorToInt(value.Min / cellSize);
        max = Vector3Int.FloorToInt(value.Max / cellSize);
        return ((double)max.x - min.x + 1) * ((double)max.y - min.y + 1) * ((double)max.z - min.z + 1) <= MaxCells;
    }
}
