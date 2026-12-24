using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.Forms;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.WindStepCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用原版整身贴图和脚后的一层风痕表现引风步。</summary>
internal static partial class WindStepCast
{

}

internal sealed partial class WindStepDrawing : IDisposable
{
    private readonly int canvasSize;
    private const float Density = 12f;
    private const string Rim = "#183F50", Wind = "#64C7CD", Crest = "#D3FFF3";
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
        canvasSize = Mathf.Max(72, Mathf.CeilToInt((Vector2.Distance(origin, destination) + 1f) * Density));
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
            float spread = settledAt < 0f ? 0f : Mathf.InverseLerp(settledAt, settledAt + Settle, time);
            float speed = settledAt < 0f
                ? Mathf.Sin(Mathf.PI * progress)
                : 1f - spread;
            // 风尾越过脚下的光圈，最长留在身后两格内。
            float length = Mathf.Min(distance, .68f + (settledAt < 0f ? 1.24f : .98f) * speed);
            DrawRibbon(position, length, .38f + .21f * spread, .12f + .08f * speed, spread, 1f - spread);
            DrawRibbon(position, length * .78f, -.42f - .23f * spread, .12f, spread, .86f * (1f - spread));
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
        float inset = Mathf.Min(length * .35f, .30f + .27f * spread);
        Vector2 tip = position - forward * inset + side * (offset * .78f);
        Vector2 tail = position - forward * length + side * offset;
        Vector2 shoulder = Vector2.Lerp(tail, tip, .58f) + side * (offset * .35f);
        Vector2 edge = side * (width * (1f - .55f * spread));
        ground.Poly(Rim, opacity * .96f, Pixel(tail), Pixel(shoulder + edge), Pixel(tip), Pixel(shoulder - edge));
        ground.Poly(Wind, opacity * .9f, Pixel(Vector2.Lerp(tail, shoulder, .30f)),
            Pixel(shoulder + edge * .50f), Pixel(tip), Pixel(shoulder - edge * .36f));
        ground.Bar(Pixel(shoulder), Pixel(Vector2.Lerp(shoulder, tip, .70f)), .78f,
            Crest, opacity * (1f - spread));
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
