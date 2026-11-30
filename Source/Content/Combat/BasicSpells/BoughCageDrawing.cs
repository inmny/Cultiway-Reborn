using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>四根短枝从两侧错时插平，在原脚点锁成可见远边和近边的矮框。</summary>
internal sealed class BoughCageDrawing : IDisposable
{
    /// <summary>两张小画布的大小、像素密度和原脚点。</summary>
    private const int Size = 64, Density = 20;

    /// <summary>锁区长短边各自的比例以及画布中点。</summary>
    private readonly Vector2 groundScale;
    private readonly Vector2 origin;

    /// <summary>湿树皮、树皮上面、裂隙，以及断口的新木颜色。</summary>
    private const string Edge = "#242b20", Wet = "#39412a", Bark = "#665233", Face = "#95663c",
        Grain = "#513d29", Cut = "#c6955b", Heart = "#edc88d";

    /// <summary>后梁先过，左右短榫随后，最后一根前梁从右往左卡入。</summary>
    private static readonly (Vector2 Heel, Vector2 Tip, float Lift, float Half, float Delay)[] Rails =
    [
        (new(-BoughCageCast.HalfWidth - .13f, BoughCageCast.HalfDepth), new(.70f, .37f), .29f, 2.25f, 0f),
        (new(-.69f, -.53f), new(-.60f, .45f), .19f, 1.85f, .14f),
        (new(.65f, .48f), new(.62f, -.49f), .23f, 1.95f, .22f),
        (new(BoughCageCast.HalfWidth + .13f, -BoughCageCast.HalfDepth - .04f), new(-.72f, -.39f), .40f, 2.65f, .34f)
    ];

    /// <summary>近梁压在脚前，其余木料和地面标记交给原版整身挡住。</summary>
    private readonly PixelWorldCanvas back, front;

    /// <summary>画布从施放受理开始固定在原锁点。</summary>
    /// <param name="parent">本次施放的画层根。</param>
    /// <param name="anchor">锁定时的实际世界脚点。</param>
    /// <param name="widthScale">东西边拉长比例，南北边按反比收窄。</param>
    internal BoughCageDrawing(Transform parent, Vector2 anchor, float widthScale)
        : this(parent, anchor, new Vector2(widthScale, 1f / widthScale))
    {
    }

    internal BoughCageDrawing(Transform parent, Vector2 anchor, Vector2 groundScale)
    {
        this.groundScale = groundScale;
        int width = Max(Size, CeilToInt(Size * groundScale.x));
        int height = Max(Size, CeilToInt(Size * groundScale.y));
        origin = new Vector2(width * .5f, height * .5f);
        back = new PixelWorldCanvas(parent, "木笼 · 地面与后梁", RenderSortingLayerNames.Objects_4, -62,
            width, height, Density);
        front = new PixelWorldCanvas(parent, "木笼 · 前梁", RenderSortingLayerNames.EffectsTop_5, 1,
            width, height, Density);
        Place(anchor);
    }

    internal void Place(Vector2 anchor)
    {
        back.Place(anchor, false);
        front.Place(anchor, false);
    }

    /// <summary>按固定锁区画标记、木梁的推进、咬合和落下。</summary>
    /// <param name="warning">地面标记的出现程度。</param>
    /// <param name="slide">木料插入的整体进度。</param>
    /// <param name="closedAge">合拢后经过的世界时间，负值表示尚未合拢。</param>
    /// <param name="opening">撤枝进度，负值表示尚未开始撤枝。</param>
    internal void Draw(float warning, float slide, float closedAge, float opening)
    {
        back.Clear();
        front.Clear();
        DrawCorners(warning * (1f - .72f * slide) * (1f - Max(0f, opening)));
        for (int index = 0; index < Rails.Length; index++)
        {
            var rail = Rails[index];
            float push = InverseLerp(rail.Delay, 1f, slide);
            if (push <= 0f) continue;

            float retract = SmoothStep(0f, 1f, InverseLerp((Rails.Length - 1 - index) * .07f, 1f, opening));
            float length = SmoothStep(.17f, 1f, push) * Lerp(1f, .17f, retract);
            float spring = closedAge < 0f ? 0f : .045f * (1f - Clamp01(closedAge / .09f));
            float lift = (rail.Lift * SmoothStep(.18f, 1f, push) + spring) * (1f - retract);
            Vector2 axis = (rail.Tip - rail.Heel).normalized;
            Vector2 heel = rail.Heel - axis * (.29f * (1f - push) + .16f * retract);
            Vector2 tip = Vector2.Lerp(rail.Heel, rail.Tip, length) - axis * (.16f * retract);
            float alpha = EaseIn(push) * (1f - InverseLerp(.62f, 1f, retract));
            bool isFront = index == Rails.Length - 1;
            DrawRail(isFront ? front : back, Point(heel, lift), Point(tip, lift + .025f),
                rail.Half * Lerp(.68f, 1f, push), alpha, isFront);
        }
        back.Publish();
        front.Publish();
    }

