using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在实际麦苗朝镜头的一侧抽出小芽，翻开叶面再弯回根部。</summary>
internal sealed class SproutPulseDrawing : IDisposable
{
    /// <summary>从实际促进到画面收尽的世界秒数。</summary>
    internal const float Duration = .52f;

    /// <summary>每格的画布像素数，以及覆盖全部落点的画布边长。</summary>
    private const int Density = 16, Size = 6 * Density;

    /// <summary>巨相额外占用的时间与画布，含实际麦根、展根和抽高后的麦穗。</summary>
    private const float GrandDuration = 1.62f, MaxForm = 8f;
    private const int GrandDensity = 10, GrandSize = 40 * GrandDensity;

    /// <summary>深绿托住叶形，嫩绿与浅黄绿分别表现叶面和叶脉。</summary>
    private const string Dark = "#285638", Green = "#6caa45", NewLeaf = "#a6df5e", Vein = "#e4f9a2";

    /// <summary>金麦穗的暗壳、厚黄麦粒和受光边。</summary>
    private const string Husk = "#6e512c", Kernel = "#dfad4f", Sunlit = "#fff1a2";

    /// <summary>固定在地图网格上的画层，以及对应的格心和实际生长位置。</summary>
    private readonly PixelWorldCanvas canvas;
    private readonly Vector2 anchor;
    private readonly IReadOnlyList<Vector2> grown;
    private readonly SpellAppearance appearance;

    /// <summary>普通嫩叶与巨麦各自的完整收势时间。</summary>
    internal float Lifetime => appearance.Target > 1f ? GrandDuration : Duration;

    /// <summary>为本次所有成功的麦苗创建一张共用画布。</summary>
    /// <param name="parent">所属世界的画层根。</param>
    /// <param name="centre">施放点选的地图位置。</param>
    /// <param name="grown">确实得到促进的格心。</param>
    /// <param name="appearance">巨相的目标体量和抽茎速度。</param>
    internal SproutPulseDrawing(Transform parent, Vector2 centre, IReadOnlyList<Vector2> grown,
        SpellAppearance appearance)
    {
        this.grown = grown;
        this.appearance = appearance;
        anchor = new Vector2(Floor(centre.x) + .5f, Floor(centre.y) + .5f);
        int size = appearance.Target > 1f ? GrandSize : Size;
        canvas = new PixelWorldCanvas(parent, "催芽 · 麦苗旁的嫩叶", RenderSortingLayerNames.EffectsTop_5, 1,
            size, size, appearance.Target > 1f ? GrandDensity : Density);
        canvas.Place(anchor, false);
    }

    /// <summary>依次画出抽茎、错开翻叶和弯低回落。</summary>
    /// <param name="age">从实际促进开始经过的世界秒数。</param>
    internal void Draw(float age, Vector3? size = null)
    {
        if (appearance.Target > 1f)
        {
            DrawGrand(age);
            return;
        }

        Vector3 scale = size ?? Vector3.one;
        float plane = Max(scale.x, scale.y);
        canvas.SetWorldScale(plane, scale.z);
        canvas.Place(anchor, false);
        canvas.Clear();
        foreach (Vector2 point in grown)
        {
            Vector2 offset = point - anchor;
            Vector2 root = Vector2.one * (Size * .5f) + new Vector2(offset.x / plane, -offset.y / scale.z) * Density;
            float side = (FloorToInt(point.x + point.y) & 1) == 0 ? 1f : -1f;
            PaintSprout(root + new Vector2(3f * side, 6f), age, side);
        }
        canvas.Publish();
    }

    internal void DrawMoving(Vector3 position, Vector2 forward, Vector3 size, float progress)
    {
        canvas.SetWorldScale(Max(size.x, size.y), size.z);
        canvas.Place((Vector2)position + Vector2.up * position.z, false);
        canvas.Clear();
        PaintSprout(Vector2.one * (Size * .5f), Lerp(.08f, .23f, progress), forward.x < 0f ? -1f : 1f);
        canvas.Publish();
    }

