using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>两片脚边暗霜、错开的身侧晶棱，以及从晶棱原位飞开的碎片。</summary>
internal sealed class IceLockDrawing : IDisposable
{
    /// <summary>像素密度、画面边界和脚点所在行。</summary>
    private const int Density = 16, Width = 104, Height = 64, FootRow = 36;

    /// <summary>贴地暗色、晶体暗面和本色、浅面和窄高光。</summary>
    private const string Edge = "#142b42", Frost = "#30546c", Deep = "#285778", Blue = "#4f95b8",
        Face = "#89ccdc", Rim = "#b7f1fa", White = "#effcff";

    /// <summary>碎片从近棱、远棱或脚边脱落，具有各自的去向、抬升和尺寸。</summary>
    private static readonly (float X, float Y, float Lift, float Drift, float Spread, float Hop, float Size)[] Chips =
    [
        (.58f, .11f, .56f, .66f, .11f, .21f, .15f),
        (.48f, .11f, .30f, .48f, .34f, .12f, .13f),
        (.39f, .12f, .10f, .33f, .45f, .10f, .11f),
        (-.66f, -.12f, .67f, -.57f, -.28f, .20f, .17f),
        (-.51f, -.13f, .35f, -.44f, -.34f, .15f, .12f),
        (-.37f, .08f, .03f, -.35f, .22f, .15f, .08f)
    ];

    /// <summary>脚下画层常贴地，两侧画层分别在人物后方及前方。</summary>
    private readonly PixelWorldCanvas ground, back, front;

    /// <summary>同一施放的碎片翻转方向保持稳定。</summary>
    private readonly int seed;

    /// <summary>建立三张透明的小画布。</summary>
    /// <param name="parent">共用施放的世界物件。</param>
    /// <param name="seed">本次施放编号。</param>
    internal IceLockDrawing(Transform parent, int seed)
    {
        this.seed = seed;
        ground = new PixelWorldCanvas(parent, "冰封 · 脚下", RenderSortingLayerNames.Objects_4, -108, Width, Height, Density);
        back = new PixelWorldCanvas(parent, "冰封 · 身后", RenderSortingLayerNames.Objects_4, -62, Width, Height, Density);
        front = new PixelWorldCanvas(parent, "冰封 · 身侧", RenderSortingLayerNames.EffectsTop_5, 1, Width, Height, Density);
    }

    /// <summary>先画暗霜和低角度折面，确认状态后分先后立起两棱，结束时从原位飞落。</summary>
    /// <param name="foot">目标实际脚点和离地高度。</param>
    /// <param name="bodyOffset">原版的步跳和抖动显示偏移。</param>
    /// <param name="bodyHeight">以原版人物身高决定画面大小。</param>
    /// <param name="side">较亮的近棱在人物哪一侧。</param>
    /// <param name="charge">结霜聚拢进度。</param>
    /// <param name="freezeAge">实效已经经过的秒数，负值表示没有冻结。</param>
    /// <param name="ending">收尾进度，负值表示仍未开始收尾。</param>
    internal void Draw(Vector3 foot, Vector2 bodyOffset, float bodyHeight, float side, float charge, float freezeAge,
        float ending)
    {
        bool frozen = freezeAge >= 0f;
        float remaining = 1f - Max(0f, ending);
        Vector2 groundCenter = (Vector2)foot + Vector2.up * ((FootRow - Height * .5f) / Density);
        Vector2 bodyCenter = groundCenter + (bodyOffset + Vector2.up * foot.z) * remaining;
        ground.Place(groundCenter, false);
        back.Place(bodyCenter, false);
        front.Place(bodyCenter, false);
        ground.Clear();
        back.Clear();
        front.Clear();

        float scale = bodyHeight * Density;
        DrawGround(scale, side, charge, frozen, remaining);
        if (frozen)
        {
            float nearRise = CrystalRise(freezeAge, 0f);
            float farRise = CrystalRise(freezeAge, .035f);
            if (ending >= 0f)
            {
                DrawChips(scale, side, nearRise, farRise, ending);
            }
            else
            {
                float flash = 1f - InverseLerp(.025f, .14f, freezeAge);
                DrawCrystal(back, Point(-.49f, -.12f, scale, side), Point(-.67f, -.12f - .67f * farRise, scale, side),
                    Max(1.45f, scale * .12f), .8f, flash * .36f);
                DrawCrystal(front, Point(.42f, .11f, scale, side), Point(.59f, .11f - .56f * nearRise, scale, side),
                    Max(1.45f, scale * .13f), 1f, flash);
            }
        }

        ground.Publish();
        back.Publish();
        front.Publish();
    }

    /// <summary>两块不闭合的暗霜沿脚边收紧，留出人物脚下的空隙。</summary>
    /// <param name="scale">人物身高换算成的像素数。</param>
    /// <param name="side">近棱所在侧。</param>
    /// <param name="charge">暗霜聚拢的进度。</param>
    /// <param name="frozen">是否确认冰封。</param>
    /// <param name="remaining">尚未散去的程度。</param>
    private void DrawGround(float scale, float side, float charge, bool frozen, float remaining)
    {
        float spread = Lerp(1.25f, 1f, charge);
        float opacity = Lerp(.63f, .96f, charge) * remaining;
        Vector2 At(float x, float y) => Point(x * spread, y, scale, side);
        Vector2 nearRoot = At(.27f, .16f), nearTip = At(.77f, -.005f), nearRidge = At(.45f, .075f);
        ground.Poly(Edge, opacity, At(.13f, .11f), At(.43f, -.07f), nearTip, At(.64f, .15f), nearRoot);
        ground.Poly(frozen ? Deep : Frost, opacity, At(.24f, .08f), At(.43f, -.05f), nearTip, nearRidge);
        ground.Poly(Frost, opacity * .85f, nearRidge, nearTip, At(.58f, .12f), nearRoot);

        Vector2 farTail = At(-.77f, .025f), farRidge = At(-.47f, -.10f), farTip = At(-.30f, -.17f);
        ground.Poly(Edge, opacity, farTail, At(-.60f, -.12f), farTip, At(-.22f, -.06f), At(-.54f, .095f));
        ground.Poly(frozen ? Deep : Frost, opacity, farTail, farRidge, farTip, At(-.33f, -.06f));
    }

