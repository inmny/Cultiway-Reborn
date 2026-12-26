using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SubWorlds.Runtime;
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
    private const int Span = 12, Density = (int)WorldSpellBrush.Density, Padding = 3, Size = (Span + Padding * 2) * Density;
    private static readonly Dictionary<Vector2Int, Patch> patches = new();
    private static readonly List<Vector2Int> retired = new();
    private static double next;

    /// <summary>一次触地只选一种短时反馈，火入水优先冒汽，雷入水激起带电水花。</summary>
    private enum Motion { Ember, Discharge, Steam, Splash, Chip, Drift, Dust }

    /// <summary>每个采样点保留触地时的方向和强度，动画按世界时间独立收势。</summary>
    private readonly struct Mark(Vector2 point, Motion motion, Pigment palette, Vector2 axis, float strength, int seed, double start, float life, InkPattern pattern)
    {
        /// <summary>法术地表按接触时的材质重画。普通足迹和扬尘使用所在地表。</summary>
        internal readonly InkPattern Pattern = pattern;
        internal readonly Motion Kind = motion;
        internal readonly Pigment Palette = palette;
        internal readonly Vector2 Point = point, Axis = axis;
        internal readonly float Strength = strength, Life = life;
        internal readonly double Start = start;
        internal readonly int Seed = seed;
    }

    /// <summary>大范围接触每格一处。精确触点按半格合并，脚步和刃缘不会覆盖这一格的法术。</summary>
    private sealed class Layer
    {
        internal readonly Dictionary<(Vector2Int Cell, int Slot), Mark> Marks = new();
        private readonly List<(Vector2Int Cell, int Slot)> expired = new();
        /// <summary>每个活跃地块共用一份暂存笔画。</summary>
        private GroundInkStamp stamp;

        internal void Add(Vector2Int cell, Vector2 point, Motion motion, Pigment ink, Vector2 direction,
            float power, int seed, double now, float duration, int slot = 0, InkPattern pattern = null)
        {
            var key = (cell, slot);
            if (Marks.TryGetValue(key, out var last) && now - last.Start < .24 && last.Strength >= power) return;
            var axis = direction.sqrMagnitude > .001f ? direction.normalized : Vector2.right;
            float life = duration * (.72f + .28f * PixelMotion.Noise(seed, 1));
            Marks[key] = new(point, motion, ink, axis, power, seed, now, life, pattern);
        }

        internal void Draw(PixelWorldCanvas canvas, Vector2 centre, float halfSize, float density, double now, float detail = 1f)
        {
            foreach (var pair in Marks)
            {
                var mark = pair.Value;
                float age = (float)(now - mark.Start);
                if (age >= mark.Life) { expired.Add(pair.Key); continue; }
                // 远景只裁去装饰，隐藏的笔画仍按原来的世界时钟过期。
                if (detail <= .02f || PixelMotion.Noise(mark.Seed, 12) > detail) continue;
                Vector2 offset = (mark.Point - centre) * density;
                Vector2 pixel = new(halfSize + offset.x, halfSize - offset.y);
                if (mark.Pattern == null)
                {
                    Paint(canvas, pixel, mark, age / mark.Life);
                    continue;
                }
                float force = Clamp(Sqrt(mark.Strength), .48f, 1.38f);
                Vector2 axis = mark.Axis * (.43f * force);
                var pose = new InkPose(default, axis, Vector2.Perpendicular(axis) * .65f,
                    age, age / mark.Life, force, mark.Seed);
                (stamp ??= new GroundInkStamp()).Draw(canvas, pixel, density, mark.Pattern, pose, mark.Palette,
                    Min(.76f, force), Min(.72f * detail, 24f / Marks.Count));
            }
            foreach (var key in expired) Marks.Remove(key);
            expired.Clear();
        }
    }

    private sealed class Patch(Vector2Int origin)
    {
        internal readonly Layer Layer = new();
        internal readonly PixelWorldCanvas Canvas = new(World.world.transform, "地表余势", RenderSortingLayerNames.Objects_4, -124, Size, Size, Density);

        internal void Draw(double now, ref SpellInkView view)
        {
            var centre = (Vector2)origin + Vector2.one * (Span * .5f);
            Canvas.Clear();
            var area = new InkPose(centre, Vector2.right, Vector2.up, 0, 0, 1, 0);
            view.InView(area, default, Span * .5f + Padding, out float detail);
            Layer.Draw(Canvas, centre, Size * .5f, Density, now, detail);
            if (Layer.Marks.Count == 0) return;
            Canvas.Place(centre, false);
            Canvas.Publish();
        }
    }

    /// <summary>演武只向自己的画布和时钟提交，场地关闭后随之释放。</summary>
    internal sealed class Preview(SubWorldCombat scene)
    {
        private readonly Layer layer = new();
        internal bool Active => layer.Marks.Count > 0;
        internal void Draw(PixelWorldCanvas canvas, Vector2 centre, float halfSize, float density) =>
            layer.Draw(canvas, centre, halfSize, density, scene.Time);

        internal void Disturb(Vector2 point, Vector2 direction, float power, bool dustOnly)
        {
            Vector2Int cell = Vector2Int.FloorToInt(point);
            if (scene.Wall(cell)) return;
            Scatter(layer, cell, point, direction, power, scene.Time, scene.Wet(cell), false, false, dustOnly);
        }
    }

    private static Layer At(Vector2Int cell)
    {
        Vector2Int origin = cell / Span * Span;
        if (!patches.TryGetValue(origin, out var patch)) patches.Add(origin, patch = new(origin));
        return patch.Layer;
    }

    /// <summary>足尖、低扫和构造冲击只卷起可达地面的材料，不送进世界结算。</summary>
    internal static void Disturb(Vector2 point, Vector2 direction, float power, bool dustOnly = false)
    {
        if (!WorldInfluence.Allows(WorldImpact.Marks) || power <= 0f) return;
        var tile = GroundCoverageV4.At(point);
        if (WorldInfluence.Protected(tile) || !GroundCoverageV4.OpenGround(tile) || tile.Type.damage_units) return;
        Scatter(At(tile.pos), tile.pos, point, direction, power, World.world.getCurWorldTime(),
            WorldInfluence.IsWet(tile), tile.building?.asset.flora == true, tile.top_type == TopTileLibrary.road, dustOnly);
    }

    private static void Scatter(Layer layer, Vector2Int cell, Vector2 point, Vector2 direction, float power,
        double now, bool wet, bool leaves, bool road, bool dustOnly)
    {
        int slot = 1 + (point.x - cell.x >= .5f ? 1 : 0) + (point.y - cell.y >= .5f ? 2 : 0);
        int seed = unchecked(cell.x * 7879 + cell.y * 941 + (int)(now * 12) * 9719 + slot * 37);
        var motion = Disturbance(wet, leaves, dustOnly);
        var ink = GroundInk(motion, road);
        layer.Add(cell, point, motion, ink.Pigment, direction, power, seed, now, dustOnly ? .32f : .56f, slot);
    }

    /// <summary>破口与抛起的碎土都沿用触地时的颜色。</summary>
    internal static Ink Soil(bool road) => road
        ? new Ink("#493125", "#825d48", "#ba9577", "#e6caa9", "#d7b694", "#f6ddb8")
        : SpellSourceRuntime.Palette(Earth);

    private static Motion Disturbance(bool wet, bool leaves, bool dustOnly) =>
        wet ? Motion.Splash : leaves ? Motion.Drift : dustOnly ? Motion.Dust : Motion.Chip;

    /// <summary>异象在各自的空间和相位绘制，不向主世界的余势字典登记第二次命中。</summary>
    internal static Color ReflectedColor(bool wet, bool leaves, bool road) =>
        PixelWorldCanvas.MarkColor(GroundInk(Disturbance(wet, leaves, true), road).Ridge);

    private static Ink GroundInk(Motion motion, bool road) => motion switch
    {
        Motion.Splash => SpellSourceRuntime.Palette(Water),
        Motion.Drift => SpellSourceRuntime.Palette(Wood),
        _ => Soil(road),
    };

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
        // 在触地时固定材质和画法。地面变化后，已抛出的碎屑仍按原来的路径退去。
        var (pattern, color) = SpellSkin.Ground(material, wet);
        if (motion == Motion.Drift)
        {
            pattern = null;
            if (leaves) color = GroundInk(motion, false).Pigment;
        }
        else if (!wet && material == Earth && tile.top_type == TopTileLibrary.road)
            color = Soil(true).Pigment;
        Vector2 point = (Vector2)GroundCoverageV4.Centre(tile) +
            new Vector2(PixelMotion.Noise(seed, 2) - .5f, PixelMotion.Noise(seed, 3) - .5f) * .72f;
        At(tile.pos).Add(tile.pos, point, motion, color, direction, power, seed, now, duration, pattern: pattern);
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
        SpellInkView view = default;
        foreach (var pair in patches)
        {
            pair.Value.Draw(now, ref view);
            if (pair.Value.Layer.Marks.Count != 0) continue;
            pair.Value.Canvas.Dispose();
            retired.Add(pair.Key);
        }
        foreach (var key in retired) patches.Remove(key);
        retired.Clear();
    }

    /// <summary>脚步或刃缘扰动的水珠、石屑和叶片沿用触地时的底色。</summary>
    private static void Paint(PixelWorldCanvas canvas, Vector2 origin, in Mark mark, float age)
    {
        int seed = mark.Seed;
        var ink = mark.Palette;
        Vector2 axis = new(mark.Axis.x, -mark.Axis.y);
        var side = Vector2.Perpendicular(axis);
        float force = Clamp(Sqrt(mark.Strength), .48f, 1.38f);
        float fade = Clamp01((1f - age) * 1.7f) * Min(1f, force);
        float drift = PixelMotion.EaseOut(age);
        var basePoint = origin + axis * (drift * 4f * force);
        if (mark.Kind == Motion.Dust)
        {
            // 脚下压出短暂暗面，两缕浮尘向行进反方向散开，踏步越大拖尾越长。
            float trail = (3f + drift * 6f) * mark.Strength;
            var tail = origin + axis * trail;
            canvas.Bar(origin, tail, 2.8f * force, ink.Edge, fade * (1f - drift) * .65f);
            for (int i = -1; i <= 1; i += 2)
            {
                var offset = side * (i * (1.1f + drift * 2.8f) * force);
                canvas.Bar(basePoint + offset, tail + offset * 1.38f, 1.34f * force, ink.Core, fade * .60f);
            }
        }
        if (mark.Kind is Motion.Chip or Motion.Dust)
        {
            float size = (1.6f + 3.8f * drift) * force;
            Vector2 puff = basePoint - Vector2.up * (drift * 5f);
            float opacity = (1f - age) * fade * .44f;
            var shadow = basePoint + Vector2.up * (size * .28f);
            canvas.Disc(shadow, size * 1.13f, size * .43f, ink.Edge, opacity * .54f);
            canvas.Disc(puff, size, size * .68f, ink.Fleck, opacity);
            canvas.Disc(puff + side * (size * .48f) - Vector2.up * (size * .44f),
                size * .71f, size * .56f, "#fff1cf", opacity);
            if (mark.Kind == Motion.Dust) return;
        }
        if (mark.Kind == Motion.Splash)
        {
            float breadth = 1f + drift * 4f;
            canvas.Disc(origin, breadth, 1.2f, ink.Mid, fade * .46f);
            canvas.Disc(origin - Vector2.up * .65f, breadth * .68f, .65f, ink.Fleck, fade * .85f);
        }
        for (int i = 0; i < 2; i++)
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
                if (solid)
                {
                    size *= 1f + .24f * force;
                    canvas.Disc(foot, size * 1.3f, .65f, ink.Edge, .34f * fade);
                    canvas.Disc(point + Vector2.up * size * .35f, size, size * .74f, ink.Edge, fade * .84f);
                }
                canvas.Disc(point, size, size * .81f, solid ? ink.Base : ink.Mid, fade);
                canvas.Disc(point - Vector2.up * size * .55f, .69f * size, .58f * size, solid ? ink.Lit : ink.Core, fade);
                continue;
            }
            float sway = Sin(t * 6f + grain * 5f);
            var mote = basePoint + new Vector2(sway * travel * 3f + sideways * 7f, -lift * travel);
            canvas.Disc(mote, size * (1f + Abs(sway)), size * .78f, ink.Mid, fade);
            canvas.Disc(mote + Vector2.right * sway, size * .8f, size * .48f, ink.Fleck, fade);
        }
    }
}
