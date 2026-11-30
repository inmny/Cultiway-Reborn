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

internal sealed partial class DazeShadeCast
{
    private const int CurtainSize = 384;
    private PixelWorldCanvas groundPleats, raisedPleats;
    private Vector2 curtainRoot;
    private DazeShadeDrawing drawing;

    private void CreateDrawing()
    {
        drawing = Own(new DazeShadeDrawing(Root));
        if (appearance.Target <= 1f) return;
        curtainRoot = SpatialActorPose.Foot(Source);
        groundPleats = Own(new PixelWorldCanvas(Root, "晃影巨相 · 伏褶", RenderSortingLayerNames.Objects_4,
            -105, CurtainSize, CurtainSize));
        raisedPleats = Own(new PixelWorldCanvas(Root, "晃影巨相 · 翻幕", RenderSortingLayerNames.Objects_4,
            -65, CurtainSize, CurtainSize));
    }

    private void Draw()
    {
        float shownAt = folding < 0f ? time : folding;
        float gather = SmoothStep(0f, 1f, Clamp01(shownAt / PrepareTime));
        float tuck = folding < 0f ? 0f : Clamp01((time - folding) / FoldTime);
        drawing.Draw(tip, forward, foldSide, gather, spread, tuck, applied, Vector3.one);
        if (raisedPleats != null) DrawCurtain(gather);
    }

