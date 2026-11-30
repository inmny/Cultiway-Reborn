using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Content.Combat.BasicSpells.DazeShadeDrawing;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>同一条影带在原版人物的前后各露一片，共用折脊。</summary>
internal sealed class DazeShadeDrawing : IDisposable
{
    /// <summary>每地块的像素数与画布边长。</summary>
    private const int Density = 16, Size = 64;

    /// <summary>影带从暗边、紫面到两种反光的颜色。</summary>
    internal const string Edge = "#231330", BackFace = "#4D315E", BackFold = "#6D4A80",
        FrontFace = "#674283", FrontFold = "#8E63A6", BackSheen = "#AE87C6", FrontSheen = "#D6AADF";

    /// <summary>远片在人物背后，近片从侧面折到脚前。</summary>
    private readonly PixelWorldCanvas behind, ahead;

    /// <summary>两片共用施放的生命周期。</summary>
    internal DazeShadeDrawing(Transform root)
    {
        behind = new PixelWorldCanvas(root, "晃影 · 远折", RenderSortingLayerNames.EffectsBack_3, 0,
            Size, Size, Density);
        ahead = new PixelWorldCanvas(root, "晃影 · 近折", RenderSortingLayerNames.EffectsTop_5, 0,
            Size, Size, Density);
    }

    /// <summary>远片先挑起露亮，近片随后翻面，在停点窄折回同一条脊。</summary>
    internal void Draw(Vector3 tip, Vector2 forward, float foldSide, float gather, float spread, float tuck,
        bool applied, Vector3 size)
    {
        float distant = SmoothStep(0f, 1f, spread);
        float near = SmoothStep(0f, 1f, Clamp01((spread - .16f) / .84f));
        float close = SmoothStep(0f, 1f, tuck);
        float opacity = gather * (1f - tuck * tuck);
        float reach = Lerp(.34f + gather * .20f, 1.22f, distant) * (1f - close * .86f);
        float width = Lerp(.12f + gather * .05f, .29f, distant) * (1f - close * .73f);
        float height = tip.z * (1f - close * .88f);
        float shoulder = .11f * (1f - close);
        float backShine = Max(0f, 1f - Abs(spread - .38f) * 2.75f) * (1f - tuck);
        float frontShine = Max(0f, 1f - Abs(spread - .82f) * 3.25f) * (1f - tuck);
        if (applied) frontShine = Max(frontShine, (1f - tuck) * (1f - tuck));

        Vector2 point = tip;
        Vector2 centre = new(Round(point.x * Density) / Density, Round(point.y * Density) / Density);
        float plane = Sqrt(size.x * size.y);
        Vector2 anchor = Vector2.one * (Size * .5f) + new Vector2(point.x - centre.x, centre.y - point.y) * (Density / plane);
        Vector2 axis = new(forward.x, -forward.y);
        Vector2 side = new Vector2(-axis.y, axis.x) * foldSide;

        behind.SetWorldScale(plane);
        ahead.SetWorldScale(plane);
        behind.Place(centre, false);
        ahead.Place(centre, false);
        behind.Clear();
        ahead.Clear();

        Vector2 joint = At(.47f, .09f * near, height * .65f);
        Vector2 peak = At(.49f, -.53f, height * .75f + shoulder * distant);
        Vector2 crest = At(.73f, -(1.18f + .40f * distant), height * .59f + shoulder);
        Vector2 tail = At(1f, -.62f + .88f * close, height * .28f);
        Vector2 hem = At(.78f, .04f + .26f * close, height * .28f);
        Vector2 lowerJoint = At(.43f, .54f, height * .26f);
        behind.Poly(Edge, opacity, peak, crest, tail, hem, lowerJoint, joint);
        behind.Poly(BackFace, opacity, peak, crest, tail, hem, joint);
        behind.Poly(BackFold, opacity, peak, Vector2.Lerp(crest, peak, .07f),
            Vector2.Lerp(tail, crest, .12f), Vector2.Lerp(joint, peak, .28f));
        behind.Poly(BackSheen, opacity * backShine, Vector2.Lerp(crest, peak, .11f), peak,
            Vector2.Lerp(peak, joint, .33f), Vector2.Lerp(crest, joint, .30f));

        Vector2 end = At(0f, 0f, height);
        Vector2 top = At(.15f, -.30f + .27f * near, height + shoulder * (.26f + .52f * near));
        Vector2 flap = At(.29f, .60f + 1.04f * near, height * .45f + .04f);
        Vector2 lip = At(.13f, .63f + .20f * near, height * .61f);
        Vector2 ridge = At(.25f, .27f + .64f * near, height * .87f);
        ahead.Poly(Edge, opacity, end, top, peak, joint, lowerJoint, flap, lip);
        ahead.Poly(FrontFace, opacity, end, top, peak, joint, flap, lip);
        ahead.Poly(FrontFold, opacity, end, top, joint, ridge);
        ahead.Poly(FrontSheen, opacity * frontShine, end, Vector2.Lerp(end, top, .85f),
            Vector2.Lerp(ridge, top, .48f), Vector2.Lerp(ridge, end, .64f));

        behind.Publish();
        ahead.Publish();

        /// <summary>将同一条折带的相对坐标放进原版俯视画面。</summary>
        /// <param name="back">离影带前缘的长度比例。</param>
        /// <param name="across">折向两侧的宽度比例。</param>
        /// <param name="lift">原版俯视显示用的离地高度。</param>
        Vector2 At(float back, float across, float lift) =>
            anchor + Density * (-axis * (back * reach) + side * (across * width) - Vector2.up * (lift * size.z / plane));
    }

    public void Dispose()
    {
        behind.Dispose();
        ahead.Dispose();
    }
}

internal static partial class DazeShadeCast
{
}
