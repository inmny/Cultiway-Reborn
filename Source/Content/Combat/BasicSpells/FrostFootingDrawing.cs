using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在一格水面内画出收拢水纹、低矮的冰板和一瞬接缝冷光。</summary>
internal sealed class FrostFootingDrawing : IDisposable
{
    /// <summary>画层的长宽和每地块的像素数，覆盖恰好一格。</summary>
    private const int Size = 24;

    /// <summary>依次为水纹暗影、冰板侧面、透光面、浅色切面和最亮接缝。</summary>
    private const string Shade = "#315460", Rim = "#527780", Body = "#789B9F",
        Pale = "#A4BFB9", Edge = "#C0D9D1", Glint = "#F2FFFD";

    /// <summary>原版水面上的像素画层和决定结冰起点的方向。</summary>
    private readonly PixelWorldCanvas ground;
    private readonly Vector2 front;

    /// <summary>上次绘制是否已经交付完全稳定的冰面。</summary>
    private bool settled;

    /// <summary>把整张图放进实际格子范围，位于人物脚下。</summary>
    /// <param name="parent">当前世界的画层根。</param>
    /// <param name="centre">原版浅水格的中心。</param>
    /// <param name="direction">施术者指向格子的方向。</param>
    internal FrostFootingDrawing(Transform parent, Vector2 centre, Vector2 direction)
    {
        front = direction == Vector2.zero ? Vector2.right : new Vector2(direction.x, -direction.y);
        ground = new PixelWorldCanvas(parent, "渡冰 · 水面", RenderSortingLayerNames.Objects_4, -95,
            Size, Size, Size);
        ground.Place(centre, false);
    }

    internal void Place(Vector3 point, Vector3 size)
    {
        settled = false;
        ground.Place((Vector2)point + Vector2.up * point.z, false);
        ground.SetWorldScale(size.x, size.y);
    }

    internal void Clear()
    {
        ground.Clear();
        ground.Publish();
    }

    /// <summary>原来的水面上出现两道迅速收拢的涟漪，冷色集中在来向一侧。</summary>
    /// <param name="progress">施术前一拍的完成比例。</param>
    internal void DrawGather(float progress)
    {
        Vector2 start = new Vector2(12f, 12f) - front * Lerp(8f, 4f, progress);
        ground.Clear();
        ground.Disc(start, Lerp(5f, 3f, progress), 1.5f, Shade, .2f + .35f * progress);
        ground.Disc(start + new Vector2(1f, -3f), Lerp(2.6f, 1.3f, progress), .65f, Edge, .6f * progress);
        ground.Disc(start + new Vector2(-2f, 2f), Lerp(3.2f, 2f, progress), .65f, Pale, .7f * progress);
        ground.Publish();
    }

    /// <summary>先填冰板暗缘与各块晶面，再让短亮沿结冰前缘走过接缝。</summary>
    /// <param name="age">实际地表改变后经过的世界秒数。</param>
    /// <param name="remaining">距冰面收回的世界秒数。</param>
    internal void DrawIce(float age, float remaining)
    {
        bool stable = age >= .32f && remaining >= .22f;
        if (stable && settled) return;
        settled = stable;

        float opacity = Lerp(.45f, 1f, SmoothStep(0f, 1f, remaining / .22f));
        float flash = 1f - SmoothStep(0f, 1f, InverseLerp(.08f, .32f, age));
        Vector2 start = new(7f, 2f), back = new(18f, 2f), right = new(22f, 7f),
            tip = new(22f, 16f), lip = new(16f, 19f), left = new(5f, 19f),
            notch = new(2f, 15f), corner = new(2f, 7f), joint = new(11f, 12f),
            farJoint = new(14f, 8f);

        ground.Clear();
        ground.Poly(Shade, opacity, start, back, right, tip, new(21f, 19f), new(16f, 22f),
            new(6f, 22f), new(2f, 18f), corner);
        ground.Poly(Rim, opacity, notch, joint, tip, lip, new(16f, 21f), new(6f, 21f));
        ground.Poly(Body, opacity, start, back, right, tip, lip, left, notch, corner);
        ground.Poly(Pale, opacity, start, back, farJoint, joint, notch, corner);
        ground.Poly(Rim, opacity, farJoint, right, tip, joint);
        ground.Poly(Pale, .73f * opacity, joint, tip, lip);

        ground.Bar(corner + Vector2.one, start + Vector2.down, .58f, Edge, opacity);
        ground.Bar(notch, joint, .56f, Rim, opacity);
        ground.Bar(joint, tip - Vector2.right, .48f, Edge, opacity);
        ground.Bar(joint, Vector2.Lerp(joint, farJoint, .8f), .62f, Glint, flash * opacity);
        ground.Bar(Vector2.Lerp(joint, lip, .45f), lip, .52f, Edge, (.36f + .5f * flash) * opacity);
        ground.Box(6f, 6f, 3f, 1f, Edge, (.38f + .32f * flash) * opacity);

        if (age < .19f)
            Reveal(age / .19f);
        ground.Publish();
    }

    /// <summary>让冰面沿施术者近侧结向远侧，以不等宽的晶边露出平面。</summary>
    /// <param name="progress">晶板逐像素铺开的比例。</param>
    private void Reveal(float progress)
    {
        float boundary = Lerp(-8f, 19f, SmoothStep(0f, 1f, progress));
        ground.Cut(new Vector4(front.x, front.y, boundary, -1f));
    }

    /// <summary>冰面收回时释放该格的像素图。</summary>
    public void Dispose() => ground.Dispose();
}