    /// <summary>沿实际影带来路铺开暗褶，再由近至远立起三道有内外面的帷幕。</summary>
    /// <param name="gather">脚边起折进度。</param>
    private void DrawCurtain(float gather)
    {
        const float pixels = 8f;
        Vector2 centre = curtainRoot + Vector2.up * 5f;
        Vector2 root = new(CurtainSize * .5f, CurtainSize * .5f + 5f * pixels);
        Vector2 path = (Vector2)tip - curtainRoot;
        Vector2 axis = path.normalized;
        Vector2 side = new Vector2(-axis.y, axis.x) * foldSide;
        float age = released < 0f ? 0f : time - released;
        float after = folding < 0f ? 0f : time - folding;
        float growth = Min(6f, appearance.At(age, appearance.Seconds));
        float length = path.magnitude;
        float fade = 1f - SmoothStep(0f, 1f, InverseLerp(.27f, RecoverTime, after));
        groundPleats.Place(centre, false);
        raisedPleats.Place(centre, false);
        groundPleats.Clear();
        raisedPleats.Clear();

        for (int pleat = 0; pleat < 3; pleat++)
        {
            float lag = .065f * pleat;
            float open = SmoothStep(0f, 1f, InverseLerp(lag - .035f, lag + .21f, age));
            float tuck = SmoothStep(0f, 1f, InverseLerp(.14f + lag, RecoverTime - .12f + lag * .5f, after));
            float width = ((1.65f - pleat * .32f) * gather +
                open * growth * (1.03f - pleat * .16f)) * (1f - .83f * tuck);
            float lift = open * growth * (2.03f - pleat * .36f) * (1f - tuck);
            float end = length * (1f - .12f * pleat);
            float start = Lerp(-gather * .85f - growth * open * (.67f - pleat * .11f), end * .82f, tuck);
            float span = end - start;
            float bend = pleat == 1 ? -1f : 1f;
            float opacity = gather * fade * (1f - pleat * .10f);
            Vector2 tail = Project(start, -bend * width * .16f, 0f);
            Vector2 broad = Project(start + span * .35f, bend * width, 0f);
            Vector2 mouth = Project(end, 0f, 0f);
            Vector2 seam = Project(start + span * .77f, bend * width * .23f, 0f);
            Vector2 hem = Project(start + span * .59f, bend * width * .83f, 0f);
            groundPleats.Poly("#241634", opacity, tail, broad, hem, mouth, seam);
            groundPleats.Poly("#604474", opacity, tail, broad, hem, Vector2.Lerp(hem, seam, .4f));
            if (lift < .04f) continue;

            // 外缘像翻折的布面铺过触点，接触端仍留在原来的停点。
            float overhang = open * growth * (1.12f - pleat * .21f) * (1f - tuck);
            Vector2 outerGround = Project(end + overhang * .91f, bend * width * .40f, 0f);
            Vector2 lowerEdge = Project(end + overhang * .33f, bend * width * .85f, 0f);
            groundPleats.Poly("#403050", opacity * .77f, mouth, outerGround, lowerEdge, hem);

            Vector2 shoulder = Project(start + span * .25f, bend * width * .89f, lift * .65f);
            Vector2 crest = Project(start + span * .56f, bend * width * .69f, lift);
            Vector2 fold = Project(start + span * .91f, bend * width * .16f, lift * .72f);
            Vector2 underside = Project(start + span * .61f, bend * width * .29f, lift * .48f);
            Vector2 outerCrest = Project(end + overhang * .86f, bend * width * .35f, lift * .67f);
            Vector2 outerFold = Project(end + overhang, bend * width * .63f, lift * .38f);
            Vector2 crease = Project(end + overhang * .42f, bend * width * .56f, lift * .33f);
            raisedPleats.Poly(Edge, opacity, fold, outerCrest, outerFold, lowerEdge, mouth);
            raisedPleats.Poly(BackFold, opacity, fold, outerCrest, outerFold, crease, mouth);
            raisedPleats.Poly(FrontFace, opacity, mouth, crease, outerFold, lowerEdge);
            raisedPleats.Poly(FrontSheen, opacity * .83f, fold, outerCrest, outerFold,
                Vector2.Lerp(outerFold, crease, .22f), Vector2.Lerp(outerCrest, crease, .24f));
            raisedPleats.Poly(Edge, opacity, tail, broad, shoulder, crest, fold, mouth, seam);
            raisedPleats.Poly(BackFace, opacity, tail, broad, shoulder, crest, underside, seam);
            raisedPleats.Poly(FrontFace, opacity, underside, crest, fold, mouth);
            raisedPleats.Poly(BackSheen, opacity * (.71f + .25f * open), shoulder, crest, fold,
                Vector2.Lerp(fold, underside, .21f), Vector2.Lerp(crest, underside, .19f),
                Vector2.Lerp(shoulder, underside, .23f));
            raisedPleats.Poly(FrontFold, opacity * .88f, underside, Vector2.Lerp(crest, fold, .64f),
                Vector2.Lerp(fold, mouth, .49f), mouth);
            for (int rib = 1; rib <= 3; rib++)
            {
                float across = rib * .2f;
                Vector2 ribTop = Vector2.Lerp(shoulder, crest, across);
                Vector2 ribFoot = Vector2.Lerp(tail, seam, across);
                raisedPleats.Poly(FrontFold, opacity * .67f, ribTop, ribFoot,
                    Vector2.Lerp(ribFoot, broad, .14f), Vector2.Lerp(ribTop, crest, .09f));
            }
        }

        // 命中反光只从真实触身的位置升起，跟随折幕闭合熄灭。
        if (applied)
        {
            float flash = 1f - InverseLerp(.06f, .22f, after);
            Vector2 contact = Project(length, 0f, tip.z);
            Vector2 crown = Project(length, 0f, tip.z + growth * .72f * flash);
            Vector2 left = Project(length, growth * -.16f * flash, tip.z + growth * .24f * flash);
            Vector2 right = Project(length, growth * .16f * flash, tip.z + growth * .24f * flash);
            raisedPleats.Poly(FrontSheen, flash, contact, left, crown, right);
        }

        groundPleats.Publish();
        raisedPleats.Publish();

        /// <summary>从真正送带处量地面和离地高度，避免让宽影假装碰过其他人物。</summary>
        /// <param name="along">沿实际来路的距离。</param><param name="across">距中央影褶的横向距离。</param>
        /// <param name="height">像素折面的离地高度。</param>
        Vector2 Project(float along, float across, float height)
        {
            Vector2 ground = axis * along + side * across;
            return root + new Vector2(ground.x, -ground.y - height) * pixels;
        }
    }
}
