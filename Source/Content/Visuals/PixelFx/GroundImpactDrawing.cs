using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core.PixelFx;
using Cultiway.Core.Skills.Spells;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>招式按接触方式选择的地面表现。实际地表还可以筛掉不适用的效果。</summary>
[Flags]
internal enum GroundImpactMarks
{
    Wave = 1,
    Fractures = 2,
    Dust = 4,
    Debris = 8,
    Sparks = 16,
    BladeCut = 32,
}

/// <summary>一次真实触地后的共用画法。地面留痕、离地碎屑与主体各自收尾。</summary>
internal sealed class GroundImpactDrawing : EffectInstance
{
    private const int Density = 16, Spokes = 28;
    private const float Duration = 1.12f;
    private static readonly Surface Soil = new("#392c20", "#845d3f", "#c4a172", "#d7bb8f");
    private static readonly Surface Paving = new("#393738", "#7e6e61", "#c5b4a0", "#c6ae95");
    private static readonly Surface Sand = new("#866340", "#ad8857", "#d3ad73", "#e6c793");
    private static readonly Surface Water = new("#26476a", "#418dc4", "#a4d8ea", "#a4d8ea");

    /// <summary>当地的深色、断面、亮棱和扩散尘色。</summary>
    private readonly struct Surface(string dark, string face, string rim, string dust)
    {
        internal readonly string Dark = dark, Face = face, Rim = rim, Dust = dust;
    }

    /// <summary>每个方向实际可铺到哪里，以及末端格子露出的材料。</summary>
    private readonly struct Ray(Vector2 edge, float limit, Surface material)
    {
        internal readonly Vector2 Edge = edge;
        internal readonly float Limit = limit;
        internal readonly Surface Material = material;
    }

    private readonly PixelWorldCanvas ground, air;
    private readonly Vector2 groundOrigin, airOrigin;
    private readonly GroundImpactMarks marks;
    private readonly int seed;
    private readonly double began;
    private readonly Ray[] rays = new Ray[Spokes];
    private readonly float span;
    private float age;

    /// <summary>从已确认的触地开始。范围沿来向和横向取游戏实际使用的半径。</summary>
    /// <param name="contact">已确定的触地点与朝向。</param>
    /// <param name="half">沿来向的半径与横向半径。</param>
    /// <param name="marks">招式选择的地表效果。</param>
    /// <param name="seed">使同一次冲击的细节保持连贯。</param>
    /// <param name="allows">此次施放的任务范围检查。</param>
    internal static void Play(in SpellEvent contact, Vector2 half, GroundImpactMarks marks, int seed,
        Func<Vector2, bool> allows = null)
    {
        if (contact.Kind != SpellEventKind.Ground || half.x <= 0f || half.y <= 0f) return;
        Vector2 point = contact.Point;
        WorldTile tile = GroundCoverageV4.At(point);
        bool water = tile?.Type is { liquid: true, lava: false };
        if ((!water && !GroundCoverageV4.OpenGround(tile)) || allows?.Invoke(point) == false) return;
        if (water) marks &= GroundImpactMarks.Wave;
        else if (tile.Type == TileLibrary.sand) marks &= ~(GroundImpactMarks.Fractures | GroundImpactMarks.Debris);
        if (marks == 0) return;
        PixelFxPresentation.Play(new GroundImpactDrawing(contact, half, marks, seed, water, allows));
    }