    /// <summary>用大小不同的折面撑起晶体，白色集中在朝光的窄棱。</summary>
    /// <param name="layer">晶体所在的画层。</param>
    /// <param name="root">脚边的晶体根部。</param>
    /// <param name="tip">当前高度的尖角。</param>
    /// <param name="width">宽处的半宽，单位为像素。</param>
    /// <param name="opacity">晶棱的可见程度。</param>
    /// <param name="flash">成功后局部短亮的强度。</param>
    private static void DrawCrystal(PixelWorldCanvas layer, Vector2 root, Vector2 tip, float width, float opacity, float flash)
    {
        Vector2 left = Vector2.Lerp(root, tip, .30f) + Vector2.left * width;
        Vector2 right = Vector2.Lerp(root, tip, .41f) + Vector2.right * (width * .82f);
        Vector2 ridge = Vector2.Lerp(root, tip, .46f) + Vector2.left * (width * .13f);
        Vector2 heel = root + Vector2.right * (width * .42f);
        layer.Poly(Edge, opacity, root + Vector2.down, left + Vector2.left * .45f, tip + Vector2.up, right, heel);
        layer.Poly(Deep, opacity, ridge, tip, right, heel);
        layer.Poly(Blue, opacity, root, left, tip, ridge, heel);
        layer.Poly(Face, opacity, left, Vector2.Lerp(left, tip, .27f), tip, ridge);
        layer.Bar(tip, Vector2.Lerp(tip, ridge, .77f), .55f, Rim, opacity);
        layer.Bar(tip, Vector2.Lerp(tip, ridge, .50f + flash * .38f), .59f, White, opacity * flash);
    }

    /// <summary>大棱消失后，长短各异的碎片先翻出亮面，再各自落地变暗。</summary>
    /// <param name="scale">人物身高换算成的像素数。</param>
    /// <param name="side">近棱所在侧。</param>
    /// <param name="nearRise">最后一次有效近棱的高度比例。</param>
    /// <param name="farRise">最后一次有效远棱的高度比例。</param>
    /// <param name="progress">碎裂后的时间比例。</param>
    private void DrawChips(float scale, float side, float nearRise, float farRise, float progress)
    {
        float travel = PixelMotion.EaseOut(progress);
        for (int index = 0; index < Chips.Length; index++)
        {
            var chip = Chips[index];
            float life = Lerp(.67f, 1f, PixelMotion.Noise(seed, index));
            float opacity = 1f - InverseLerp(life * .45f, life, progress);
            if (opacity <= 0f) continue;

            float height = chip.Lift * (chip.X > 0f ? nearRise : farRise);
            float lift = height * (1f - progress) + chip.Hop * 4f * progress * (1f - progress);
            float x = chip.X + chip.Drift * travel, y = chip.Y + chip.Spread * travel;
            Vector2 center = Point(x, y - lift, scale, side);
            float turn = side * ((index % 2 == 0 ? 1f : -1f) * progress * 5.4f - .37f);
            Vector2 along = new(Sin(turn), -Cos(turn));
            Vector2 across = new(-along.y, along.x);
            float size = Max(1.15f, chip.Size * scale) * Lerp(1f, .59f, progress);
            Vector2 tip = center + along * size;
            Vector2 corner = center + across * (size * .55f);
            Vector2 basePoint = center - along * (size * .73f);
            var layer = chip.Y < 0f ? back : front;

            ground.Bar(Point(x - .035f, y, scale, side), Point(x + .035f, y + .013f, scale, side),
                .46f, Edge, opacity * (.48f - progress * .2f));
            layer.Poly(Deep, opacity, tip, corner, basePoint, center - across * (size * .38f));
            layer.Poly(progress < .42f && index % 2 == 0 ? Face : Blue, opacity, tip, center, basePoint, corner);
        }
    }

    /// <summary>两侧的棱分别从脚边升起，尖端稍后才到最高处。</summary>
    /// <param name="age">冻结已生效的秒数。</param>
    /// <param name="delay">这根棱延后起高的秒数。</param>
    private static float CrystalRise(float age, float delay) =>
        SmoothStep(.38f, 1f, InverseLerp(delay, delay + .075f, age));

    /// <summary>把俯视脚点附近的比例转成画布像素。</summary>
    /// <param name="x">横向位置。</param>
    /// <param name="y">画布向下的深度，抬高的部位往上偏。</param>
    /// <param name="scale">人物身高换算成的像素数。</param>
    /// <param name="side">近棱所在侧。</param>
    private static Vector2 Point(float x, float y, float scale, float side) =>
        new(Width * .5f + side * x * scale, FootRow + y * scale);

    /// <summary>归还本次独有的三张画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        back.Dispose();
        front.Dispose();
    }
}
