using System.Collections.Generic;
using Cultiway.Core;
using Cultiway.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.Content.UI.Atlas;

/// <summary>仅绘制当前问题的世界坐标。顶点在地图上投影，鼠标继续落在原版地图。</summary>
internal sealed class AtlasOverlay : MaskableGraphic
{
    /// <summary>地图线条及覆盖范围，不保留世界对象。</summary>
    private readonly List<(Vector2 a, Vector2 b, Color32 color, float width, bool directed)> strokes = new();
    private readonly List<Rect> plots = new();
    private readonly HashSet<Vector2Int> cells = new();
    private readonly List<(Vector2 a, Vector2 b)> outline = new();
    private long regionId = -1;
    private int revision;
    private Vector2 origin, horizontal, vertical;
    /// <summary>选区的真实范围，供定位时选择能容下边界的视野。</summary>
    internal Rect? Area { get; private set; }
    private Rect? outlineArea;

    /// <summary>切页时只抹去本次叠加的笔迹。</summary>
    internal void Begin()
    {
        Area = null;
        strokes.Clear();
        plots.Clear();
        SetVerticesDirty();
    }

    /// <summary>地块归属由调用方提供，边线只走外轮廓，共用边不重复描画。</summary>
    internal void Zones(IEnumerable<TileZone> zones)
    {
        regionId = -1;
        cells.Clear();
        foreach (var zone in zones)
            if (zone != null) cells.Add(new Vector2Int(zone.x, zone.y));
        Border((float)MapBox.width / World.world.zone_calculator.zones_total_x);
    }

    /// <summary>自然地区沿实际格子绘制。镜头移动及资料刷新复用已提取的轮廓。</summary>
    internal void Region(GeoRegion region)
    {
        if (regionId != region.getID() || revision != region.GeometryRevision)
        {
            cells.Clear();
            foreach (var tile in WorldboxGame.I.GeoRegions.EnumerateRegionTiles(region))
                cells.Add(new Vector2Int(tile.x, tile.y));
            Border(1);
            regionId = region.getID();
            revision = region.GeometryRevision;
        }
        else DrawBorder();
    }

    private void Border(float size)
    {
        outline.Clear();
        outlineArea = null;
        foreach (var cell in cells)
        {
            Edge(cell, Vector2Int.down, Vector2Int.right, Vector2Int.zero);
            Edge(cell, Vector2Int.up, Vector2Int.right, Vector2Int.up);
            Edge(cell, Vector2Int.left, Vector2Int.up, Vector2Int.zero);
            Edge(cell, Vector2Int.right, Vector2Int.up, Vector2Int.right);
        }
        cells.Clear();
        outlineArea = Area;
        DrawBorder();

        // 相邻的直线段合成一笔，避免大块疆域逐格生成图元。
        void Edge(Vector2Int cell, Vector2Int normal, Vector2Int axis, Vector2Int offset)
        {
            if (cells.Contains(cell + normal)) return;
            var prior = cell - axis;
            if (cells.Contains(prior) && !cells.Contains(prior + normal)) return;
            var end = cell + axis;
            while (cells.Contains(end) && !cells.Contains(end + normal)) end += axis;
            Vector2 a = (Vector2)(cell + offset) * size, b = (Vector2)(end + offset) * size;
            outline.Add((a, b));
            Expand(a, b);
        }
    }

    private void DrawBorder()
    {
        Area = outlineArea;
        foreach (var edge in outline) Line(edge.a, edge.b, UiJournal.Style.Gold);
    }

    /// <summary>从真实地块序列读取轨道或灵脉，合并相同方向的相邻地块。</summary>
    internal void Path(IEnumerable<int> tiles, Color color)
    {
        Vector2 start = default, last = default, step = default;
        bool first = true;
        foreach (int id in tiles)
        {
            if ((uint)id >= World.world.tiles_list.Length) continue;
            Vector2 point = World.world.tiles_list[id].posV3 + new Vector3(.5f, .5f);
            if (first) { first = false; start = last = point; continue; }
            if (point == last) continue;
            Expand(last, point);
            if (point - last != step && last != start)
            {
                Line(start, last, color, 2.2f);
                start = last;
            }
            step = point - last;
            last = point;
        }
        if (start != last) Line(start, last, color, 2.2f);
    }

