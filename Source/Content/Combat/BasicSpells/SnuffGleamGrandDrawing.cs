using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把断辉的两道折面立成贴随实际刃尖的长幕，收势时从触点逐折卷回。</summary>
internal sealed class SnuffGleamGrandDrawing : IDisposable
{
    /// <summary>前层画折面，地层画同一折面的地脚。</summary>
    private readonly PixelWorldCanvas folds, ground;

    /// <summary>两层使用同一网格，保证地脚和立面对应。</summary>
    private const int Side = 576, Density = 12;

    /// <summary>最大幕形仍能覆盖斜向抬升及原版人物的显示偏移。</summary>
    private const float MaxSpread = 15f;

    /// <summary>在现有原版画层内准备透明画布。</summary>
    /// <param name="root">该次施放的画层根节点。</param>
    internal SnuffGleamGrandDrawing(Transform root)
    {
        folds = new PixelWorldCanvas(root, "断辉巨相 · 影幕", RenderSortingLayerNames.EffectsTop_5,
            1, Side, Side, Density);
        ground = new PixelWorldCanvas(root, "断辉巨相 · 折影", RenderSortingLayerNames.Objects_4,
            -109, Side, Side, Density);
    }

    /// <summary>先画两折的落地轮廓，再按实际刃尖高度和起落节奏画折面。</summary>
    /// <param name="tip">原术实际刃尖，包含接触高度。</param>
    /// <param name="offset">刃尖的原版显示偏移。</param>
    /// <param name="axis">影带实际行进方向。</param>
    /// <param name="size">当前外观倍率。</param>
    /// <param name="gather">起折进度。</param>
    /// <param name="flight">行进进度。</param>
    /// <param name="after">收势进度。</param>
    /// <param name="removed">是否确实解除原版法术增益。</param>
    internal void Draw(Vector3 tip, Vector2 offset, Vector2 axis, float size, float gather, float flight,
        float after, bool removed)
    {
        Vector2 centre = (Vector2)tip;
        folds.Place(centre, false);
        ground.Place(centre, false);
        folds.Clear();
        ground.Clear();

        float open = SmoothStep(0f, 1f, gather);
        float withdraw = SmoothStep(0f, 1f, InverseLerp(0f, removed ? .93f : .68f, after));
        float spread = Clamp(size, 1f, MaxSpread);
        float breadth = (.30f + spread * .56f) * open * (1f - withdraw * .88f);
        float reach = SmoothStep(.25f, 1f, Mathf.InverseLerp(.10f, .84f, flight));
        float length = (.62f + spread * .95f * reach) * open * (1f - withdraw * .72f);
        float rise = (.25f + spread * .43f) * open;
        float rearFold = SmoothStep(0f, 1f, InverseLerp(.02f, .60f, after));
        float frontFold = SmoothStep(0f, 1f, InverseLerp(.23f, .88f, after));
        float ink = open * (1f - withdraw);
        Vector2 side = new(-axis.y, axis.x);
        Vector2 foot = Vector2.one * (Side * .5f);
        Vector2 screen = new Vector2(offset.x, -offset.y) * Density;
        Vector2 Flat(Vector2 delta) => foot + new Vector2(delta.x, -delta.y) * Density;
        Vector2 Lift(Vector2 delta, float height) => Flat(delta) + screen - Vector2.up * (height * Density);

        if (ink > 0f)
        {
            Vector2 pinch = -axis * (length * .98f);
            Vector2 wave = -axis * (length * .56f) - side * (breadth * .74f);
            Vector2 shoulder = -axis * (length * .25f) + side * breadth;
            Vector2 crease = -axis * (length * .46f);
            Vector2 hem = -axis * (length * .75f) + side * (breadth * .70f);
            ground.Poly("#302136", ink * .78f, foot, Flat(shoulder), Flat(crease + side * breadth * .24f),
                Flat(hem), Flat(pinch), Flat(wave), Flat(crease - side * breadth * .26f));
            ground.Poly("#654773", ink * .70f, Flat(shoulder), Flat(hem), Flat(pinch), Flat(crease));
            ground.Bar(Flat(shoulder), Flat(crease), 2.4f, "#9c7bab", ink * .76f);
            ground.Bar(Flat(wave), Flat(crease - axis * (length * .20f)), 1.7f, "#7e6093", ink * .70f);

            float frontHigh = tip.z + rise * (.86f + Sin(PI * flight) * .14f) * (1f - frontFold);
            float backHigh = tip.z + rise * (.44f + Sin(PI * Clamp01(flight - .13f)) * .33f) * (1f - rearFold);
            Vector2 nose = Lift(Vector2.zero, tip.z);
            Vector2 shoulderTop = Lift(shoulder, frontHigh);
            Vector2 waveTop = Lift(wave, backHigh);
            Vector2 hinge = Lift(crease, tip.z + rise * .51f * (1f - frontFold));
            Vector2 tail = Lift(pinch, tip.z * .45f + rise * .15f * (1f - rearFold));
            Vector2 shoulderLow = Lift(shoulder, tip.z * .52f);
            Vector2 waveLow = Lift(wave, tip.z * .34f);
            Vector2 hemEdge = Lift(hem, tip.z * .38f + rise * .19f * (1f - frontFold));
            folds.Poly("#251830", ink, hinge, waveTop, tail, waveLow);
            folds.Poly("#524066", ink, hinge, waveTop, tail, Vector2.Lerp(waveTop, waveLow, .55f));
            folds.Bar(waveTop, Vector2.Lerp(waveTop, hinge, .75f), 1.4f, "#ad9abc", ink);
            folds.Poly("#4f365d", ink, shoulderTop, hinge, tail, hemEdge, shoulderLow);
            folds.Poly("#705480", ink, shoulderLow, hinge, Vector2.Lerp(hinge, tail, .70f), hemEdge);
            folds.Bar(shoulderLow, hemEdge, 2f, "#aa8bbf", ink * .72f);
            folds.Poly("#362344", ink, nose, shoulderTop, hinge, tail, shoulderLow);
            folds.Poly("#806397", ink, nose, shoulderTop, hinge,
                Vector2.Lerp(nose, shoulderLow, .63f));
            folds.Poly("#5c4474", ink, shoulderTop, hinge, tail, Vector2.Lerp(shoulderTop, shoulderLow, .62f));
            folds.Bar(nose, shoulderTop, 2.1f, "#cec8ee", ink);

            // 影幕越大越能读到分段的折骨，夹在实色片面之间。
            int seams = FloorToInt(spread * .62f);
            for (int index = 1; index <= seams; index++)
            {
                float at = index / (seams + 1f);
                Vector2 upper = Vector2.Lerp(shoulderTop, hinge, at);
                Vector2 lower = Vector2.Lerp(shoulderLow, tail, at);
                Vector2 notch = Vector2.Lerp(upper, lower, .35f);
                folds.Bar(upper, notch, 1.15f, "#b59bcc", ink * (.86f - at * .38f));
                folds.Bar(notch, Vector2.Lerp(notch, lower, .70f), .85f, "#412955", ink * .70f);
            }
        }

        if (removed)
        {
            float curl = SmoothStep(0f, 1f, InverseLerp(0f, .74f, after));
            float alpha = 1f - InverseLerp(.31f, .97f, after);
            Vector2 touch = Lift(Vector2.zero, tip.z);
            Vector2 lip = Lift(-axis * (spread * .18f * curl) + side * (.19f + curl * spread * .15f),
                tip.z + spread * (.14f + .16f * curl));
            Vector2 heel = Lift(-axis * (spread * .30f * curl) - side * (spread * .16f * curl), tip.z * .7f);
            folds.Poly("#553d70", alpha, touch, lip, heel, Vector2.Lerp(lip, heel, .55f));
            folds.Bar(touch, lip, 2.8f, "#eee3ff", alpha);
        }
        ground.Publish();
        folds.Publish();
    }

    /// <summary>施放结束后归还两层画布。</summary>
    public void Dispose()
    {
        folds.Dispose();
        ground.Dispose();
    }
}
