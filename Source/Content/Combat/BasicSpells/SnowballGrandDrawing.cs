using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>让压实雪核裹着厚重的翻雪外层，触碰后分成贴地雪片和上卷雪柱。</summary>
internal sealed class SnowballGrandDrawing(Transform root, int seed, Func<Vector2, float> floor) : IDisposable
{
    /// <summary>从第一处触点到雪片全部散去的世界秒数。</summary>
    internal const float ScatterDuration = .94f;

    /// <summary>画布的范围和地图像素粒度。</summary>
    private const int Density = 8, Size = 256;
    private const string Dark = "#416079", Shade = "#7996ae", Snow = "#c3d7df", Light = "#f3f1e6";
    private readonly PixelWorldCanvas ground = new(root, "雪球巨相 · 地面", RenderSortingLayerNames.Objects_4,
        -109, Size, Size, Density);
    private readonly PixelWorldCanvas air = new(root, "雪球巨相 · 翻雪", RenderSortingLayerNames.EffectsTop_5,
        0, Size, Size, Density);
    private Vector2 anchor;

    /// <summary>沿实际球心翻卷，碰撞后改用实际触点和碰撞面往外抖落。</summary>
    internal void Draw(Vector3 centre, Vector3 contact, Vector3 normal, Vector2 direction, float flight,
        float growth, float age, bool landed)
    {
        anchor = (Vector2)(age < 0f ? centre : contact);
        ground.Place(anchor, false);
        air.Place(anchor, false);
        ground.Clear();
        air.Clear();
        float reach = .42f * Min(growth, 10f);
        if (reach >= .06f)
        {
            if (age < 0f) Roll(centre, direction, flight, reach);
            else Burst(contact, normal, direction, reach, age, landed);
        }
        ground.Publish();
        air.Publish();
    }

    /// <summary>以贴地暗影衬出雪球的实际位置，松雪分成不同厚度的旋卷雪帽。</summary>
    private void Roll(Vector3 centre, Vector2 direction, float flight, float reach)
    {
        Vector2 side = new(-direction.y, direction.x);
        float height = centre.z - floor(centre);
        ground.Disc(Pixel(centre), reach * Density, reach * Density * .46f, Dark, .24f);
        float packed = reach * (.66f + .13f * Sin(flight * PI));
        Vector2 crown = (Vector2)centre - direction * (reach * .12f);
        SnowChunk(Pixel(crown, height + reach * .63f), packed, packed * .92f, .98f);
        for (int index = 0; index < 15; index++)
        {
            float spin = index * 2.40f + flight * (3.7f + index % 3 * .46f);
            float ring = .56f + .43f * Noise(index * 7);
            Vector2 point = (Vector2)centre + (direction * Cos(spin) * .67f + side * Sin(spin) * .80f) * (ring * reach);
            float rise = height + reach * (.55f + .41f * Cos(spin + index * .7f));
            float size = reach * (.23f + .13f * Noise(index * 7 + 1));
            SnowChunk(Pixel(point, rise), size, size * (.81f + .13f * Sin(spin)), .93f);
        }
    }

    /// <summary>触地时沿来向扇扫，碰到立面时退向碰撞面外，随后雪柱逐层塌回。</summary>
    private void Burst(Vector3 contact, Vector3 normal, Vector2 direction, float reach, float age, bool landed)
    {
        Vector2 outward = landed ? direction : ((Vector2)normal).normalized;
        if (outward == Vector2.zero) outward = -direction;
        Vector2 side = new(-outward.y, outward.x);
        float sweep = PixelMotion.EaseOut(age / .42f);
        float melt = 1f - SmoothStep(0f, 1f, InverseLerp(.25f, .86f, age));
        for (int lobe = -2; lobe <= 2; lobe++)
        {
            float offset = lobe * (landed ? 1.04f : .68f);
            Vector2 foot = (Vector2)contact + reach * sweep *
                (outward * (.84f - .16f * Abs(lobe)) + side * offset);
            float width = Density * reach * (.32f + .40f * sweep) * melt;
            Vector2 stripe = Pixel(foot);
            ground.Disc(stripe, width, width * .62f, Dark, melt * .72f);
            ground.Disc(stripe + new Vector2(0f, -width * .14f), width * .87f, width * .49f, Snow, melt * .87f);
        }
        for (int index = 0; index < 21; index++)
        {
            int key = 97 + index * 7;
            float delay = Noise(key) * .16f;
            float life = .43f + .33f * Noise(key + 1);
            float progress = (age - delay) / life;
            if (progress < 0f || progress >= 1f) continue;

            float spread = PixelMotion.EaseOut(progress);
            float across = (Noise(key + 2) * 2f - 1f) * reach * (landed ? 2.5f : 1.35f);
            float forward = (.24f + .94f * Noise(key + 3)) * reach * spread;
            Vector2 point = (Vector2)contact + outward * forward + side * (across * spread);
            float opacity = 1f - SmoothStep(0f, 1f, InverseLerp(.4f, 1f, progress));
            float size = reach * (.15f + .16f * Noise(key + 4)) * (1f - progress * .60f);
            float peak = reach * (.27f + 1.16f * Noise(key + 5));
            float baseHeight = Max(0f, contact.z - floor(point)) * (1f - progress);
            float height = baseHeight + peak * Sin(progress * PI);
            ground.Disc(Pixel(point), size * Density, size * Density * .50f, Snow, opacity * .5f);
            SnowChunk(Pixel(point, height), size, size * (.62f + .38f * Noise(key + 6)), opacity);
        }
    }

    /// <summary>用雪块的实色底、起皱的雪面和上翘的亮边表现不同厚度。</summary>
    private void SnowChunk(Vector2 point, float width, float height, float opacity)
    {
        float rx = width * Density, ry = height * Density;
        air.Disc(point, rx, ry, Dark, opacity);
        air.Disc(point + new Vector2(-rx * .12f, -ry * .14f), rx * .86f, ry * .70f, Shade, opacity);
        air.Disc(point + new Vector2(-rx * .22f, -ry * .34f), rx * .64f, ry * .48f, Snow, opacity);
        air.Disc(point + new Vector2(-rx * .32f, -ry * .55f), rx * .36f, ry * .22f, Light, opacity);
    }

    /// <summary>由地图脚点和离地高度投到同一张像素画布。</summary>
    private Vector2 Pixel(Vector2 point, float height = 0f) =>
        Vector2.one * (Size * .5f) + new Vector2(point.x - anchor.x, anchor.y - point.y - height) * Density;

    /// <summary>用固定种子取每片雪的形状和节拍。</summary>
    private float Noise(int key) => PixelMotion.Noise(seed, key);

    /// <summary>收势时释放地面和半空两层。</summary>
    public void Dispose()
    {
        ground.Dispose();
        air.Dispose();
    }
}
