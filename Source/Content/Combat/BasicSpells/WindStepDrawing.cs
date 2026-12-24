using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.Forms;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用原版整身贴图和脚后的一层风痕表现引风步。</summary>
internal static partial class WindStepCast
{

}

internal sealed partial class WindStepDrawing : IDisposable
{
    /// <summary>脚后风痕收尽的时间，独立于人物收步。</summary>
    internal const float Tail = .31f;

    private readonly int canvasSize;
    private const float Density = 12f;
    private const string Rim = "#103956", Wind = "#29C7CE", Crest = "#C1FFF1";
    private readonly PixelWorldCanvas ground;
    private readonly Vector2 drawingCenter, origin, destination, forward;
    private readonly SpellAppearance appearance;
    private float drawnAt;

    internal WindStepDrawing(Transform root, Vector2 origin, Vector2 destination, Vector2 forward,
        SpellAppearance appearance, Action<SpellResult> observer = null)
    {
        this.origin = origin;
        this.destination = destination;
        this.forward = forward;
        this.appearance = appearance;
        canvasSize = Mathf.Max(72, Mathf.CeilToInt((Vector2.Distance(origin, destination) + 2.4f) * Density));
        drawingCenter = (origin + destination) * .5f;
        ground = new PixelWorldCanvas(root, "引风步 · 脚后风痕", RenderSortingLayerNames.Objects_4,
            -108, canvasSize, canvasSize, Density);
        ground.Place(drawingCenter, false);
        CreateGrandWake(root, observer);
    }

    /// <summary>用原版已画过的人物位置画两缕风，收步后风痕从脚后向两侧散开。</summary>
    internal void Wake(Vector2 position, float time, float settledAt, float progress)
    {
        if (drawnAt == time) return;
        drawnAt = time;
        ground.Clear();
        float distance = Vector2.Dot(position - origin, forward);
        if (distance > 0f)
        {
            float spread = settledAt < 0f ? 0f : Mathf.InverseLerp(settledAt, settledAt + Tail, time);
            // 两缕风在脚后向外翻开。收步时留住完整的弧，再从尾部向人物收短。
            float open = Mathf.SmoothStep(0f, 1f, progress * 2f);
            float fold = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.16f, 1f, spread));
            float length = Mathf.Min(distance, 1.4f + 1.25f * open) * (1f - .68f * fold);
            float offset = .42f + .25f * open + .29f * spread;
            DrawRibbon(position, length, offset, .34f, fold, 1f - fold);
            DrawRibbon(position, length * .83f, -offset * .92f, .25f, fold, .96f * (1f - fold));
        }
        ground.Publish();
    }

    /// <summary>画一缕脚后窄风，用暗边和短亮块让它在草地上也能读出方向。</summary>
    /// <param name="length">从真实脚点量起的尾部距离。</param>
    /// <param name="offset">风痕往路径侧面移开的距离。</param>
    /// <param name="width">风痕最宽处的一半。</param>
    /// <param name="spread">收步后逐渐散开的比例。</param>
    /// <param name="opacity">这缕风现在的整体透明度。</param>
    private void DrawRibbon(Vector2 position, float length, float offset, float width, float spread, float opacity)
    {
        Vector2 side = new(-forward.y, forward.x);
        Vector2 tip = position - forward * (.11f * length) + side * (offset * .58f);
        Vector2 tail = position - forward * length + side * (offset * .60f);
        Vector2 shoulder = Vector2.Lerp(tail, tip, .62f) + side * (offset * .54f);
        Vector2 edge = side * (Mathf.Sign(offset) * width * (1f - .65f * spread));
        Vector2 outer = shoulder + edge, inner = shoulder - edge;
        Vector2 back = Vector2.Lerp(tail, outer, .52f) + edge * .21f;
        Vector2 front = Vector2.Lerp(outer, tip, .58f) + edge * .24f;
        ground.Poly(Rim, opacity, Pixel(tail), Pixel(back), Pixel(outer), Pixel(front), Pixel(tip), Pixel(inner));
        ground.Poly(Wind, opacity, Pixel(Vector2.Lerp(tail, back, .24f)), Pixel(back - edge * .22f),
            Pixel(outer - edge * .28f), Pixel(front - edge * .22f), Pixel(tip), Pixel(inner + edge * .37f));
        ground.Poly(Crest, opacity, Pixel(Vector2.Lerp(back, shoulder, .39f)), Pixel(shoulder + edge * .45f),
            Pixel(front - edge * .35f), Pixel(Vector2.Lerp(shoulder, tip, .63f)), Pixel(shoulder - edge * .22f));
    }

    /// <summary>把地面坐标换成画布中向下增长的像素坐标。</summary>
    /// <param name="point">地图上的真实位置。</param>
    private Vector2 Pixel(Vector2 point) => new(
        canvasSize * .5f + (point.x - drawingCenter.x) * Density,
        canvasSize * .5f - (point.y - drawingCenter.y) * Density);

    public void Dispose()
    {
        ground.Dispose();
        grandGround?.Dispose();
        grandAir?.Dispose();
    }
}
