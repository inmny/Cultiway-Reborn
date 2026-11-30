using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Content.Combat.BasicSpells.WarmLanternCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>薄灯的暖色斜面托到肩前，暗槽翻出亮芯，再散成贴着头肩的几点余火。</summary>
internal sealed partial class WarmLanternCast
{
    private WarmLanternDrawing lantern;

    private void CreateDrawing()
    {
        if (appearance.Target > 1f) CreateGrandDrawing();
        else lantern = Own(new WarmLanternDrawing(Root));
    }

    private void Draw()
    {
        if (appearance.Target > 1f)
        {
            DrawGrandLantern();
            return;
        }
        float age = resolvedAt >= 0f ? time - resolvedAt : -1f;
        lantern.Draw(focus, new LanternPose(head, shoulder, seat, side, bodyHeight), Clamp01(time / GatherTime),
            TravelProgress, age, cleared, restored > 0f, Vector3.one);
    }
}

internal sealed class WarmLanternDrawing : IDisposable
{
    /// <summary>画布大小与每地块的像素密度。</summary>
    private const int CanvasSize = 56;
    internal const int Density = 12;

    /// <summary>灯槽、暗铜底、暖面、翻起的金边以及短促的亮芯。</summary>
    internal const string Slot = "#47292A", Copper = "#9D5941", Amber = "#D58B50",
        Gold = "#F2BA73", Core = "#FFF1CD";

    /// <summary>本次施放唯一的透明画层。</summary>
    private readonly PixelWorldCanvas lantern;

    /// <summary>画布的屏幕投影中心和随人物大小取值的画笔尺度。</summary>
    private Vector2 canvasCenter;
    private Vector2 drawScale;
    private float scale, side;

    /// <summary>建立随本次施放回收的画布。</summary>
    internal WarmLanternDrawing(Transform root) =>
        lantern = new PixelWorldCanvas(root, "温灯 · 薄盏", RenderSortingLayerNames.EffectsTop_5, 1,
            CanvasSize, CanvasSize, Density);

    /// <summary>按真实灯位画亮芯、空收或尚在路上的实色灯面。</summary>
    internal void Draw(Vector3 focus, in LanternPose pose, float gather, float travel, float age,
        bool cleared, bool restored, Vector3 size)
    {
        side = pose.Side;
        scale = Clamp(pose.Height * Density / 12f, .77f, 1.9f);
        drawScale = new Vector2(Sqrt(size.x * size.y), size.z);
        canvasCenter = Project(focus);
        canvasCenter = new Vector2(Round(canvasCenter.x * Density), Round(canvasCenter.y * Density)) / Density;
        lantern.SetWorldScale(drawScale.x, drawScale.y);
        lantern.Place(canvasCenter, false);
        lantern.Clear();

        if (cleared)
        {
            float opening = Lerp(.48f, 1f, InverseLerp(0f, .065f, age));
            float fold = SmoothStep(0f, 1f, InverseLerp(.06f, .23f, age));
            DrawBowl(ToPixel(focus), Lerp(1f, .25f, fold), .18f + .8f * fold, opening * (1f - fold), 1f - fold);
            DrawEmbers(age, pose.Head, pose.Shoulder);
            if (restored) DrawWarmth(age, pose.Shoulder);
        }
        else if (age >= 0f)
        {
            float fold = SmoothStep(0f, 1f, age / EmptyTime);
            DrawBowl(ToPixel(focus) + Vector2.down * -fold, Lerp(1f, .26f, fold), .15f + fold, 0f, 1f - fold);
        }
        else
        {
            gather = SmoothStep(0f, 1f, gather);
            float swing = Sin(travel * PI);
            DrawBowl(ToPixel(focus), Lerp(.36f, 1f, gather) - swing * .10f, .75f * (1f - gather) - swing * 1.2f,
                0f, gather);
        }

        lantern.Publish();
    }

    /// <summary>回暖确实补回生命时，在肩头画一束向上收起的火光。</summary>
    /// <param name="age">从实际回暖起经过的世界秒数。</param>
    private void DrawWarmth(float age, Vector3 shoulder)
    {
        float rise = InverseLerp(0f, .28f, age);
        float alpha = 1f - rise;
        Vector2 point = ToPixel(shoulder) + new Vector2(-side * 2f, -2f - 7f * rise) * scale;
        lantern.Poly(Gold, alpha, point + Vector2.down * 4f * scale, point + Vector2.left * 2f * scale,
            point + Vector2.up * 2f * scale, point + Vector2.right * 2f * scale);
        lantern.Box(point.x, point.y + scale, scale, 2f * scale, Core, alpha);
    }

