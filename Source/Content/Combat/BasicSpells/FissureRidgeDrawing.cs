using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在原版脚点下画短导向和逐段翻起的土板。</summary>
internal sealed class FissureRidgeDrawing : IDisposable
{
    /// <summary>每格八像素，画布能容纳任意朝向的四格裂缝与低矮断面。</summary>
    private const int Density = 8, Side = 80;
    /// <summary>岩层在最高一拍能离开实际接触面多少世界格。</summary>
    private const float MaxCliff = 5.4f;
    /// <summary>巨崖可向两边翻出的岩面宽度。岩檐外伸，受击仍按脚下的土带算。</summary>
    private const float Overhang = 2.2f;
    /// <summary>裂隙、背光土面、表土、暖色断面、断面尖角和土尘的颜色。</summary>
    private const string Seam = "#3c2a24", Shade = "#634535", Soil = "#886446",
        Cut = "#bd8d58", Edge = "#ddae75", Dust = "#a4815c";

    /// <summary>原版整身人物位于这张土层前方。</summary>
    private readonly PixelWorldCanvas ground;
    /// <summary>由施放提供正在生效的地块边界。</summary>
    private readonly Func<Vector2, bool> openAt;
    /// <summary>画布中心对应的脚点和本次裂缝的两个地面方向。</summary>
    private Vector2 origin;
    private readonly Vector2 forward, across;
    /// <summary>朝向画面下方的一侧和各段碎土的固定种子。</summary>
    private readonly float nearSide;
    private readonly int seed;
    /// <summary>画布中央的像素坐标。</summary>
    private readonly Vector2 foot;
    /// <summary>本次实地土带的宽度、巨相倍率和成形时间。</summary>
    private readonly float halfWidth;
    private readonly SpellAppearance look;

    /// <summary>把点状像素固定在原版脚点的地面层。</summary>
    /// <param name="parent">本次施放所在世界。</param>
    /// <param name="origin">出脚时的人物脚点。</param>
    /// <param name="forward">裂缝沿地面推进的方向。</param>
    /// <param name="across">裂缝地面横向。</param>
    /// <param name="openAt">判断像素投影所在的地块是否可通行。</param>
    /// <param name="seed">本次施放的固定种子。</param>
    /// <param name="reach">实地行程。</param>
    /// <param name="halfWidth">实地土带的半宽。</param>
    /// <param name="look">巨相随时间成形的曲线。</param>
    internal FissureRidgeDrawing(Transform parent, Vector2 origin, Vector2 forward, Vector2 across,
        Func<Vector2, bool> openAt, int seed, float reach, float halfWidth, SpellAppearance look)
    {
        this.origin = origin;
        this.forward = forward;
        this.across = across;
        this.openAt = openAt;
        this.seed = seed;
        this.halfWidth = halfWidth;
        this.look = look;
        nearSide = across.y < 0f || across.y == 0f && across.x > 0f ? halfWidth : -halfWidth;
        float heightRoom = look.NeedsScaleDrawing ? MaxCliff + Overhang : 0f;
        int side = Mathf.Max(Side, 2 * CeilToInt((reach + halfWidth + heightRoom + .5f) * Density));
        foot = Vector2.one * (side * .5f);
        ground = new PixelWorldCanvas(parent, "裂脊 · 土层", RenderSortingLayerNames.Objects_4, -108,
            side, side, Density);
        ground.Place(origin, false);
    }

    internal void Place(Vector2 point, float lift)
    {
        origin = point;
        ground.Place(point + Vector2.up * lift, false);
    }

    /// <summary>先画正在推进的窄缝，再按前后叠放已抬起的各段，最后画真实挡点土尘。</summary>
    /// <param name="time">施放已经过的世界秒数。</param>
    /// <param name="ridges">确实抬起过的段与各自时点。</param>
    /// <param name="guideFrom">这一小段导向的起点距离。</param>
    /// <param name="guideTo">真实前缘距离。</param>
    /// <param name="blockedAt">撞停发生的时间，未撞时为负。</param>
    /// <param name="obstruction">实际碰到的格面或格角。</param>
    /// <param name="fallTime">本次土脊开始回落的时点。</param>
    /// <param name="life">每段从升起算起的寿命。</param>
    internal void Draw(float time, IReadOnlyList<FissureRidgeCast.Ridge> ridges, float guideFrom, float guideTo,
        float blockedAt, Vector2 obstruction, float fallTime, float life)
    {
        ground.Clear();
        float dustAge = time - blockedAt;
        bool blocked = blockedAt >= 0f;
        float guideAlpha = blocked ? 1f - Clamp01(dustAge / FissureRidgeCast.DustLife) : 1f;
        bool grand = look.NeedsScaleDrawing;
        if (grand && guideTo > guideFrom)
        {
            ground.Poly(Shade, guideAlpha * .87f, At(guideFrom, -halfWidth), At(guideTo, -halfWidth),
                At(guideTo, halfWidth), At(guideFrom, halfWidth));
            ground.Bar(At(guideFrom, nearSide * .92f), At(guideTo, nearSide * .92f), 1.35f, Cut, guideAlpha);
        }
        DrawGuide(guideFrom, guideTo, guideAlpha);

        for (int layer = 0; layer < ridges.Count; layer++)
        {
            int index = forward.y > 0f ? ridges.Count - 1 - layer : layer;
            RidgeAt(ridges[index], time, index, grand, fallTime, life);
        }
        if (blocked && dustAge < FissureRidgeCast.DustLife) DrawDust(obstruction, dustAge);

        ClipPixels(blocked ? guideTo : float.PositiveInfinity);
        if (grand)
        {
            // 土层按地块裁边。立起的断面可遮到远处地面，所以另在裁边后作画。
            for (int layer = 0; layer < ridges.Count; layer++)
            {
                int index = forward.y > 0f ? ridges.Count - 1 - layer : layer;
                DrawCliff(ridges[index], time, index, fallTime, life);
            }
        }
        ground.Publish();
    }