    private void Expand(Vector2 a, Vector2 b)
    {
        Rect bounds = Area ?? new Rect(a, Vector2.zero);
        bounds.min = Vector2.Min(bounds.min, a);
        bounds.max = Vector2.Max(bounds.max, b);
        Area = bounds;
    }

    internal void Include(Vector2 point) => Expand(point, point);
    internal void Field(Rect rect) => plots.Add(rect);
    private void Line(Vector2 a, Vector2 b, Color color, float width = 1.4f) => strokes.Add((a, b, color, width, false));
    internal void Flow(Vector2 source, Vector2 target) => strokes.Add((source, target, UiJournal.Style.Jade, 1.5f, true));

    /// <summary>与地图图钉共用同一组屏幕基准。镜头静止时无需逐点重新计算。</summary>
    internal void Project(Camera map, Camera ui)
    {
        Vector2 At(Vector3 point)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, map.WorldToScreenPoint(point), ui, out var result);
            return result;
        }
        var zero = At(Vector3.zero);
        var x = (At(Vector3.right * 128) - zero) / 128;
        var y = (At(Vector3.up * 128) - zero) / 128;
        if (zero == origin && x == horizontal && y == vertical) return;
        origin = zero;
        horizontal = x;
        vertical = y;
        SetVerticesDirty();
    }

    /// <summary>局部地图在窗口坐标中复用同一批地块与线路。</summary>
    internal void ProjectLocal(Vector2 lowerLeft, float scale)
    {
        origin = rectTransform.rect.min - lowerLeft * scale;
        horizontal = Vector2.right * scale;
        vertical = Vector2.up * scale;
        SetVerticesDirty();
    }

    internal Vector2 Position(Vector2 point) => origin + point.x * horizontal + point.y * vertical;

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var view = rectTransform.rect;
        foreach (var field in plots)
        {
            var a = Position(field.min);
            var b = Position(field.max);
            Quad(a, new Vector2(a.x, b.y), b, new Vector2(b.x, a.y), new Color32(112, 255, 180, 92));
        }
        foreach (var stroke in strokes)
        {
            var a = Position(stroke.a);
            var b = Position(stroke.b);
            if (Mathf.Max(a.x, b.x) < view.xMin || Mathf.Min(a.x, b.x) > view.xMax ||
                Mathf.Max(a.y, b.y) < view.yMin || Mathf.Min(a.y, b.y) > view.yMax) continue;
            var unit = Vector2.Perpendicular(b - a).normalized;
            Ribbon(unit * (stroke.width * .5f + .85f), new Color32(13, 25, 27, 192));
            Ribbon(unit * (stroke.width * .5f), stroke.color);
            if (stroke.directed && (b - a).sqrMagnitude > 24 * 24)
            {
                var tip = Vector2.Lerp(a, b, .62f);
                var tangent = (b - a).normalized;
                var tail = tip - tangent * 6;
                Quad(tip, tail + unit * 4, tail + tangent * 2, tail - unit * 4, UiJournal.Style.Jade);
            }
            void Ribbon(Vector2 offset, Color32 tint) => Quad(a - offset, a + offset, b + offset, b - offset, tint);
        }
        void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 tint)
        {
            int start = mesh.currentVertCount;
            if (start >= 64000) return;
            mesh.AddVert(a, tint, Vector2.zero);
            mesh.AddVert(b, tint, Vector2.zero);
            mesh.AddVert(c, tint, Vector2.zero);
            mesh.AddVert(d, tint, Vector2.zero);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }
    }
}
