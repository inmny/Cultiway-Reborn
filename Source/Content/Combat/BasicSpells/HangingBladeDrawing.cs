using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>短线留在地面，直立铁剑及实际接触的少量反跳碎屑画在前层。</summary>
internal sealed class HangingBladeDrawing : IDisposable
{
    /// <summary>每格像素数和两张原版画布的局部原点。</summary>
    private const int Density = 16;
    private static readonly Vector2 FootprintOrigin = new(24f, 10f), BladeOrigin = new(28f, 65f);

    /// <summary>铁剑的实体色板、刃线和一拍接触亮色。</summary>
    private const string Outline = "#232A31", Side = "#424B59", Cold = "#65717C", Face = "#929FA5",
        Edge = "#D9E1DB", Glint = "#FBF1D0", Gold = "#C7A981", Grip = "#4F3C38";

    /// <summary>固定地影与随实际高度移动的剑身画层。</summary>
    private readonly PixelWorldCanvas ground, air;
    private Vector2 centre;
    private float side;
    private readonly int seed;

    /// <summary>把预警压在实际地面，并为离地铁剑分配独立画层。</summary>
    /// <param name="root">本次施放的显示根。</param>
    /// <param name="centre">固定刃线的中点。</param>
    /// <param name="side">实体从哪侧的暗面翻出。</param>
    /// <param name="seed">由真实施放编号决定的屑片种子。</param>
    internal HangingBladeDrawing(Transform root, Vector2 centre, float side, int seed)
    {
        this.seed = seed;
        ground = new PixelWorldCanvas(root, "悬剑 · 地影", RenderSortingLayerNames.Objects_4, -104,
            48, 20, Density);
        air = new PixelWorldCanvas(root, "悬剑 · 铁刃", RenderSortingLayerNames.EffectsTop_5, 1,
            56, 96, Density);
        Place(centre, side, Vector3.one);
    }

    internal void Place(Vector2 point, float facing, Vector3 size)
    {
        centre = point;
        side = facing;
        ground.Place(centre, false);
        ground.SetWorldScale(size.x, size.y);
        air.SetWorldScale(size.x, size.z);
    }

    /// <summary>起坠前显示地面短线，触碰后以真实挡点代替预警。</summary>
    /// <param name="time">经过的世界秒数。</param>
    /// <param name="height">剑尖离地的实际高度。</param>
    /// <param name="age">从首次接触经过的世界秒数，尚未接触时为负。</param>
    /// <param name="contact">首次实际接触的点和离地高度。</param>
    /// <param name="blocked">是否先碰到墙或屏障。</param>
    internal void Draw(float time, float height, float age, Vector3 contact, bool blocked)
    {
        ground.Clear();
        air.Clear();
        air.Place(centre + Vector2.up * (height + (BladeOrigin.y - 48f) / Density), false);
        if (age < 0f)
        {
            float drop = InverseLerp(HangingBladeCast.FallAt, HangingBladeCast.FallAt + HangingBladeCast.FallFor, time);
            Shadow(InverseLerp(0f, .06f, time), drop);
            float form = InverseLerp(.035f, HangingBladeCast.FallAt, time);
            if (form > 0f) Sword(form, drop, 0f, 1f, 0f);
        }
        else
        {
            float rebound = InverseLerp(.01f, .115f, age);
            float rise = .115f * Sin(rebound * PI);
            float fold = InverseLerp(.055f, .165f, age);
            float flash = 1f - InverseLerp(.012f, .048f, age);
            if (fold < 1f) Sword(1f, 1f, rise, 1f - fold, flash);
            Impact(contact, height, age, flash, blocked);
        }
        ground.Publish();
        air.Publish();
    }

    /// <summary>在实际刃宽内压出两层短影，接近地面时中心变窄变实。</summary>
    /// <param name="form">预警从浅到实的程度。</param>
    /// <param name="drop">剑身从起坠到触地的进度。</param>
    private void Shadow(float form, float drop)
    {
        float span = HangingBladeCast.HalfSpan * Density;
        float depth = HangingBladeCast.HalfWidth * Density;
        Vector2 left = FootprintOrigin - Vector2.right * span, right = FootprintOrigin + Vector2.right * span;
        ground.Poly(Outline, .58f + .22f * drop, left, left + new Vector2(2f, -depth),
            right + new Vector2(-2f, -depth), right, right + new Vector2(-2f, depth), left + new Vector2(2f, depth));
        ground.Bar(left + Vector2.right * 2f, right - Vector2.right * 2f, Lerp(1.15f, .65f, drop),
            Outline, .55f + drop * .36f);
        ground.Bar(left + new Vector2(2f, -1f), left + new Vector2(5f, -1f), .55f, Gold, .75f * form);
        ground.Bar(right + new Vector2(-5f, -1f), right + new Vector2(-2f, -1f), .55f, Gold, .75f * form);
    }

