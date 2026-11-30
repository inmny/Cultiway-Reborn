using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Content.Combat.BasicSpells.LoosenWindCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用实色风带表现低飞、脚边受压和两侧错开散去。</summary>
internal sealed partial class LoosenWindDrawing : IDisposable
{
    /// <summary>每格的像素数与单层宽高。</summary>
    private const int Density = 12, Size = 48;

    /// <summary>从暗青边到青白折面的四档颜色。</summary>
    private const string Edge = "#365F62", Shade = "#61928A", Face = "#A3D8C8", Rim = "#E5F5E5";

    /// <summary>主体在人物背后，扫过近脚边的小部分单独放在前层。</summary>
    private readonly PixelWorldCanvas back, front;
    private readonly SpellAppearance appearance;

    /// <summary>画布对齐地图像素，侧向跟随本次气流的来向。</summary>
    private Vector2 centre, lateral, incoming;
    private Vector3 head;
    private float footScale, time, travelProgress, after;
    private bool released, cleared;

    /// <summary>建立随本次施放统一回收的两张画布。</summary>
    internal LoosenWindDrawing(Transform root, SpellAppearance appearance)
    {
        this.appearance = appearance;
        back = new PixelWorldCanvas(root, "疏风 · 低风", RenderSortingLayerNames.Objects_4, -62,
            Size, Size, Density);
        front = new PixelWorldCanvas(root, "疏风 · 近脚", RenderSortingLayerNames.EffectsTop_5, 1,
            Size, Size, Density);
        if (appearance.Target > 1f) grand = CreateGrandDrawing(root);
    }

    /// <summary>飞行按真实轨迹绘制，收势的形状由结算结果决定。</summary>
    internal void Draw(Vector3 point, Vector2 direction, float scale, float clock, bool launched, float progress,
        float recovery, bool succeeded)
    {
        head = point;
        incoming = direction;
        footScale = scale;
        time = clock;
        travelProgress = progress;
        after = recovery;
        released = launched;
        cleared = succeeded;
        Vector2 projected = Project(head);
        centre = new Vector2(Round(projected.x * Density), Round(projected.y * Density)) / Density;
        lateral = new Vector2(-incoming.y, incoming.x);
        back.Place(centre, false);
        front.Place(centre, false);
        back.Clear();
        front.Clear();
        if (after < 0f)
        {
            if (!released) DrawGather();
            else DrawDrift();
        }
        else if (cleared)
        {
            DrawLoadedFold(after);
            DrawLooseEnd(after, -1f, .09f);
            DrawLooseEnd(after, 1f, .14f);
        }
        else DrawEmpty();

        back.Publish();
        front.Publish();
        if (grand != null) DrawGrand();
    }

    /// <summary>暗青的小折面从施术者脚边抬起，亮处朝送风方向偏。</summary>
    private void DrawGather()
    {
        float gather = SmoothStep(0f, 1f, time / GatherTime);
        Vector2 root = At(head, -.23f * gather, -.03f);
        Vector2 bend = At(head, -.10f, -.14f * gather, .11f * gather);
        Vector2 tip = At(head, .13f * gather, -.02f, .15f * gather);
        Vector2 hem = At(head, -.02f, .12f * gather);
        back.Poly(Edge, .90f * gather, root, bend, tip, hem);
        back.Poly(Face, .86f * gather, bend, tip, Vector2.Lerp(hem, root, .52f));
    }

    /// <summary>松开的短风带前缘先落低，尾折稍后翻转并漏出地面。</summary>
    private void DrawDrift()
    {
        float progress = travelProgress;
        float opening = SmoothStep(0f, 1f, progress);
        float length = Lerp(.35f, .81f, opening);
        float breadth = Lerp(.16f, .25f, Sin(progress * PI));
        float curl = Lerp(.24f, .07f, opening);
        float sway = Sin(progress * 5.8f) * .085f;
        Vector2 heel = At(head, -length, .08f + sway, curl * .48f);
        Vector2 backFold = At(head, -length * .73f, -breadth * .77f + sway, curl);
        Vector2 crest = At(head, -length * .28f, -breadth, curl * .80f);
        Vector2 tip = At(head, .07f * (1f - progress), -.05f, curl * .24f);
        Vector2 notch = At(head, -length * .29f, .06f, curl * .15f);
        Vector2 hem = At(head, -length * .45f, breadth, .02f);
        back.Poly(Edge, .96f, heel, backFold, crest, tip, notch, hem);
        back.Poly(Shade, .99f, heel, backFold, crest, tip, notch, Vector2.Lerp(hem, notch, .39f));
        back.Poly(Face, .98f, Vector2.Lerp(heel, backFold, .53f), backFold, crest,
            Vector2.Lerp(crest, tip, .73f), Vector2.Lerp(hem, notch, .66f));
        back.Poly(Rim, .93f, Vector2.Lerp(backFold, crest, .38f), crest,
            Vector2.Lerp(crest, tip, .52f), Vector2.Lerp(crest, notch, .48f));
        float tail = Sin(progress * PI);
        back.Poly(Shade, .70f * tail, At(head, -length - .24f, .08f),
            At(head, -length - .13f, -.04f, .10f), At(head, -length - .06f, -.02f, .045f),
            At(head, -length - .14f, .15f));
    }

