using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.ThunderMightCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>身侧聚电，生效时折亮，最后只剩几段短电。</summary>
internal sealed class ThunderMightDrawing : IDisposable
{
    /// <summary>画布边长、每地块像素数及其中心。</summary>
    private const int Size = 80, Density = 12;
    private static readonly Vector2 Center = new(Size * .5f, Size * .5f);

    /// <summary>电弧的暗边、紫面、淡紫亮面和暖白亮芯。</summary>
    private const string Edge = "#482358", Violet = "#A65BE0", Pale = "#EAC6FF", Warm = "#FFF5E0";

    /// <summary>暖白的闪光和宽折面的持续时间，单位为世界秒。</summary>
    private const float WarmTime = .032f, FoldTime = .057f;

    /// <summary>巨相收势比身边的短电长，逐段熄灭仍早于战意结束。</summary>
    internal const float CrownReleaseTime = 1.12f;
    private const int CrownSize = 384, CrownDensity = 12;
    private static readonly Vector2 CrownCenter = Vector2.one * (CrownSize / 2f);

    /// <summary>巨相的背光面和受光面，用于分开交叠的折脊。</summary>
    private const string CrownShade = "#703FA7", CrownFace = "#BB86F4";

    /// <summary>远侧电弧和脚边闪光在人后，近侧两道只沿身侧走。</summary>
    private readonly PixelWorldCanvas back, front;
    private readonly PixelWorldCanvas crownRoots, crownBranches;
    private readonly SpellAppearance appearance;

    /// <summary>原版站姿的像素高度以及加成生效时的脚位和朝向。</summary>
    private float bodyPixels;

    public void Dispose()
    {
        back.Dispose();
        front.Dispose();
        crownRoots?.Dispose();
        crownBranches?.Dispose();
    }

    /// <summary>按原版人物尺度建立两层画布，随本次施放回收。</summary>
    internal ThunderMightDrawing(Transform root, SpellAppearance appearance)
    {
        this.appearance = appearance;
        back = new PixelWorldCanvas(root, "雷励 · 远侧与脚边", RenderSortingLayerNames.Objects_4, -62,
            Size, Size, Density);
        front = new PixelWorldCanvas(root, "雷励 · 近侧", RenderSortingLayerNames.EffectsTop_5, 1,
            Size, Size, Density);
        if (appearance.Target > 1f)
        {
            crownRoots = new PixelWorldCanvas(root, "雷励 · 雷根", RenderSortingLayerNames.Objects_4, -64,
                CrownSize, CrownSize, CrownDensity);
            crownBranches = new PixelWorldCanvas(root, "雷励 · 折雷冠", RenderSortingLayerNames.EffectsTop_5, 0,
                CrownSize, CrownSize, CrownDensity);
        }
    }

    /// <summary>电弧跟随人物站位。脚边闪光固定在加成生效的位置。</summary>
    /// <param name="after">实际结算后经过的世界秒数。</param>
    internal void Draw(Vector3 foot, Vector2 displayOffset, bool flip, float bodyHeight, Vector2 releaseFoot,
        bool releaseFlip, float time, float resultAge, bool applied)
    {
        bodyPixels = Mathf.Clamp(bodyHeight * Density, 12f, 30f);
        Vector2 anchor = (Vector2)foot + Vector2.up * foot.z + displayOffset;
        float after = Mathf.Max(0f, resultAge);
        back.Place(anchor, flip);
        front.Place(anchor, flip);
        back.Clear();
        front.Clear();

        if (applied && after < FoldTime)
        {
            Vector2 delta = releaseFoot - anchor;
            Vector2 ground = Center + new Vector2(flip ? -delta.x : delta.x, -delta.y) * Density;
            DrawFootFlash(ground, releaseFlip == flip ? 1f : -1f, after);
        }

        DrawArcs(time, resultAge, after, applied);
        back.Publish();
        front.Publish();
        if (crownRoots != null) DrawCrown(applied ? releaseFoot : (Vector2)foot, time, resultAge, after, applied);
    }

