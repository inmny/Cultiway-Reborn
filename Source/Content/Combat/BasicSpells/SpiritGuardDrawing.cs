using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.SpiritGuardCast;

namespace Cultiway.Content.Combat.BasicSpells;

internal readonly struct SpiritGuardPicture(Vector3 foot, float bodyHeight, float capacity, float remaining,
    float brokenAt, bool frontal, Vector2 facing, Vector2 breakNormal, Vector3 shardStart, Vector2 shardEnd)
{
    internal readonly Vector3 Foot = foot, ShardStart = shardStart;
    internal readonly Vector2 Facing = facing, BreakNormal = breakNormal, ShardEnd = shardEnd;
    internal readonly float BodyHeight = bodyHeight, Capacity = capacity, Remaining = remaining, BrokenAt = brokenAt;
    internal readonly bool Frontal = frontal;
}

internal sealed partial class SpiritGuardDrawing : IDisposable
{
    /// <summary>每地块像素数、画布边长和半圈罡面上的取样段数。</summary>
    private const int Density = 12, Size = 96, ArcSteps = 12;

    /// <summary>罡膜由暗边、青蓝本色和浅青反光组成，暖白留给真实受击。</summary>
    private const string Dark = "#284751", BackFace = "#4F818C", Face = "#579FA7",
        Rim = "#467681", Edge = "#A3D8D2", FlashEdge = "#C7F0E2", FlashCore = "#FFF4CE";

    /// <summary>画布上脚部的位置，留出头顶与余势所需的空间。</summary>
    private static readonly Vector2 BasePixel = new(Size / 2f, Size / 2f + 12f);

    /// <summary>原版人物身后的高弧和脚前透光的低弧。</summary>
    private readonly PixelWorldCanvas back, front;
    private readonly SpellAppearance grandAppearance;
    private readonly int seed;
    private SpiritGuardPicture picture;
    private IReadOnlyList<GuardHit> hits;

    /// <summary>半圈罡面的上弧和反向脚边，以及沿同一条弧铺出的窄边。</summary>
    private readonly Vector2[] surface = new Vector2[2 * (ArcSteps + 1)];
    private readonly Vector2[] rimBand = new Vector2[2 * (ArcSteps + 1)];

    /// <summary>分别把远侧罡面和脚前罡面放进人物前后画层。</summary>
    internal SpiritGuardDrawing(Transform root, int seed, SpellAppearance grandAppearance)
    {
        this.seed = seed;
        this.grandAppearance = grandAppearance;
        back = new PixelWorldCanvas(root, "护身罡 · 身后", RenderSortingLayerNames.Objects_4, -62,
            Size, Size, Density);
        front = new PixelWorldCanvas(root, "护身罡 · 脚前", RenderSortingLayerNames.EffectsTop_5, 1,
            Size, Size, Density);
        if (grandAppearance.Target > 1f) CreateGrandDrawing(root);
    }

    /// <summary>先画贴脚的壳或飞散的碎片，最后把每次真实吸收的亮点画到该击的位置。</summary>
    internal void Draw(float age, in SpiritGuardPicture picture, IReadOnlyList<GuardHit> hits)
    {
        this.picture = picture;
        this.hits = hits;
        Vector2 center = (Vector2)picture.Foot + Vector2.up * (picture.Foot.z + 12f / Density);
        back.Place(center, false);
        front.Place(center, false);
        back.Clear();
        front.Clear();

        float height = Mathf.Clamp(picture.BodyHeight * Density, 11f, 34f);
        float radius = height * .66f + 1.8f;
        if (picture.BrokenAt >= 0f)
        {
            DrawShards(age - picture.BrokenAt, radius, height);
            DrawLandingShard(age - picture.BrokenAt);
        }
        else
            DrawShell(age, radius, height);
        foreach (GuardHit hit in hits)
            DrawHit(hit, age);

        back.Publish();
        front.Publish();
        if (grandBack != null) DrawGrand(age);
    }

    /// <summary>两片相接的罡面由脚边升起，到期时向脚边收拢。</summary>
    /// <param name="age">从施放开始经过的世界秒数。</param>
    /// <param name="radius">围绕人物的横向半宽，单位为像素。</param>
    /// <param name="height">人物的绘制高度，单位为像素。</param>
    private void DrawShell(float age, float radius, float height)
    {
        float closing = Mathf.InverseLerp(Duration, Duration + SettleTime, age);
        DrawSurface(back, false, age, radius, height, closing);
        DrawSurface(front, true, age, radius, height, closing);
    }

