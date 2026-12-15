using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Core.Visuals.WorldEffects;
using PixelFx;
using Ink = Cultiway.Content.Combat.SkillV4.SpellSourceRuntime.Ink;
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

    /// <summary>一次触地只选一种短时反馈，火入水优先冒汽，雷入水激起带电水花。</summary>
    private enum Motion { Ember, Discharge, Steam, Splash, Chip, Drift }

    /// <summary>每个采样点保留触地时的方向和强度，动画按世界时间独立收势。</summary>
    private readonly struct Mark(Motion motion, Ink palette, Vector2 axis, float strength, int seed, double start, float life)
    {
        internal readonly Motion Kind = motion;
        internal readonly Ink Palette = palette;
        internal readonly Vector2 Axis = axis;
        internal readonly float Strength = strength, Life = life;
        internal readonly double Start = start;
        internal readonly int Seed = seed;
    }

    private sealed class Patch(Vector2Int origin)
    {
        internal readonly Dictionary<Vector2Int, Mark> Marks = new();
        internal readonly PixelWorldCanvas Canvas = new(World.world.transform, "地表余势", RenderSortingLayerNames.Objects_4, -124, Size, Size, Density);
        private readonly List<Vector2Int> expired = new();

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
                Paint(Canvas, point, mark, age / mark.Life);
            }
            foreach (var cell in expired) Marks.Remove(cell);
            expired.Clear();
            if (Marks.Count == 0) return;
            Canvas.Place((Vector2)origin + Vector2.one * (Span * .5f), false);
            Canvas.Publish();
        }
    }

    /// <summary>只为被选中的真实接触格申请画布。采样仅影响飞屑，原版地块逐格结算。</summary>
    internal static void Record(WorldTile tile, string material, float power, Vector2 direction, bool wet)
    {
        if (!WorldInfluence.Allows(WorldImpact.Marks) || power <= 0f) return;
        bool leaves = tile.building?.asset.flora == true;
        var motion = (material, wet) switch
        {
            (Fire, true) => Motion.Steam,
            (_, true) or (Water, _) => Motion.Splash,
            (Lightning, _) => Motion.Discharge,
            (Fire, _) => Motion.Ember,
            (Wood or Wind or Poison or Yin or Yang or SpellV4Decorations.Time, _) => Motion.Drift,
            _ when leaves => Motion.Drift,
            _ => Motion.Chip,
        };
        var (density, duration) = motion switch
        {
            Motion.Discharge => (.18f, .43f),
            Motion.Ember => (.36f, 1.08f),
            Motion.Steam => (.38f, .88f),
            Motion.Splash => (.48f, .69f),
            Motion.Drift => (.31f, 1.02f),
            _ => (.42f, .65f),
        };
        double now = World.world.getCurWorldTime();
        int seed = unchecked(tile.x * 7879 + tile.y * 941 + (int)(now * 12) * 9719);
        if (PixelMotion.Noise(seed, 0) >= density * Clamp(power, .45f, 1.2f)) return;
        Vector2Int origin = tile.pos / Span * Span;
        if (!patches.TryGetValue(origin, out var patch)) patches.Add(origin, patch = new(origin));
        if (patch.Marks.TryGetValue(tile.pos, out var last) && now - last.Start < .24 && last.Strength >= power) return;
        var color = motion switch
        {
            Motion.Steam => Ice,
            Motion.Splash when material != Lightning => Water,
            Motion.Drift when leaves => Wood,
            _ => material,
        };
        var axis = direction.sqrMagnitude > .001f ? direction.normalized : Vector2.right;
        float life = duration * (.72f + .28f * PixelMotion.Noise(seed, 1));
        patch.Marks[tile.pos] = new(motion, SpellSourceRuntime.Palette(color), new(axis.x, -axis.y), power, seed, now, life);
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

    /// <summary>从格内错开的触点起动。轻的灰烬随热气上浮，水珠和石屑先飞出再落回地面。</summary>
    private static void Paint(PixelWorldCanvas canvas, Vector2 centre, in Mark mark, float age)
    {
        int seed = mark.Seed;
        var ink = mark.Palette;
        var axis = mark.Axis;
        var side = Vector2.Perpendicular(axis);
        var origin = centre + new Vector2(PixelMotion.Noise(seed, 2) - .5f, PixelMotion.Noise(seed, 3) - .5f) * 10f;
        float force = Clamp(Sqrt(mark.Strength), .48f, 1.38f);
        float fade = Clamp01((1f - age) * 1.7f) * Min(1f, force);
        float drift = PixelMotion.EaseOut(age);
        var basePoint = origin + axis * (drift * 4f * force);
        if (mark.Kind == Motion.Steam || mark.Kind == Motion.Chip || mark.Kind == Motion.Ember)
        {
            bool steam = mark.Kind == Motion.Steam;
            float size = (1.6f + 3.8f * drift) * force;
            Vector2 puff = basePoint - Vector2.up * (drift * (steam ? 12f : 5f));
            float opacity = (1f - age) * fade * (steam ? .58f : .27f);
            canvas.Disc(puff, size, size * .68f, steam ? ink.Face : "#b89c7a", opacity);
            canvas.Disc(puff + side * (size * .48f) - Vector2.up * (size * .44f),
                size * .71f, size * .56f, steam ? ink.Flash : "#ead7af", opacity);
            if (steam) return;
        }
        if (mark.Kind == Motion.Splash)
        {
            float breadth = 1f + drift * 4f;
            canvas.Disc(origin, breadth, 1.2f, ink.Face, fade * .46f);
            canvas.Disc(origin - Vector2.up * .65f, breadth * .68f, .65f, ink.Wisp, fade * .85f);
        }
        int count = mark.Kind == Motion.Discharge ? 1 : 2;
        for (int i = 0; i < count; i++)
        {
            float grain = PixelMotion.Noise(seed, 4 + i);
            float delay = .18f * i + .1f * grain;
            float t = (age - delay) / (1f - delay);
            if (t <= 0f) continue;
            float sideways = PixelMotion.Noise(seed, 6 + i) - .5f;
            float lift = (5f + grain * 8f) * force;
            float travel = PixelMotion.EaseOut(t);
            float size = (.85f + grain * .75f) * (1f - .56f * t);
            var foot = origin + (axis * (4f + 5f * grain) + side * (sideways * 14f)) * (force * travel);
            if (mark.Kind is Motion.Chip or Motion.Splash)
            {
                var point = foot - Vector2.up * (4f * t * (1f - t) * lift);
                bool solid = mark.Kind == Motion.Chip;
                if (solid) canvas.Disc(foot, size * 1.3f, .65f, ink.Deep, .34f * fade);
                canvas.Disc(point, size, size * .81f, solid ? ink.Belly : ink.Face, fade);
                canvas.Disc(point - Vector2.up * size * .55f, .69f * size, .58f * size, solid ? ink.Ridge : ink.Flash, fade);
                continue;
            }
            if (mark.Kind == Motion.Discharge)
            {
                // 电火在触点附近跳两次，第二次只留一粒冷光。
                float pulse = Max(0f, 1f - Abs(t - .21f) * 4.5f) + .58f * Max(0f, 1f - Abs(t - .64f) * 6f);
                canvas.Disc(foot, 2.7f, 1.6f, ink.Face, pulse * .54f);
                canvas.Disc(foot, 1.05f, .92f, ink.Flash, pulse);
                continue;
            }
            float sway = Sin(t * 6f + grain * 5f);
            var mote = basePoint + new Vector2(sway * travel * 3f + sideways * 7f, -lift * travel);
            if (mark.Kind == Motion.Ember)
            {
                canvas.Disc(mote, size * 1.75f, size * 1.55f, ink.Face, fade * .65f);
                canvas.Disc(mote, size * .72f, size, t < .52f ? ink.Wisp : ink.Ridge, fade);
            }
            else
            {
                canvas.Disc(mote, size * (1f + Abs(sway)), size * .78f, ink.Face, fade);
                canvas.Disc(mote + Vector2.right * sway, size * .8f, size * .48f, ink.Wisp, fade);
            }
        }
    }
}