    /// <summary>用实色铁面、厚暗侧、窄刃和短柄组成竖直剪影，翻面时反光沿棱换边。</summary>
    /// <param name="form">刃面从影中翻出的程度。</param>
    /// <param name="drop">下坠进度。</param>
    /// <param name="rise">触碰后短促反跳的高度。</param>
    /// <param name="visible">回收时剑身仍露出的宽度比例。</param>
    /// <param name="flash">触碰时的刃面反光。</param>
    private void Sword(float form, float drop, float rise, float visible, float flash)
    {
        float width = Lerp(.19f, 1f, PixelMotion.EaseOut(form)) * visible;
        float turn = Lerp(-.85f, .72f, form) - drop * 1.24f + (1f - visible) * .62f;
        float seam = turn * 3.7f;
        float faceSide = turn < 0f ? -1f : 1f;
        float shade = InverseLerp(.08f, .36f, form) * Lerp(.64f, 1f, visible);
        float span = HangingBladeCast.HalfSpan * Density;
        float shoulder = HangingBladeCast.BladeHeight * Density;
        float neck = span * HangingBladeCast.ShoulderRatio;
        Vector2 Point(float lateral, float high) =>
            BladeOrigin + new Vector2(lateral * width * side, -high - rise * Density);

        air.Poly(Outline, shade, Point(-span, 0f), Point(span, 0f), Point(neck, shoulder), Point(-neck, shoulder));
        air.Poly(Cold, shade, Point(-span + 1.3f, 2.1f), Point(span - 1.25f, 2.1f),
            Point(neck - .88f, shoulder - 1.5f), Point(-neck + .9f, shoulder - 1.5f));
        float darkWall = faceSide * (span - 2.25f);
        air.Poly(Side, shade, Point(seam, 2.1f), Point(darkWall, 2.1f),
            Point(faceSide * (neck - 1.85f), shoulder - 1.5f), Point(seam * .52f, shoulder - 1.5f));
        air.Poly(Face, shade, Point(seam - faceSide * 1f, 2.1f), Point(-darkWall, 2.1f),
            Point(-faceSide * (neck - 1.85f), shoulder - 1.5f), Point(seam * .52f, shoulder - 1.5f));
        air.Bar(Point(seam, 3.2f), Point(seam * .53f, shoulder - 4f), .52f, Edge,
            shade * Lerp(.60f, 1f, Abs(turn)));
        air.Bar(Point(-span + 1.6f, 1f), Point(span - 1.6f, 1f), .62f, flash > .4f ? Glint : Edge, shade);

        air.Poly(Outline, shade, Point(-span, shoulder - 1.4f), Point(-span, shoulder + 1.3f),
            Point(-4f, shoulder + .85f), Point(-2.5f, shoulder + 2.2f), Point(-2.3f, shoulder + 7.4f),
            Point(-3.2f, shoulder + 8.1f), Point(-2.4f, shoulder + 10.5f), Point(2.4f, shoulder + 10.5f),
            Point(3.2f, shoulder + 8.1f), Point(2.3f, shoulder + 7.4f), Point(2.5f, shoulder + 2.2f),
            Point(4f, shoulder + .85f), Point(span, shoulder + 1.3f), Point(span, shoulder - 1.4f),
            Point(4f, shoulder - 2.4f), Point(-4f, shoulder - 2.4f));
        air.Bar(Point(-span + 1.3f, shoulder + .2f), Point(-3.6f, shoulder - .9f), .59f, Gold, shade);
        air.Bar(Point(3.6f, shoulder - .9f), Point(span - 1.3f, shoulder + .2f), .59f, Gold, shade);
        air.Bar(Point(0f, shoulder + 1.9f), Point(0f, shoulder + 7.8f), Max(.53f, width * 1.25f), Grip, shade);
        air.Bar(Point(-1.6f, shoulder + 9f), Point(1.6f, shoulder + 9f), .63f, Cold, shade);
    }

    /// <summary>在真实接触位置压亮一拍，再让三点铁屑弹起、回落、变暗。</summary>
    /// <param name="point">墙、屏障或地面的实际接触位置。</param>
    /// <param name="height">停住时刃口的离地高度。</param>
    /// <param name="age">已经接触的世界秒数。</param>
    /// <param name="flash">接触亮度。</param>
    /// <param name="blocked">墙与屏障的亮线比接地刃线短。</param>
    private void Impact(Vector3 point, float height, float age, float flash, bool blocked)
    {
        Vector2 delta = (Vector2)point - centre;
        Vector2 touch = BladeOrigin + new Vector2(delta.x, -delta.y - (point.z - height)) * Density;
        if (flash > 0f)
        {
            float half = blocked ? 3.6f : HangingBladeCast.HalfSpan * Density * .84f;
            air.Bar(touch - Vector2.right * half, touch + Vector2.right * half, .75f, Gold, flash);
            air.Bar(touch - Vector2.right * half * .38f, touch + Vector2.right * half * .55f,
                .65f, Glint, flash);
        }

        for (int index = 0; index < 3; index++)
        {
            float variance = PixelMotion.Noise(seed, index);
            float elapsed = age - .012f * index;
            float life = Lerp(.13f, .21f, variance);
            if (elapsed < 0f || elapsed >= life) continue;
            float progress = elapsed / life;
            float away = index == 1 ? -1f : 1f;
            float throwDistance = Lerp(4.5f, 10.5f, variance);
            float lift = 4f * progress * (1f - progress) * Lerp(2.2f, 5.2f, variance);
            Vector2 bit = touch + new Vector2(away * (1f + progress * throwDistance), -lift + (index - 1f) * progress);
            float fade = 1f - InverseLerp(.58f, 1f, progress);
            air.Box(bit.x, bit.y, progress < .47f ? 2f : 1f, 1f,
                progress < .36f ? Edge : Side, fade);
        }
    }

    /// <summary>把地影和离地画层一并归还。</summary>
    public void Dispose()
    {
        ground.Dispose();
        air.Dispose();
    }
}