    /// <summary>画薄盏的实体边、深槽与局部亮芯。翻芯时上缘抬起而下缘留在原处。</summary>
    /// <param name="center">灯在画布内的真实位置。</param>
    /// <param name="width">收拢和侧转时的横向比例。</param>
    /// <param name="tilt">两侧灯缘的高度差。</param>
    /// <param name="opening">翻芯的程度，闭合时槽内只留暗色。</param>
    /// <param name="alpha">灯面当前的显色程度。</param>
    private void DrawBowl(Vector2 center, float width, float tilt, float opening, float alpha)
    {
        if (alpha <= 0f) return;
        Vector2 At(float along, float down) => center + new Vector2(side * along * width, down + tilt * along / 5f) * scale;

        float lifted = opening * 1.75f;
        lantern.Poly(Slot, alpha, At(-5f, -.8f), At(-2.8f, -2.5f - lifted), At(2.7f, -2.4f - lifted),
            At(5f, -.65f), At(3.5f, 1.75f), At(-2.6f, 2.35f), At(-4.5f, 1.1f));
        lantern.Poly(Copper, alpha, At(-4.2f, .35f), At(-2.4f, .96f), At(4.2f, .03f),
            At(2.95f, 1.19f), At(-2.5f, 1.68f));
        lantern.Poly(Amber, alpha, At(-4.35f, -.8f), At(-2.55f, -1.88f - lifted), At(2.55f, -1.78f - lifted),
            At(4.25f, -.53f), At(1.45f, .32f), At(-2.55f, .66f));
        lantern.Poly(Slot, alpha, At(-3.04f, -.61f), At(-1.72f, -1.32f - lifted), At(2.32f, -1.28f - lifted),
            At(3.11f, -.61f), At(.8f, -.25f), At(-1.48f, -.13f));
        lantern.Poly(Gold, alpha, At(-4.35f, -.8f), At(-2.55f, -1.88f - lifted), At(-.55f, -1.85f - lifted),
            At(-1.76f, -.92f), At(-3.27f, -.28f));
        if (opening <= 0f) return;

        lantern.Poly(Core, alpha, At(-2.7f, -.66f), At(-1.48f, -1.21f - lifted), At(.2f + opening, -.97f - lifted),
            At(1.52f, -.62f), At(-1.15f, -.37f));
    }

    /// <summary>从实际肩边和头侧错时向上散出少量暖点。</summary>
    /// <param name="age">从解除虚弱起经过的世界秒数。</param>
    private void DrawEmbers(float age, Vector3 head, Vector3 shoulder)
    {
        for (int index = 0; index < 5; index++)
        {
            float progress = (age - index * .024f) / (.25f - index * .006f);
            if (progress < 0f || progress >= 1f) continue;

            float rise = SmoothStep(0f, 1f, progress);
            Vector2 root = ToPixel(Vector3.Lerp(shoulder, head, index * .21f));
            float across = side * (2f + index % 2 * 1.7f + rise * (index - 1f) * 1.05f);
            Vector2 point = root + new Vector2(across, -rise * (5.8f + index * .85f)) * scale;
            float alpha = 1f - InverseLerp(.32f, 1f, progress);
            float size = Max(1f, scale * Lerp(1.6f, .7f, progress));
            lantern.Box(point.x, point.y, size, size, progress < .27f ? Core : Gold, alpha);
        }
    }

    /// <summary>按原版摄像机的方向将离地高度加到画面的纵坐标。</summary>
    /// <param name="point">含高度的地图位置。</param>
    private static Vector2 Project(Vector3 point) => new(point.x, point.y + point.z);

    /// <summary>将真实触点投到此帧画布，像素行从上往下排列。</summary>
    /// <param name="point">含高度的地图位置。</param>
    private Vector2 ToPixel(Vector3 point)
    {
        Vector2 offset = (Project(point) - canvasCenter) * Density;
        return new Vector2(CanvasSize * .5f + offset.x / drawScale.x, CanvasSize * .5f - offset.y / drawScale.y);
    }

    public void Dispose() => lantern.Dispose();
}
