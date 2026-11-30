using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Content.Combat.BasicSpells.MendArmorCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用两片窄钢表现脚边的合口，闪光留给已经解除的破甲。</summary>
internal sealed partial class MendArmorCast
{
    private MendArmorDrawing drawing;

    private void CreateDrawing() => drawing = Own(new MendArmorDrawing(Root));

    private void Draw() => drawing.Draw(focus, bodyScale, Clamp01(time / GatherTime), TravelProgress,
        resolvedAt < 0f ? -1f : time - resolvedAt, reached, removed > 0, reinforced, Vector3.one);
}

internal sealed class MendArmorDrawing : IDisposable
{
    /// <summary>每格像素数和单层画布宽高。</summary>
    private const int Density = 12, Size = 40;

    /// <summary>钢片的暗边、折面、本色、暖边和缝内亮点。</summary>
    internal const string Edge = "#394751", Steel = "#647F88", Face = "#A9C2C3",
        Brass = "#D9C180", Glint = "#FFF1B3";

    /// <summary>远片从人物背后过，近片和合缝仅在脚边的前层。</summary>
    private readonly PixelWorldCanvas back, front;

    /// <summary>每帧投到原版画面后，钢片合口在画布里的位置。</summary>
    private Vector2 seam;
    private float bodyScale;

    /// <summary>建立随施放回收的两个画层。</summary>
    internal MendArmorDrawing(Transform root)
    {
        back = new PixelWorldCanvas(root, "补甲 · 远片", RenderSortingLayerNames.Objects_4, -62,
            Size, Size, Density);
        front = new PixelWorldCanvas(root, "补甲 · 近片", RenderSortingLayerNames.EffectsTop_5, 1,
            Size, Size, Density);
    }

    /// <summary>先沿脚点定位画布，再画出钢片的开合和真实结算的收势。</summary>
    internal void Draw(Vector3 focus, float bodyScale, float gather, float travel, float age, bool reached,
        bool cleared, bool reinforced, Vector3 size)
    {
        this.bodyScale = bodyScale;
        Vector2 projected = new(focus.x, focus.y + focus.z);
        Vector2 centre = new Vector2(Round(projected.x * Density), Round(projected.y * Density)) / Density;
        seam = new Vector2(Size * .5f, Size * .5f + 2f * bodyScale);
        float plane = Sqrt(size.x * size.y);
        back.SetWorldScale(plane, size.z);
        front.SetWorldScale(plane, size.z);
        back.Place(centre, false);
        front.Place(centre, false);
        back.Clear();
        front.Clear();

        if (age < 0f)
        {
            gather = SmoothStep(0f, 1f, gather);
            float press = SmoothStep(0f, 1f, InverseLerp(.24f, 1f, travel));
            float gap = Lerp(Lerp(1.2f, 4.5f, gather), .25f, press) + 2f * Sin(PI * travel);
            float spread = 1.7f * (1f - press);
            float yaw = Sin(PI * travel);
            DrawPlate(back, -1f, gap, spread, Lerp(.42f, 1f, gather), Lerp(.70f, 1.14f, yaw), gather);
            DrawPlate(front, 1f, gap, spread, Lerp(.50f, .93f, gather), Lerp(1.16f, .77f, yaw), gather);
        }
        else
        {
            if (cleared)
            {
                float settle = SmoothStep(0f, 1f, InverseLerp(.06f, FinishTime, age));
                DrawPlate(back, -1f, .25f, 0f, 1f - settle * .40f, Lerp(.70f, .31f, settle), 1f - settle);
                DrawPlate(front, 1f, .25f, 0f, .93f - settle * .40f, Lerp(1.16f, .34f, settle), 1f - settle);
                if (age < .09f)
                {
                    front.Box(seam.x - 1f, seam.y - 1f, 3f, 2f, Brass);
                    front.Box(seam.x, seam.y - 2f, 1f, 2f, Glint, 1f - age / .09f);
                }
                if (reinforced) DrawBrace(age);
            }
            else
            {
                float recoil = SmoothStep(0f, 1f, age / EmptyTime);
                float gap = Lerp(reached ? 1.2f : 3.5f, 4.8f, recoil);
                DrawPlate(back, -1f, gap, recoil, .84f - .36f * recoil, .65f, .82f * (1f - recoil));
                DrawPlate(front, 1f, gap, recoil, .78f - .30f * recoil, .59f, .82f * (1f - recoil));
            }
        }

        back.Publish();
        front.Publish();
    }

    public void Dispose()
    {
        back.Dispose();
        front.Dispose();
    }

    /// <summary>护片确实生效时，从接缝向上翻起，露出压在正面的钢面。</summary>
    /// <param name="age">实际解除破甲后经过的世界秒数。</param>
    private void DrawBrace(float age)
    {
        float lift = SmoothStep(0f, 1f, age / .11f);
        float alpha = 1f - SmoothStep(0f, 1f, InverseLerp(.14f, FinishTime, age));
        Vector2 left = seam + new Vector2(-4f, -1f - 4f * lift) * bodyScale;
        Vector2 right = seam + new Vector2(4f, -1f - 4f * lift) * bodyScale;
        Vector2 basePoint = seam + new Vector2(0f, 2f - 2f * lift) * bodyScale;
        front.Poly(Edge, alpha, left, right, (right + basePoint) / 2f, basePoint, (left + basePoint) / 2f);
        front.Poly(Steel, alpha, left, right, basePoint);
        front.Bar(left, right, .65f, Brass, alpha);
    }

    /// <summary>用暗边托住实色折面，收窄或翻转时暖色只留在切口边缘。</summary>
    /// <param name="layer">当前钢片所属画层。</param>
    /// <param name="side">钢片在接缝的左侧或右侧。</param>
    /// <param name="gap">切口距离中心的像素数。</param>
    /// <param name="spread">两片在画面前后的错开量。</param>
    /// <param name="length">钢片张开的长度比例。</param>
    /// <param name="depth">翻转时所见的厚度比例。</param>
    /// <param name="alpha">刚成形或收势时剩余的不透明度。</param>
    private void DrawPlate(PixelWorldCanvas layer, float side, float gap, float spread, float length, float depth, float alpha)
    {
        Vector2 tip = seam + new Vector2(side * gap, side * spread) * bodyScale;
        Vector2 ridge = tip + new Vector2(side * 1.7f * length, -2.5f * depth) * bodyScale;
        Vector2 shoulder = tip + new Vector2(side * 5.4f * length, -1.9f * depth + side * .6f) * bodyScale;
        Vector2 tail = tip + new Vector2(side * 7.2f * length, .3f + side * .7f) * bodyScale;
        Vector2 heel = tip + new Vector2(side * 5.2f * length, 2.5f * depth + side * .7f) * bodyScale;
        Vector2 hem = tip + new Vector2(side * 1f, 1.8f * depth) * bodyScale;
        layer.Poly(Edge, alpha, tip, ridge, shoulder, tail, heel, hem);
        layer.Poly(Steel, alpha, tip, ridge, shoulder, Vector2.Lerp(shoulder, tail, .67f),
            Vector2.Lerp(shoulder, heel, .67f), Vector2.Lerp(tip, hem, .63f));
        layer.Poly(Face, alpha, tip, ridge, shoulder, Vector2.Lerp(shoulder, heel, .44f),
            Vector2.Lerp(ridge, hem, .47f));
        layer.Bar(Vector2.Lerp(tip, ridge, .33f), Vector2.Lerp(ridge, shoulder, .50f), .51f, Brass, alpha);
    }
}
