using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从实体木鳞两翼生出剖开的木脊，只供远景辨认起落。</summary>
internal sealed class BarkScaleRidgeDrawing : IDisposable
{
    /// <summary>每格八像素，根脊的宽高在画布内展开。</summary>
    private const int Size = 256, Density = 8;
    private const string RootShadow = "#302519", RootBark = "#654029", RootWood = "#bc8147",
        OuterFace = "#78482d", InnerFace = "#b57a40", Edge = "#e8b66d", Split = "#ffe0a0";

    /// <summary>每段根脊的横向、前向位置、底宽和竖面高度，从铰边一直排到根尖。</summary>
    private static readonly Vector4[] Spine =
    [
        new(.68f, -.18f, .28f, .26f), new(1.65f, .55f, .92f, 2.9f),
        new(3.45f, 1.64f, 1.16f, 6.1f), new(5.15f, 2.82f, .89f, 8.1f),
        new(6.5f, 4.58f, .56f, 4.4f), new(7.25f, 5.95f, .02f, .04f)
    ];

    /// <summary>贴地树根和竖面使用不同画层，让实体木鳞和触点露在前面。</summary>
    private readonly PixelWorldCanvas ground, crest;
    private BarkScaleShape shape;
    private readonly float reach;

    /// <summary>按木鳞朝向铺画布，内圈根脊比外圈略短。</summary>
    /// <param name="parent">当前世界的画布根。</param>
    /// <param name="shape">木鳞的地面锚点和朝向。</param>
    /// <param name="scale">实体木鳞的最终大小，只用于区分两圈的画面层次。</param>
    internal BarkScaleRidgeDrawing(Transform parent, BarkScaleShape shape, float scale)
    {
        this.shape = shape;
        reach = Lerp(.73f, 1f, InverseLerp(1.4f, 2f, scale));
        ground = new PixelWorldCanvas(parent, "木鳞 · 铺地长根", RenderSortingLayerNames.Objects_4, -106,
            Size, Size, Density);
        crest = new PixelWorldCanvas(parent, "木鳞 · 远景根脊", RenderSortingLayerNames.EffectsTop_5, -1,
            Size, Size, Density);
        Place(shape);
    }

    internal void Place(BarkScaleShape current, float lift = 0f)
    {
        shape = current;
        Vector2 display = shape.Root + Vector2.up * lift;
        ground.Place(display, false);
        crest.Place(display, false);
    }

    /// <summary>根须先从脚边铺开，竖面逐段拔高，中箭时沿入射方向伏倒，空招则贴着根退回。</summary>
    /// <param name="elapsed">该片木鳞开始翻起后的时间。</param>
    /// <param name="after">触箭或到期后的收势进度。</param>
    /// <param name="struck">是否已实际挡下一支箭。</param>
    /// <param name="incoming">实际箭的方向。</param>
    internal void Draw(float elapsed, float after, bool struck, Vector3 incoming)
    {
        ground.Clear();
        crest.Clear();
        float growth = SmoothStep(0f, 1f, InverseLerp(0f, .33f, elapsed));
        float fold = SmoothStep(0f, 1f, InverseLerp(.04f, .94f, after));
        float alpha = InverseLerp(.025f, .14f, elapsed) * (1f - InverseLerp(.55f, .99f, after));
        if (alpha > 0f)
        {
            for (int wing = -1; wing <= 1; wing += 2)
                DrawWing(wing, growth * (1f - fold * (struck ? .23f : .81f)), fold, alpha,
                    struck ? (Vector2)incoming : Vector2.zero, struck ? InverseLerp(0f, .18f, after) * (1f - fold) : 0f);
        }
        ground.Publish();
        crest.Publish();
    }

    /// <summary>沿折线画宽底、断续竖面和露木边，最后向外分出两条次根。</summary>
    private void DrawWing(int wing, float spread, float fold, float alpha, Vector2 incoming, float flash)
    {
        Vector3 Base(Vector4 section) => (shape.Across * (wing * section.x) +
            (Vector3)shape.Forward * section.y) * (reach * spread);
        Vector3 Width(Vector4 section) => (Vector3)shape.Forward * (section.z * spread * reach);
        Vector3 Top(Vector4 section)
        {
            float lift = SmoothStep(0f, 1f, InverseLerp(.18f + section.y * .043f, .95f, spread));
            float height = section.w * lift * reach;
            return Base(section) + (Vector3)incoming * (height * .37f * fold) + Vector3.forward * (height * (1f - fold));
        }

        for (int index = 1; index < Spine.Length; index++)
        {
            Vector4 first = Spine[index - 1], second = Spine[index];
            Vector3 a = Base(first), b = Base(second), aw = Width(first), bw = Width(second);
            Vector3 topA = Top(first), topB = Top(second);
            ground.Poly(RootShadow, alpha * .6f, Project(a - aw * 1.36f), Project(b - bw * 1.36f),
                Project(b + bw * 1.36f), Project(a + aw * 1.36f));
            ground.Poly(RootBark, alpha, Project(a - aw), Project(b - bw), Project(b + bw), Project(a + aw));
            ground.Bar(Project(a), Project(b), 2.5f * spread, RootWood, alpha);

            float view = shape.Forward.y;
            Vector3 rimA = a + aw * (view >= 0f ? -1f : 1f), rimB = b + bw * (view >= 0f ? -1f : 1f);
            crest.Poly(view >= 0f ? OuterFace : InnerFace, alpha, Project(rimA), Project(rimB), Project(topB), Project(topA));
            crest.Poly(InnerFace, alpha, Project(Vector3.Lerp(rimA, topA, .43f)),
                Project(Vector3.Lerp(rimB, topB, .34f)), Project(topB), Project(topA));
            crest.Bar(Project(topA), Project(topB), 1.8f * spread, Edge, alpha);
            crest.Bar(Project(rimA), Project(topA), 1.15f * spread, RootBark, alpha);
            if (flash > 0f)
                crest.Bar(Project(Vector3.Lerp(rimA, topA, .47f)), Project(topA), 1.6f * spread, Split, alpha * flash);
        }

        for (int index = 2; index <= 4; index += 2)
        {
            Vector3 root = Base(Spine[index]);
            Vector3 fork = root + (shape.Across * (wing * .55f) - (Vector3)shape.Forward * 1.35f) * (reach * spread);
            Vector3 tip = fork + (shape.Across * (wing * 1.75f) - (Vector3)shape.Forward * .75f) * (reach * spread);
            ground.Poly(RootBark, alpha, Project(root + Width(Spine[index]) * .6f), Project(fork), Project(tip),
                Project(fork - Width(Spine[index]) * .45f), Project(root - Width(Spine[index]) * .4f));
            ground.Bar(Project(fork), Project(tip), 1.3f * spread, RootWood, alpha);
        }
    }

    /// <summary>离地高度投到原版画面纵轴。</summary>
    private static Vector2 Project(Vector3 point) => new(Size * .5f + point.x * Density,
        Size * .5f - (point.y + point.z) * Density);

    /// <summary>随原木鳞结束一起回收两层画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        crest.Dispose();
    }
}