    /// <summary>脚边先挑起一折青白风带，随后像受重一样向低处收紧。</summary>
    /// <param name="age">完成解缓后经过的世界秒数。</param>
    private void DrawLoadedFold(float age)
    {
        float press = SmoothStep(0f, 1f, InverseLerp(.025f, .13f, age));
        float opacity = 1f - InverseLerp(.10f, .19f, age);
        if (opacity <= 0f) return;

        float reach = Lerp(1f, .66f, press) * footScale;
        float lift = Lerp(.36f, .075f, press) * footScale;
        Vector2 heel = At(head, -.53f * reach, .06f * reach);
        Vector2 shoulder = At(head, -.35f * reach, -.31f * reach, lift * .54f);
        Vector2 crest = At(head, -.04f * reach, -.37f * reach, lift);
        Vector2 toe = At(head, .30f * reach, -.17f * reach, lift * .27f);
        Vector2 tuck = At(head, .02f * reach, .06f * reach);
        Vector2 hem = At(head, -.13f * reach, .31f * reach, lift * .18f);
        back.Poly(Edge, opacity, heel, shoulder, crest, toe, tuck, hem);
        back.Poly(Shade, opacity, heel, shoulder, crest, toe, tuck, Vector2.Lerp(hem, tuck, .32f));
        back.Poly(Face, opacity, Vector2.Lerp(heel, shoulder, .43f), crest,
            Vector2.Lerp(crest, toe, .76f), Vector2.Lerp(tuck, hem, .37f));
        back.Poly(Rim, opacity * (1f - press * .74f), Vector2.Lerp(shoulder, crest, .43f), crest,
            Vector2.Lerp(crest, toe, .65f), Vector2.Lerp(crest, tuck, .46f));

        Vector2 near = At(head, -.03f * reach, 0f);
        Vector2 lip = At(head, -.25f * reach, .25f * reach, lift * .25f);
        if ((incoming * -.25f + lateral * .25f).y < -.04f)
            front.Poly(Shade, opacity, near, lip, hem, tuck);
    }

    /// <summary>从压紧的折口错时撕开两翼，先丢高光，再变薄回暗。</summary>
    /// <param name="age">完成解缓后经过的世界秒数。</param>
    /// <param name="side">沿来向分开的侧边，取负一或正一。</param>
    /// <param name="delay">这一侧开始松开的时点。</param>
    private void DrawLooseEnd(float age, float side, float delay)
    {
        float life = (age - delay) / (LoosenTime - delay);
        if (life <= 0f || life >= 1f) return;

        float spread = PixelMotion.EaseOut(life);
        float along = footScale * Lerp(-.22f, side < 0f ? .28f : .46f, spread);
        float across = footScale * side * Lerp(.19f, side < 0f ? .81f : .64f, spread);
        float width = footScale * Lerp(.24f, .07f, life);
        float length = footScale * Lerp(.35f, .14f, life);
        float lift = footScale * (.025f + .33f * life * (1f - life));
        float alpha = SmoothStep(0f, 1f, life * 12f) * (1f - SmoothStep(0f, 1f, InverseLerp(.40f, 1f, life)));
        Vector2 root = At(head, along - length, across - side * width * .55f);
        Vector2 elbow = At(head, along - length * .35f, across - side * width * .34f, lift * .45f);
        Vector2 ridge = At(head, along + length * .34f, across + side * width * .62f, lift);
        Vector2 tip = At(head, along + length, across + side * width, lift * .48f);
        Vector2 hem = At(head, along - length * .02f, across + side * width * 1.16f);
        Vector2 offset = incoming * along + lateral * across;
        PixelWorldCanvas layer = offset.y < -.10f ? front : back;
        layer.Poly(Edge, alpha, root, elbow, ridge, tip, hem);
        layer.Poly(Shade, alpha * (1f - life * .62f), root, elbow, ridge, tip, Vector2.Lerp(hem, elbow, .37f));
        layer.Poly(Face, alpha * (1f - InverseLerp(.16f, .64f, life)), elbow, ridge,
            Vector2.Lerp(ridge, tip, .72f), Vector2.Lerp(elbow, hem, .60f));
    }

    /// <summary>空收时气流的前缘缩回，只剩一小片暗色余风。</summary>
    private void DrawEmpty()
    {
        float fade = 1f - SmoothStep(0f, 1f, after / EmptyTime);
        Vector2 root = At(head, -.47f * fade, .025f);
        Vector2 fold = At(head, -.25f * fade, -.15f * fade, .08f * fade);
        Vector2 tip = At(head, -.035f, .015f, .025f * fade);
        Vector2 hem = At(head, -.18f * fade, .12f * fade);
        back.Poly(Edge, .82f * fade, root, fold, tip, hem);
        back.Poly(Shade, .76f * fade, root, fold, Vector2.Lerp(fold, tip, .72f), Vector2.Lerp(root, hem, .48f));
    }

    /// <summary>按来向和实际高度定位一个画布顶点。</summary>
    /// <param name="anchor">当前气流或脚边的真实世界位置。</param>
    /// <param name="along">顺来向的地图距离。</param>
    /// <param name="across">横过来向的地图距离。</param>
    /// <param name="lift">在锚点以上的高度。</param>
    private Vector2 At(Vector3 anchor, float along, float across, float lift = 0f)
    {
        Vector3 point = anchor + (Vector3)(incoming * along + lateral * across) + Vector3.forward * lift;
        Vector2 offset = (Project(point) - centre) * Density;
        return new Vector2(Size * .5f + offset.x, Size * .5f - offset.y);
    }

    /// <summary>沿原版俯视画面的向上方向投影离地高度。</summary>
    /// <param name="point">包括离地高度的真实世界位置。</param>
    private static Vector2 Project(Vector3 point) => new(point.x, point.y + point.z);

    public void Dispose()
    {
        back.Dispose();
        front.Dispose();
        grand?.Dispose();
    }
}