    /// <summary>从原锁区四角画短折角，木料就位后留下浅淡的脚下暗影。</summary>
    /// <param name="alpha">标记从出现到消退的可见程度。</param>
    private void DrawCorners(float alpha)
    {
        for (int horizontal = -1; horizontal <= 1; horizontal += 2)
        for (int vertical = -1; vertical <= 1; vertical += 2)
        {
            Vector2 corner = Point(new Vector2(horizontal * BoughCageCast.HalfWidth,
                vertical * BoughCageCast.HalfDepth));
            Vector2 across = corner + Vector2.left * (4f * horizontal);
            Vector2 along = corner + Vector2.down * (2.5f * vertical);
            back.Bar(across, corner, 1.05f, Edge, alpha * .90f);
            back.Bar(corner, along, .84f, Edge, alpha * .90f);
            back.Bar(across, corner, .48f, Cut, alpha * .83f);
        }
    }

    /// <summary>先铺湿暗外缘和压低的一面，再画不齐的树皮和带木芯的斜断口。</summary>
    /// <param name="layer">这根木料相对原版整身所在的画层。</param>
    /// <param name="heel">木料后端的画面坐标。</param>
    /// <param name="tip">插入端的画面坐标。</param>
    /// <param name="half">枝棱的像素半宽。</param>
    /// <param name="alpha">该段的可见程度。</param>
    /// <param name="near">是否为镜头前方那根亮梁。</param>
    private static void DrawRail(PixelWorldCanvas layer, Vector2 heel, Vector2 tip, float half, float alpha, bool near)
    {
        Vector2 axis = (tip - heel).normalized;
        Vector2 rim = new Vector2(axis.y, -axis.x) * half;
        if (rim.y > 0f) rim = -rim;
        Vector2 shoulder = Vector2.Lerp(heel, tip, .36f);
        Vector2 topHeel = heel + rim * .66f;
        Vector2 topShoulder = shoulder + rim;
        Vector2 topTip = tip + rim * .70f;
        Vector2 lowTip = tip - rim * .70f + axis * .55f;
        Vector2 lowShoulder = shoulder - rim * .76f + Vector2.down;
        Vector2 lowHeel = heel - rim * .61f;
        layer.Poly(Edge, alpha, topHeel - axis, topShoulder + rim * .28f, topTip + axis * .51f,
            lowTip + axis * .61f, lowShoulder + Vector2.down * .55f, lowHeel - axis);
        layer.Poly(near ? Face : Bark, alpha, topHeel, topShoulder, topTip, lowTip, lowShoulder, lowHeel);
        layer.Poly(Wet, alpha, heel, shoulder - rim * .10f, tip - rim * .16f, lowTip, lowShoulder, lowHeel);
        layer.Bar(Vector2.Lerp(heel, shoulder, .48f), Vector2.Lerp(shoulder, tip, .45f) + rim * .26f,
            .47f, near ? Cut : Face, alpha * .76f);
        layer.Bar(Vector2.Lerp(heel, shoulder, .28f) - rim * .40f, shoulder - rim * .54f,
            .48f, Grain, alpha);

        float bevel = Min(3.6f, (tip - heel).magnitude * .27f);
        Vector2 seam = Vector2.Lerp(topShoulder, topTip, .38f) - rim * .23f;
        Vector2 innerHeel = topTip - axis * bevel;
        Vector2 innerTip = lowTip - axis * (bevel * .53f) + rim * .12f;
        layer.Bar(seam, innerHeel - axis * .28f, .44f, Grain, alpha);
        layer.Poly(Cut, alpha, innerHeel, topTip, lowTip, innerTip);
        layer.Poly(near ? Heart : Cut, alpha, innerHeel + axis * .55f, topTip - rim * .32f,
            lowTip + rim * .61f, innerTip + rim * .47f);
    }

    /// <summary>原版相机的画面向上包含了地图纵向和离地高度。</summary>
    /// <param name="point">相对锁点的平面位置。</param>
    /// <param name="lift">木棱的离地高度。</param>
    private Vector2 Point(Vector2 point, float lift = 0f) =>
        origin + new Vector2(point.x * groundScale.x, -point.y * groundScale.y - lift) * Density;

    /// <summary>木料刚冒出时迅速变成实色。</summary>
    /// <param name="push">本根木料的推进比例。</param>
    private static float EaseIn(float push) => InverseLerp(0f, .24f, push);

    /// <summary>归还两个原版画层及对应画布。</summary>
    public void Dispose()
    {
        front.Dispose();
        back.Dispose();
    }
}