    /// <summary>触地时只采一次可达地面。后续每帧用同一批边界与材料推进余势。</summary>
    private GroundImpactDrawing(in SpellEvent contact, Vector2 half, GroundImpactMarks marks, int seed,
        bool water, Func<Vector2, bool> allows)
    {
        this.marks = marks;
        this.seed = seed;
        Vector2 centre = contact.Point;
        Vector2 forward = contact.DirectionOr(Vector2.right).normalized;
        began = World.world.getCurWorldTime();
        span = Max(half.x, half.y);
        Vector2 across = Vector2.Perpendicular(forward);
        Surface first = Material(GroundCoverageV4.At(centre));
        for (int index = 0; index < Spokes; index++)
        {
            float angle = index * (2f * PI / Spokes);
            Vector2 edge = forward * (Cos(angle) * half.x) + across * (Sin(angle) * half.y);
            float last = 0f;
            Surface color = first;
            int steps = Max(1, CeilToInt(edge.magnitude / .21f));
            for (int step = 1; step <= steps; step++)
            {
                float at = (float)step / steps;
                Vector2 point = centre + edge * at;
                WorldTile tile = GroundCoverageV4.At(point);
                bool open = water ? tile?.Type is { liquid: true, lava: false } : GroundCoverageV4.OpenGround(tile);
                if (!open || allows?.Invoke(point) == false) break;
                last = at;
                color = Material(tile);
            }
            rays[index] = new Ray(edge, last, color);
        }

        Transform root = PixelWorldCast.WorldEffectRoot(World.world);
        int side = CeilToInt((2f * span + .7f) * Density);
        int airSide = CeilToInt((2f * span + 3.2f) * Density);
        groundOrigin = Vector2.one * (side * .5f);
        airOrigin = Vector2.one * (airSide * .5f);
        ground = new PixelWorldCanvas(root, "触地 · 冲击波与裂痕", RenderSortingLayerNames.Objects_4, -101,
            side, side, Density);
        air = new PixelWorldCanvas(root, "触地 · 尘土与碎屑", RenderSortingLayerNames.EffectsTop_5, 2,
            airSide, airSide, Density);
        ground.Place(centre, false);
        air.Place(centre + Vector2.up * contact.Point.z, false);
    }

    public override void Update(double time) => age = Max(0f, (float)(time - began));

    public override bool Completed => age >= Duration;

    /// <summary>先画只扩开一次的浅冲击沿，再画原位裂纹与抛离地面的材料。</summary>
    public override void Draw(List<PixelDraw> output)
    {
        ground.Clear();
        air.Clear();
        if (Has(GroundImpactMarks.Wave) && age < .42f) DrawWave();
        if (Has(GroundImpactMarks.BladeCut)) DrawCut();
        for (int index = 0; index < Spokes; index++)
        {
            Ray ray = rays[index];
            if (ray.Limit < .08f) continue;
            if (Has(GroundImpactMarks.Fractures) && index % 4 == (index / 4) % 3) DrawFracture(ray, index);
            if (Has(GroundImpactMarks.Dust) && index % 2 == 0) DrawDust(ray, index);
            if (Has(GroundImpactMarks.Debris) && index % 3 == 1) DrawChip(ray, index);
            if (Has(GroundImpactMarks.Sparks) && index % 3 != 1) DrawSpark(ray, index);
        }
        ground.Publish();
        air.Publish();
    }

    /// <summary>一道向外退光的窄边。遇到不通的方向就断开。</summary>
    private void DrawWave()
    {
        float front = Lerp(.22f, 1f, PixelMotion.EaseOut(age / .39f));
        float fade = 1f - InverseLerp(.07f, .42f, age);
        for (int index = 0; index < Spokes; index++)
        {
            Ray ray = rays[index], next = rays[(index + 1) % Spokes];
            if (front > Min(ray.Limit, next.Limit) || (index + seed) % 8 == 0) continue;
            Vector2 a = Bed(ray.Edge * front), b = Bed(next.Edge * front);
            ground.Bar(a, b, Lerp(1.15f, 2.2f, fade), ray.Material.Dark, fade * .59f);
            ground.Bar(a, Vector2.Lerp(a, b, .81f), .67f, ray.Material.Rim, fade * .74f);
        }
    }

