using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>同一条横向折带供地影、下落挡面和接地选敌使用。</summary>
internal readonly struct CrossFallFootprint
{
    /// <summary>折带最远脚点离中心的距离上限。</summary>
    internal const float Reach = .80f;

    /// <summary>沿折线每侧的厚度。折线自身的进深另占约 .15 格。</summary>
    internal const float HalfDepth = .175f;

    /// <summary>局部坐标的横向跨度和前后折痕，整条宽 1.50 格。</summary>
    private static readonly Vector2[] Folds = [new(-.75f, -.07f), new(-.21f, .08f), new(.24f, -.055f), new(.75f, .045f)];

    /// <summary>本次点选中心、来向和横向。</summary>
    internal readonly Vector2 Centre, Forward, Side;
    internal float Scale { get; }

    /// <summary>用受理时人物的朝向给原地点选确定横向。</summary>
    /// <param name="source">受理时施术者脚点。</param>
    /// <param name="aim">本次点选。</param>
    /// <param name="right">原地点选时人物朝右。</param>
    internal CrossFallFootprint(Vector2 source, Vector2 aim, bool right, float scale = 1f)
    {
        Centre = aim;
        Forward = (aim - source).normalized;
        if (Forward == Vector2.zero) Forward = right ? Vector2.right : Vector2.left;
        Side = new Vector2(-Forward.y, Forward.x);
        Scale = scale;
    }

    /// <summary>两端及中间折点的数目。</summary>
    internal static int FoldCount => Folds.Length;

    /// <summary>取折带上的世界点，成形时逐渐张开。</summary>
    /// <param name="index">从一端数起的折点。</param>
    /// <param name="depth">偏离折线的前后距离。</param>
    /// <param name="spread">张开到完整宽度的比例。</param>
    /// <returns>此处的实际平面位置。</returns>
    internal Vector2 Point(int index, float depth, float spread = 1f) =>
        Centre + (Side * Folds[index].x + Forward * (Folds[index].y + depth)) * (spread * Scale);

    /// <summary>检查脚点是否在三段相接的折带里，包括两端。</summary>
    /// <param name="point">实际脚点。</param>
    /// <returns>脚点位于水脚覆盖处。</returns>
    internal bool Contains(Vector2 point)
    {
        Vector2 offset = (point - Centre) / Scale;
        float across = Vector2.Dot(offset, Side);
        if (across < Folds[0].x || across > Folds[^1].x) return false;

        int end = 1;
        while (across > Folds[end].x) end++;
        Vector2 left = Folds[end - 1], right = Folds[end];
        float middle = Mathf.Lerp(left.y, right.y, Mathf.InverseLerp(left.x, right.x, across));
        return Mathf.Abs(Vector2.Dot(offset, Forward) - middle) <= HalfDepth;
    }

    /// <summary>取出真正被折带覆盖的原版格子和格内一个实际接触点。</summary>
    /// <param name="map">当前世界。</param>
    /// <returns>供本次施放持续读取的格子和接触位置。</returns>
    internal List<(WorldTile Tile, Vector2 Point)> Capture(MapBox map)
    {
        var cells = new List<(WorldTile, Vector2)>();
        float reach = Reach * Scale;
        for (int row = Mathf.FloorToInt(Centre.y - reach); row <= Mathf.FloorToInt(Centre.y + reach); row++)
        for (int column = Mathf.FloorToInt(Centre.x - reach); column <= Mathf.FloorToInt(Centre.x + reach); column++)
        {
            const float inset = .0001f;
            var rect = new Rect(column + inset, row + inset, 1f - 2f * inset, 1f - 2f * inset);
            if (TryOverlap(rect, out Vector2 point)) cells.Add((map.GetTile(column, row), point));
        }
        return cells;
    }

    /// <summary>比对每段的四条边，取折带在格内的真实位置。</summary>
    /// <param name="cell">一格的内部边界。</param>
    /// <param name="point">重叠处的点。</param>
    /// <returns>该格与窄带有重叠。</returns>
    private bool TryOverlap(Rect cell, out Vector2 point)
    {
        for (int end = 1; end < FoldCount; end++)
        {
            Vector2 backStart = Point(end - 1, -HalfDepth), backEnd = Point(end, -HalfDepth);
            Vector2 frontStart = Point(end - 1, HalfDepth), frontEnd = Point(end, HalfDepth);
            if (Clip(Point(end - 1, 0f), Point(end, 0f), cell, out point) ||
                Clip(backStart, backEnd, cell, out point) || Clip(frontStart, frontEnd, cell, out point) ||
                Clip(backStart, frontStart, cell, out point) || Clip(backEnd, frontEnd, cell, out point)) return true;
        }
        point = default;
        return false;
    }

    /// <summary>裁出线段落在格子里的那部分，返回其中点。</summary>
    /// <param name="from">线段起点。</param>
    /// <param name="to">线段终点。</param>
    /// <param name="cell">要检查的原版格子边界。</param>
    /// <param name="point">交段中点。</param>
    /// <returns>线段碰到格子。</returns>
    private static bool Clip(Vector2 from, Vector2 to, Rect cell, out Vector2 point)
    {
        Vector2 delta = to - from;
        float enter = 0f, exit = 1f;
        bool overlaps = Axis(from.x, delta.x, cell.xMin, cell.xMax) &&
            Axis(from.y, delta.y, cell.yMin, cell.yMax);
        point = overlaps ? from + delta * ((enter + exit) * .5f) : default;
        return overlaps;

        /// <summary>用这一轴缩短线段允许进入格子的时段。</summary>
        /// <param name="start">单轴起点。</param>
        /// <param name="step">单轴位移。</param>
        /// <param name="low">格子近边。</param>
        /// <param name="high">格子远边。</param>
        /// <returns>当前仍有交段。</returns>
        bool Axis(float start, float step, float low, float high)
        {
            if (step == 0f) return start >= low && start <= high;
            float first = (low - start) / step, last = (high - start) / step;
            enter = Mathf.Max(enter, Mathf.Min(first, last));
            exit = Mathf.Min(exit, Mathf.Max(first, last));
            return enter <= exit;
        }
    }

    /// <summary>地面与原版阻挡都可作为点选位置，从落水结果区分。</summary>
    /// <param name="tile">中心所在的原版格。</param>
    /// <returns>此处可承接水脚。</returns>
    internal static bool CanReceive(WorldTile tile) =>
        tile != null && (Blocks(tile) || tile.Type is { ground: true, liquid: false, lava: false });

    /// <summary>读取原版挡面的绝对高度，仅从实际被水脚覆盖的格子取点。</summary>
    /// <param name="cells">本次折带盖到的格子。</param>
    /// <param name="ground">点选处地表的绝对高度。</param>
    /// <param name="wall">最高挡格及其实际触点，平地为空。</param>
    /// <returns>整幕最先能落到的绝对高度。</returns>
    internal float Surface(List<(WorldTile Tile, Vector2 Point)> cells, float ground,
        out (WorldTile Tile, Vector2 Point)? wall)
    {
        float highest = ground;
        wall = null;
        foreach (var cell in cells)
        {
            if (!Blocks(cell.Tile)) continue;
            float top = (cell.Tile.top_type?.wall == true
                    ? ConstructedAbilityService.BodyWallHeights?.Invoke(cell.Tile)?.y : null)
                ?? Floor(cell.Point) + Mathf.Max(cell.Tile.Type.block_height, cell.Tile.top_type?.block_height ?? 0f);
            if (top < highest || top == highest && wall.HasValue &&
                (cell.Point - Centre).sqrMagnitude >= (wall.Value.Point - Centre).sqrMagnitude) continue;
            highest = top;
            wall = cell;
        }
        return highest;
    }

    /// <summary>在接地那一拍确认施术来向与敌人脚点之间没有原版墙身。</summary>
    /// <param name="map">本次世界。</param>
    /// <param name="from">起势时施术者的脚点。</param>
    /// <param name="to">接地候选的实际脚点。</param>
    /// <returns>从来路看没有原版挡格。</returns>
    internal static bool GroundLineOpen(MapBox map, Vector2 from, Vector2 to)
    {
        Vector2 low = Vector2.Min(from, to), high = Vector2.Max(from, to);
        for (int row = Mathf.CeilToInt(low.y) - 1; row <= Mathf.FloorToInt(high.y); row++)
        for (int column = Mathf.CeilToInt(low.x) - 1; column <= Mathf.FloorToInt(high.x); column++)
            if (Blocks(map.GetTile(column, row)) && Clip(from, to, new Rect(column, row, 1f, 1f), out _))
                return false;
        return true;
    }

    /// <summary>共用地表的绝对高度，原版平地为零。</summary>
    /// <param name="point">需要读取的世界位置。</param>
    /// <returns>实际地表的高度。</returns>
    internal static float Floor(Vector2 point) => ConstructedAbilityService.BodyTerrain?.Sample(point.x, point.y) ?? 0f;

    /// <summary>只用原版的墙和实心地块属性判断阻挡。</summary>
    /// <param name="tile">待检查的原版格。</param>
    /// <returns>这里存在挡面。</returns>
    private static bool Blocks(WorldTile tile) =>
        tile?.Type is { block: true } or { wall: true } or { mountains: true } ||
        tile?.top_type is { block: true } or { wall: true };
}
