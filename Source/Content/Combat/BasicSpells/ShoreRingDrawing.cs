using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>暗青厚浪抬起一面冻蓝水唇，翻落后只剩低矮的水沫。</summary>
internal sealed class ShoreRingDrawing : IDisposable
{
    /// <summary>按原版地块放置整像素，外沿周围留出浪高和水花的空间。</summary>
    private const int Density = 16, OriginalSize = 108, CrestSegments = 72;

    /// <summary>触足和撞墙的水滴在一个短跳内回到地面。</summary>
    private const float SplashLife = .24f;

    /// <summary>真实点选、对齐后的画布原点和本次水纹的种子。</summary>
    private Vector2 centre, bottomLeft;
    private readonly int seed;
    private readonly float phase;

    /// <summary>真实外沿、画布边长及巨潮外观资料。</summary>
    private float reach;
    private readonly int size;
    private readonly SpellAppearance appearance;

    /// <summary>每片翻浪在左右端与中点可到达的最远实地。</summary>
    private float[] crestLimits;
    private float? fittedHeight;
    private readonly List<Vector2> waveData = new();

    /// <summary>浪体留在接地层，触点水花可盖住脚边。</summary>
    private readonly PixelWorldCanvas wave, spray;
    private ShoreRingGround ground;

    /// <summary>把两层像素放到同一实际地面位置。</summary>
    /// <param name="root">本次施放的世界画层根。</param>
    /// <param name="centre">实际点选中心。</param>
    /// <param name="seed">本次施放独有的水纹种子。</param>
    /// <param name="reach">真实浪头的最远半径。</param>
    /// <param name="appearance">翻浪高度、厚度与增长时间。</param>
    internal ShoreRingDrawing(Transform root, Vector2 centre, int seed, float reach, SpellAppearance appearance)
    {
        this.seed = seed;
        this.reach = reach;
        this.appearance = appearance;
        bool raised = appearance.Target > 1f;
        crestLimits = raised ? new float[CrestSegments * 2] : null;
        size = reach <= ShoreRingCast.Radius && !raised ? OriginalSize :
            Mathf.CeilToInt((reach + (raised ? 4.4f : .65f)) * 2f * Density);
        phase = PixelMotion.Noise(seed, 0) * 2f * Mathf.PI;
        wave = new PixelWorldCanvas(root, "环潮 · 浪体", RenderSortingLayerNames.EffectsBack_3, 2, size, size, Density);
        spray = new PixelWorldCanvas(root, "环潮 · 水花", RenderSortingLayerNames.Objects_4, 32, size, size, Density);
        Place(centre);
    }

    private void Place(Vector3 point)
    {
        centre = point;
        Vector2 snapped = new(Mathf.Round(point.x * Density) / Density, Mathf.Round(point.y * Density) / Density);
        bottomLeft = snapped - Vector2.one * (size * .5f / Density);
        snapped.y += point.z;
        wave.Place(snapped, false);
        spray.Place(snapped, false);
    }

    internal void Fit(Vector3 point, float radius, float height)
    {
        Place(point);
        reach = radius;
        fittedHeight = height;
        if (height <= 1f) crestLimits = null;
        else if (crestLimits == null)
        {
            crestLimits = new float[CrestSegments * 2];
            if (ground != null) ReadGround(ground);
        }
    }

    /// <summary>让每个像素读与脚点结算相同的实地遮挡。</summary>
    /// <param name="terrain">水浪实际使用的地面边界。</param>
    internal void ReadGround(ShoreRingGround terrain)
    {
        ground = terrain;
        if (crestLimits == null) return;
        for (int sample = 0; sample < crestLimits.Length; sample++)
            crestLimits[sample] = ground.Limit(Axis(sample * .5f));
    }