    /// <summary>在地表留下崖根，基础术则完整沿用低土板的画法。</summary>
    private void RidgeAt(in FissureRidgeCast.Ridge ridge, float time, int index, bool grand, float fallTime, float life)
    {
        float age = time - ridge.RaisedAt;
        if (!grand)
        {
            DrawRidge(ridge, age, index);
            return;
        }
        if (age >= life) return;
        float alpha = 1f - InverseLerp(fallTime + .07f, life, age);
        float advance = PixelMotion.EaseOut(age / .21f);
        float settle = Mathf.SmoothStep(0f, 1f, InverseLerp(fallTime, life, age));
        float skirt = halfWidth + Lerp(0f, 1.45f, advance * (1f - settle));
        float middle = (ridge.From + ridge.To) * .5f;
        float length = ridge.To - ridge.From;
        float from = middle - length * .5f * advance;
        float to = middle + length * .5f * advance;
        ground.Poly(Shade, alpha, At(from, 0f), At(Lerp(from, to, .27f), -skirt * .83f),
            At(Lerp(from, to, .69f), -skirt), At(to, -halfWidth * .38f), At(to, halfWidth * .55f),
            At(Lerp(from, to, .77f), skirt * .86f), At(Lerp(from, to, .30f), skirt), At(from, halfWidth * .43f));
        ground.Poly(Soil, alpha, At(from, nearSide * .72f), At(middle, Mathf.Sign(nearSide) * skirt),
            At(to, nearSide * .55f), At(middle, nearSide * .43f));
        ground.Bar(At(from, 0f), At(to, 0f), 2.8f, Seam, alpha);
    }

