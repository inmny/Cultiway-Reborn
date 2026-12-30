using System;
using Cultiway.Const;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Content.Combat.BasicSpells.FirePillarCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>地面的热缝和空中的喷焰共用同一柱脚。背景火纹按时间共享，火星和裂口按阵位变化。</summary>
internal sealed class FirePillarDrawing(Transform root, int seed) : IDisposable
{
    private const int Density = 12;
    private const string Rust = "#96242A", Orange = "#FF791B", Honey = "#FFE989", White = "#FFFAD7";
    private PixelWorldCanvas ground, air, sparks;
    private int detail;
    private float Unit => Density * detail;
    private Vector2 Foot => Vector2.one * (2f * Unit);

    /// <summary>预警沿真实作用圈亮起，中心先透出几缕火星。</summary>
    internal void Prepare(Vector2 point, float scale, float progress)
    {
        BeginGround(point, scale, (progress - 1f) * WarningTime);
        float radius = Radius * Unit;
        ground.SpellInk(PixelSpellInk.PillarWarning,
            new Rect(Foot - Vector2.one * radius, Vector2.one * (2f * radius)),
            new Vector4(Foot.x, Foot.y, radius, progress), default);
        Heat(progress * progress * .68f, progress - 1f);
        ground.Publish();
    }

    private void BeginGround(Vector2 point, float scale, float elapsed)
    {
        ground ??= PixelWorldCanvas.ForExtent(root, "炎柱 · 地火", RenderSortingLayerNames.Objects_4,
            -105, 4 * Density, Density, scale, out detail);
        ground.Place(point, (seed & 2) != 0);
        ground.SetWorldScale(scale / detail);
        ground.Clear(FirePillarFlame.Hearth(elapsed, detail));
    }

    /// <summary>离手后按世界时间上冲。作用时点过后断流，剩余热气、碎焰与余烬各自消散。</summary>
    internal void Draw(Vector2 point, float scale, float heightScale, float elapsed)
    {
        float age = elapsed - RiseTime;
        float rise = Clamp01(elapsed / RiseTime);
        BeginGround(point, scale, elapsed);
        Heat((.62f + .38f * rise) * (1f - SmoothStep(0f, 1f, age / .48f)), elapsed);
        ground.Publish();

        air ??= new PixelWorldCanvas(root, "炎柱 · 喷焰", RenderSortingLayerNames.Objects_4, -85,
            4 * Density * detail, 5 * Density * detail, Density);
        sparks ??= new PixelWorldCanvas(root, "炎柱 · 飞火", RenderSortingLayerNames.EffectsTop_5, 1,
            4 * Density * detail, 5 * Density * detail, Density);
        var centre = point + Vector2.up * (1.5f * heightScale);
        air.Place(centre, (seed & 1) != 0);
        sparks.Place(centre, (seed & 1) != 0);
        air.SetWorldScale(scale / detail, heightScale / detail);
        sparks.SetWorldScale(scale / detail, heightScale / detail);
        air.Clear(FirePillarFlame.At(elapsed, detail));
        sparks.Clear();
        air.Bind(WorldPlane.Upright(point.y + .02f));
        sparks.Bind(WorldPlane.Upright(point.y - .02f));
        Embers(elapsed, scale);
        air.Publish();
        sparks.Publish();
    }

    private void Heat(float intensity, float time)
    {
        if (intensity <= 0f) return;
        float radius = Radius * Unit * 1.48f;
        ground.PillarGlow(new Vector4(Foot.x, Foot.y, radius, radius * .87f), intensity, time);
    }

    /// <summary>从柱脚甩出的碎火走低抛线，火冠脱出的余烬向上飘。每粒只随这一柱的时钟运动。</summary>
    private void Embers(float elapsed, float scale)
    {
        int count = 14 + Min(detail, 5) * 7;
        float pixel = Max(1f, Unit * .102f / Sqrt(scale));
        for (int i = 0; i < count; i++)
        {
            float drift = PixelMotion.Noise(seed, i * 3);
            float speed = PixelMotion.Noise(seed, i * 3 + 1);
            bool high = i % 3 != 0;
            float delay = PixelMotion.Noise(seed, i * 3 + 2) * (high ? .24f : .065f);
            float t = (elapsed - delay - (high ? .075f : .015f)) / (.30f + speed * .21f);
            if (t <= 0f || t >= 1f) continue;
            float side = (i & 1) == 0 ? -1f : 1f;
            float x = side * (high ? .25f + .48f * drift + t * (.4f + speed) * (1.45f - t)
                                   : .22f + .33f * drift + 1.1f * t);
            float y = high ? .32f + 1.16f * drift + t * (1.35f + speed) :
                (2f + speed * 3f) * t * (1f - t) + (drift - .5f) * t;
            Vector2 at = new((2f + x) * Unit, (4f - y) * Unit);
            float fade = 1f - InverseLerp(.53f, 1f, t);
            Vector2 trail = high ? new Vector2(-side * .42f, 1f) : new Vector2(-side, 1.6f - 3.2f * t);
            sparks.Bar(at, at + trail * (pixel * (2.3f + speed) * fade), pixel * .6f, t < .5f ? Orange : Rust, fade);
            sparks.Box(at.x, at.y, pixel, pixel, t < .27f ? White : t < .62f ? Honey : Orange, fade);
        }
    }

    public void Dispose()
    {
        ground?.Dispose();
        air?.Dispose();
        sparks?.Dispose();
    }
}