    /// <summary>先由远到近涂水底，再叠上卷起的前唇和真实接触水花。</summary>
    /// <param name="time">换成普通环潮节拍后的时间。</param>
    /// <param name="elapsed">实际经过的世界秒数。</param>
    /// <param name="splashes">实际接触留下的点、方向、时点及是否抵墙。</param>
    internal void Draw(float time, float elapsed, List<(Vector2 Point, Vector2 Axis, float Time, bool Wall)> splashes)
    {
        wave.Clear();
        spray.Clear();
        float loading = Mathf.Clamp01(time / ShoreRingCast.PressAt);
        float progress = Mathf.Clamp01((time - ShoreRingCast.PressAt) / ShoreRingCast.Travel);
        float front = time < ShoreRingCast.PressAt
            ? Mathf.SmoothStep(ShoreRingCast.DryRadius, ShoreRingCast.PressRadius, loading)
            : ShoreRingCast.Front(time, reach);
        float opacity = Mathf.SmoothStep(0f, 1f, loading);
        DrawWaveOnGpu(time, loading, progress, front, opacity);
        if (crestLimits != null) DrawCrest(time, elapsed, loading, progress, front);
        foreach (var splash in splashes) DrawSplash(splash, time);
        wave.Publish();
        spray.Publish();
    }

    /// <summary>用潮头半径、实际挡点和连通水面在显卡生成浪体及翻唇。</summary>
    private void DrawWaveOnGpu(float time, float loading, float progress, float front, float opacity)
    {
        waveData.Clear();
        waveData.Add(new Vector2(ShoreRingCast.PressRadius, ShoreRingCast.PressAt));
        waveData.Add(new Vector2(ShoreRingCast.Travel, ShoreRingCast.Drain));
        waveData.Add(new Vector2(reach, .30f));
        ground.AddBlockerBounds(waveData);
        Vector2 pivot = (centre - bottomLeft) * Density;
        pivot.y = size - pivot.y;
        float pixelReach = front * Density;
        var bounds = new Rect(pivot - Vector2.one * (pixelReach + .31f * Density),
            Vector2.one * (2f * (pixelReach + .31f * Density)));
        wave.SpellInk(PixelSpellInk.ShoreRing, bounds, new Vector4(pivot.x, pivot.y, Density, size),
            new Vector4(time, loading, progress, front),
            new Vector4(opacity, phase, seed, ShoreRingCast.DryRadius), waveData);
    }

