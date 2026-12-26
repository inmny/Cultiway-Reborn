using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal enum GroundSurfaceStyle { Lightning, Frost, Spring, Ember, Mud, Wet, Poison }

/// <summary>同次施放的同种地面材料共用一片覆盖，纹理只显示在有效格内。</summary>
internal sealed partial class GroundSurfaceV4 : IDisposable
{
    /// <summary>按所属场景裁减附加纹理，不修改实际覆盖的地格。</summary>
    private readonly WorldSpellBrush brush;
    private readonly Rect world;
    private readonly float density;
    private readonly GroundSurfaceStyle style;
    private readonly PixelWorldCanvas canvas;
    private readonly Dictionary<Vector2Int, int> cells = new();
    private readonly Vector2[] outline = new Vector2[8];
    private readonly List<Vector2> roundOutline = new();
    private Vector2Int low, high;
    private SpellVolume roundArea;
    private float roundInner;
    private int peak, areaCount;

    private bool IsRound => areaCount == 1 && roundArea.Round;

    private Vector2 OuterRadii
    {
        get
        {
            const float inset = .045f;
            return new Vector2(Mathf.Max(.15f, roundArea.Half.x - inset),
                Mathf.Max(.15f, roundArea.Half.y - inset));
        }
    }

    private float InnerRadius => Mathf.Min(roundInner > 0f ? roundInner + .045f : 0f,
        Mathf.Min(OuterRadii.x, OuterRadii.y) - .12f);

    internal GroundSurfaceV4(WorldSpellBrush brush, Rect world, float density, GroundSurfaceStyle style)
    {
        this.brush = brush;
        this.world = world;
        this.density = density;
        this.style = style;
        canvas = new PixelWorldCanvas(brush.Root, "地面区域", RenderSortingLayerNames.Objects_4, -102,
            Mathf.RoundToInt(world.width * density), Mathf.RoundToInt(world.height * density), density);
        canvas.Place(world.center, false);
    }

    internal void AddArea(GroundCoverageV4.Field field, float opacity, float power,
        int beat, in SpellFrame frame, bool preparing)
    {
        if (Mathf.RoundToInt(opacity * 12f) == 0) return;
        bool any = false;
        foreach (GroundCoverageV4.Site site in field.Active)
        {
            Vector2Int cell = site.Cell;
            AddCell(cell, opacity);
            if (!preparing) activeMaterialCells.Add(cell);
            any = true;
        }
        if (!any) return;
        if (areaCount++ == 0)
        {
            roundArea = field.Volume;
            roundInner = field.Inner;
        }
        materialAreas.Add(new MaterialArea(field, opacity, frame.Age, power, frame.Seed, preparing, beat));
    }

    internal void AddCell(Vector2Int cell, float opacity)
    {
        int level = Mathf.Clamp(Mathf.RoundToInt(opacity * 12f), 0, 12);
        if (level == 0) return;
        if (cells.Count == 0) low = high = cell;
        low = Vector2Int.Min(low, cell);
        high = Vector2Int.Max(high, cell);
        if (!cells.TryGetValue(cell, out int previous) || previous < level) cells[cell] = level;
        peak = Mathf.Max(peak, level);
    }

    internal bool Publish(float clock)
    {
        if (cells.Count == 0) return false;
        canvas.Clear();
        var (bed, edge) = style switch
        {
            GroundSurfaceStyle.Lightning => ("#35495d", "#769cbb"),
            GroundSurfaceStyle.Frost => ("#36566f", "#91c2d6"),
            GroundSurfaceStyle.Spring => ("#275b49", "#94bc75"),
            GroundSurfaceStyle.Ember => ("#542c27", "#ad6743"),
            GroundSurfaceStyle.Mud => ("#50352e", "#986d53"),
            _ => ("#325966", "#628d95"),
        };
        Vector2Int clipLow = low, clipHigh = high;
        if (IsRound)
        {
            Vector2 reach = Vector2.one * roundArea.Reach;
            clipLow = Vector2Int.Min(low, Vector2Int.FloorToInt((Vector2)roundArea.Centre - reach));
            clipHigh = Vector2Int.Max(high, Vector2Int.FloorToInt((Vector2)roundArea.Centre + reach));
        }
        var bounds = new RectInt(clipLow.x - 1, clipLow.y - 1, clipHigh.x - clipLow.x + 3, clipHigh.y - clipLow.y + 3);
        canvas.CutGroundCells(bounds, world.min, cells.ContainsKey);
        if (IsRound) DrawRoundBed(bed, edge);
        else DrawBed(bed, edge);
        if (style == GroundSurfaceStyle.Wet) DrawWetCurrents(clock, edge);
        else
        {
            DrawMaterial(clock, edge);
            materialAreas.Clear();
            activeMaterialCells.Clear();
        }
        canvas.Publish();
        cells.Clear();
        peak = 0;
        areaCount = 0;
        return true;
    }

    private void DrawRoundBed(string bed, string edge)
    {
        const int sides = 28;
        Vector2 centre = roundArea.Centre;
        Vector2 forward = roundArea.Forward;
        Vector2 side = new(-forward.y, forward.x);
        Vector2 radii = OuterRadii;
        float inner = InnerRadius;
        float alpha = peak / 12f;
        roundOutline.Clear();
        AppendLoop(radii, false);
        if (inner > 0f) AppendLoop(Vector2.one * inner, true);
        canvas.Poly(bed, alpha * (style == GroundSurfaceStyle.Lightning ? .17f : .64f), roundOutline);
        for (int index = 0; index < sides; index++)
        {
            float strength = .19f + .19f * Mathf.Max(0f, Mathf.Sin(Mathf.PI * 2f * index / sides));
            Line(Point(radii, index), Point(radii, index + 1), .10f, edge, alpha * strength);
        }

        void AppendLoop(Vector2 size, bool reverse)
        {
            for (int index = 0; index <= sides; index++)
                roundOutline.Add(Pixel(Point(size, reverse ? sides - index : index)));
        }

        Vector2 Point(Vector2 size, int index)
        {
            float angle = Mathf.PI * 2f * (index % sides) / sides;
            return centre + side * (Mathf.Cos(angle) * size.x) + forward * (Mathf.Sin(angle) * size.y);
        }
    }