    private void PaintSprout(Vector2 root, float age, float side)
    {
        float rise = PixelMotion.EaseOut(InverseLerp(0f, .14f, age));
        float firstLeaf = PixelMotion.EaseOut(InverseLerp(.035f, .18f, age));
        float secondLeaf = PixelMotion.EaseOut(InverseLerp(.075f, .22f, age));
        float fall = SmoothStep(0f, 1f, InverseLerp(.24f, Duration, age));
        float fade = 1f - SmoothStep(0f, 1f, InverseLerp(.32f, Duration, age));
        string face = age < .30f ? NewLeaf : Green;

        Vector2 tip = root + new Vector2(side * Lerp(.9f, 2.65f, fall), -Lerp(1.4f, 7.4f, rise) + 5.2f * fall);
        Vector2 joint = Vector2.Lerp(root, tip, .53f) - new Vector2(.55f * side, 0f);
        canvas.Disc(root, 1.8f, .9f, Dark, .8f * fade);
        canvas.Bar(root, joint, .75f, Dark, fade);
        canvas.Bar(joint, tip, .75f, Dark, fade);
        canvas.Bar(root, joint, .44f, Green, fade);
        canvas.Bar(joint, tip, .44f, face, fade);

        if (firstLeaf > 0f)
            Leaf(joint, new Vector2(-3.8f * side, Lerp(-2.4f, 1.2f, fall)), firstLeaf, fall, face, fade);
        if (secondLeaf > 0f)
            Leaf(tip, new Vector2(Lerp(3.4f, 1.3f, fall) * side, Lerp(-1.2f, 2f, fall)),
                secondLeaf, fall, face, fade);
    }

    /// <summary>先沿地面张开分杈麦根，再抽茎翻叶和织出麦穗，最后伏回根部。</summary>
    /// <param name="age">从原版麦苗实际增长起经过的世界秒数。</param>
    private void DrawGrand(float age)
    {
        float form = Min(MaxForm, appearance.At(age, appearance.Seconds));
        float fade = 1f - SmoothStep(0f, 1f, InverseLerp(1.20f, GrandDuration, age));
        float fold = SmoothStep(0f, 1f, InverseLerp(1.04f, GrandDuration, age));
        float stretch = PixelMotion.EaseOut(InverseLerp(.08f, .64f, age)) * (1f - .87f * fold);
        float spread = PixelMotion.EaseOut(InverseLerp(0f, .51f, age)) * (1f - .76f * fold);

        canvas.Clear();
        foreach (Vector2 point in grown)
        {
            Vector2 offset = point - anchor;
            Vector2 root = Vector2.one * (GrandSize * .5f) + new Vector2(offset.x, -offset.y) * GrandDensity;
            float side = (FloorToInt(point.x + point.y) & 1) == 0 ? 1f : -1f;
            int roots = Clamp(CeilToInt(form), 3, 8);
            for (int index = 0; index < roots; index++)
            {
                float angle = (index + side * .125f) * 2f * PI / roots;
                Vector2 axis = new(Cos(angle), Sin(angle));
                Vector2 reach = new Vector2(axis.x, axis.y * .55f) * (form * 11.7f * spread);
                Vector2 turn = new Vector2(-reach.y, reach.x);
                Vector2 fork = root + reach * .56f + turn * .07f * side;
                Vector2 edge = turn.normalized * (1f + form * .45f) * spread;
                canvas.Poly(Dark, fade, root, fork + edge, root + reach, fork - edge);
                canvas.Bar(root, fork, 1.3f, NewLeaf, fade);
                canvas.Bar(fork, root + reach * .90f, 1.1f, Green, fade);
                canvas.Bar(fork, root + reach * .83f + turn * .22f * side, 1.8f, Dark, fade);
                canvas.Bar(fork, root + reach * .80f + turn * .20f * side, .9f, NewLeaf, fade);
            }

            if (stretch <= 0f) continue;
            DrawStalk(root, -side, form * .73f, stretch, fold, age - .10f, fade * .92f);
            DrawStalk(root, side * 1.45f, form * .58f, stretch, fold, age - .20f, fade * .94f);
            DrawStalk(root, side * .53f, form, stretch, fold, age, fade);
        }
        canvas.Publish();
    }

