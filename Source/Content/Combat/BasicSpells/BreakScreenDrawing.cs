using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>将暗钢楔、脚下投影和沿真实屏障压碎的锡片画在各自的高度。</summary>
internal sealed partial class BreakScreenDrawing : IDisposable
{
    /// <summary>每格的像素数，以及地面和空中画层的大小。</summary>
    private const int Density = 16, ShadowSize = 32, AirWidth = 64, AirHeight = 96;

    /// <summary>空中画布的中心高度和空收时楔尖的最低高度。</summary>
    private const float AirCentre = 2.05f, EmptyHeight = .55f;

    /// <summary>地上用冷暗色，楔体保留钢面厚度，银白只留在短棱上。</summary>
    private const string Shade = "#202B35", Rim = "#222C39", Bevel = "#40536A",
        Steel = "#647990", Face = "#3E4D60", Tin = "#A0B4C4", Silver = "#E6EFF2";

    /// <summary>两张原版画层、固定落点及碎屑的实例种子。</summary>
    private readonly PixelWorldCanvas ground, air;
    private Vector2 centre;
    private Vector2 scale = Vector2.one;
    private readonly int seed;

    /// <summary>本次压下的实际起点高度。</summary>
    private readonly float topHeight;
    /// <summary>高楔额外使用的画布空间，地面仍在原先的位置。</summary>
    private readonly int extraAirPixels;

    /// <summary>各画布的实际大小，以及巨楔的增长曲线。</summary>
    private readonly int shadowSize, airWidth;
    private readonly SpellAppearance appearance;

    /// <summary>将影留在地面，将楔与受力余屑放到离地的画层。</summary>
    /// <param name="root">本次施放的画层根节点。</param>
    /// <param name="centre">实际点选的世界坐标。</param>
    /// <param name="seed">本次施放的固定种子。</param>
    /// <param name="topHeight">钢楔真正开始压下的高度。</param>
    /// <param name="appearance">巨楔从原比例展开的曲线。</param>
    internal BreakScreenDrawing(Transform root, Vector2 centre, int seed, float topHeight, SpellAppearance appearance)
    {
        this.seed = seed;
        this.topHeight = topHeight;
        this.appearance = appearance;
        float grand = GrandSize(appearance.Target);
        shadowSize = ShadowSize + CeilToInt(grand * 30f);
        airWidth = AirWidth + CeilToInt(grand * 38f);
        extraAirPixels = CeilToInt(Max(0f, topHeight - BreakScreenCast.TopHeight) * Density + grand * 25f);
        ground = new PixelWorldCanvas(root, "破幕 · 地面暗影", RenderSortingLayerNames.Objects_4, -108,
            shadowSize, shadowSize, Density);
        air = new PixelWorldCanvas(root, "破幕 · 钢楔与锡屑", RenderSortingLayerNames.EffectsTop_5, 1,
            airWidth, AirHeight + extraAirPixels, Density);
        Place(centre);
    }

    internal void Place(Vector2 point)
    {
        centre = point;
        ground.Place(centre, false);
        air.Place(centre + Vector2.up * (AirCentre + extraAirPixels / (2f * Density)), false);
    }

    internal void Fit(Vector3 size)
    {
        scale = new Vector2(Sqrt(size.x * size.y), size.z);
        ground.SetWorldScale(size.x, size.y);
        air.SetWorldScale(scale.x, scale.y);
    }

    /// <summary>先露暗影，再把上方薄窄的钢面翻成向下的楔。</summary>
    /// <param name="progress">从聚楔开始到压下的进度。</param>
    internal void Gather(float progress, float? actualHeight = null)
    {
        ground.Clear();
        air.Clear();
        if (appearance.Target > 1f)
        {
            GatherGrand(progress);
            Publish();
            return;
        }

        Shadow(Lerp(3.5f, 9f, progress), Lerp(.12f, .42f, progress));

        float turn = SmoothStep(0f, 1f, InverseLerp(.15f, .78f, progress));
        if (turn > 0f)
        {
            float height = actualHeight ?? topHeight + .56f * (1f - progress * progress);
            Wedge(PixelAt(centre, height), Lerp(4f, 10.2f, turn), Lerp(3.5f, 13f, turn),
                Lerp(-3.1f, .7f, turn), false, 1f);
        }

        Publish();
    }