    /// <summary>脚下先铺宽折根，各根错时拔起双叉，生效后从梢端分段收断。</summary>
    /// <param name="after">实际结算后经过的世界秒数。</param>
    private void DrawCrown(Vector2 ground, float time, float resultAge, float after, bool applied)
    {
        crownRoots.Place(ground, false);
        crownBranches.Place(ground, false);
        crownRoots.Clear();
        crownBranches.Clear();
        float size = Mathf.Min(6f, appearance.At(time, appearance.Seconds));
        float build = Mathf.Clamp01(time / GatherTime);
        float blank = resultAge >= 0f && !applied ? 1f - after / EmptyTime : 1f;
        for (int index = 0; index < 6; index++)
        {
            float rayAt = (index % 3) * .10f;
            float rootGrowth = Mathf.InverseLerp(rayAt, .66f + rayAt, build);
            if (rootGrowth <= 0f) continue;
            float fade = blank * (1f - Mathf.InverseLerp(.68f + rayAt, CrownReleaseTime - .07f + rayAt * .28f, after));
            if (fade <= 0f) continue;
            float angle = .21f + index * Mathf.PI / 3f;
            Vector2 axis = new(Mathf.Cos(angle), -Mathf.Sin(angle));
            Vector2 side = new(-axis.y, axis.x);
            float fold = index % 2 == 0 ? 1f : -1f;
            float rootWithdraw = 1f - .62f * Mathf.InverseLerp(.64f + rayAt, CrownReleaseTime, after);
            float distance = CrownDensity * (.45f + 1.04f * size) * rootGrowth * rootWithdraw;
            Vector2 rootTip = CrownCenter + axis * distance;
            Vector2 turn = CrownCenter + (axis * .49f - side * (.14f * fold)) * distance;
            Vector2 rootFork = rootTip - axis * (distance * .22f) + side * (.20f * fold * distance);
            float width = Mathf.Lerp(2.4f, 9.5f, rootGrowth) * rootWithdraw;
            Vector2 heel = CrownCenter + axis * 5f;
            crownRoots.Poly(Edge, fade, heel, turn - side * width, rootTip,
                rootFork, turn + side * width * .64f);
            crownRoots.Poly(CrownShade, fade, heel + axis * 5f, turn - side * width * .76f,
                rootTip, turn + side * width * .38f);
            crownRoots.Poly(CrownFace, fade, Vector2.Lerp(heel, turn, .37f), turn - side * width * .41f,
                rootTip, turn + side * width * .08f);
            crownRoots.Bar(turn, Vector2.Lerp(turn, rootTip, .80f), 1.6f, Pale, fade);
            crownRoots.Bar(Vector2.Lerp(turn, rootTip, .61f), rootFork, 1.1f, CrownFace, fade);

            float rise = Mathf.InverseLerp(.30f + rayAt, 1f, build);
            if (rise <= 0f) continue;
            float retract = 1f - Mathf.InverseLerp(.39f + rayAt, .90f + rayAt, after);
            if (retract <= 0f) continue;
            float height = CrownDensity * size * (.93f + .17f * (index % 3)) * rise * retract;
            Vector2 neck = rootTip + side * (width * fold * .52f) - Vector2.up * height * .46f;
            Vector2 shoulder = rootTip - axis * (distance * .20f) - Vector2.up * height * .70f;
            Vector2 high = rootTip - axis * (distance * .36f) - Vector2.up * height;
            Vector2 prong = shoulder + axis * (distance * .30f) - Vector2.up * height * .19f;
            float depth = width * rise * (.74f + .26f * retract);
            Vector2 across = Vector2.right * depth;
            crownBranches.Poly(Edge, fade, rootTip, neck + across, shoulder + across * .63f,
                high, shoulder - across * .55f, neck - across * .81f);
            crownBranches.Poly(CrownShade, fade, rootTip, neck + across * .77f, shoulder + across * .38f,
                high, shoulder - across * .29f, neck - across * .56f);
            crownBranches.Poly(CrownFace, fade, rootTip, neck - across * .48f, shoulder - across * .30f,
                high, shoulder + across * .07f, neck + across * .21f);
            crownBranches.Poly(applied && after < .12f ? Warm : Pale, fade,
                Vector2.Lerp(rootTip, neck, .21f), neck - across * .32f, shoulder - across * .19f,
                Vector2.Lerp(shoulder, high, .83f), shoulder + across * .01f, neck + across * .02f);
            if (retract > .23f)
            {
                Vector2 forkEnd = Vector2.Lerp(shoulder, prong, Mathf.InverseLerp(.23f, .83f, retract));
                Vector2 elbow = Vector2.Lerp(shoulder, forkEnd, .48f) + Vector2.up * depth * .30f;
                crownBranches.Poly(Edge, fade, neck, elbow - Vector2.up * depth * .46f, forkEnd,
                    elbow + Vector2.up * depth * .34f, shoulder);
                crownBranches.Poly(CrownFace, fade, Vector2.Lerp(neck, shoulder, .45f),
                    elbow - Vector2.up * depth * .20f, forkEnd, elbow + Vector2.up * depth * .12f, shoulder);
            }
        }
        crownRoots.Publish();
        crownBranches.Publish();
    }