    /// <summary>先找出变形后的连片轮廓，再铺上透光本色、窄边和一段侧向反光。</summary>
    /// <param name="layer">人物背后或身前的画层。</param>
    /// <param name="foreground">是否为脚前的低罡面。</param>
    /// <param name="age">从施放开始经过的世界秒数。</param>
    /// <param name="radius">罡面的横向半宽。</param>
    /// <param name="height">人物的绘制高度。</param>
    /// <param name="closing">到期后收拢的进度。</param>
    private void DrawSurface(PixelWorldCanvas layer, bool foreground, float age, float radius, float height,
        float closing)
    {
        float charge = picture.Remaining / picture.Capacity;
        float fade = 1f - closing;
        float startAngle = foreground ? 0f : Mathf.PI;
        float sweep = Mathf.PI;
        if (picture.Frontal)
        {
            sweep = FrontHalfAngle;
            bool startsAtFacing = foreground == (picture.Facing.x > 0f);
            if (!startsAtFacing) startAngle += Mathf.PI - sweep;
        }
        for (int index = 0; index <= ArcSteps; index++)
        {
            float angle = startAngle + sweep * index / ArcSteps;
            float near = Mathf.Sin(angle);
            float reach = ShellReach(age, near) * (1f - .93f * closing);
            Vector2 heel = OnShell(radius, height, angle, 0f);
            Vector2 crest = OnShell(radius, height, angle, reach) + BendRim(angle, age, height) * reach;
            int opposite = surface.Length - 1 - index;
            surface[index] = crest;
            surface[opposite] = heel;

            float side = Mathf.Abs(Mathf.Cos(angle));
            float thickness = Mathf.Lerp(foreground ? .55f : .86f, 1.55f, side) *
                Mathf.Lerp(.68f, 1.15f, charge) * Mathf.Lerp(.35f, 1f, fade);
            rimBand[index] = crest;
            rimBand[opposite] = Vector2.MoveTowards(crest, heel, thickness);
        }

        float film = foreground ? Mathf.Lerp(.10f, .21f, charge) : Mathf.Lerp(.21f, .36f, charge);
        layer.Poly(foreground ? Face : BackFace, fade * film, surface);
        layer.Poly(foreground ? Face : Rim, fade * (foreground ? .38f : .94f), rimBand);

        for (int index = 0; index <= ArcSteps; index++)
        {
            int opposite = surface.Length - 1 - index;
            rimBand[index] = Vector2.MoveTowards(surface[opposite], surface[index], foreground ? 1.1f : .8f);
            rimBand[opposite] = surface[opposite];
        }
        layer.Poly(Dark, fade * (foreground ? .40f : .31f), rimBand);

        int start = foreground ? 8 : 0;
        int end = foreground ? 12 : 7;
        float sheen = Mathf.Lerp(start + 1f, end - 1f, Mathf.Clamp01(age / Duration));
        for (int index = start; index < end; index++)
        {
            float gleam = 1f - Mathf.InverseLerp(.5f, 3.3f, Mathf.Abs(index + .5f - sheen));
            layer.Bar(surface[index], surface[index + 1], Mathf.Lerp(.40f, .83f, gleam), Edge,
                fade * gleam * (foreground ? .55f : .90f) * Mathf.Lerp(.60f, 1f, charge));
        }
    }

    /// <summary>远侧先起，脚前略晚，两侧的相接处同时升起。</summary>
    /// <param name="age">从施放开始经过的世界秒数。</param>
    /// <param name="near">圆周采样点的前后位置，正值为脚前。</param>
    private static float ShellReach(float age, float near) =>
        .14f + .86f * PixelMotion.EaseOut((age - .028f * near) / .15f);

