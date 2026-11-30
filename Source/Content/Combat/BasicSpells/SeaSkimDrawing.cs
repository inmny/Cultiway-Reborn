using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把水梭画成有厚度的透蓝水片，梭尖卷起一点冷白，尾涡留在水线上。</summary>
internal sealed class SeaSkimDrawing : IDisposable
{
    /// <summary>像素随原版地图对齐，画布容纳梭体和已经落后的尾涡。</summary>
    private const float Density = 16f;

    /// <summary>主体和尾涡在人后，只有破开的少量溅沫在人前。</summary>
    private readonly PixelWorldCanvas water, spray;

    /// <summary>画法跟着本次实际浅水路线与固定纹理种子。</summary>
    private SeaSkimPath path;
    private readonly int seed;
    /// <summary>巨相沿水脊生长，巨相画层预留较长的水尾与高处水沫。</summary>
    private readonly SpellAppearance appearance;
    private readonly int size;
    /// <summary>本次已确认的岸边水花走向和出发时点。</summary>
    private Vector2 splashStart, splashBank;
    private float splashAt = -1f;
    private Vector2 centre;
    private readonly List<Vector2> skimmerData = new();

    /// <summary>创建本次专属的两个画层。</summary>
    /// <param name="root">由原版施放管理的画层根。</param>
    /// <param name="path">实际梭体和水边数据。</param>
    /// <param name="seed">同一施放内保持一致的纹理种子。</param>
    /// <param name="appearance">水脊目标大小与生长时间。</param>
    internal SeaSkimDrawing(Transform root, SeaSkimPath path, int seed, SpellAppearance appearance)
    {
        this.path = path;
        this.seed = seed;
        this.appearance = appearance;
        // 最高水脊离梭尖的投影不超过十五格，保留两侧裁边余量。
        size = appearance.Target > 1f ? 512 : 80;
        water = new PixelWorldCanvas(root, "割沫 · 水梭和旧涡", RenderSortingLayerNames.Objects_4, -91,
            size, size, Density);
        spray = new PixelWorldCanvas(root, "割沫 · 破开的沫", RenderSortingLayerNames.EffectsTop_5, 1,
            size, size, Density);
    }

    /// <summary>先铺已经扫过的暗涡，再画当前的梭体和实际触点退回的水花。</summary>
    /// <param name="distance">梭尖已经实际扫过的距离。</param>
    /// <param name="elapsed">已过去的世界时间。</param>
    /// <param name="age">停止以后的世界秒数，负数表示梭体仍在走。</param>
    /// <param name="contact">实际停止的三维位置。</param>
    /// <param name="away">水花从挡面退回水中的方向。</param>
    /// <param name="broke">是否在某处真正触身或遇挡。</param>
    internal void Draw(float distance, float elapsed, float age, Vector3 contact, Vector2 away, bool broke,
        float lift = 0f)
    {
        Vector2 front = path.Front(distance);
        centre = new Vector2(Mathf.Round(front.x * Density), Mathf.Round(front.y * Density)) / Density;
        water.Place(centre + Vector2.up * lift, false);
        spray.Place(centre + Vector2.up * lift, false);
        water.Clear();
        spray.Clear();

        Wake(distance, elapsed);
        if (appearance.Target > 1f) DrawRolls(distance, elapsed, age);
        if (age < .15f) Skimmer(front, distance, elapsed, Mathf.Clamp01(age / .15f));
        if (broke && age >= 0f) Break(contact, away, age);
        if (splashAt >= 0f) DrawBankSplash(elapsed - splashAt);

        water.Publish();
        spray.Publish();
    }

    internal void SetPath(SeaSkimPath next) => path = next;

    /// <summary>用正式结算确认的触点和干岸位置开启横向水花。</summary>
    /// <param name="start">实际伤处。</param>
    /// <param name="bank">横向水花真正够到的干岸。</param>
    /// <param name="elapsed">正式伤害确认时距出梭的时间。</param>
    internal void ConfirmBankSplash(Vector2 start, Vector2 bank, float elapsed)
    {
        splashStart = start;
        splashBank = bank;
        splashAt = elapsed;
    }