    /// <summary>远侧先向内收，近侧跟上，生效时三个折角分别向肩外和脚边弹开。</summary>
    /// <param name="after">实际结算后经过的世界秒数。</param>
    private void DrawArcs(float time, float resultAge, float after, bool applied)
    {
        float charge = Mathf.Clamp01(time / GatherTime);
        float snap = applied ? 1f - Mathf.InverseLerp(WarmTime, FoldTime, after) : 0f;
        float spread = Mathf.Lerp(1.29f, .89f, charge) + .24f * snap;
        float thickness = Mathf.Lerp(.57f, .89f, charge) + .36f * snap;
        float fade = resultAge >= 0f && !applied ? 1f - after / EmptyTime : 1f;
        bool warm = applied && after < WarmTime;

        Vector2 Point(float x, float y) => Center + new Vector2(x * spread, y) * bodyPixels;

        if (charge > 0f)
            DrawArc(back, Point(.09f, -.69f), Point(-.55f, -.79f - .06f * snap), Point(-.42f, -.57f),
                Point(-.78f - .05f * snap, -.48f), Point(-.48f, -.24f),
                .115f * thickness, fade * .88f, after, .116f, false, applied);

        if (charge > .18f)
            DrawArc(front, Point(.39f, -.91f), Point(.79f + .07f * snap, -.73f - .10f * snap),
                Point(.62f, -.59f), Point(.87f, -.47f + .04f * snap), Point(.40f, -.31f),
                .15f * thickness, fade, after, .154f, warm, applied);

        if (charge > .52f)
            DrawArc(front, Point(.35f, -.29f), Point(.64f, -.30f + .035f * snap), Point(.56f, -.18f),
                Point(.81f + .04f * snap, -.15f), Point(.58f, -.06f),
                .10f * thickness, fade * .94f, after, .094f, false, applied);
    }

