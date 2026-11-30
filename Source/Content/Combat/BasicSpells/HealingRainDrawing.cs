using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class HealingRainCast
{
    /// <summary>以与人物相近的像素密度绘制雨区、落雨和脚边恢复。</summary>
    private const int Density = 12, GroundSize = 56, AirWidth = 64, AirHeight = 100, FootSize = 16, DropCount = 18;

    /// <summary>溅花和恢复闪光各自的可见时间。</summary>
    private const float SplashTime = .16f, RecoveryFlashTime = .23f;

    /// <summary>雨滴的暗缘、水色、亮面，及只用于恢复的暖绿色。</summary>
    private const string Ink = "#244857", Water = "#438DA5", Aqua = "#83CBDB", Glint = "#D2F2F1",
        LeafShade = "#34543E", Leaf = "#8DC46A", LeafLight = "#D6EB98", HealLight = "#FFF3C0";

    /// <summary>各画布与同一个地图点对齐时的像素原点。</summary>
    private static readonly Vector2 GroundOrigin = Vector2.one * (GroundSize * .5f);
    private static readonly Vector2 AirOrigin = new(AirWidth * .5f, AirHeight * .5f);
    private static readonly Vector2 FootOrigin = Vector2.one * (FootSize * .5f);

    /// <summary>一颗雨滴的地图落点、飞行时间与形状在起手时就固定。</summary>
    /// <param name="offset">落点相对圆心的地图位置。</param>
    /// <param name="landing">相对实际结算的落地时刻。</param>
    /// <param name="fallTime">从成形到落地所用时间。</param>
    /// <param name="height">开始下落时的离地高度。</param>
    /// <param name="drift">下落全程的横向偏移量。</param>
    /// <param name="large">是否为更饱满的主雨滴。</param>
    private readonly struct RainDrop(Vector2 offset, float landing, float fallTime, float height, float drift, bool large)
    {
        /// <summary>落点相对圆心的实际地图位移。</summary>
        internal readonly Vector2 Offset = offset;

        /// <summary>每颗雨滴自己的接触时刻、下落时长、初始高度和侧移。</summary>
        internal readonly float Landing = landing, FallTime = fallTime, Height = height, Drift = drift;

        /// <summary>主雨滴会形成更厚的亮面和稍大的溅花。</summary>
        internal readonly bool Large = large;
    }

    /// <summary>贴地的落点与水花、人物后侧的雨滴和可从人物前方掠过的雨滴。</summary>
    private PixelWorldCanvas ground, back, front;

    /// <summary>同一阵雨中错时落地的雨滴，以及实际恢复时才出现的脚边画层。</summary>
    private readonly List<PixelWorldCanvas> recoveryLights = new();
    private RegularRain normalRain;

    /// <summary>建立相互独立的画层，提前确定每一滴雨的真实落点。</summary>
    private void CreateDrawing()
    {
        normalRain = Own(new RegularRain(Root, unchecked((int)Id)));
        normalRain.Place(centre, Vector3.one * WidthScale);
    }

    private static RainDrop[] BuildDrops(int seed)
    {
        var drops = new RainDrop[DropCount];
        float turn = PixelMotion.Noise(seed, DropCount * 5) * 2f * PI;
        for (int index = 0; index < drops.Length; index++)
        {
            int sample = index * 5;
            float angle = turn + index * 2.39996f + Lerp(-.19f, .19f, PixelMotion.Noise(seed, sample));
            float spread = ((index * 7) % DropCount + PixelMotion.Noise(seed, sample + 1)) / DropCount;
            Vector2 offset = new Vector2(Cos(angle), Sin(angle)) * (Radius * Lerp(.10f, .76f, Sqrt(spread)));
            float cadence = index / (DropCount - 1f);
            drops[index] = new RainDrop(offset, .135f * cadence * cadence,
                Lerp(.17f, .245f, PixelMotion.Noise(seed, sample + 2)),
                Lerp(1.35f, 2.13f, PixelMotion.Noise(seed, sample + 3)),
                Lerp(.04f, .25f, PixelMotion.Noise(seed, sample + 4)), index % 3 == 0);
        }
        return drops;
    }

    /// <summary>按实际脚部坐标记下这次恢复的闪光位置。</summary>
    /// <param name="foot">实际恢复时脚部的地面位置与离地高度。</param>
    private void MarkRecovery(Vector3 foot)
    {
        if (normalRain != null) normalRain.MarkRecovery(foot);
        else recoveryLights.Add(Own(RecoveryLight(Root, foot)));
    }

    private static PixelWorldCanvas RecoveryLight(Transform root, Vector3 foot)
    {
        var light = new PixelWorldCanvas(root, "润雨 · 回血亮点", RenderSortingLayerNames.EffectsTop_5, 2,
            FootSize, FootSize, Density);
        light.Place(new Vector2(foot.x, foot.y + Max(0f, foot.z)), false);
        return light;
    }

    private void Draw(float age) => normalRain.Draw(age);

    internal sealed class RegularRain(Transform root, int seed) : IDisposable
    {
        private readonly PixelWorldCanvas ground = new(root, "润雨 · 雨区与溅花", RenderSortingLayerNames.Objects_4,
            -103, GroundSize, GroundSize, Density);
        private readonly PixelWorldCanvas back = new(root, "润雨 · 后侧雨滴", RenderSortingLayerNames.Objects_4,
            -61, AirWidth, AirHeight, Density);
        private readonly PixelWorldCanvas front = new(root, "润雨 · 前侧雨滴", RenderSortingLayerNames.EffectsTop_5,
            1, AirWidth, AirHeight, Density);
        private readonly RainDrop[] drops = BuildDrops(seed);
        private readonly List<PixelWorldCanvas> lights = new();

        internal void Place(Vector3 point, Vector3 size)
        {
            Vector2 projected = (Vector2)point + Vector2.up * point.z;
            ground.Place(projected, false);
            back.Place(projected, false);
            front.Place(projected, false);
            ground.SetWorldScale(size.x, size.y);
            back.SetWorldScale(size.x, size.y);
            front.SetWorldScale(size.x, size.y);
        }

        internal void MarkRecovery(Vector3 foot) => lights.Add(RecoveryLight(root, foot));

        internal void Draw(float age) => PaintRain(age, drops, ground, back, front, lights);

        public void Dispose()
        {
            foreach (PixelWorldCanvas light in lights) light.Dispose();
            front.Dispose();
            back.Dispose();
            ground.Dispose();
        }
    }

    /// <summary>先画地面边界，再按每颗雨滴的实际时点画高度或溅花，最后画确认后的恢复高光。</summary>
    /// <param name="age">距实际结算的秒数，起手阶段为负数。</param>
    private static void PaintRain(float age, RainDrop[] drops, PixelWorldCanvas ground, PixelWorldCanvas back,
        PixelWorldCanvas front, List<PixelWorldCanvas> lights)
    {
        ground.Clear();
        back.Clear();
        front.Clear();
        DrawBoundary(ground, age);
        foreach (RainDrop drop in drops)
        {
            float local = age - drop.Landing;
            if (local >= 0f && local < SplashTime)
                DrawSplash(ground, drop, local / SplashTime);
            else if (local >= -drop.FallTime && local < 0f)
                DrawFallingDrop(ground, back, front, drop, 1f + local / drop.FallTime);
        }

        ground.Publish();
        back.Publish();
        front.Publish();
        foreach (PixelWorldCanvas light in lights)
            DrawRecovery(light, age);
    }

    /// <summary>用短弧交代实际作用圈，在后续水花散开前先淡去。</summary>
    /// <param name="age">距实际结算的秒数。</param>
    private static void DrawBoundary(PixelWorldCanvas ground, float age)
    {
        float visible = Lerp(.32f, .92f, InverseLerp(-WindupTime, -.10f, age)) *
            (1f - InverseLerp(-.015f, .15f, age));
        if (visible <= 0f) return;

        for (int arc = 0; arc < 12; arc++)
        {
            float angle = (arc + .15f) * PI / 6f;
            for (int segment = 0; segment < 3; segment++)
            {
                float from = angle + segment * .095f;
                float to = from + .095f;
                Vector2 first = new(Cos(from), Sin(from));
                Vector2 next = new(Cos(to), Sin(to));
                float edge = Radius * Density - .8f;
                ground.Bar(GroundOrigin + first * edge, GroundOrigin + next * edge, .68f, Ink, visible);
                if (segment == 1)
                    ground.Bar(GroundOrigin + first * (edge - 1f), GroundOrigin + next * (edge - 1f),
                        .52f, Water, visible);
            }
        }
    }

    /// <summary>雨滴从紧凑亮珠拉成偏斜的水滴，暗面与亮块随同一次下坠移动。</summary>
    /// <param name="drop">这颗雨滴的真实落点及运动数据。</param>
    /// <param name="progress">由高处落到地面的进度。</param>
    private static void DrawFallingDrop(PixelWorldCanvas ground, PixelWorldCanvas back, PixelWorldCanvas front,
        in RainDrop drop, float progress)
    {
        float height = drop.Height * (1f - progress * (.28f + .72f * progress));
        Vector2 point = AirOrigin + new Vector2(drop.Offset.x - drop.Drift * (1f - progress),
            -drop.Offset.y - height) * Density;
        int headX = RoundToInt(point.x), headY = RoundToInt(point.y);
        int length = RoundToInt(Lerp(3f, drop.Large ? 8f : 6f, progress));
        float opacity = Lerp(.64f, 1f, InverseLerp(0f, .20f, progress));
        PixelWorldCanvas air = drop.Offset.y > 0f ? back : front;

        for (int row = 0; row < length; row++)
        {
            int left = headX - RoundToInt(row * .24f);
            int width = row == 0 || row == length - 1 ? 1 : drop.Large && row < 4 ? 3 : 2;
            air.Box(left, headY - row, width, 1, row == 0 ? Water : Ink, opacity);
            if (width > 1)
                air.Box(left, headY - row, width - 1, 1, row < 4 ? Aqua : Water, opacity);
        }
        if (drop.Large)
            air.Box(headX, headY - 1, 1, 1, Glint, opacity);

        Vector2 shadow = GroundOrigin + new Vector2(drop.Offset.x, -drop.Offset.y) * Density;
        float nearGround = InverseLerp(.59f, 1f, progress);
        ground.Disc(shadow, 1.55f, .9f, Ink, nearGround * .72f);
    }

    /// <summary>水滴打平后在原地撑开矮溅花，暗边散开成两段后收尽。</summary>
    /// <param name="drop">和下坠阶段相同的雨滴与落点。</param>
    /// <param name="progress">溅花从接触到消失的进度。</param>
    private static void DrawSplash(PixelWorldCanvas ground, in RainDrop drop, float progress)
    {
        Vector2 point = GroundOrigin + new Vector2(drop.Offset.x, -drop.Offset.y) * Density;
        point = new Vector2(RoundToInt(point.x), RoundToInt(point.y));
        float spread = PixelMotion.EaseOut(progress);
        float reach = Lerp(1.4f, drop.Large ? 4.15f : 3.05f, spread);
        float opacity = 1f - SmoothStep(0f, 1f, InverseLerp(.22f, .99f, progress));
        Vector2 left = point - Vector2.right * reach, right = point + Vector2.right * reach;
        ground.Disc(point, reach, Lerp(.9f, 1.35f, spread), Ink, .84f * opacity * (1f - progress));
        ground.Bar(left, Vector2.Lerp(left, point, .55f), .62f, Water, opacity);
        ground.Bar(Vector2.Lerp(right, point, .46f), right, .62f, Water, opacity);
        if (progress < .38f)
        {
            ground.Box(point.x - 1f, point.y, drop.Large ? 3 : 2, 1, Aqua, opacity);
            if (drop.Large)
                ground.Box(point.x, point.y - 1f, 1, 1, Glint, opacity);
        }

        float wing = 4f * progress * (1f - progress);
        ground.Box(left.x + .5f, left.y - wing * (drop.Large ? 2.8f : 1.8f), 1, 1, Aqua, opacity);
        ground.Box(right.x - .7f, right.y - wing * 1.85f, 1, 1, Water, opacity);
    }

    /// <summary>用贴脚的暖亮块确认回血，亮芯先灭，随后只剩向两侧散开的小点。</summary>
    /// <param name="light">只为实际回血者创建的脚部画层。</param>
    /// <param name="age">本次真实回血后经过的秒数。</param>
    /// <param name="grand">是否为大雨中需要从远景辨认的暖光。</param>
    private static void DrawRecovery(PixelWorldCanvas light, float age, bool grand = false)
    {
        light.Clear();
        float alpha = 1f - SmoothStep(0f, 1f, InverseLerp(.04f, RecoveryFlashTime, age));
        float spread = Lerp(2f, 5f, PixelMotion.EaseOut(age / RecoveryFlashTime));
        float core = 1f - InverseLerp(.035f, .13f, age);
        light.Disc(FootOrigin + Vector2.up, spread, 1.3f, LeafShade, alpha * .88f);
        light.Box(FootOrigin.x - 2f, FootOrigin.y, 5, 1, Leaf, alpha * core);
        light.Box(FootOrigin.x - 1f, FootOrigin.y - 1f, 3, 2, LeafLight, alpha * core);
        light.Box(FootOrigin.x, FootOrigin.y - 2f, 1, 2, HealLight, alpha * core);
        light.Box(FootOrigin.x - spread, FootOrigin.y - 1f, 1, 1, LeafLight, alpha);
        light.Box(FootOrigin.x + spread, FootOrigin.y + 1f, 1, 1, Leaf, alpha);
        if (grand && age < .29f)
        {
            float flash = 1f - InverseLerp(.06f, .29f, age);
            light.Bar(FootOrigin + new Vector2(-4f, 3f), FootOrigin + new Vector2(-2f, -5f), 1.25f, Leaf, flash);
            light.Bar(FootOrigin + new Vector2(4f, 3f), FootOrigin + new Vector2(2f, -5f), 1.25f, LeafLight, flash);
        }
        light.Publish();
    }
}
