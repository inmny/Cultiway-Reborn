using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Core.Visuals.WorldEffects;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Content.Combat.SkillV4.SpellV4Decorations;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>独立于人物和法体寿命的地表余势。每个活跃小区共用一张像素画布。</summary>
internal static class SurfaceAftermath
{
    private const int Span = 12, Density = 14, Padding = 3, Size = (Span + Padding * 2) * Density;
    private static readonly Dictionary<Vector2Int, Patch> patches = new();
    private static readonly List<Vector2Int> retired = new();
    private static double next;

    /// <summary>保存接触当时的材质与来向，水上的热气与陆上的炭片分别绘制。</summary>
    private readonly struct Mark(string material, Vector2 axis, float strength, double start, float life, bool water, bool leaves)
    {
        internal readonly string Material = material;
        internal readonly Vector2 Axis = axis;
        internal readonly float Strength = strength, Life = life;
        internal readonly double Start = start;
        internal readonly bool Water = water, Leaves = leaves;
    }

    private sealed class Patch(Vector2Int origin)
    {
        internal readonly Dictionary<Vector2Int, Mark> Marks = new();
        internal readonly PixelWorldCanvas Canvas = new(World.world.transform, "地表余势", RenderSortingLayerNames.Objects_4, -124, Size, Size, Density);
        private readonly List<Vector2Int> expired = new();

        private static bool HasHeat(Vector2Int cell, double now) =>
            patches.TryGetValue(cell / Span * Span, out var patch) && patch.Marks.TryGetValue(cell, out var mark) &&
            mark.Material == Fire && !mark.Water && now - mark.Start < mark.Life;

        internal void Draw(double now)
        {
            Canvas.Clear();
            foreach (var pair in Marks)
            {
                var mark = pair.Value;
                float age = (float)(now - mark.Start);
                if (age >= mark.Life) { expired.Add(pair.Key); continue; }
                var cell = pair.Key - origin;
                var point = new Vector2(Padding + .5f + cell.x, Span + Padding - .5f - cell.y) * Density;
                int seed = unchecked(pair.Key.x * 7879 + pair.Key.y * 941);
                if (mark.Material == Fire && !mark.Water)
                {
                    // 借用相邻地格相连的炭层，岸边、墙面和阵形孔洞仍露出原地表。
                    float charred = Clamp01((1f - age / mark.Life) * 1.45f) * Min(1, mark.Strength) * 4.8f;
                    Canvas.Scorch(new Vector4(point.x - Density / 2, point.y - Density / 2, Density, seed),
                        new Vector4(charred, HasHeat(pair.Key + Vector2Int.left, now) ? 1 : 0,
                            HasHeat(pair.Key + Vector2Int.right, now) ? 1 : 0,
                            (HasHeat(pair.Key + Vector2Int.down, now) ? 1 : 0) + (HasHeat(pair.Key + Vector2Int.up, now) ? 2 : 0)));
                }
                Paint(Canvas, point, mark, age, seed);
            }
            foreach (var cell in expired) Marks.Remove(cell);
            expired.Clear();
            if (Marks.Count == 0) return;
            Canvas.Place((Vector2)origin + Vector2.one * (Span * .5f), false);
            Canvas.Publish();
        }
    }

    internal static void Record(WorldTile tile, string material, float power, Vector2 direction, bool wet)
    {
        if (!WorldInfluence.Allows(WorldImpact.Marks)) return;
        Vector2Int origin = tile.pos / Span * Span;
        if (!patches.TryGetValue(origin, out var patch)) patches.Add(origin, patch = new(origin));
        double now = World.world.getCurWorldTime();
        if (patch.Marks.TryGetValue(tile.pos, out var last) && now - last.Start < .24 && last.Strength > power) return;
        float life = !WorldInfluence.Allows(WorldImpact.Surface) || wet || power < .42f ? 1.15f :
            Clamp((2.8f + power * 2f) / WorldInfluence.Rules.Recovery, 1.1f, 18f);
        var axis = direction.sqrMagnitude > .001f ? direction.normalized : Vector2.right;
        patch.Marks[tile.pos] = new(material, new(axis.x, -axis.y), power, now, life, wet, tile.building?.asset.flora == true);
    }