    /// <summary>同一道电弧有两块短折面，细颈相接。退场时拦腰断开，两段错时熄灭。</summary>
    /// <param name="layer">电弧所在画层。</param>
    /// <param name="root">靠近人物的起点。</param>
    /// <param name="first">第一段最宽的折角。</param>
    /// <param name="neck">两个折角之间的细颈。</param>
    /// <param name="second">第二段最宽的折角。</param>
    /// <param name="tip">电弧的末端尖角。</param>
    /// <param name="width">最宽处的半宽，以人物高度为单位。</param>
    /// <param name="alpha">整段电弧的亮度。</param>
    /// <param name="after">实际结算后经过的世界秒数。</param>
    /// <param name="end">最后一截熄灭的时点。</param>
    /// <param name="warm">第一块折面此刻是否闪出暖白。</param>
    private void DrawArc(PixelWorldCanvas layer, Vector2 root, Vector2 first, Vector2 neck, Vector2 second,
        Vector2 tip, float width, float alpha, float after, float end, bool warm, bool applied)
    {
        if (applied && after >= FoldTime)
        {
            float remaining = 1f - Mathf.InverseLerp(FoldTime, end, after);
            float outside = Mathf.Clamp01(remaining * 2.6f - .48f);
            Vector2 drift = new Vector2(Mathf.Sign(first.x - Center.x), -.3f) * bodyPixels * .11f * (1f - remaining);
            layer.Bar(Vector2.Lerp(first, neck, .13f) + drift, Vector2.Lerp(first, neck, .29f + .54f * remaining) + drift,
                .85f, Pale, alpha * remaining);
            layer.Bar(second + drift, Vector2.Lerp(second, tip, .24f + .50f * outside) + drift,
                .72f, Violet, alpha * outside);
            return;
        }

        Vector2 firstSide = new Vector2(root.y - neck.y, neck.x - root.x).normalized * (width * bodyPixels);
        Vector2 lastSide = new Vector2(neck.y - tip.y, tip.x - neck.x).normalized * (width * bodyPixels * .77f);
        Vector2 waist = (firstSide + lastSide) * .16f;
        layer.Poly(Edge, alpha, root, first + firstSide, neck + waist, second + lastSide, tip,
            second - lastSide, neck - waist, first - firstSide);
        layer.Poly(Violet, alpha, Vector2.Lerp(root, first, .18f), first + firstSide * .67f, neck + waist * .58f,
            second + lastSide * .62f, Vector2.Lerp(second, tip, .80f), second - lastSide * .68f,
            neck - waist * .58f, first - firstSide * .65f);
        layer.Poly(warm ? Warm : Pale, alpha, Vector2.Lerp(root, first, .46f), first + firstSide * .47f,
            Vector2.Lerp(first, neck, .78f), first - firstSide * .28f);
        layer.Poly(Pale, alpha * .9f, Vector2.Lerp(neck, second, .59f), second + lastSide * .33f,
            Vector2.Lerp(second, tip, .53f), second - lastSide * .25f);
    }

    /// <summary>生效脚边压出一块横向短折面，暖白先退，紫边随即消失。</summary>
    /// <param name="ground">生效时的地面位置在画布中的坐标。</param>
    /// <param name="side">生效时的朝向在当前画布中的左右符号。</param>
    /// <param name="after">实际生效后经过的世界秒数。</param>
    private void DrawFootFlash(Vector2 ground, float side, float after)
    {
        float retreat = Mathf.InverseLerp(WarmTime, FoldTime, after);
        float alpha = 1f - retreat;
        Vector2 Point(float x, float y) => ground + new Vector2(side * x, y) * (bodyPixels * (1f - .28f * retreat));

        back.Poly(Edge, alpha, Point(-.26f, .12f), Point(.07f, -.095f), Point(.41f, -.052f),
            Point(.82f, -.12f), Point(.57f, .082f), Point(.30f, .12f), Point(.13f, .18f));
        back.Poly(Violet, alpha, Point(-.13f, .105f), Point(.09f, -.05f), Point(.41f, -.03f),
            Point(.72f, -.083f), Point(.53f, .064f), Point(.28f, .077f), Point(.10f, .14f));
        back.Poly(after < WarmTime ? Warm : Pale, alpha, Point(.06f, .071f), Point(.20f, -.024f),
            Point(.61f, -.05f), Point(.48f, .036f), Point(.24f, .043f), Point(.13f, .104f));
    }
}