    /// <summary>水花先横贴湿地，再在岸根扬起后散去。</summary>
    /// <param name="age">确认触岸以来的世界时间。</param>
    private void DrawBankSplash(float age)
    {
        float progress = age / .34f;
        if (progress is < 0f or >= 1f) return;
        for (int index = -15; index <= 15; index++)
        {
            float along = index / 15f;
            Vector2 offset = path.Forward * (along * 2.6f);
            Vector2 start = splashStart + offset;
            Vector2 bank = splashBank + offset;
            if (!path.IsWater(start) || !path.IsDryBank(bank)) continue;
            float travel = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress * 2.9f - Mathf.Abs(along) * .38f));
            Vector2 foot = Vector2.Lerp(start, bank, travel);
            if (travel < 1f && !path.IsWater(foot)) continue;
            float lift = Mathf.Sin(progress * Mathf.PI) * (2.4f - Mathf.Abs(along)) * travel;
            Vector2 point = Pixel(foot + Vector2.up * lift);
            float opacity = 1f - progress * progress;
            spray.Box(point.x, point.y + lift * Density * .24f, 8f, Mathf.Max(3f, lift * Density * .62f), "#78d4e0", opacity);
            spray.Box(point.x, point.y, 8f, 6f, "#e0fcf3", opacity);
        }
    }

    /// <summary>沿已经通过的浅水卷起三道错开的梭脊。每道由贴水的暗根、卷面和断续的高沫组成。</summary>
    /// <param name="distance">走过的实际水程。</param>
    /// <param name="elapsed">从出梭开始的时间。</param>
    /// <param name="age">停梭后退潮的时间。</param>
    private void DrawRolls(float distance, float elapsed, float age)
    {
        float sizeFactor = (Mathf.Min(7f, appearance.At(elapsed, appearance.Seconds)) - 1f) / 6f;
        float wash = age < 0f ? 0f : Mathf.Clamp01(age / SeaSkimCast.Fade);
        float strength = Mathf.Clamp01(sizeFactor * 4f) * (1f - wash * wash);
        if (strength <= 0f) return;

        for (int roll = 2; roll >= 0; roll--)
        {
            float back = .22f + roll * .72f + wash * .8f;
            if (distance <= back) continue;

            Vector2 root = path.Front(distance - back);
            float spread = (.6f + sizeFactor * (7.5f - roll * .65f)) * (1f - wash * .32f);
            float lift = sizeFactor * (6.1f - roll * .9f) * (1f - wash * .83f);
            float thickness = .22f + sizeFactor * (1.28f - roll * .18f);
            int samples = Mathf.CeilToInt(spread * 5f);
            for (int index = -samples; index <= samples; index++)
            {
                float wing = (float)index / samples;
                Vector2 foot = root + path.Side * (wing * spread) - path.Forward * (.42f + .38f * wing * wing);
                if (Vector2.Dot(foot - path.Origin, path.Forward) < 0f || !path.IsWater(foot)) continue;

                float ripple = Mathf.Sin(wing * 14f - elapsed * 15f + roll * 1.9f);
                float crest = lift * Mathf.Sqrt(1f - wing * wing) * (.81f + .19f * ripple);
                Vector2 basePoint = Pixel(foot);
                water.Disc(basePoint, thickness * Density, (thickness * .38f + .12f) * Density, "#17466c", strength);
                if (crest < .1f) continue;

                Vector2 slope = Pixel(foot - path.Forward * .18f + Vector2.up * (crest * .33f));
                Vector2 face = Pixel(foot - path.Forward * .33f + Vector2.up * (crest * .61f));
                Vector2 lip = Pixel(foot - path.Forward * .53f + Vector2.up * (crest * .89f));
                water.Box(slope.x, slope.y, 7f, crest * Density * .70f, "#2083aa", strength);
                water.Box(face.x, face.y, 7f, crest * Density * .47f, "#4abbd4", strength);
                water.Box(lip.x, lip.y, 7f, crest * Density * .23f, "#9ce5ed", strength);
                if (ripple > -.24f || wash > .22f)
                    spray.Box(lip.x - 1f, lip.y - crest * Density * .095f, 7f, 3f + sizeFactor * 3f,
                        "#e0fcf3", strength);
            }
        }
    }

    /// <summary>沿已走的真实水线留下两条错开的短涡，越老越暗，岸上不落笔。</summary>
    /// <param name="distance">梭尖已经扫过的距离。</param>
    /// <param name="elapsed">已经过去的世界时间。</param>
    private void Wake(float distance, float elapsed)
    {
        const float step = .063f;
        int first = Mathf.Max(0, Mathf.CeilToInt((elapsed - SeaSkimCast.Fade) * path.Speed / step));
        int last = Mathf.FloorToInt((distance - .12f) / step);
        for (int index = first; index <= last; index++)
        {
            float mark = index * step;
            float age = Mathf.Clamp01((elapsed - mark / path.Speed) / SeaSkimCast.Fade);
            float wave = Mathf.Sin(index * .39f + seed * .36f);
            float fade = (1f - age) * (1f - age);
            Vector2 foot = path.Front(mark);
            float spread = Mathf.Lerp(.11f, .36f, age);
            for (int side = -1; side <= 1; side += 2)
            {
                if (side * wave < -.36f - age * .3f) continue;
                Vector2 at = foot + path.Side * (side * (spread + wave * .07f));
                if (!path.IsWater(at)) continue;

                Vector2 pixel = Pixel(at);
                water.Box(pixel.x, pixel.y, age < .36f ? 1.7f : 1.1f, 1f, "#225f89", fade * .73f);
                if (age < .34f && wave * side > .29f)
                {
                    pixel = Pixel(at - path.Side * (side / Density));
                    water.Box(pixel.x, pixel.y, 1.15f, 1f, "#85cadb", fade * .45f);
                }
            }
        }
    }

    /// <summary>以贴水的梭形为底，逐像素取样上下两截，前鬃随短纹向前翻过。</summary>
    /// <param name="front">实际梭尖位置。</param>
    /// <param name="distance">梭尖走过的实际行程。</param>
    /// <param name="time">用来推进内部水纹的世界时间。</param>
    /// <param name="fold">停止以后梭体压矮、缩短和回暗的进度。</param>
    private void Skimmer(Vector2 front, float distance, float time, float fold)
    {
        float fullLength = SeaSkimPath.BodyLength(distance);
        float length = fullLength * (1f - fold * .46f);
        float width = path.BodyWidth(fullLength) * (1f + fold * .27f);
        float height = SeaSkimPath.HalfHeight * (1f - fold * .8f);
        float flow = time * 19f + seed * .37f;
        int radius = Mathf.CeilToInt((length + width + height) * Density);
        DrawSkimmerOnGpu(front, length, width, height, flow, fold, radius);
    }

    /// <summary>向显卡提交水梭轮廓及附近浅水格，离地各层按真实落点检查水面。</summary>
    private void DrawSkimmerOnGpu(Vector2 front, float length, float width, float height, float flow, float fold, int radius)
    {
        float reach = (radius + 1f) / Density;
        int left = Mathf.FloorToInt(centre.x - reach), right = Mathf.CeilToInt(centre.x + reach);
        int bottom = Mathf.FloorToInt(centre.y - reach - height), top = Mathf.CeilToInt(centre.y + reach + height);
        skimmerData.Clear();
        skimmerData.Add(new Vector2(fold, right - left));
        skimmerData.Add(new Vector2(left, bottom));
        for (int index = 0; index <= 4; index++) skimmerData.Add(SeaSkimPath.WidthProfilePoint(index));
        int cell = 0;
        for (int row = bottom; row < top; row++)
        for (int column = left; column < right; column++, cell++)
        {
            float open = path.IsWater(new Vector2(column + .5f, row + .5f)) ? 1f : 0f;
            if (cell % 2 == 0) skimmerData.Add(new Vector2(open, 0f));
            else skimmerData[skimmerData.Count - 1] = new Vector2(skimmerData[skimmerData.Count - 1].x, open);
        }
        int start = size / 2 - radius, span = radius * 2 + 1;
        water.SpellInk(PixelSpellInk.SeaSkim, new Rect(start, start - 1, span, span),
            new Vector4(centre.x, centre.y, size * .5f, Density),
            new Vector4(front.x, front.y, path.Forward.x, path.Forward.y),
            new Vector4(length, width, height, flow), skimmerData);
    }

    /// <summary>只从实际接触处抖出几条斜开的水舌，落回仍连着的原版水面。</summary>
    /// <param name="contact">水梭的真实触点及高度。</param>
    /// <param name="away">从挡面退回水中的方向。</param>
    /// <param name="age">自相碰过去的世界秒数。</param>
    private void Break(Vector3 contact, Vector2 away, float age)
    {
        Vector2 sideways = new(-away.y, away.x);
        for (int index = 0; index < 7; index++)
        {
            float variant = PixelMotion.Noise(seed, index);
            float progress = (age - index * .011f) / (.14f + .13f * variant);
            if (progress < 0f || progress >= 1f) continue;

            float spread = progress * (index - 3f) * (.08f + .06f * variant);
            Vector2 at = (Vector2)contact + away * (.035f + progress * (.19f + .18f * variant)) + sideways * spread;
            if (!path.IsWater(at)) continue;

            float lift = Mathf.Max(0f, contact.z) * (1f - progress) + progress * (1f - progress) * (.34f + .51f * variant);
            Vector2 pixel = Pixel(at + Vector2.up * lift);
            float alpha = 1f - Mathf.SmoothStep(0f, 1f, progress);
            spray.Box(pixel.x, pixel.y, progress < .40f ? 2f : 1f, 1f, "#81c8e1", alpha);
            if (index % 2 == 0 && progress < .47f)
                spray.Box(pixel.x, pixel.y - 1f, 1f, 1f, "#e2f7ff", alpha);
        }
    }

    /// <summary>把原版地图位置换成画布里向下的绘图坐标。</summary>
    /// <param name="point">地图上的绘画点。</param>
    private Vector2 Pixel(Vector2 point) =>
        new(size * .5f + (point.x - centre.x) * Density, size * .5f - (point.y - centre.y) * Density);

    /// <summary>随施放退出归还两张画布。</summary>
    public void Dispose()
    {
        spray.Dispose();
        water.Dispose();
    }
}