    /// <summary>先从每节的中线打开岩盖，再把两岸连续的断面翻开，最后分边沉回。</summary>
    /// <param name="ridge">实地确认的这一段土带。</param>
    /// <param name="time">全段施放经过的世界秒数。</param>
    /// <param name="section">本段编号，决定岩层起伏和先沉的一边。</param>
    /// <param name="fallTime">本段开始回落的时点。</param>
    /// <param name="life">本段从升起到收尽的寿命。</param>
    private void DrawCliff(in FissureRidgeCast.Ridge ridge, float time, int section, float fallTime, float life)
    {
        float age = time - ridge.RaisedAt;
        if (age >= life) return;
        float length = ridge.To - ridge.From;
        float middle = (ridge.From + ridge.To) * .5f;
        if (!openAt(origin + forward * middle)) return;
        float growth = Clamp((look.At(time, look.Seconds) - 1f) * .47f, .26f, MaxCliff) *
            Lerp(.34f, 1f, Clamp01(length / 2f));
        for (int layer = 0; layer < 2; layer++)
        {
            int sample = section * 23 + layer * 5;
            float side = (layer == 0 ? -1f : 1f) * Mathf.Sign(nearSide);
            float unfold = PixelMotion.EaseOut(age / (.17f + layer * .04f));
            float lift = PixelMotion.EaseOut(age / (.12f + layer * .048f));
            float fall = fallTime + ((section + layer) % 2 == 0 ? 0f : .115f);
            float drop = Mathf.SmoothStep(0f, 1f, InverseLerp(fall, life - .035f, age));
            float alpha = 1f - InverseLerp(fall + .13f, life, age);
            float h = Density * growth * Lerp(.66f, 1f, PixelMotion.Noise(seed, sample)) * lift * (1f - drop);
            if (h < .8f) continue;

            // 先从中段向两头开裂。回落时岩檐继续外摆，最后沿各自的斜面滑进根部。
            float openLength = length * Lerp(.13f, .5f, unfold) * Lerp(1f, .60f, drop);
            float pivot = middle + (layer == 0 ? -.21f : .21f) * length * drop;
            float from = Max(ridge.From, pivot - openLength), to = Min(ridge.To, pivot + openLength);
            float bend = Lerp(from, to, Lerp(.38f, .64f, PixelMotion.Noise(seed, sample + 1)));
            float eave = halfWidth + Overhang * unfold * (1f - drop * drop);
            Vector2 heel = At(from, side * halfWidth * .51f), toe = At(to, side * halfWidth * .65f);
            Vector2 root = At(bend, side * halfWidth);
            Vector2 lipA = At(from, side * eave * .57f) - Vector2.up * (h * .64f);
            Vector2 crown = At(bend, side * eave * .71f) - Vector2.up * (h * .99f);
            Vector2 lipB = At(to, side * eave * .58f) - Vector2.up * (h * .73f);
            Vector2 edge = At(bend, side * eave) - Vector2.up * (h * (.56f - drop * .18f));

            ground.Poly(Seam, alpha, heel, lipA, crown, lipB, toe, root);
            ground.Poly(layer == 0 ? Shade : Soil, alpha, heel, lipA, crown, edge, root);
            ground.Poly(layer == 0 ? Soil : Cut, alpha, lipA, crown, lipB, edge);
            ground.Poly(Cut, alpha * .84f, lipA, crown, lipB, Vector2.Lerp(edge, crown, .36f));
            ground.Bar(lipA, crown, 2.5f, Edge, alpha);
            ground.Bar(crown, lipB, 2.1f, Edge, alpha);
            ground.Bar(Vector2.Lerp(lipA, heel, .49f), Vector2.Lerp(edge, root, .42f), 2.6f, Shade, alpha);
            ground.Bar(Vector2.Lerp(edge, root, .46f), Vector2.Lerp(lipB, toe, .60f), 2.1f, Soil, alpha);

            float chipAge = InverseLerp(fall, life - .04f, age);
            if (chipAge > 0f)
            {
                Vector2 chip = Vector2.Lerp(edge, At(Lerp(bend, to, .39f), side * eave * .87f), chipAge);
                ground.Box(chip.x, chip.y, 3f, 2f, Edge, alpha * (1f - chipAge));
            }
        }
    }

    /// <summary>把前缘前进画成窄折缝，浅色只露在前端几粒松土上。</summary>
    /// <param name="from">导向实际起点。</param>
    /// <param name="to">当前已抵达的前缘。</param>
    /// <param name="alpha">撞停以后短暂回暗。</param>
    private void DrawGuide(float from, float to, float alpha)
    {
        const float spacing = .23f;
        if (to - from < .05f || alpha <= 0f) return;
        Vector2 previous = At(from, 0f);
        for (int step = 1; from + (step - 1) * spacing < to; step++)
        {
            float start = from + (step - 1) * spacing;
            float end = Min(to, start + spacing);
            float side = (step % 2 == 0 ? -.11f : .10f) * Clamp01((end - start) / spacing);
            Vector2 next = At(end, side);
            ground.Bar(previous, next, .66f, Seam, alpha);
            if (to - start < .48f)
            {
                Vector2 lip = Project(across * (nearSide * .34f));
                ground.Bar(Vector2.Lerp(previous, next, .27f) + lip, next + lip, .47f, Cut, alpha * .87f);
            }
            previous = next;
        }
    }