    /// <summary>真实受击时只让迎击的那段罡边内陷，随即弹回。</summary>
    /// <param name="angle">沿脚边绕行的角度。</param>
    /// <param name="age">从施放开始经过的世界秒数。</param>
    /// <param name="height">人物的绘制高度。</param>
    private Vector2 BendRim(float angle, float age, float height)
    {
        Vector2 rimOutward = new(Mathf.Cos(angle), Mathf.Sin(angle));
        Vector2 bend = Vector2.zero;
        foreach (GuardHit hit in hits)
        {
            Vector2 normal = new(hit.Outward.x, -hit.Outward.y);
            float side = Mathf.InverseLerp(.48f, 1f, Vector2.Dot(normal, rimOutward));
            float progress = Mathf.Clamp01((age - hit.Time) / HitTime);
            float press = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.12f, .54f, progress));
            float rebound = .22f * Mathf.Sin(Mathf.PI * Mathf.InverseLerp(.38f, .88f, progress));
            float strength = Mathf.Lerp(1.6f, 2.6f + .16f * height, Mathf.Sqrt(hit.Amount / picture.Capacity));
            bend -= (normal - Vector2.up * .42f) * (side * side * (press - rebound) * strength);
        }
        return Vector2.ClampMagnitude(bend, height * .28f);
    }

    /// <summary>把同一片罡膜上的位置投影到原版的脚部坐标。</summary>
    /// <param name="radius">横向半宽。</param>
    /// <param name="height">人物的绘制高度。</param>
    /// <param name="angle">沿脚边绕行的角度。</param>
    /// <param name="reach">从脚边到罡面顶缘的比例。</param>
    private static Vector2 OnShell(float radius, float height, float angle, float reach)
    {
        float near = Mathf.Sin(angle);
        float rise = .61f - near * (near > 0f ? .33f : .40f);
        return BasePixel + new Vector2(Mathf.Cos(angle) * radius * (.86f + .14f * reach),
            near * radius * .32f * (1f - .22f * reach) - height * rise * reach);
    }

    /// <summary>真实撞点先压出一片亮折面，再沿切向放开几枚细屑。</summary>
    /// <param name="hit">实际吸收的位置、方向和量。</param>
    /// <param name="age">从施放开始经过的世界秒数。</param>
    private void DrawHit(GuardHit hit, float age)
    {
        float progress = Mathf.Clamp01((age - hit.Time) / HitTime);
        Vector3 offset = hit.Point - picture.Foot;
        Vector2 point = BasePixel + new Vector2(offset.x, -offset.y - offset.z) * Density;
        Vector2 normal = new(hit.Outward.x, -hit.Outward.y);
        if (normal == Vector2.zero) normal = Vector2.down;
        Vector2 tangent = new(-normal.y, normal.x);
        PixelWorldCanvas layer = hit.Outward.y > .12f ? back : front;
        float size = Mathf.Lerp(2.4f, 5.8f, Mathf.Sqrt(hit.Amount / picture.Capacity));
        float flash = 1f - Mathf.InverseLerp(.16f, .62f, progress);
        float core = 1f - Mathf.InverseLerp(.15f, .35f, progress);
        float spread = size * (1f + .36f * progress);
        if (flash > 0f)
        {
            Vector2 left = point - tangent * spread - normal * (size * .43f);
            Vector2 right = point + tangent * (spread * .84f) - normal * (size * .58f);
            Vector2 ridge = point + normal * (size * .32f);
            layer.Poly(Rim, .66f * flash, left, ridge, right, point - normal * size * .74f);
            layer.Poly(FlashEdge, .93f * flash, left, ridge, right, point - normal * (size * .15f));
            layer.Bar(point - tangent * (size * .54f), point + tangent * (size * .35f),
                Mathf.Lerp(.55f, 1f, core), FlashCore, core);
        }

        float drift = PixelMotion.EaseOut(progress);
        for (int index = 0; index < 4; index++)
        {
            Vector2 travel = normal * (size + index * .8f) + tangent * ((index - 1.5f) * size * 1.4f);
            Vector2 fleck = point + travel * drift + Vector2.down * (progress * 2.2f);
            layer.Bar(fleck, fleck + travel.normalized * (2.6f - drift), .55f,
                index == 1 ? FlashEdge : Edge, .88f * (1f - progress));
        }
    }

    /// <summary>破盾时从原罡面剥出宽片，受力一侧先飞开，小碎屑最后落低。</summary>
    /// <param name="age">破盾后经过的世界秒数。</param>
    /// <param name="radius">破盾时的横向半宽。</param>
    /// <param name="height">破盾时人物的绘制高度。</param>
    private void DrawShards(float age, float radius, float height)
    {
        const int shardCount = 12;
        float arc = picture.Frontal ? 2f * FrontHalfAngle : 2f * Mathf.PI;
        float startAngle = picture.Frontal ? (picture.Facing.x > 0f ? 0f : Mathf.PI) - FrontHalfAngle : 0f;
        float step = arc / shardCount;
        float phase = Mathf.Clamp01(age / ShatterTime);
        for (int index = 0; index < shardCount; index++)
        {
            float angle = startAngle + (index + .5f) * step;
            float near = Mathf.Sin(angle);
            Vector2 outward = new(Mathf.Cos(angle), near);
            float force = .5f + .5f * Vector2.Dot(outward, new Vector2(picture.BreakNormal.x, -picture.BreakNormal.y));
            float variation = PixelMotion.Noise(seed, index);
            float delay = .19f * (1f - force) + .07f * variation;
            float progress = Mathf.InverseLerp(delay, .78f + .17f * variation, phase);
            float fade = 1f - Mathf.InverseLerp(.36f, 1f, progress);
            float reach = ShellReach(picture.BrokenAt, near);
            Vector2 travel = new(outward.x, outward.y * .62f);
            PixelWorldCanvas layer = near > 0f ? front : back;
            if (fade > 0f)
            {
                float spread = PixelMotion.EaseOut(progress);
                float width = step * Mathf.Lerp(.44f, .13f, progress);
                float turn = (variation - .5f) * step * spread;
                float lift = reach * Mathf.Lerp(.96f, .55f, progress);
                Vector2 drift = travel * (.55f + (3f + radius * (.38f + .37f * force)) * spread) +
                    Vector2.up * (height * (.39f * progress * progress - .27f * progress));
                Vector2 left = OnShell(radius, height, angle + turn - width, lift) + drift;
                Vector2 right = OnShell(radius, height, angle + turn + width, lift * .89f) + drift;
                Vector2 point = OnShell(radius, height, angle + turn + width * .31f,
                    lift * Mathf.Lerp(.26f + .27f * variation, .72f, progress)) + drift;
                layer.Poly(near > 0f ? Face : Rim, fade * .84f, left, right, point);
                layer.Bar(left, right, Mathf.Lerp(.83f, .42f, progress), Edge, fade * .87f);
            }

            float fleckAge = Mathf.InverseLerp(delay * .50f, .87f + .13f * variation, phase);
            float tail = Mathf.InverseLerp(1f, .59f, fleckAge) * Mathf.InverseLerp(0f, .21f, fleckAge);
            if (tail <= 0f) continue;

            Vector2 origin = OnShell(radius, height, angle - .18f, reach * (.32f + .48f * variation));
            Vector2 fly = travel * (8f + radius * (.36f + .30f * force)) + Vector2.down * (3f + 9f * variation);
            Vector2 fleck = origin + fly * PixelMotion.EaseOut(fleckAge) +
                Vector2.up * (height * .48f * fleckAge * fleckAge);
            layer.Bar(fleck, fleck - fly.normalized * Mathf.Lerp(3.1f, 1.25f, fleckAge), .55f,
                variation > .54f ? FlashEdge : Rim, tail * .90f);
        }
    }

    /// <summary>把最大的一片画到实测落脚边，落地前沿短抛弧下滑。</summary>
    /// <param name="age">破盾后经过的世界秒数。</param>
    private void DrawLandingShard(float age)
    {
        if (picture.BreakNormal == Vector2.zero || picture.Foot.z > .05f) return;
        float travel = Mathf.Clamp01(age / ShardFlightTime);
        Vector3 landing = new(picture.ShardEnd.x, picture.ShardEnd.y, 0f);
        Vector3 offset = Vector3.Lerp(picture.ShardStart, landing, travel) - picture.Foot;
        offset.z += .22f * Mathf.Sin(Mathf.PI * travel);
        Vector2 point = BasePixel + new Vector2(offset.x, -offset.y - offset.z) * Density;
        Vector2 edge = new Vector2(1f, .8f - 1.18f * travel);
        float fade = 1f - Mathf.InverseLerp(ShardFlightTime, ShatterTime, age);
        front.Poly(Face, fade, point - edge * 3f, point + Vector2.up * 2.25f, point + edge * 3f);
        front.Bar(point - edge * 3f, point + edge * 3f, .7f, Edge, fade);
    }

    public void Dispose()
    {
        back.Dispose();
        front.Dispose();
        grandBack?.Dispose();
        grandFront?.Dispose();
    }
}