    /// <summary>有接触时楔尖顶住第一处真实表面，再由各触点散屑；空收时钢面在半空内折。</summary>
    /// <param name="progress">压下后的收束进度。</param>
    /// <param name="contacts">共用屏障结算实际扣除容量的位置和数值。</param>
    internal void Settle(float progress, IReadOnlyList<(Vector3 Point, float Absorbed)> contacts)
    {
        ground.Clear();
        air.Clear();
        if (appearance.Target > 1f)
        {
            SettleGrand(progress, contacts);
            Publish();
            return;
        }

        bool hit = contacts.Count > 0;
        float fold = SmoothStep(0f, 1f, InverseLerp(.08f, hit ? .57f : .68f, progress));
        Shadow(Lerp(8f, 3f, progress), .42f * (1f - progress));
        if (fold < 1f)
        {
            Vector2 tip = hit
                ? PixelAt(contacts[0].Point, contacts[0].Point.z)
                : PixelAt(centre, EmptyHeight + .31f * fold);
            Wedge(tip, hit ? Lerp(9.6f, 13f, fold) : Lerp(9.6f, 1.8f, fold),
                Lerp(12.4f, 2.1f, fold), Lerp(1.2f, -2.1f, fold), hit && progress < .28f,
                1f - SmoothStep(0f, 1f, InverseLerp(.44f, 1f, fold)));
        }

        for (int index = 0; index < contacts.Count; index++)
        {
            var (point, absorbed) = contacts[index];
            Crush(PixelAt(point, point.z), progress, Clamp01(absorbed / BreakScreenCast.Force),
                unchecked(seed + index * 4099));
        }

        Publish();
    }

    /// <summary>把同一世界点的离地高度投到画面上，让楔尖和锡屑读同一个真实触点。</summary>
    /// <param name="point">地图坐标。</param><param name="height">点高出当地地面的距离。</param>
    private Vector2 PixelAt(Vector2 point, float height)
    {
        Vector2 offset = point - centre;
        float vertical = offset.y + height - AirCentre - extraAirPixels / (2f * Density);
        return new Vector2(airWidth * .5f + offset.x * Density / scale.x,
            (AirHeight + extraAirPixels) * .5f - vertical * Density / scale.y);
    }

    /// <summary>画出压扁的地面暗影，位置始终跟随锁定的地面。</summary>
    /// <param name="span">影子的半宽，单位为像素。</param><param name="opacity">本帧暗影的深浅。</param>
    private void Shadow(float span, float opacity)
    {
        float centrePixel = ShadowSize * .5f;
        ground.Poly(Shade, opacity, new(centrePixel - span, centrePixel),
            new(centrePixel - span * .57f, centrePixel - 2f), new(centrePixel + span * .64f, centrePixel - 2f),
            new(centrePixel + span, centrePixel), new(centrePixel + span * .47f, centrePixel + 2f),
            new(centrePixel - span * .61f, centrePixel + 2f));
    }