    internal static void Clear()
    {
        foreach (var patch in patches.Values) patch.Canvas.Dispose();
        patches.Clear();
        retired.Clear();
        next = 0;
    }

    internal static void Update(double now)
    {
        if (patches.Count == 0 || now < next) return;
        next = now + .045;
        foreach (var pair in patches)
        {
            pair.Value.Draw(now);
            if (pair.Value.Marks.Count != 0) continue;
            pair.Value.Canvas.Dispose();
            retired.Add(pair.Key);
        }
        foreach (var key in retired) patches.Remove(key);
        retired.Clear();
    }

    /// <summary>地块种子固定裂纹。火星、碎片和水沫沿来向错开起落，保留暗底与受光边。</summary>
    private static void Paint(PixelWorldCanvas ink, Vector2 centre, Mark mark, float age, int seed)
    {
        bool hot = mark.Material is Fire or Lightning;
        bool spray = mark.Water || mark.Material is Water or Ice;
        bool healing = mark.Material == Wood;
        var (deep, mid, tip) = spray ? ("#245074", "#73c4d4", "#edfaff") : mark.Material switch
        {
            Fire => ("#411c23", "#cf4724", "#ffd679"),
            Lightning => ("#352038", "#896495", "#e5dafa"),
            Wood => ("#235036", "#7ec84f", "#e3fa9d"),
            Poison => ("#322439", "#745185", "#bcdf65"),
            _ => ("#392923", "#936340", "#f1ca83")
        };
        float variance = PixelMotion.Noise(seed + 3181, 17);
        centre += new Vector2(variance - .5f, PixelMotion.Noise(seed + 523, 88) - .5f) * 10f;
        float fade = (.48f + .48f * variance) * Clamp01((1f - age / mark.Life) * 1.8f) * Clamp(mark.Strength, .35f, 1f);
        Vector2 axis = mark.Axis, side = new(-axis.y, axis.x);
        if (hot && !spray)
        {
            if (variance < .73f || age > 1.75f) return;
        }
        if (spray && variance < .56f || healing && variance < .6f) return;
        for (int i = 0; i < 1 + (int)(variance * 2.5f); i++)
        {
            float grain = PixelMotion.Noise(seed, i), phase = age - .24f * grain;
            if (phase < 0) continue;
            Vector2 p = centre + side * ((grain - .5f) * 10f) + axis * ((PixelMotion.Noise(seed + 9, i) - .5f) * 8);
            float size = 1.3f + grain * 2.1f;
            Vector2 end = p + axis * size + side * (grain * 3 - 1.5f);
            if (mark.Water)
            {
                p += axis * (phase * 4);
                ink.Disc(p, size + phase * 3f, 1.15f, mid, fade * .72f);
                ink.Disc(p + Vector2.up, size * .82f, .6f, tip, fade);
            }
            else
            {
                if (!hot) ink.Disc(p, size, size * .57f, deep, fade * .58f);
                ink.Bar(p - axis * size, end, .85f, deep, fade);
                if (hot && phase < 1.4f)
                {
                    float flame = (1 - phase / 1.4f) * (3 + 6 * grain);
                    Vector2 tongue = p + new Vector2(Sin(phase * 16 + i + seed % 33) * 2, -flame);
                    ink.Bar(p, tongue, 1.1f, mid, fade * .84f);
                    ink.Bar(p, Vector2.Lerp(p, tongue, .58f), .6f, tip, fade);
                }
                ink.Bar(p, end + Vector2.up, .56f, mid, fade * (hot ? Clamp01(1.6f - phase) : .89f));
            }
            float t = phase / (.42f + .39f * grain);
            if (t >= 1) continue;
            float lift = (hot || healing ? t : 4 * t * (1 - t)) * (9 + 13 * grain);
            Vector2 air = p + axis * (t * 9) - Vector2.up * lift;
            float opacity = (1 - t * t) * fade;
            if (hot || spray || mark.Material == Wind)
                ink.Disc(air, 1 + 3 * t, 1 + 4 * t, spray ? "#dbfaff" : "#c3aa8e", opacity * .45f);
            ink.Disc(air, 1.2f, 1.8f, mark.Leaves ? "#558634" : mid, opacity);
            ink.Disc(air - Vector2.up, .8f, .8f, mark.Leaves ? "#d1eb78" : tip, opacity);
        }
    }
}
