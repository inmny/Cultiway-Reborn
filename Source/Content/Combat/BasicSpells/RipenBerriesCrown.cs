using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>催实巨相从实际果株脚下铺根，在树冠中画出确认结果后的果串虚影。</summary>
internal sealed class RipenBerriesCrown : IDisposable
{
    /// <summary>画布像素密度和树根的中心。</summary>
    private const int Density = 8, Size = 320;
    private static readonly Vector2 Centre = Vector2.one * (Size * .5f);
    /// <summary>画布的纵坐标向下，所以升起用负纵向。</summary>
    private static readonly Vector2 Rise = Vector2.down;

    /// <summary>根脉相对于施术方向的末端。</summary>
    private static readonly Vector2[] Roots =
    [
        new(-10.5f, .3f), new(-7.5f, 4.7f), new(-1.8f, -5.5f), new(3.6f, 5.2f), new(8.9f, -3.8f), new(10.4f, .6f),
    ];

    /// <summary>离地枝冠的外梢位置，以根部为原点。高度由下支至顶支错开。</summary>
    private static readonly Vector2[] Boughs =
    [
        new(-10.5f, 4.1f), new(10.8f, 4.7f), new(-7.8f, 7.1f), new(7.4f, 8.3f), new(-1.8f, 10.2f),
    ];

    /// <summary>贴地根与离地卷枝分别绘制。真实朝向只用于铺根。</summary>
    private readonly PixelWorldCanvas floor, canopy;
    private readonly Vector2 forward, across;
    private readonly SpellAppearance appearance;
    /// <summary>先铺完整片叶荫，再从同一组枝梢画果，免得后画的叶片遮住前支果色。</summary>
    private readonly Vector2[] fruitTips = new Vector2[Boughs.Length], fruitElbows = new Vector2[Boughs.Length];
    private readonly float[] fruitSizes = new float[Boughs.Length];

    /// <summary>成功结果后留给展冠、亮果和收枝的时长。</summary>
    internal float SettleTime => Max(.94f, appearance.Seconds + .67f);

    /// <summary>以已锁定果株的脚点居中，并分别设置根影和枝冠画层。</summary>
    /// <param name="root">施放画层的根节点。</param>
    /// <param name="foot">实际果株脚点。</param>
    /// <param name="direction">由施术者朝向果株的地面方向。</param>
    /// <param name="appearance">枝冠尺寸和成长时间。</param>
    internal RipenBerriesCrown(Transform root, Vector2 foot, Vector2 direction, SpellAppearance appearance)
    {
        this.appearance = appearance;
        forward = GroundPixels(direction);
        across = GroundPixels(new Vector2(-direction.y, direction.x));
        floor = new PixelWorldCanvas(root, "催实 · 果冠根势", RenderSortingLayerNames.Objects_4, -94,
            Size, Size, Density);
        canopy = new PixelWorldCanvas(root, "催实 · 果冠卷枝", RenderSortingLayerNames.EffectsTop_5, 0,
            Size, Size, Density);
        floor.Place(foot, false);
        canopy.Place(foot, false);
    }

    /// <summary>把世界平面方向换为纵向朝下的画布方向。</summary>
    /// <param name="point">原版世界方向或相对位置。</param>
    private static Vector2 GroundPixels(Vector2 point) => new(point.x, -point.y);

    /// <summary>根先向外铺、枝脉逐层攀升，实有果时才添亮果串，再由外枝向根回收。</summary>
    /// <param name="elapsed">从分位起势经过的世界秒数。</param>
    /// <param name="resolvedAt">实际接触结算时点，尚未结算时为负。</param>
    /// <param name="ripened">本次是否实际催出新果。</param>
    /// <param name="bearing">果子是否仍在原株上。</param>
    internal void Draw(float elapsed, float resolvedAt, bool ripened, bool bearing)
    {
        float after = resolvedAt < 0f ? 0f : elapsed - resolvedAt;
        float flight = resolvedAt < 0f ? elapsed : resolvedAt;
        float rootGrowth = SmoothStep(0f, .56f, flight / RipenBerriesDrawing.ContactTime);
        float crownGrowth = SmoothStep(0f, .31f, flight / RipenBerriesDrawing.ContactTime);
        float fade = 1f;
        if (ripened)
        {
            rootGrowth += SmoothStep(0f, .44f, after / .27f);
            crownGrowth += SmoothStep(0f, .69f, after / .38f);
            fade = 1f - SmoothStep(0f, 1f, InverseLerp(SettleTime - .39f, SettleTime, after));
        }
        else if (resolvedAt >= 0f)
            fade = 1f - SmoothStep(0f, 1f, after / RipenBerriesDrawing.FoldTime);

        float growthTime = Max(.12f, appearance.Seconds);
        float extent = Clamp(appearance.At(ripened ? elapsed : flight, growthTime) / 5.8f, .24f, 1.28f);
        floor.Clear();
        canopy.Clear();
        DrawRoots(rootGrowth * extent * Lerp(.68f, 1f, fade), fade);
        DrawCanopy(crownGrowth * extent, fade, bearing ? after : -1f);
        floor.Publish();
        canopy.Publish();
    }

