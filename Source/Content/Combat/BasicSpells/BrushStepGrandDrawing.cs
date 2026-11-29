using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class BrushStepCast
{
    /// <summary>以固定世界像素画出宽风和翻卷截面。</summary>
    private const int GrandDensity = 12, GrandSide = 640;

    /// <summary>远景的风梁以实色亮面衬出暗侧，最高处才留一道冷白翻边。</summary>
    private const string RidgeShade = "#355D66", RidgeFace = "#A0D1CB", RidgeLip = "#EBF8DA";

    /// <summary>五路低风共用暗风底和浅色实边，各路按本次进度连成一面。</summary>
    private const string BackShade = "#244A54", BackFace = "#76B8AD", BackLip = "#D5EAD0";

    /// <summary>暗风压在地上，翻出的风棱从人物背后升起。</summary>
    private PixelWorldCanvas grandGround, grandRidge;

    /// <summary>开出两张跟随本次扫履回收的画布。</summary>
    private void CreateGrandDrawing()
    {
        grandGround = Own(new PixelWorldCanvas(Root, "扫履巨相·掠地", RenderSortingLayerNames.Objects_4,
            -99, GrandSide, GrandSide, GrandDensity));
        grandRidge = Own(new PixelWorldCanvas(Root, "扫履巨相·风梁", RenderSortingLayerNames.Objects_4,
            -63, GrandSide, GrandSide, GrandDensity));
    }

    /// <summary>把宽风的根留在来路上，让有空隙的风棱错时掀高，并在实际触足后压回脚边。</summary>
    /// <param name="elapsed">本阵位已经过的世界秒数。</param>
    /// <param name="retreat">结算后已经收回的比例。</param>
    private void DrawGrand(float elapsed, float retreat)
    {
        Vector2 front = new(edge.x, edge.y);
        Vector2 side = new(-direction.y, direction.x);
        Vector2 anchor = (origin + front) * .5f;
        Vector2 canvasCentre = new Vector2(Round(anchor.x * GrandDensity), Round(anchor.y * GrandDensity)) / GrandDensity;
        grandGround.Place(canvasCentre, false);
        grandRidge.Place(canvasCentre, false);
        grandGround.Clear();
        grandRidge.Clear();

        float moment = Min(elapsed, settledAt < 0f ? ContactTime : settledAt);
        float growth = appearance.At(moment, appearance.Seconds);
        float opened = SmoothStep(0f, 1f, progress);
        float faded = 1f - SmoothStep(0f, 1f, retreat);
        float strength = Sqrt(opened) * faded * InverseLerp(1f, 2.2f, growth);
        float width = Min(9.2f, 1.17f * growth) * (.17f + .83f * opened) * Lerp(1f, .23f, retreat);
        float travelled = Vector2.Distance(origin, front);
        float wake = Min(8f, 1.08f * growth) * opened * (1f - SmoothStep(0f, 1f, retreat));
        float length = travelled * Lerp(1f, .35f, retreat) + wake;
        float peak = Min(13f, 1.7f * growth);
        Vector2 At(float along, float across, float height = 0f)
        {
            Vector2 position = front + direction * along + side * across + Vector2.up * height - canvasCentre;
            return Vector2.one * (GrandSide * .5f) + new Vector2(position.x, -position.y) * GrandDensity;
        }

        // 各阵位的低风背跟着各自脚线展开。成功后风梢才从触点散向前方。
        float back = Min(12f, growth * 1.55f) * opened * Lerp(1f, .28f, retreat);
        float frontCurl = removed ? Min(9f, growth * 1.15f) * SmoothStep(0f, 1f,
            InverseLerp(0f, .23f, retreat)) * (1f - SmoothStep(0f, 1f, retreat)) : 0f;
        float band = Min(4.8f, growth * .69f) * opened * Lerp(1f, .36f, retreat);
        float backInk = Sqrt(opened) * (1f - SmoothStep(.24f, .92f, retreat));
        grandGround.Poly(BackShade, backInk, At(-back, -band * .29f),
            At(-back * .68f, -band * .94f), At(-back * .26f, -band), At(frontCurl * .72f, -band * .58f),
            At(frontCurl, -band * .14f), At(frontCurl * .58f, band * .43f),
            At(-back * .37f, band * .91f), At(-back * .8f, band * .57f));
        grandGround.Poly(BackFace, backInk, At(-back * .93f, -band * .28f),
            At(-back * .61f, -band * .71f), At(-back * .19f, -band * .57f), At(frontCurl, -band * .14f),
            At(frontCurl * .35f, band * .25f), At(-back * .42f, band * .68f), At(-back * .77f, band * .36f));
        for (int index = 0; index < 4; index++)
        {
            float across = ((index + .5f) / 4f * 2f - 1f) * band;
            float offset = PixelMotion.Noise((int)Id, 114 + index);
            float tail = -back * (.61f + .31f * offset);
            float tip = frontCurl * (.51f + .37f * offset);
            grandGround.Poly(index % 2 == 0 ? BackLip : BackShade, backInk * .85f,
                At(tail, across), At(Lerp(tail, tip, .42f), across - band * .10f),
                At(tip, across * .51f), At(Lerp(tail, tip, .69f), across + band * .09f));
        }

        // 两片薄风在前缘留出缺口，翻棱仍在实际触点处收回。
        grandGround.Poly(Sole, strength * .83f, At(-length, 0), At(-length * .58f, -width * .64f),
            At(-length * .29f, -width), At(-.05f, -width * .48f), At(0, 0),
            At(-.13f, width * .49f), At(-length * .36f, width * .89f), At(-length * .71f, width * .38f));

        // 近地两片风叶从施术者脚下向外翻，亮边朝实际接触点折回。
        float gathering = SmoothStep(0f, 1f, InverseLerp(0f, ReleaseTime, moment)) * (1f - opened) * faded;
        float intake = Lerp(.45f, 4f, gathering);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            float wing = sign * width;
            grandGround.Poly(Body, strength * .88f, At(-length, 0), At(-length * .56f, wing * .62f),
                At(-length * .29f, wing * .95f), At(-length * .12f, wing * .46f), At(0, 0),
                At(-length * .43f, wing * .24f));
            float seed = gathering * .88f;
            grandGround.Poly(Sole, seed, At(-travelled, 0), At(-travelled - intake * .54f, sign * .72f),
                At(-travelled - intake, sign * 1.5f), At(-travelled - intake * .34f, sign * 1.03f));
            grandGround.Poly(RidgeFace, seed, At(-travelled, 0), At(-travelled - intake * .49f, sign * .72f),
                At(-travelled - intake * .83f, sign * 1.34f), At(-travelled - intake * .38f, sign * .96f));
        }

        for (int index = 0; index < 7; index++)
        {
            float lane = (index - 3f) / 3f;
            float bend = PixelMotion.Noise((int)Id, 79 + index);
            float rise = SmoothStep(0f, 1f, InverseLerp(.08f + .16f * Abs(lane), .78f, progress));
            float drop = SmoothStep(0f, 1f, InverseLerp(.02f + .16f * Abs(lane), .84f, retreat));
            float height = peak * rise * (1f - .91f * drop) * (.54f + .25f * bend + .21f * (1f - Abs(lane)));
            float across = lane * width * .87f;
            float tipAcross = across * Lerp(.67f, 1.08f, drop);
            float root = -length * (.45f + .13f * bend + .18f * Abs(lane));
            float lip = -length * (.16f + .12f * Abs(lane));
            Vector2 basePoint = At(lip, tipAcross);
            Vector2 tail = At(root, across);
            Vector2 shoulder = At(root * .84f, across, height * .48f);
            Vector2 crest = At(lip - .22f - wake * .32f, tipAcross * .89f, height);
            Vector2 hook = At(Min(0f, lip + .21f), tipAcross * .8f, height * .63f);
            float ink = Min(1f, strength * rise * Lerp(1.12f, 1.48f, bend));
            grandGround.Bar(tail, basePoint, 2f + 2f * growth / (1f + growth), Sheet, ink * .43f);
            grandRidge.Poly(RidgeShade, ink, tail, shoulder, crest, hook, basePoint);
            grandRidge.Poly(RidgeFace, ink, shoulder, crest, hook,
                Vector2.Lerp(basePoint, crest, .46f), Vector2.Lerp(tail, shoulder, .56f));
            grandRidge.Poly(RidgeLip, ink, Vector2.Lerp(shoulder, crest, .58f), crest, hook,
                Vector2.Lerp(basePoint, crest, .62f));
        }

        // 只有实际解缓才在原脚点向两边翻开一双近地风舌。
        if (removed)
        {
            float spread = PixelMotion.EaseOut(retreat) * width;
            float fold = .14f + .58f * Sin(PI * retreat);
            for (int sign = -1; sign <= 1; sign += 2)
                grandRidge.Poly(Turn, faded * .82f, At(-.22f, 0), At(.04f, sign * spread, fold),
                    At(-.31f, sign * (spread + .28f), fold * .56f), At(-.52f, sign * spread * .45f));
        }
        grandGround.Publish();
        grandRidge.Publish();
    }
}