    /// <summary>让一块低土板先翻出错开的断面，再从同一个脚印落回去。</summary>
    /// <param name="ridge">抬升范围和起始时点。</param>
    /// <param name="age">从抬升那一帧起经过的时间。</param>
    /// <param name="index">本次施放的第几段。</param>
    private void DrawRidge(in FissureRidgeCast.Ridge ridge, float age, int index)
    {
        if (age >= FissureRidgeCast.RidgeLife) return;
        float lift = PixelMotion.EaseOut(age / .075f);
        float sink = InverseLerp(FissureRidgeCast.FallAfter, .235f, age);
        float fade = 1f - InverseLerp(.19f, FissureRidgeCast.RidgeLife, age);
        float start = ridge.From, length = ridge.To - start;
        float height = Lerp(1.65f, 3.8f, lift) * (1f - .90f * sink) * Lerp(.75f, 1f, Clamp01(length));
        float crown = .46f + (index % 2 == 0 ? -.09f : .07f);
        Vector2 Local(float along, float cross) => At(start + length * along, nearSide * cross);

        Vector2 heel = Local(.025f, .09f), tip = Local(.985f, -.08f);
        Vector2 back = Local(.32f, -.91f), front = Local(.53f, .96f);
        Vector2 shoulder = Local(.81f, .64f);
        Vector2 shelf = Local(crown - .15f, -.57f) - Vector2.up * (height * .72f);
        Vector2 crest = Local(crown + sink * .09f, -.51f) - Vector2.up * height;
        Vector2 ledge = Local(.76f, -.43f) - Vector2.up * (height * .87f);
        Vector2 fold = Local(crown + .23f, .44f) - Vector2.up * (height * (.68f - .08f * sink));
        Vector2 nose = Local(.90f, -.32f) - Vector2.up * (height * .51f);

        ground.Poly(Seam, fade * .83f, heel, back, tip, shoulder, front, Local(.18f, .76f));
        ground.Poly(Shade, fade, heel, shelf, crest, ledge, nose, tip, shoulder, front);
        ground.Poly(Soil, fade, heel, shelf, back, crest, fold, front);
        ground.Poly(Cut, fade, shelf, crest, ledge, nose, tip, fold, back);
        ground.Poly(Edge, fade * (1f - .73f * sink), shelf, crest, ledge, Vector2.Lerp(ledge, fold, .54f),
            Vector2.Lerp(crest, fold, .58f));
        ground.Bar(fold, Vector2.Lerp(front, shoulder, .54f), .48f, Seam, fade * .85f);
        ground.Bar(heel, front, .46f, Seam, fade);
        DrawGrit(start, length, age, index);
    }

    /// <summary>少量翻起的土粒留在所在段的脚印里，先跳一下再落地。</summary>
    /// <param name="start">这段的真实起点距离。</param>
    /// <param name="length">这段的真实抬升长度。</param>
    /// <param name="age">抬升后经过的时间。</param>
    /// <param name="section">当前分段编号。</param>
    private void DrawGrit(float start, float length, float age, int section)
    {
        for (int index = 0; index < 3; index++)
        {
            int sample = section * 19 + index * 4;
            float flight = Lerp(.115f, .185f, PixelMotion.Noise(seed, sample));
            float at = Clamp01(age / flight);
            float fade = 1f - InverseLerp(flight, .24f, age);
            float along = start + length * Lerp(.22f, .84f, PixelMotion.Noise(seed, sample + 1));
            float side = nearSide * (index == 1 ? -1f : 1f) * Lerp(.34f, .91f, at);
            Vector2 foot = At(along, side);
            float loft = Lerp(1.2f, 2.8f, PixelMotion.Noise(seed, sample + 2));
            Vector2 chip = foot - Vector2.up * (4f * loft * at * (1f - at));
            ground.Box(chip.x, chip.y, index == 0 ? 2f : 1f, 1f, at < .68f ? Cut : Soil, fade);
        }
    }

    /// <summary>挡点只压出几粒向来处回弹的碎土。</summary>
    /// <param name="contact">真实格面上的碰点。</param>
    /// <param name="age">从前缘撞停到现在的时间。</param>
    private void DrawDust(Vector2 contact, float age)
    {
        float fade = 1f - Clamp01(age / FissureRidgeCast.DustLife);
        float drift = PixelMotion.EaseOut(age / FissureRidgeCast.DustLife);
        Vector2 press = foot + Project(contact - origin - forward * .12f);
        ground.Disc(press, 2f, 1f, Seam, fade * .85f);
        for (int index = 0; index < 5; index++)
        {
            float retreat = .12f + drift * (.10f + .055f * index);
            float spread = (index - 2) * (.04f + .025f * drift);
            float loft = 1.45f * 4f * drift * (1f - drift) * (1f - .12f * index);
            Vector2 pixel = foot + Project(contact - origin - forward * retreat + across * spread)
                - Vector2.up * loft;
            ground.Box(pixel.x, pixel.y, index == 1 ? 2f : 1f, 1f, index < 2 ? Cut : Dust, fade);
        }
    }

    /// <summary>裁掉投影落入挡格的像素，并将撞停后的画面全部收在真实前缘内。</summary>
    /// <param name="stop">实际挡点在行进方向上的距离，畅通时不额外截断。</param>
    private void ClipPixels(float stop)
    {
        ground.CutTiles(origin, openAt, forward, stop);
    }

    /// <summary>把真实脚点转成画布上的俯视坐标。</summary>
    /// <param name="along">沿裂缝的实际地块距离。</param>
    /// <param name="side">离中心线的实际地块距离。</param>
    private Vector2 At(float along, float side) => foot + Project(forward * along + across * side);

    /// <summary>地面朝上的方向在画布上向上，画布纵轴向下。</summary>
    /// <param name="offset">以地块为单位的地面位移。</param>
    private static Vector2 Project(Vector2 offset) => new(offset.x * Density, -offset.y * Density);

    /// <summary>随施放收回这张临时地面层。</summary>
    public void Dispose() => ground.Dispose();
}