    /// <summary>从同一麦根画一茎麦穗，分两节抽高，叶面和穗粒先后展开。</summary>
    /// <param name="root">确认生长的麦根。</param>
    /// <param name="lean">侧茎的偏向和张开程度。</param>
    /// <param name="form">本茎的当前体量。</param>
    /// <param name="stretch">已经抽高的比例。</param>
    /// <param name="fold">收势时伏回根部的比例。</param>
    /// <param name="age">本茎自己的起势时间。</param>
    /// <param name="fade">本茎的可见度。</param>
    private void DrawStalk(Vector2 root, float lean, float form, float stretch, float fold, float age, float fade)
    {
        float opened = PixelMotion.EaseOut(InverseLerp(.14f, .66f, age));
        float headed = PixelMotion.EaseOut(InverseLerp(.36f, .83f, age));
        Vector2 elbow = root + new Vector2(lean * 3.8f, -7.9f) * (form * stretch);
        Vector2 crown = elbow + new Vector2(lean * (4.3f + 3f * fold), -5.1f) * (form * stretch);
        float stem = 1f + form * .58f;
        canvas.Bar(root, elbow, stem, Dark, fade);
        canvas.Bar(elbow, crown, stem * .78f, Dark, fade);
        canvas.Bar(root, elbow, stem * .52f, NewLeaf, fade);
        canvas.Bar(elbow, crown, stem * .44f, Green, fade);

        float side = lean > 0f ? 1f : -1f;
        for (int index = 0; index < 4; index++)
        {
            float ratio = (index + 1f) / 5f;
            Vector2 joint = Vector2.Lerp(root, elbow, ratio);
            float outward = (index & 1) == 0 ? side : -side;
            Vector2 reach = new Vector2(outward * Lerp(9.2f, 5.2f, ratio), -3.5f + 6f * fold) * form;
            float open = Clamp01(opened * 1.45f - ratio * .42f);
            if (open > 0f)
                Leaf(joint, reach, open, fold, index % 2 == 0 ? NewLeaf : Green, fade, stem * .94f);
        }

        if (headed <= 0f) return;
        Vector2 grainAxis = (crown - elbow).normalized;
        Vector2 wing = new(-grainAxis.y, grainAxis.x);
        for (int index = 0; index < 6; index++)
        {
            float ratio = (index + 1f) / 6f;
            Vector2 basePoint = Vector2.Lerp(elbow, crown, .33f + .67f * ratio);
            float width = Mathf.Sin(PI * (.19f + ratio * .69f)) * form * headed;
            for (int face = -1; face <= 1; face += 2)
            {
                Vector2 belly = basePoint + wing * (face * width * .94f) + grainAxis * width * .73f;
                Vector2 tip = basePoint + wing * (face * width * 1.24f) + grainAxis * width * 1.61f;
                canvas.Poly(Husk, fade, basePoint, belly - grainAxis * width * .36f, tip,
                    belly + grainAxis * width * .36f);
                canvas.Bar(belly, Vector2.Lerp(belly, tip, .71f), Max(.5f, width * .40f), Kernel, fade);
                canvas.Bar(belly, Vector2.Lerp(belly, tip, .61f), Max(.4f, width * .18f), Sunlit, fade);
                canvas.Bar(tip, tip + grainAxis * width * .84f, .72f, Sunlit, fade);
            }
        }
    }

    /// <summary>叶面从细芯翻宽，落下时收成一条暗边。</summary>
    /// <param name="root">叶柄接到茎上的像素位置。</param>
    /// <param name="reach">全开时叶尖相对叶柄的方向与距离。</param>
    /// <param name="open">叶面展开程度。</param>
    /// <param name="fall">叶片折回程度。</param>
    /// <param name="face">当前叶面的颜色。</param>
    /// <param name="fade">这片叶子的可见程度。</param>
    /// <param name="thickness">巨相叶面随茎一同变厚。</param>
    private void Leaf(Vector2 root, Vector2 reach, float open, float fall, string face, float fade,
        float thickness = 1f)
    {
        Vector2 tip = root + reach * open;
        Vector2 belly = Vector2.Lerp(root, tip, .58f);
        Vector2 width = new Vector2(-reach.y, reach.x).normalized *
            (1.65f * open * (1f - .74f * fall) * thickness);
        canvas.Poly(Dark, fade, root, belly + width, tip, belly - width);
        canvas.Poly(face, fade, Vector2.Lerp(root, belly, .24f), belly + width * .55f,
            Vector2.Lerp(belly, tip, .77f), belly - width * .55f);
        if (open > .6f && fall < .65f)
            canvas.Bar(Vector2.Lerp(root, tip, .23f), Vector2.Lerp(root, tip, .80f), .43f, Vein, fade * (1f - fall));
    }

    /// <summary>回收本次临时画布。</summary>
    public void Dispose() => canvas.Dispose();
}