    /// <summary>从株根铺开有深浅边缘的根脉，并在真实拐点分出根须。</summary>
    /// <param name="reach">此刻根脉伸展比例。</param>
    /// <param name="alpha">本次收势后的可见度。</param>
    private void DrawRoots(float reach, float alpha)
    {
        for (int i = 0; i < Roots.Length; i++)
        {
            Vector2 signed = Roots[i];
            Vector2 tip = (forward * signed.x + across * signed.y) * (Density * reach);
            if (tip.sqrMagnitude < 1f) continue;
            Vector2 bend = tip * .39f + across * ((i % 2 == 0 ? 1f : -1f) * reach * 5f);
            floor.Bar(Centre, Centre + bend, 9f * reach + 1f, "#493c2d", alpha * .88f);
            floor.Bar(Centre + bend, Centre + tip, 5.2f * reach + 1f, "#52482f", alpha * .85f);
            floor.Bar(Centre, Centre + bend, 1.8f + 2f * reach, "#e2b86e", alpha * .84f);
            floor.Bar(Centre + bend, Centre + tip, 1.2f + reach, "#ccab67", alpha * .84f);
            Vector2 fiber = Vector2.Lerp(bend, tip, .7f) + across * (i % 2 == 0 ? 11f : -11f) * reach;
            floor.Bar(Centre + bend, Centre + fiber, 1f + reach, "#78764a", alpha * .88f);
        }
    }

    /// <summary>从根往上画一条厚枝、五支错位卷梢和叶片，已结果的卷梢在叶底依次亮果。</summary>
    /// <param name="rise">此刻枝冠伸展比例。</param>
    /// <param name="fade">收枝后的可见度和剩余形状比例。</param>
    /// <param name="bearingAge">实际结果经过的时间，没有果时为负。</param>
    private void DrawCanopy(float rise, float fade, float bearingAge)
    {
        float height = rise * Lerp(.32f, 1f, fade);
        if (height < .025f) return;
        Vector2 knee = Centre + GroundPixels(new Vector2(.7f, 3.2f)) * (Density * height);
        Vector2 stem = Centre + GroundPixels(new Vector2(-.8f, 8.65f)) * (Density * height);
        canopy.Poly("#493b32", fade, Centre + Vector2.left * (14f * height), knee + Vector2.left * (9f * height),
            stem, knee + Vector2.right * (13f * height), Centre + Vector2.right * (16f * height));
        canopy.Poly("#976339", fade, Centre + Vector2.left * (6f * height), knee + Vector2.left * (4f * height),
            stem, knee + Vector2.right * (6f * height), Centre + Vector2.right * (9f * height));
        canopy.Bar(Centre + Vector2.left * (4f * height), knee, 4.7f * height + 1f, "#dca35a", fade);

        for (int i = 0; i < Boughs.Length; i++)
        {
            fruitSizes[i] = 0f;
            float open = SmoothStep(0f, 1f, InverseLerp(.06f + .12f * i, .48f + .10f * i, rise));
            if (open <= 0f) continue;
            Vector2 join = Vector2.Lerp(knee, stem, .08f + .16f * i);
            Vector2 end = Centre + GroundPixels(Boughs[i]) * (Density * height);
            Vector2 tip = Vector2.Lerp(join, end, Lerp(.52f, 1f, fade) * open);
            Vector2 elbow = Vector2.Lerp(join, tip, .45f) - Rise * (6f * height * open);
            float size = open * height;
            DrawTwig(join, elbow, tip, size, fade);
            DrawLeaf(elbow, tip, size, fade);

            fruitTips[i] = tip;
            fruitElbows[i] = elbow;
            fruitSizes[i] = size * InverseLerp(.06f + .075f * i, .17f + .075f * i, bearingAge);
        }
        for (int i = 0; i < Boughs.Length; i++)
            if (fruitSizes[i] > 0f) DrawFruit(fruitTips[i], fruitElbows[i], fruitSizes[i], fade);
    }

