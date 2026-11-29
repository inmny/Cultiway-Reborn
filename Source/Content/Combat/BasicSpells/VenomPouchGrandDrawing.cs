using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>远景中的浓液从重腹和折叠尾瓣成形，到触地后翻成数片高低错落的湿浪。</summary>
internal sealed class VenomPouchGrandDrawing(Transform root, int seed) : IDisposable
{
    /// <summary>像素密度、画布边长与各段湿面的颜色。</summary>
    private const int Density = 14, Size = 208;
    /// <summary>六倍时浓腹和翻卷厚度达到本画法的上限。</summary>
    private const float FullScale = 6f;
    private const string Edge = "#223019", Dark = "#415122", Body = "#738936", Face = "#A1B84B", Glint = "#D9E987";

    /// <summary>翻溅的厚液盖过脚边，足迹留在人物身后。</summary>
    private readonly PixelWorldCanvas upper = new(root, "毒囊巨相 · 浓液", RenderSortingLayerNames.EffectsTop_5,
        0, Size, Size, Density);
    private readonly PixelWorldCanvas ground = new(root, "毒囊巨相 · 泼痕", RenderSortingLayerNames.Objects_4,
        -103, Size, Size, Density);
    private static readonly Vector2 Middle = Vector2.one * (Size / 2f);

    /// <summary>实际触地后让高处的液瓣分批垂落。</summary>
    internal const float SpreadTime = .73f;

    /// <summary>沿实际短弧画浓液重腹、前缘和三片稍晚卷入的尾瓣。</summary>
    /// <param name="centre">真实滴心的地图投影。</param>
    /// <param name="height">真实滴心的离地高度。</param>
    /// <param name="axis">滴身在屏幕上的运动方向。</param>
    /// <param name="travel">滴心在地图上的前进方向。</param>
    /// <param name="scale">当前实际增长倍率。</param>
    /// <param name="progress">离手后的飞行进度。</param>
    internal void Fly(Vector2 centre, float height, Vector2 axis, Vector2 travel, float scale, float progress)
    {
        upper.Place(centre + Vector2.up * height, false);
        ground.Place(centre, false);
        upper.Clear();
        ground.Clear();
        float fill = Clamp01((scale - 1f) / (FullScale - 1f));
        float fall = SmoothStep(0f, 1f, InverseLerp(.45f, 1f, progress));
        Vector2 forward = new(axis.x, -axis.y);
        Vector2 flank = new(-forward.y, forward.x);
        float belly = Lerp(5f, 29f, fill) * Lerp(1f, .70f, fall);
        float length = Lerp(6f, 39f, fill) * Lerp(.86f, 1.23f, fall);
        Vector2 nose = Middle + forward * length * .36f;
        Vector2 tail = Middle - forward * length;
        Vector2 rim = Middle + flank * belly;
        Vector2 far = Middle - flank * belly * .80f;
        upper.Poly(Edge, fill, nose, rim + forward * .38f * length,
            rim - forward * .39f * length, tail, far - forward * .45f * length, far);
        upper.Poly(Body, fill, nose - forward * 2f, rim - flank * 2f + forward * .28f * length,
            rim - flank * 3f - forward * .35f * length, tail + forward * 4f, far + flank * 3f);
        upper.Poly(Face, fill, nose - forward * 3f, rim - flank * 3f + forward * .22f * length,
            Middle - forward * length * .35f + flank * belly * .54f, Middle);
        for (int index = 0; index < 3; index++)
        {
            float drag = PixelMotion.Noise(seed, index + 11);
            float bend = Sin(progress * 6f - index * .9f + drag);
            Vector2 ridge = Middle - forward * length * (.19f + index * .20f);
            Vector2 fold = ridge + flank * belly * (.55f + bend * .16f) - forward * length * .23f;
            upper.Poly(Dark, fill * .93f, ridge, fold, fold + forward * length * .20f, ridge + flank * 2f);
            upper.Poly(Glint, fill * .84f, ridge + flank * 2f, fold + forward * length * .19f,
                fold + forward * length * .33f, ridge + forward * 2f);
        }
        Vector2 shadow = Middle - new Vector2(travel.x, -travel.y) * length * .18f;
        ground.Disc(shadow, length * .65f, belly * .49f, Edge, fill * .52f);
        upper.Publish();
        ground.Publish();
    }