    /// <summary>按真实浪沿逐段抬起卷浪，浪脊向前翻，白沫在浪脚过后拉开。</summary>
    /// <param name="time">换成普通环潮节拍后的时间。</param>
    /// <param name="elapsed">实际经过的世界秒数。</param>
    /// <param name="loading">压落前的聚水进度。</param>
    /// <param name="progress">向外推浪的进度。</param>
    /// <param name="front">这一拍真实浪头外沿。</param>
    private void DrawCrest(float time, float elapsed, float loading, float progress, float front)
    {
        float growth = (fittedHeight ?? Mathf.Min(4f, appearance.At(elapsed, appearance.Seconds))) - 1f;
        float extraWidth = fittedHeight.HasValue ? Mathf.Max(0f, reach / ShoreRingCast.Radius - 1f) : growth;
        float rise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(loading * .5f + progress * 2f));
        for (int segment = 0; segment < CrestSegments; segment++)
        {
            int sample = segment * 2;
            float limit = Mathf.Min(crestLimits[sample], Mathf.Min(crestLimits[sample + 1],
                crestLimits[(sample + 2) % crestLimits.Length]));
            float outer = Mathf.Min(front, limit - .05f);
            if (outer <= ShoreRingCast.DryRadius + .12f) continue;
            float foamAge = Mathf.Clamp01((time - ShoreRingCast.Arrival(outer, reach)) / ShoreRingCast.Drain);
            if (foamAge >= 1f) continue;

            float angle = segment * (2f * Mathf.PI / CrestSegments);
            float roll = angle * 5f + phase - progress * 6f;
            float swell = .52f + .30f * Mathf.Sin(roll) + .18f * Mathf.Sin(angle * 11f + phase + progress * 7f);
            float peak = (.3f + growth * 1.42f) * (swell + .42f);
            float height = (fittedHeight.HasValue ? peak : Mathf.Min(3.65f, peak)) * rise * (1f - foamAge);
            float width = (.54f + extraWidth * .93f) * (.83f + .17f * swell) * rise;
            if (height < .08f) continue;

            Vector2 left = Axis(segment), right = Axis(segment + 1);
            float heel = Mathf.Max(ShoreRingCast.DryRadius, outer - width * (1f - .57f * foamAge));
            float shoulder = Mathf.Lerp(heel, outer, .56f);
            Vector2 footL = Project(left * outer), footR = Project(right * outer);
            Vector2 heelL = Project(left * heel), heelR = Project(right * heel);
            Vector2 lipL = Project(left * shoulder, height), lipR = Project(right * shoulder, height);
            Vector2 turnL = Project(left * Mathf.Lerp(shoulder, outer, .73f), height * .75f);
            Vector2 turnR = Project(right * Mathf.Lerp(shoulder, outer, .73f), height * .75f);
            float weight = (1f - foamAge) * Mathf.Clamp01(growth * 1.25f) * loading;
            wave.Poly("#15516a", weight, heelL, heelR, footR, footL);
            wave.Poly(swell > .60f ? "#69c6d5" : "#3699b0", weight, heelL, heelR, lipR, lipL);
            wave.Poly("#26718e", weight * .94f, footL, footR, turnR, turnL);
            wave.Poly(swell > .55f ? "#e3fbfb" : "#93dce5", weight, lipL, lipR, turnR, turnL);

            if ((segment % 3 != 1 && swell < .6f) || heel >= shoulder - .12f) continue;
            float drift = Mathf.Lerp(shoulder, heel, .4f + .48f * foamAge);
            float foamWidth = Mathf.Min((drift - heel) * .5f, (.16f + .25f * swell) * (1f - foamAge));
            wave.Poly("#cbf3f3", weight * .88f, Project(left * drift), Project(right * (drift - foamWidth)),
                Project(right * (drift - foamWidth * 2f)), Project(left * (drift - foamWidth)));
        }
    }

    /// <summary>从当前分段编号还原沿地面的水路方向。</summary>
    /// <param name="index">以一个扇段为单位的编号，也可以读取半段。</param>
    private static Vector2 Axis(float index)
    {
        float angle = index * (2f * Mathf.PI / CrestSegments);
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
    }

    /// <summary>从潮眼偏移与真实离地高度换算为画布像素。</summary>
    /// <param name="offset">从潮眼量起的地面偏移。</param>
    /// <param name="lift">水面高出地面的距离。</param>
    private Vector2 Project(Vector2 offset, float lift = 0f)
    {
        Vector2 pixel = (centre + offset - bottomLeft) * Density;
        return new Vector2(pixel.x, size - pixel.y - lift * Density);
    }

    /// <summary>沿来水两侧溅开几块水滴，先抬高，再压成沿地面的短亮斑。</summary>
    /// <param name="splash">由这次真实接触记录出的冲击点。</param>
    /// <param name="time">经过的世界秒数。</param>
    private void DrawSplash((Vector2 Point, Vector2 Axis, float Time, bool Wall) splash, float time)
    {
        float age = (time - splash.Time) / SplashLife;
        if (age >= 1f) return;
        Vector2 side = new(-splash.Axis.y, splash.Axis.x);
        for (int drop = 0; drop < 10; drop++)
        {
            int key = 17001 + drop * 5;
            float part = Mathf.Clamp01((age - .12f * PixelMotion.Noise(seed, key)) / .88f);
            float lift = 4f * part * (1f - part) * Mathf.Lerp(.08f, .28f, PixelMotion.Noise(seed, key + 1));
            float drift = PixelMotion.EaseOut(part);
            float across = (PixelMotion.Noise(seed, key + 2) - .5f) * (.16f + drift * .58f);
            float along = drift * Mathf.Lerp(.04f, .26f, PixelMotion.Noise(seed, key + 3));
            Vector2 foot = splash.Point + side * across + splash.Axis * (splash.Wall ? -along : along);
            if (!ground.Reaches(foot)) continue;
            Vector2 pixel = (foot - bottomLeft) * Density;
            float alpha = 1f - Mathf.SmoothStep(0f, 1f, part);
            float dropWidth = drop % 3 == 0 && part < .55f ? 2f : 1f;
            spray.Box(pixel.x, size - pixel.y, dropWidth + 1f, 1f, "#20768E", alpha * .87f);
            spray.Box(pixel.x, size - pixel.y - lift * Density, dropWidth, 1f,
                part < .60f && drop % 3 != 1 ? "#D5F5FC" : "#70BDDA", alpha);
        }
    }

    /// <summary>回收施放的两张原版画层。</summary>
    public void Dispose()
    {
        spray.Dispose();
        wave.Dispose();
    }
}