    /// <summary>粗裂口先撑开，中段露出一面土棱，末梢分叉后和落点一起淡去。</summary>
    private void DrawFracture(in Ray ray, int index)
    {
        float noise = Grain(index + 51);
        float progress = PixelMotion.EaseOut(Clamp01((age - index % 3 * .013f) / .20f));
        if (progress <= 0f) return;
        float remain = 1f - InverseLerp(.63f, Duration, age);
        float length = Lerp(.33f, .91f, noise * noise) * (index % 3 == 0 ? 1f : .86f);
        Vector2 trace = ray.Edge * (Min(ray.Limit, length) * progress);
        Vector2 side = Vector2.Perpendicular(trace) * (index % 2 == 0 ? 1 : -1);
        Vector2 start = Bed(trace * .045f), heel = Bed(trace * .16f - side * .075f);
        Vector2 split = Bed(trace * .34f + side * Lerp(.07f, .18f, Grain(index + 52)));
        Vector2 seam = Bed(trace * .49f + side * .06f);
        Vector2 bend = Bed(trace * .70f - side * Lerp(.04f, .11f, noise));
        Vector2 tip = Bed(trace * .86f + side * .017f), end = Bed(trace - side * .035f);
        float width = Lerp(1.15f, 3.35f, InverseLerp(.5f, 5.5f, span)) * Lerp(.80f, 1.36f, noise);
        ground.Bar(start, heel, width, ray.Material.Dark, remain);
        ground.Bar(heel, split, width * .94f, ray.Material.Dark, remain);
        ground.Bar(split, seam, width * .70f, ray.Material.Dark, remain);
        ground.Bar(seam, bend, width * .66f, ray.Material.Dark, remain);
        ground.Bar(bend, tip, width * .39f, ray.Material.Dark, remain * .95f);
        ground.Bar(tip, end, width * .27f, ray.Material.Dark, remain * .80f);
        Vector2 rim = side.normalized * (width * 1.53f);
        ground.Poly(ray.Material.Face, remain * .91f, heel, split, Vector2.Lerp(heel, split, .71f) + rim);
        ground.Poly(ray.Material.Face, remain * .85f, split, seam, Vector2.Lerp(split, seam, .61f) + rim * .71f);
        ground.Bar(heel + rim * .41f, split + rim * .57f, .74f, ray.Material.Rim, remain * .64f);
        if (progress > .43f)
        {
            Vector2 fork = Bed(trace * .64f + side * .23f);
            ground.Bar(split, fork, width * .37f, ray.Material.Dark, remain * .93f);
            ground.Bar(fork, Bed(trace * .76f + side * .21f), width * .23f, ray.Material.Dark, remain * .81f);
        }
    }

    /// <summary>窄落刃沿真实刃口留下切线，冷钢与火星共用这条轴。</summary>
    private void DrawCut()
    {
        Ray left = rays[Spokes / 2], right = rays[0];
        Vector2 a = Bed(left.Edge * left.Limit), b = Bed(right.Edge * right.Limit);
        float linger = 1f - InverseLerp(.24f, .65f, age);
        float flash = 1f - InverseLerp(.023f, .15f, age);
        if (linger > 0f) ground.Bar(a, b, 2f, left.Material.Dark, linger);
        if (flash > 0f) ground.Bar(a, b, .86f, "#ffeac3", flash);
    }

    /// <summary>黄尘从近低处翻出，厚根渐渐变淡，上层的尘片晚一些退掉。</summary>
    private void DrawDust(in Ray ray, int index)
    {
        float noise = Grain(index + 27);
        float phase = (age - Lerp(.052f, .19f, noise)) / Lerp(.44f, .71f, noise);
        if (phase is < 0f or >= 1f) return;
        float drift = PixelMotion.EaseOut(phase);
        float fade = InverseLerp(0f, .15f, phase) * (1f - InverseLerp(.32f, 1f, phase));
        float travel = Lerp(.42f, .82f, Grain(index + 36));
        Vector2 foot = ray.Edge * (ray.Limit * Lerp(travel * .41f, travel, drift));
        float height = Lerp(.042f, Lerp(.32f, .90f, noise), drift) * Lerp(.67f, 1f, InverseLerp(1f, 3f, span));
        float size = Lerp(3.2f, 15.4f, InverseLerp(.62f, 5.5f, span)) * Lerp(.76f, 1.37f, noise) * Lerp(.61f, 1.75f, drift);
        Vector2 p = Lift(foot, height), outward = Plane(ray.Edge.normalized).normalized;
        ground.Disc(Bed(foot), size * 1.09f, size * .34f, ray.Material.Dust, fade * .28f);
        air.Disc(p - outward * size * .42f + new Vector2(0f, size * .25f),
            size * .95f, size * .37f, ray.Material.Face, fade * .45f);
        air.Disc(p, size * .82f, size * .52f, ray.Material.Dust, fade * .54f);
        air.Disc(p + outward * size * .54f + new Vector2(0f, -size * .26f),
            size * .58f, size * .37f, ray.Material.Dust, fade * .37f);
        air.Disc(p - outward * size * .34f + new Vector2(0f, -size * .43f),
            size * .46f, size * .38f, ray.Material.Dust, fade * .28f);
    }