    /// <summary>七片厚液从真实触点翻卷。贴地部分依照可溅及的位置，浪尖随后落回。</summary>
    /// <param name="point">真实首次触点。</param>
    /// <param name="direction">入射方向。</param>
    /// <param name="age">触面后经过的世界秒数。</param>
    /// <param name="scale">实际触面时的增长倍率。</param>
    /// <param name="open">是否触到可溅及的开放地面。</param>
    /// <param name="allows">贴地足迹沿用结算通路检查。</param>
    internal void Spread(Vector2 point, Vector2 direction, float age, float scale, bool open, Func<Vector2, bool> allows)
    {
        upper.Clear();
        ground.Clear();
        if (open)
        {
            upper.Place(point, false);
            ground.Place(point, false);
            float bearing = Atan2(direction.y, direction.x);
            float fill = Clamp01((scale - 1f) / (FullScale - 1f));
            for (int index = 0; index < 7; index++)
            {
                float variation = PixelMotion.Noise(seed, index + 41);
                float phase = InverseLerp(.025f + .064f * variation, .52f + .20f * variation, age);
                float fade = fill * (1f - InverseLerp(.42f, 1f, phase));
                if (phase <= 0f || fade <= 0f) continue;
                float angle = bearing + (index - 3) * .86f + (variation - .5f) * .25f;
                Vector2 axis = new(Cos(angle), Sin(angle));
                Vector2 step = axis * Lerp(.18f, .73f, PixelMotion.EaseOut(phase));
                Vector2 side = new(-axis.y, axis.x);
                float breadth = Lerp(.10f, .26f, variation) * (1f - phase * .5f);
                Vector2 root = step * .38f;
                if (!allows(point + step) || !allows(point + root + side * breadth) ||
                    !allows(point + root - side * breadth)) continue;

                Vector2 baseLeft = Pixel(root + side * breadth);
                Vector2 baseRight = Pixel(root - side * breadth);
                Vector2 outer = Pixel(step);
                float lift = 4f * phase * (1f - phase) * Lerp(1.80f, 4.65f, variation) * fill * Density;
                Vector2 crown = outer - Vector2.up * lift;
                float foldWidth = Lerp(2f, 34f, fill) * Sin(PI * phase);
                Vector2 curl = crown - (outer - Middle) * .31f + Vector2.up * lift * .23f;
                Vector2 lip = crown + new Vector2(side.x, -side.y) * foldWidth + Vector2.up * lift * .13f;
                // 浪唇先向施放方向的两翼甩开，再连着原来的湿面向内垂落。
                float spill = Mathf.Sign(axis.x) * 18f * fill * Sin(PI * phase);
                lip.x += spill;
                ground.Poly(Edge, fade, Middle, baseLeft, outer, baseRight);
                ground.Poly(Body, fade, Middle, Vector2.Lerp(baseLeft, baseRight, .2f), outer);
                upper.Poly(Edge, fade, baseLeft, lip, crown, curl, outer, baseRight);
                upper.Poly(Dark, fade, baseLeft, lip + Vector2.up * 2f, crown + Vector2.up * 3f, outer);
                upper.Poly(Body, fade, lip + Vector2.up * 2f, crown + Vector2.up * 2f,
                    curl + Vector2.up * 1.6f, Vector2.Lerp(outer, baseLeft, .4f));
                upper.Poly(Face, fade, lip + Vector2.up * 2f, crown + Vector2.up * 2f,
                    Vector2.Lerp(curl, outer, .32f), Vector2.Lerp(lip, outer, .43f));
                upper.Poly(Glint, fade * .9f, Vector2.Lerp(crown, lip, .25f) + Vector2.up * 3f,
                    Vector2.Lerp(crown, lip, .8f) + Vector2.up * 2f, Vector2.Lerp(crown, outer, .19f));
                upper.Disc(curl - Vector2.up * (2f + phase * 4f), 1.65f, 2.15f, Glint, fade * .88f);
            }
        }
        upper.Publish();
        ground.Publish();
    }

    /// <summary>把相对地面坐标换成画布上向下的像素坐标。</summary>
    /// <param name="offset">距实际触点的地图偏移。</param>
    private static Vector2 Pixel(Vector2 offset) => Middle + new Vector2(offset.x, -offset.y) * Density;

    /// <summary>收回巨相两层画布。</summary>
    public void Dispose()
    {
        upper.Dispose();
        ground.Dispose();
    }
}