    private void DrawBed(string bed, string edge)
    {
        for (int row = low.y; row <= high.y; row++)
        {
            for (int column = low.x; column <= high.x;)
            {
                var first = new Vector2Int(column, row);
                if (!cells.TryGetValue(first, out int level))
                {
                    column++;
                    continue;
                }
                int start = column++;
                while (column <= high.x && cells.TryGetValue(new Vector2Int(column, row), out int next) &&
                    next == level) column++;
                var last = new Vector2Int(column - 1, row);
                bool leftEdge = !cells.ContainsKey(first + Vector2Int.left), rightEdge = !cells.ContainsKey(last + Vector2Int.right);
                float bottomLeft = leftEdge && !cells.ContainsKey(first + Vector2Int.down) ? .23f : 0f;
                float bottomRight = rightEdge && !cells.ContainsKey(last + Vector2Int.down) ? .23f : 0f;
                float topLeft = leftEdge && !cells.ContainsKey(first + Vector2Int.up) ? .23f : 0f;
                float topRight = rightEdge && !cells.ContainsKey(last + Vector2Int.up) ? .23f : 0f;
                float alpha = level / 12f;
                outline[0] = Pixel(new Vector2(start + bottomLeft, row));
                outline[1] = Pixel(new Vector2(column - bottomRight, row));
                outline[2] = Pixel(new Vector2(column, row + bottomRight));
                outline[3] = Pixel(new Vector2(column, row + 1f - topRight));
                outline[4] = Pixel(new Vector2(column - topRight, row + 1f));
                outline[5] = Pixel(new Vector2(start + topLeft, row + 1f));
                outline[6] = Pixel(new Vector2(start, row + 1f - topLeft));
                outline[7] = Pixel(new Vector2(start, row + bottomLeft));
                if (style == GroundSurfaceStyle.Lightning)
                {
                    canvas.Poly(bed, alpha * .16f, outline);
                    continue;
                }
                canvas.Poly(bed, alpha * .64f, outline);
                if (leftEdge) Line(new Vector2(start + .12f, row + bottomLeft),
                    new Vector2(start + .12f, row + 1f - topLeft), .12f, edge, alpha * .49f);
                if (rightEdge) Line(new Vector2(column - .12f, row + bottomRight),
                    new Vector2(column - .12f, row + 1f - topRight), .12f, edge, alpha * .34f);
            }
        }
    }

    /// <summary>湿地水渍保留很浅的持续反光。</summary>
    private void DrawWetCurrents(float clock, string edge)
    {
        float phase = clock * .6f;
        const float amplitude = .33f;
        const float densityY = 1.13f;
        float strength = .31f * Mathf.Clamp01(peak / 8f);
        float shift = phase * densityY;
        int first = Mathf.FloorToInt((low.y - .38f - shift) / densityY);
        int last = Mathf.CeilToInt((high.y + 1.38f - shift) / densityY);
        for (int strip = first; strip <= last; strip++)
        {
            Vector2 point = Flow(low.x);
            for (int column = low.x; column <= high.x; column++)
            {
                Vector2 next = Flow(column + 1f);
                if (!TouchesSurface(column, point.y, next.y))
                {
                    point = next;
                    continue;
                }
                float shimmer = .48f + .52f * Mathf.Sin(column * .64f + strip * 1.74f - phase * 3f);
                Line(point, next, .23f, edge, strength * .48f);
                Line(point + Vector2.up * .077f, next + Vector2.up * .077f, .09f, "#b4d9d8",
                    strength * Mathf.Max(.12f, shimmer));
                point = next;
            }

            Vector2 Flow(float x) => new(x, strip * densityY + shift +
                amplitude * Mathf.Sin(x * 1.15f + strip * .72f - phase * 2.15f));
        }
    }

    private bool TouchesSurface(int column, float first, float last)
    {
        int lowRow = Mathf.FloorToInt(Mathf.Min(first, last) - .18f);
        int highRow = Mathf.FloorToInt(Mathf.Max(first, last) + .18f);
        for (int row = lowRow; row <= highRow; row++)
            if (cells.ContainsKey(new Vector2Int(column, row))) return true;
        return false;
    }

    private Vector2 Pixel(Vector2 point) => new((point.x - world.xMin) * density, (world.yMax - point.y) * density);

    private void Line(Vector2 from, Vector2 to, float width, string color, float alpha)
    {
        Vector2 delta = to - from;
        float enter = 0f, exit = 1f;
        if (!ClipAxis(from.x, delta.x, low.x, high.x + 1f, ref enter, ref exit) ||
            !ClipAxis(from.y, delta.y, low.y, high.y + 1f, ref enter, ref exit) || exit <= enter) return;
        canvas.Bar(Pixel(from + delta * enter), Pixel(from + delta * exit), width * density * .5f, color, alpha);
    }

    private static bool ClipAxis(float start, float move, float lower, float upper, ref float enter, ref float exit)
    {
        if (Mathf.Abs(move) < 1e-6f) return start >= lower && start <= upper;
        float first = (lower - start) / move, last = (upper - start) / move;
        enter = Mathf.Max(enter, Mathf.Min(first, last));
        exit = Mathf.Min(exit, Mathf.Max(first, last));
        return enter < exit;
    }

    public void Dispose() => canvas.Dispose();
}
