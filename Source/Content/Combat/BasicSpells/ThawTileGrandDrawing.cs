using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把掌前的折光展成暖翼，触地后从真实格心蒸出逐层断开的湿汽。</summary>
internal sealed class ThawTileGrandDrawing(Transform root) : IDisposable
{
    /// <summary>按接近原术的像素密度绘制，给离地折面预留空间。</summary>
    private const int Density = 16, Size = 896;
    private const float MaxScale = 12f;
    private const string Edge = "#40344C", Amber = "#AE5345", Gold = "#F3984C", White = "#FFF1CE";
    private static readonly Vector2 Origin = new(Size / 2f, Size / 2f);
    private readonly PixelWorldCanvas air = new(root, "融冰 · 展翼与湿汽", RenderSortingLayerNames.EffectsTop_5,
        0, Size, Size, Density);

    /// <summary>两片暖翼沿真实来向张开，接触前折脊压低，逐段亮起翼尖。</summary>
    /// <param name="point">原术暖光的实际位置及高度。</param>
    /// <param name="direction">暖光的实际来向。</param>
    /// <param name="scale">当前外观大小。</param>
    /// <param name="progress">从掌前开翼到触地的进度。</param>
    internal void Fold(Vector3 point, Vector2 direction, float scale, float progress)
    {
        Place(point);
        Vector2 along = new(direction.x, -direction.y);
        Vector2 across = new(-along.y, along.x);
        scale = Mathf.Min(scale, MaxScale);
        float spread = scale * Mathf.SmoothStep(0f, 1f, progress * 1.8f);
        float rise = scale * Mathf.Sin(Mathf.PI * progress);
        Vector2 keel = Origin + along * (17f * spread);
        Vector2 tail = Origin - along * (22f * spread);
        Vector2 ridge = Origin + along * (10f * spread) + Vector2.down * (11f * rise);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 lateral = across * side;
            float sweep = spread * (side < 0 ? .86f : 1f);
            Vector2 tip = Origin - along * (11f * sweep) + lateral * (19f * sweep);
            Vector2 hinge = Origin + along * (13f * sweep) + lateral * (8f * sweep);
            Vector2 crown = tip + along * (8f * sweep) + Vector2.down * (10f * rise);
            Vector2 shoulder = Vector2.Lerp(ridge, crown, .48f) + along * (9f * sweep);
            Vector2 notch = Vector2.Lerp(tip, tail, .30f) + along * (4f * sweep);
            air.Poly(Edge, 1f, tail, notch, tip, crown, shoulder, hinge, keel);
            Vector2 underside = Vector2.Lerp(tail, tip, .55f) + Vector2.down * (-4f * rise);
            air.Poly(Edge, .9f, tail, underside, tip, Vector2.Lerp(tip, ridge, .42f), keel);
            air.Poly(Amber, 1f, tail, notch, tip, crown, ridge);
            air.Poly(Gold, 1f, ridge, crown, shoulder, hinge, keel);
            air.Poly("#FFCA75", 1f, ridge, crown, shoulder, Vector2.Lerp(ridge, hinge, .55f));
            for (int rib = 1; rib <= 3; rib++)
            {
                float span = rib * .23f;
                Vector2 top = Vector2.Lerp(ridge, crown, span);
                Vector2 bottom = Vector2.Lerp(tail, notch, span);
                Vector2 fold = Vector2.Lerp(top, bottom, .47f) + along * (3f * sweep);
                air.Bar(top, fold, Mathf.Max(1f, sweep * .15f), "#FEC681", .85f);
                air.Bar(fold, bottom, Mathf.Max(1f, sweep * .13f), "#663940", .85f);
            }
            air.Bar(ridge, Vector2.Lerp(crown, ridge, .10f), Mathf.Max(1f, sweep * .19f), White);
        }
        air.Publish();
    }

    /// <summary>湿汽从已化冻格子内三处先后起身，前缘卷起再断开。</summary>
    /// <param name="point">成功解冻的实际格心。</param>
    /// <param name="direction">暖翼落地的方向。</param>
    /// <param name="scale">接触时的外观大小。</param>
    /// <param name="progress">湿边收尽的进度。</param>
    internal void Steam(Vector3 point, Vector2 direction, float scale, float progress)
    {
        Place(point);
        scale = Mathf.Min(scale, MaxScale);
        Vector2 across = new(-direction.y, -direction.x);
        for (int strip = -1; strip <= 1; strip++)
        {
            float lift = Mathf.Clamp01((progress - (strip + 1) * .10f) / .80f);
            if (lift <= 0f || lift >= 1f) continue;
            Vector2 foot = Origin + across * (strip * 6f);
            Vector2 crown = foot + Vector2.down * (scale * (4f + 14f * lift)) +
                Vector2.right * (strip * scale * (1f + 2.2f * lift));
            Vector2 curl = crown + Vector2.right * (scale * (2f + strip * .8f));
            Vector2 mid = Vector2.Lerp(foot, crown, .48f);
            float opacity = Mathf.Sin(lift * Mathf.PI);
            Vector2 thickness = Vector2.right * (scale * Mathf.Lerp(1.8f, .5f, lift));
            Vector2 shoulder = Vector2.Lerp(mid, crown, .52f) - thickness * .8f;
            air.Poly("#645563", opacity * .86f, foot, mid - thickness, shoulder, crown, curl, mid + thickness);
            air.Poly("#F5D8B2", opacity * .94f, mid, shoulder, crown, curl, Vector2.Lerp(mid, curl, .48f));
            air.Bar(crown, curl, Mathf.Max(1f, scale * .14f), "#FFF2DC", opacity);
        }
        air.Publish();
    }

    /// <summary>按实际落点和屏幕高度定位画稿。</summary>
    /// <param name="point">暖光或湿汽所在的三维位置。</param>
    private void Place(Vector3 point)
    {
        air.Place(new Vector2(point.x, point.y + point.z), false);
        air.Clear();
    }

    /// <summary>空收时立即撤掉暖翼。</summary>
    internal void Clear()
    {
        air.Clear();
        air.Publish();
    }

    /// <summary>退出或换世界时释放独立画层。</summary>
    public void Dispose() => air.Dispose();
}