    /// <summary>用整块暗面、偏窄的亮侧面与短受力棱画出下尖的钢楔。</summary>
    /// <param name="tip">楔尖在画布上的坐标。</param><param name="width">楔身半宽。</param>
    /// <param name="depth">楔身从尖到背的高度。</param><param name="lean">楔背的横向偏移。</param>
    /// <param name="loaded">本帧是否正顶住实际屏障。</param><param name="opacity">本帧材料的可见度。</param>
    private void Wedge(Vector2 tip, float width, float depth, float lean, bool loaded, float opacity)
    {
        Vector2 At(float across, float up) => tip + new Vector2(across * width + lean * up, -up * depth);
        Vector2 left = At(-1f, .69f), backLeft = At(-.57f, 1f), backRight = At(.63f, .91f),
            right = At(1f, .64f), ridge = At(.12f, .72f);

        air.Poly(Rim, opacity, left, backLeft, backRight, right, At(.51f, .21f), tip, At(-.51f, .21f));
        air.Poly(Face, opacity, At(-.92f, .68f), ridge, At(.04f, .11f), At(-.48f, .25f));
        air.Poly(Steel, opacity, ridge, At(.91f, .64f), At(.45f, .27f), At(.04f, .11f));
        air.Poly(Bevel, opacity, At(-.92f, .70f), At(-.54f, .92f), At(.58f, .83f), At(.89f, .68f), ridge);
        air.Poly(loaded ? Silver : Tin, opacity, At(.16f, .58f), At(.28f, .52f),
            At(.12f, .16f), At(.03f, .12f));
    }

    /// <summary>触点先挤出断续亮边，再沿两侧抖开少量折薄的锡片。</summary>
    /// <param name="at">真实触点投到空中画布后的位置。</param><param name="progress">压下后的收束进度。</param>
    /// <param name="load">此次扣量占整次劲力的比例。</param><param name="contactSeed">每个触点的固定种子。</param>
    private void Crush(Vector2 at, float progress, float load, int contactSeed)
    {
        float crease = 1f - InverseLerp(.08f, .33f, progress);
        float span = Lerp(4f, 7f, load);
        if (crease > 0f)
        {
            air.Poly(Rim, crease, at + new Vector2(-span, .1f), at + new Vector2(-span * .57f, -2f),
                at + new Vector2(span * .45f, -1.7f), at + new Vector2(span, .2f),
                at + new Vector2(span * .39f, 1.35f), at + new Vector2(-span * .55f, 1f));
            air.Bar(at + new Vector2(-span * .68f, 0f), at + new Vector2(-.9f, -.65f), .7f, Silver, crease);
            air.Bar(at + new Vector2(.4f, -.56f), at + new Vector2(span * .60f, .10f), .65f, Tin, crease);
        }

        int count = 4 + RoundToInt(3f * load);
        for (int index = 0; index < count; index++)
        {
            float pace = PixelMotion.Noise(contactSeed, index * 3);
            float age = InverseLerp(.16f * pace, Lerp(.67f, 1f, pace), progress);
            if (age >= 1f) continue;

            float side = index % 2 == 0 ? -1f : 1f;
            float reach = PixelMotion.Noise(contactSeed, index * 3 + 1);
            float bend = PixelMotion.Noise(contactSeed, index * 3 + 2);
            float spread = age * (2f - age);
            Vector2 point = at + new Vector2(side * (1f + spread * Lerp(5f, 13f, reach)),
                -age * (1f - age) * Lerp(6f, 18f, bend) - .2f * index);
            float width = Lerp(1.9f + reach, .8f, age);
            float tilt = Lerp(-1.4f, 1.1f, bend) * (1f - 2f * age);
            Vector2 edge = point + new Vector2(side * width, tilt);
            float opacity = 1f - SmoothStep(0f, 1f, InverseLerp(.28f, 1f, age));
            air.Poly(Rim, opacity, point + new Vector2(-side, .35f), point + new Vector2(0f, -1.5f),
                edge, point + new Vector2(side * .5f, .95f));
            air.Poly(age < .34f && index < 3 ? Silver : Tin, opacity, point + new Vector2(0f, -1.4f),
                edge, point + new Vector2(side * .25f, .10f));
        }
    }

    /// <summary>把地面暗影和离地材料按各自图层提交给相机。</summary>
    private void Publish()
    {
        ground.Publish();
        air.Publish();
    }

    /// <summary>本次结束后回收两张画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        air.Dispose();
    }
}
