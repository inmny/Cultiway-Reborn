using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal enum GroundSurfaceStyle { Lightning, Frost, Spring, Ember, Mud, Wet }

/// <summary>同次施放的同种地面材料共用一片覆盖，纹理只显示在有效格内。</summary>
internal sealed partial class GroundSurfaceV4 : IDisposable
{
    private readonly struct Pulse(SpellVolume area, float power, int section, int sections)
    {
        internal readonly SpellVolume Area = area;
        internal readonly float Power = power;
        internal readonly int Section = section, Sections = sections;
    }

    private readonly Rect world;
    private readonly float density;
    private readonly GroundSurfaceStyle style;
    private readonly PixelWorldCanvas canvas;
    private readonly Dictionary<Vector2Int, int> cells = new();
    private readonly List<Pulse> pulses = new();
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
            float inset = HasMaterial ? .045f : .22f;
            return new Vector2(Mathf.Max(.15f, roundArea.Half.x - inset),
                Mathf.Max(.15f, roundArea.Half.y - inset));
        }
    }

    private float InnerRadius => Mathf.Min(roundInner > 0f ? roundInner + (HasMaterial ? .045f : .19f) : 0f,
        Mathf.Min(OuterRadii.x, OuterRadii.y) - .12f);

    internal GroundSurfaceV4(Transform root, Rect world, float density, GroundSurfaceStyle style)
    {
        this.world = world;
        this.density = density;
        this.style = style;
        canvas = new PixelWorldCanvas(root, "地面区域", RenderSortingLayerNames.Objects_4, -102,
            Mathf.RoundToInt(world.width * density), Mathf.RoundToInt(world.height * density), density);
        canvas.Place(world.center, false);
    }

    internal void AddArea(WorldSpellCast cast, SpellVolume area, float inner, float opacity, float power,
        int section, int sections, in SpellFrame frame, bool preparing)
    {
        bool any = false;
        foreach (WorldTile tile in GroundCoverageV4.Cells(cast, area, inner, clip: true))
        {
            Vector2Int cell = new(tile.x, tile.y);
            AddCell(cell, opacity);
            if (HasMaterial && !preparing && cells.ContainsKey(cell)) activeMaterialCells.Add(cell);
            any = true;
        }
        if (!any || opacity < 1f / 24f) return;
        if (areaCount++ == 0)
        {
            roundArea = area;
            roundInner = inner;
        }
        if (HasMaterial)
            materialAreas.Add(new MaterialArea(area, inner, opacity, frame.Age, power, frame.Seed, preparing));
        else if (power > .01f)
            pulses.Add(new Pulse(area, power, section, sections));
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
        var (bed, edge, light) = style switch
        {
            GroundSurfaceStyle.Lightning => ("#22476c", "#599bce", "#d8f8ff"),
            GroundSurfaceStyle.Frost => ("#36566f", "#91c2d6", "#e1faff"),
            GroundSurfaceStyle.Spring => ("#275b49", "#94bc75", "#fbf3b6"),
            GroundSurfaceStyle.Ember => ("#613527", "#d4723b", "#ffbf6a"),
            GroundSurfaceStyle.Mud => ("#684831", "#a27a56", "#d1ac78"),
            _ => ("#325966", "#628d95", "#b4d9d8"),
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
        if (HasMaterial)
        {
            DrawMaterial(clock, edge);
            materialAreas.Clear();
            activeMaterialCells.Clear();
        }
        else if (style == GroundSurfaceStyle.Lightning)
            foreach (Pulse pulse in pulses) DrawLightning(pulse, edge, light);
        else
            DrawCurrents(clock, edge, light);
        canvas.Publish();
        cells.Clear();
        pulses.Clear();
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
        canvas.Poly(bed, alpha * .64f, roundOutline);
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
                canvas.Poly(bed, alpha * .64f, outline);
                if (leftEdge) Line(new Vector2(start + .12f, row + bottomLeft),
                    new Vector2(start + .12f, row + 1f - topLeft), .12f, edge, alpha * .49f);
                if (rightEdge) Line(new Vector2(column - .12f, row + bottomRight),
                    new Vector2(column - .12f, row + 1f - topRight), .12f, edge, alpha * .34f);
            }
        }
    }

    private void DrawLightning(Pulse pulse, string edge, string light)
    {
        Vector2 forward = pulse.Area.Forward;
        Vector2 side = new(-forward.y, forward.x);
        Vector2 origin = (Vector2)pulse.Area.Centre - forward * pulse.Area.Half.y;
        float length = pulse.Area.Half.y * 2f;
        float sectionLength = length / pulse.Sections;
        for (int index = 0; index < pulse.Sections; index++)
        {
            bool live = index == pulse.Section;
            float from = index * sectionLength;
            Vector2 start = origin + forward * from;
            Vector2 bend = start + forward * (sectionLength * .42f) + side * (index % 2 == 0 ? .38f : -.38f);
            Vector2 end = start + forward * sectionLength;
            float strength = live ? pulse.Power : .17f * Mathf.Clamp01(peak / 8f);
            Line(start, bend, live ? .42f : .18f, edge, strength * .68f);
            Line(bend, end, live ? .42f : .18f, edge, strength * .68f);
            if (!live) continue;
            Line(start, bend, .145f, light, strength * .95f);
            Line(bend, end, .145f, light, strength * .95f);
            Line(bend, bend + forward * .63f - side * .66f, .13f, light, strength * .63f);
        }
    }

    private void DrawCurrents(float clock, string edge, string light)
    {
        float power = 0f, phase = clock * .6f;
        foreach (Pulse pulse in pulses)
            power = Mathf.Max(power, pulse.Power);
        const float amplitude = .33f;
        float densityY = style is GroundSurfaceStyle.Wet ? 1.13f : .86f;
        float strength = (style is GroundSurfaceStyle.Wet ? .31f : .20f + .41f * power) * Mathf.Clamp01(peak / 8f);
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
                Line(point + Vector2.up * .077f, next + Vector2.up * .077f, .09f, light,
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
        if (!IsRound || HasMaterial)
        {
            Stroke(enter, exit);
            return;
        }

        if (!EllipseSpan(from, delta, OuterRadii, out float outerEnter, out float outerExit)) return;
        enter = Mathf.Max(enter, outerEnter);
        exit = Mathf.Min(exit, outerExit);
        float inner = InnerRadius;
        if (inner > 0f && EllipseSpan(from, delta, Vector2.one * inner, out float innerEnter, out float innerExit))
        {
            Stroke(enter, Mathf.Min(exit, innerEnter));
            Stroke(Mathf.Max(enter, innerExit), exit);
        }
        else Stroke(enter, exit);

        void Stroke(float start, float end)
        {
            if (end <= start) return;
            canvas.Bar(Pixel(from + delta * start), Pixel(from + delta * end), width * density * .5f, color, alpha);
        }
    }

    private bool EllipseSpan(Vector2 start, Vector2 travel, Vector2 radii, out float enter, out float exit)
    {
        Vector2 forward = roundArea.Forward;
        Vector2 side = new(-forward.y, forward.x);
        Vector2 offset = start - (Vector2)roundArea.Centre;
        Vector2 local = new(Vector2.Dot(offset, side) / radii.x, Vector2.Dot(offset, forward) / radii.y);
        Vector2 move = new(Vector2.Dot(travel, side) / radii.x, Vector2.Dot(travel, forward) / radii.y);
        float length = move.sqrMagnitude, projection = Vector2.Dot(local, move);
        float discriminant = projection * projection - length * (local.sqrMagnitude - 1f);
        enter = exit = 0f;
        if (discriminant < 0f || length < 1e-7f) return false;
        float root = Mathf.Sqrt(discriminant);
        enter = (-projection - root) / length;
        exit = (-projection + root) / length;
        return true;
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