    /// <summary>碎块用实色断面与亮棱，按不同高度和时差落回地表。</summary>
    private void DrawChip(in Ray ray, int index)
    {
        float noise = Grain(index + 71);
        float phase = (age - Lerp(.014f, .094f, noise)) / Lerp(.36f, .58f, noise);
        if (phase is < 0f or >= 1f) return;
        float fade = 1f - InverseLerp(.59f, 1f, phase);
        float peak = Lerp(.20f, .91f, noise) * Lerp(.64f, 1f, InverseLerp(1f, 3f, span));
        Vector2 foot = ray.Edge * (ray.Limit * Lerp(.20f, .89f, PixelMotion.EaseOut(phase)));
        Vector2 p = Lift(foot, peak * 4f * phase * (1f - phase));
        float size = Lerp(1.8f, 5.4f, noise) * Lerp(.65f, 1.45f, InverseLerp(.8f, 5f, span));
        float lean = Cos(phase * 9f + index);
        Vector2 tip = p + new Vector2(size, size * .26f * lean);
        Vector2 high = p + new Vector2(size * .17f * lean, -size * .65f);
        ground.Disc(Bed(foot), size * .65f, size * .30f, ray.Material.Dark, fade * .58f);
        air.Poly(ray.Material.Dark, fade, high, tip, p + new Vector2(-size * .24f, size * .38f),
            p + new Vector2(-size * .57f, 0f));
        air.Poly(ray.Material.Face, fade, high, tip, p);
        air.Bar(high, Vector2.Lerp(high, tip, .73f), .63f, ray.Material.Rim, fade * .93f);
    }

    /// <summary>明确选了金属接触时才画短促的暖火星。</summary>
    private void DrawSpark(in Ray ray, int index)
    {
        float noise = Grain(index + 107);
        float phase = (age - Lerp(0f, .045f, noise)) / Lerp(.12f, .23f, noise);
        if (phase is < 0f or >= 1f) return;
        Vector2 foot = ray.Edge * (ray.Limit * Lerp(.24f, .95f, PixelMotion.EaseOut(phase)));
        float height = Lerp(.09f, .40f, noise) * 4f * phase * (1f - phase);
        Vector2 end = Lift(foot, height);
        Vector2 start = end - Plane(ray.Edge.normalized * Lerp(.13f, .034f, phase) + Vector2.up * .04f);
        float fade = 1f - phase;
        air.Bar(start, end, 1.12f, "#df783d", fade);
        air.Bar(Vector2.Lerp(start, end, .45f), end, .61f, "#fff1bd", fade);
    }

    private bool Has(GroundImpactMarks mark) => (marks & mark) != 0;
    private float Grain(int index) => PixelMotion.Noise(seed, index);
    private static Surface Material(WorldTile tile) => tile.Type.liquid ? Water :
        tile.top_type == TopTileLibrary.road ? Paving : tile.Type == TileLibrary.sand ? Sand : Soil;
    private static Vector2 Plane(Vector2 offset) => new(offset.x * Density, -offset.y * Density);
    private Vector2 Bed(Vector2 offset) => groundOrigin + Plane(offset);
    private Vector2 Lift(Vector2 offset, float height) => airOrigin + Plane(offset + Vector2.up * height);

    public override void Dispose()
    {
        ground.Dispose();
        air.Dispose();
    }
}
