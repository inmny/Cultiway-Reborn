using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.ChaosRingCast;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class ChaosRingDrawing
{
    /// <summary>前缘较短时只有少数折锋，外圈才把各段的中缝都推开。</summary>
    private const int CrestCount = 24;

    /// <summary>以当前贴地前缘为折片外脚，逐段立起折锋并在收势时压回地面。</summary>
    /// <param name="at">本阵位的世界经过时间。</param>
    /// <param name="front">与实际触敌共用的前缘半径。</param>
    /// <param name="seed">本阵位的固定纹理种子。</param>
    private void DrawCrests(float at, float front, int seed, float sweepEnd, float endAt)
    {
        crests.Place(centre, false);
        crests.Clear();
        float growth = Clamp01((crestAppearance.At(at - ReleaseAt, crestAppearance.Seconds) - 1f) / 3f);
        float fade = SmoothStep(1f, 0f, InverseLerp(sweepEnd, endAt, at));
        float extent = growth * fade;
        if (extent > 0f && front > .6f)
        {
            const float slice = 2f * PI / CrestCount;
            float start = PixelMotion.Noise(seed, 1) * slice;
            // 先画画面后侧，再画前侧，让前面的折片盖住较远的折片。
            for (int side = 0; side < 2; side++)
            for (int i = 0; i < CrestCount / 2; i++)
            {
                float angle = start + slice * (side == 0 ? i : CrestCount - 1 - i);
                float grain = PixelMotion.Noise(seed, i + side * CrestCount / 2 + 5);
                float rise = SmoothStep(0f, 1f, InverseLerp(.6f + grain * 3.3f, 5.3f + grain * 1.4f, front));
                DrawCrest(angle, slice, front, grain, rise * extent, fade);
            }
        }
        crests.Publish();
    }

    /// <summary>一块折片由贴地楔根、立起的硬壳、斜向断面和缝内碎片组成。</summary>
    /// <param name="angle">折片在圆周上的方向。</param>
    /// <param name="slice">相邻折片的圆周间隔。</param>
    /// <param name="front">外脚所在的前缘半径。</param>
    /// <param name="grain">本段固定的形状差别。</param>
    /// <param name="rise">这一段当前张开的程度。</param>
    /// <param name="fade">收势时余形剩余的比例。</param>
    private void DrawCrest(float angle, float slice, float front, float grain, float rise, float fade)
    {
        if (rise < .015f) return;
        Vector2 radial = new(Cos(angle), Sin(angle));
        Vector2 tangent = new(-radial.y, radial.x);
        Vector2 root = radial * front;
        float span = front * slice * Lerp(.28f, .48f, grain) * Lerp(.45f, 1f, rise);
        float depth = Min(front * .45f, Lerp(.55f, 1.75f, rise));
        float height = MaxCrestHeight * Lerp(.45f, .95f, grain) * rise;
        Vector2 left = root - tangent * span - radial * .18f;
        Vector2 right = root + tangent * span - radial * .18f;
        Vector2 back = root - radial * depth;
        if (!allows(centre + root) || !allows(centre + left) || !allows(centre + right) ||
            !allows(centre + back)) return;

        float alpha = Clamp01(fade * 2f);
        ground.Poly("#362339", alpha, GroundPixel(left), GroundPixel(root), GroundPixel(right), GroundPixel(back));
        ground.Poly("#95638B", alpha, GroundPixel(left), GroundPixel(root),
            GroundPixel(Vector2.Lerp(right, back, .32f)), GroundPixel(Vector2.Lerp(back, left, .32f)));

        Vector2 foot = CrestPixel(root), low = CrestPixel(left), far = CrestPixel(right);
        Vector2 shoulder = CrestPixel(back - tangent * span * .48f) + Vector2.down * (height * .56f * Density);
        Vector2 peak = CrestPixel(back + tangent * span * .17f) + Vector2.down * (height * Density);
        Vector2 breakEdge = CrestPixel(root + tangent * span * .66f - radial * depth * .35f) +
            Vector2.down * (height * .72f * Density);
        crests.Poly("#442A50", alpha, low, foot, far, breakEdge, peak, shoulder);
        crests.Poly("#8E537F", alpha, low, shoulder, peak, Vector2.Lerp(foot, peak, .32f), foot);
        crests.Poly("#D78CB3", alpha, shoulder, peak, breakEdge,
            Vector2.Lerp(breakEdge, foot, .22f), Vector2.Lerp(peak, foot, .29f));
        crests.Poly("#F3C4D1", alpha, Vector2.Lerp(shoulder, peak, .38f), peak,
            Vector2.Lerp(peak, breakEdge, .61f), Vector2.Lerp(peak, foot, .17f));

        Vector2 chip = Vector2.Lerp(peak, breakEdge, .55f) + Vector2.down * (2f + height * 1.4f);
        float chipSize = 1.1f + grain * 1.2f;
        crests.Poly("#B76C9D", alpha, chip + Vector2.down * chipSize,
            chip + Vector2.left * chipSize, chip + Vector2.up * chipSize, chip + Vector2.right * chipSize);
    }

    /// <summary>把相对圆心的地图点换成贴地画层像素。</summary>
    /// <param name="point">相对圆心的地图点。</param>
    private Vector2 GroundPixel(Vector2 point) => Vector2.one * (CanvasSize * .5f) +
        new Vector2(point.x, -point.y) * Density;

    /// <summary>把相对圆心的地图点换成折锋画层像素。</summary>
    /// <param name="point">相对圆心的地图点。</param>
    private Vector2 CrestPixel(Vector2 point) => Vector2.one * (CrestCanvasSize * .5f) +
        new Vector2(point.x, -point.y) * Density;
}