    /// <summary>弯枝以厚的木块撑住叶荫，浅色上棱跟随实际折线。</summary>
    /// <param name="join">离开主干的位置。</param>
    /// <param name="elbow">枝梢折点。</param>
    /// <param name="tip">展开后的叶尖。</param>
    /// <param name="size">此刻枝梢尺度。</param>
    /// <param name="alpha">此刻可见度。</param>
    private void DrawTwig(Vector2 join, Vector2 elbow, Vector2 tip, float size, float alpha)
    {
        canopy.Poly("#493730", alpha, join + Rise * (7f * size), elbow + Rise * (7f * size),
            tip, elbow - Rise * (4f * size), join - Rise * (4f * size));
        canopy.Bar(join, elbow, 7f * size + 1f, "#a66c3d", alpha);
        canopy.Bar(elbow, tip, 4f * size + 1f, "#d2a35b", alpha);
    }

    /// <summary>用连接的宽叶荫横贯枝梢，亮面和暗叶下缘形成相叠的叶瓣。</summary>
    /// <param name="elbow">枝梢折点。</param>
    /// <param name="tip">展开后的叶尖。</param>
    /// <param name="size">叶片当下宽度比例。</param>
    /// <param name="alpha">叶片的可见度。</param>
    private void DrawLeaf(Vector2 elbow, Vector2 tip, float size, float alpha)
    {
        Vector2 side = Vector2.right * Sign(tip.x - elbow.x) * size;
        Vector2 up = Rise * size;
        Vector2 inner = Vector2.Lerp(elbow, tip, .14f) - side * 11f;
        Vector2 ridge = Vector2.Lerp(elbow, tip, .55f);
        Vector2 crown = ridge + up * 28f;
        Vector2 end = tip + side * 13f + up * 3f;
        canopy.Poly("#274c44", alpha, inner, inner + up * 16f, crown - side * 10f, crown + side * 12f,
            end + up * 10f, end, end - side * 14f - up * 10f, ridge - up * 12f, inner + side * 10f - up * 6f);
        canopy.Poly("#5a884e", alpha, inner + up * 7f, inner + up * 17f, crown - side * 10f, crown + side * 12f,
            end + up * 10f, end, ridge - up * 4f);
        canopy.Poly("#a2af58", alpha, inner + up * 11f, crown - side * 10f, crown + side * 12f,
            end + up * 10f, ridge + up * 7f);
        canopy.Bar(inner + up * 7f, end + up * 3f, 1.5f + size * 2f, "#d6c97a", alpha * .78f);
        canopy.Bar(ridge, crown - side * 10f, 1.4f + size * 1.5f, "#d6c97a", alpha * .65f);
    }

    /// <summary>从叶底垂下一串三颗棱角不齐的果影，果影跟枝梢一起回收。</summary>
    /// <param name="tip">枝梢。</param>
    /// <param name="elbow">枝梢折点。</param>
    /// <param name="size">当下果实大小比例。</param>
    /// <param name="alpha">亮果可见度。</param>
    private void DrawFruit(Vector2 tip, Vector2 elbow, float size, float alpha)
    {
        for (int i = 0; i < 5; i++)
        {
            Vector2 stem = Vector2.Lerp(elbow, tip, .08f + .23f * i);
            Vector2 point = stem + new Vector2((i - 2) * 2f, i % 2 == 0 ? 14f : 20f) * size;
            Vector2 fruit = Vector2.one * (size * (i % 2 == 0 ? 1.3f : 1.08f));
            canopy.Bar(stem, point, 1f + 1.4f * size, "#c7b46a", alpha);
            canopy.Disc(point, 7.2f * fruit.x, 6.4f * fruit.y, "#643143", alpha);
            canopy.Disc(point + Rise * (1.5f * size), 5.8f * fruit.x, 4.6f * fruit.y, "#e77283", alpha);
            canopy.Bar(point + new Vector2(-2.2f, -3.1f) * size,
                point + new Vector2(1.9f, -3.4f) * size, 1f + 2.1f * size, "#ffce94", alpha);
        }
    }

    /// <summary>交还两张临时画布。</summary>
    public void Dispose()
    {
        canopy.Dispose();
        floor.Dispose();
    }
}
