using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class WaveStrideDrawing
{
    /// <summary>远景浪墙的画布尺寸、密度和沿水渠每截宽度。</summary>
    private const int GrandCanvas = 288;
    private const float GrandDensity = 8f, GrandSection = .5f;

    /// <summary>贴着浅水的浪根与高处折下的浪面分开绘制。</summary>
    private PixelWorldCanvas grandSurface, grandWall;

    /// <summary>已走过的浅水脚点，及沿这段水渠向两侧展开的方向。</summary>
    private Vector2 waterRoot, waterAxis;

    /// <summary>每渡只记录一次浪墙长成时的宽、高。</summary>
    private bool markedGrandWave;

    /// <summary>以整段脚程中点安放画布，侧向沿水格行列取样。</summary>
    /// <param name="root">本次施放的画层根。</param>
    private void CreateGrandDrawing(Transform root)
    {
        waterAxis = Mathf.Abs(forward.x) >= Mathf.Abs(forward.y) ? Vector2.up : Vector2.right;
        grandSurface = new PixelWorldCanvas(root, "踏浪 · 漫渠浪根", RenderSortingLayerNames.EffectsBack_3,
            0, GrandCanvas, GrandCanvas, GrandDensity);
        grandWall = new PixelWorldCanvas(root, "踏浪 · 翻雪浪墙", RenderSortingLayerNames.EffectsTop_5,
            0, GrandCanvas, GrandCanvas, GrandDensity);
        grandSurface.Place(drawingCenter, false);
        grandWall.Place(drawingCenter, false);
    }

    /// <summary>由真触水点掀开两道横卷，浪根裁在许可内的实有浅水，卷面在压岸后向水面折落。</summary>
    /// <param name="recovery">压岸阶段的总时长。</param>
    /// <param name="markGrandWave">可选的浪墙长成记录。</param>
    private void DrawGrandWave(float recovery, Action<Vector2, float, float> markGrandWave)
    {
        grandSurface.Clear();
        grandWall.Clear();
        float age = Mathf.Max(0f, time - wetAt);
        float growth = appearance.At(age, appearance.Seconds);
        float spread = Mathf.Min(13f, .45f + growth * 1.05f);
        float release = landedAt < 0f ? 0f : Mathf.Clamp01((time - landedAt) / (recovery * .92f));
        float sheet = Mathf.SmoothStep(0f, 1f, age / .065f) * (1f - release * release);
        float height = spread * .49f * sheet;
        if (sheet > 0f && OpenWater(waterRoot))
        {
            var left = DrawGrandWing(-waterAxis, spread, height, age, release, sheet);
            var right = DrawGrandWing(waterAxis, spread * .94f, height, age, release, sheet);
            Vector2 extent = Vector2.one * 2f + waterAxis * Mathf.Max(left.Reach, right.Reach);
            var lower = Vector2Int.FloorToInt(waterRoot - extent);
            var upper = Vector2Int.CeilToInt(waterRoot + extent);
            grandSurface.CutVisibility(new RectInt(lower, upper - lower), OpenWater);
            if (!markedGrandWave && age >= Mathf.Max(.065f, appearance.Seconds))
            {
                markedGrandWave = true;
                markGrandWave?.Invoke(waterRoot, left.Reach + right.Reach, Mathf.Max(left.Height, right.Height));
            }
        }
        grandSurface.Publish();
        grandWall.Publish();
    }

    /// <summary>从触水处连续扫向一侧；遇到旱地或失去许可就截断这一翼。</summary>
    /// <param name="axis">从真实触水点向外的方向。</param>
    /// <param name="span">当前允许画出的单侧宽度。</param>
    /// <param name="height">本拍水墙中部的最高高度。</param>
    /// <param name="age">本渡实际触水后的时间。</param>
    /// <param name="release">压岸后折回水面的进度。</param>
    /// <param name="sheet">浪面当前的厚实程度。</param>
    private (float Reach, float Height) DrawGrandWing(Vector2 axis, float span, float height, float age,
        float release, float sheet)
    {
        float reach = 0f, highest = 0f;
        for (float along = 0f; along < span; along += GrandSection)
        {
            float end = Mathf.Min(along + GrandSection, span);
            Vector2 inner = waterRoot + axis * along;
            Vector2 outer = waterRoot + axis * end;
            if (!OpenWater(outer)) break;
            float fuse = 1f - Mathf.Abs((along + end) * .5f / span - .34f) * .7f;
            float curl = .84f + .14f * Mathf.Sin(age * 18f - along * .68f);
            float outerCurl = .84f + .14f * Mathf.Sin(age * 18f - end * .68f);
            float tip = Mathf.SmoothStep(0f, 1f, (span - end + .12f) / 1.65f);
            float passage = Mathf.SmoothStep(.12f, 1f, along / 1.5f);
            float peak = height * fuse * passage * Mathf.Lerp(.26f, 1f, tip);
            float pitch = .14f + .72f * release;
            Vector2 toe = forward * (.30f + .30f * curl + .56f * release);
            Vector2 shoulder = forward * (-.30f + .13f * curl);
            Vector2 innerTop = inner + forward * pitch + Vector2.up * (peak * curl);
            Vector2 outerTop = outer + forward * pitch + Vector2.up * (peak * outerCurl);
            Vector2 innerFold = innerTop - Vector2.up * (.18f + peak * .23f) + forward * .22f;
            Vector2 outerFold = outerTop - Vector2.up * (.18f + peak * .23f) + forward * .22f;

            grandSurface.Poly(Trough, .88f * sheet, GrandPixel(inner + shoulder), GrandPixel(outer + shoulder),
                GrandPixel(outer + toe), GrandPixel(inner + toe));
            grandSurface.Bar(GrandPixel(inner + toe * .46f), GrandPixel(outer + toe * .46f),
                1f + 3f * sheet, Face, .86f * sheet);
            if (peak >= .12f)
            {
                highest = Mathf.Max(highest, peak * Mathf.Max(curl, outerCurl));
                grandWall.Poly(Body, .88f * sheet, GrandPixel(inner), GrandPixel(outer),
                    GrandPixel(outerTop), GrandPixel(innerTop));
                grandWall.Poly(Face, .95f * sheet, GrandPixel(innerTop), GrandPixel(outerTop),
                    GrandPixel(outerFold), GrandPixel(innerFold));
                grandWall.Bar(GrandPixel(innerTop), GrandPixel(outerTop), 1f + 2f * sheet, Crest, .96f * sheet);
                if (curl >= .92f)
                {
                    Vector2 spray = (innerTop + outerTop) * .5f + forward * (.25f + release * .5f);
                    spray.y += Mathf.Sin(age * 18f - along * .68f) * .28f;
                    Vector2 fleck = GrandPixel(spray);
                    grandWall.Box(fleck.x, fleck.y, 2.5f, 1.5f, Foam, sheet);
                }
            }
            reach = end;
        }

        return (reach, highest);
    }

    /// <summary>浪翼只能立在当前仍许可的原版浅水格。</summary>
    /// <param name="point">待铺开的地图坐标。</param>
    private bool OpenWater(Vector2 point) => local != null ? local.Wet(Vector2Int.FloorToInt(point)) :
        WaveStrideCast.TileAt(map, point) is { } tile &&
        tile.Type == TileLibrary.shallow_waters && !tile.isOnFire() && scope?.Allows(abilityId, tile) != false;

    /// <summary>把水面或抬起后的坐标投到远景画布。</summary>
    /// <param name="point">地图投影位置。</param>
    private Vector2 GrandPixel(Vector2 point) => new(
        GrandCanvas * .5f + (point.x - drawingCenter.x) * GrandDensity,
        GrandCanvas * .5f - (point.y - drawingCenter.y) * GrandDensity);
}
