using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class DawnLineCast
{
    /// <summary>按原版人物像素大小画一截光带和两片短余光。</summary>
    private const int Density = 16, Size = 48;
    private const float BandLength = 1.04f;

    /// <summary>暗金轮廓包着金色折面，暖白只留在受光的一面。</summary>
    private const string Dark = "#78522D", Bronze = "#B2813F", Gold = "#E7B45F",
        Honey = "#F7CE82", Cream = "#FFE8B1", White = "#FFF7DA";

    /// <summary>地面反光、人物身后的短片和人物身前的光带。</summary>
    private PixelWorldCanvas ground, back, front;

    /// <summary>巨相画布在接触点两侧留出折扇的展开空间。</summary>
    private int DrawingSize => IsGrand ? 480 : Size;

    /// <summary>创建由本次施放回收的三层原版画布。</summary>
    private void CreateDrawing()
    {
        ground = Own(new PixelWorldCanvas(Root, "曙线 · 实地受光", RenderSortingLayerNames.Objects_4,
            -106, DrawingSize, DrawingSize, Density));
        back = Own(new PixelWorldCanvas(Root, "曙线 · 后片", RenderSortingLayerNames.Objects_4,
            -62, DrawingSize, DrawingSize, Density));
        front = Own(new PixelWorldCanvas(Root, "曙线 · 暖光", RenderSortingLayerNames.EffectsTop_5,
            1, DrawingSize, DrawingSize, Density));
    }

    /// <summary>在实际地图位置重画这一拍，离地部分按原版高度上移。</summary>
    private void Draw()
    {
        Vector3 anchor = stoppedAt >= 0f ? stop : Along(releasedAt >= 0f ? reach : StartReach);
        Vector2 projected = new(anchor.x, anchor.y + anchor.z);
        ground.Place(anchor, false);
        back.Place(projected, false);
        front.Place(projected, false);
        ground.Clear();
        back.Clear();
        front.Clear();

        Vector2 axis = new(forward.x, -forward.y);
        Vector2 middle = Vector2.one * (DrawingSize * .5f);
        if (IsGrand) DrawCrown(anchor, middle);
        if (releasedAt < 0f)
        {
            float pull = SmoothStep(0f, 1f, time / Windup);
            DrawBand(middle, axis, Lerp(2.3f, 4.4f, pull), Lerp(.28f, .70f, pull), .80f * pull, pull * .25f);
        }
        else
        {
            float age = stoppedAt < 0f ? 0f : time - stoppedAt;
            float fold = SmoothStep(0f, 1f, InverseLerp(0f, .12f, age));
            float flight = Clamp01((time - releasedAt) / .14f);
            Vector3 head = Along(reach) - anchor;
            Vector2 center = middle + new Vector2(head.x, -head.y - head.z) * Density;
            float trail = Min(reach, Lerp(.42f, BandLength, flight)) * Density;
            float flare = 1f - InverseLerp(.035f, .17f, time - releasedAt);
            if (trail >= .65f && fold < 1f)
            {
                DrawBand(center, axis, trail * Lerp(1f, .48f, fold), Lerp(1f, .53f, fold),
                    1f - fold, Max(flare, restored > 0f ? 1f - fold * 2f : 0f));
                Vector2 under = middle + new Vector2(head.x, -head.y) * Density;
                ground.Bar(under - axis * (trail * .91f), under, Lerp(2.3f, .7f, fold), Bronze,
                    .26f * (1f - fold) / (1f + Max(0f, anchor.z)));
            }

            if (stoppedAt >= 0f && restored > 0f)
                DrawOpening(middle, axis, age, anchor.z);
            else if (blocked)
                DrawBlockedLip(middle, axis, age);
        }

        ground.Publish();
        back.Publish();
        front.Publish();
    }

    /// <summary>用整个金面生发，前沿保留钝角，后沿卷成较窄的暗边。</summary>
    /// <param name="center">光沿中心在画布上的像素位置。</param><param name="axis">屏幕上的来向。</param>
    /// <param name="length">光沿向后拖出的可见长度。</param><param name="spread">收尖时的横向宽度比例。</param>
    /// <param name="opacity">当前金面的不透明度。</param><param name="heat">当拍亮白面的强度。</param>
    private void DrawBand(Vector2 center, Vector2 axis, float length, float spread, float opacity, float heat)
    {
        Vector2 side = new(-axis.y, axis.x);
        Vector2 wide = side * ((HalfSpan + Rim) * Density * spread);
        Vector2 lip = center + axis * (Rim * Density * .58f);
        Vector2 edge = center + axis * (Rim * Density);
        Vector2 tail = center - axis * length;
        Vector2 shoulder = Vector2.Lerp(tail, center, .56f);
        front.Poly(Dark, opacity, edge - wide * .58f, edge + wide * .58f, lip + wide * .83f, center + wide,
            shoulder + wide * .77f, tail + wide * .31f, tail - wide * .19f, shoulder - wide * .60f,
            center - wide, lip - wide * .83f);
        front.Poly(Bronze, opacity, lip + wide * .77f, center + wide * .86f, shoulder + wide * .61f,
            tail + wide * .17f, shoulder - wide * .31f, center - wide * .47f);
        front.Poly(Gold, opacity, lip - wide * .71f, lip + wide * .66f, Vector2.Lerp(tail, center, .41f) + wide * .14f,
            shoulder - wide * .45f, center - wide * .81f);
        Vector2 fold = Vector2.Lerp(tail, center, Lerp(.67f, .31f, heat));
        front.Poly(heat > .33f ? White : Cream, opacity, lip - wide * .53f, lip + wide * Lerp(.14f, .48f, heat),
            center + wide * .31f, fold + wide * .11f, shoulder - wide * .29f, center - wide * .64f);
    }

    /// <summary>恢复确实入账时，从原触点错开撑出两片矮光，再从边缘缩回。</summary>
    /// <param name="contact">实际触点的屏幕像素。</param><param name="axis">屏幕上的来向。</param>
    /// <param name="age">从实际恢复到当前的世界秒数。</param><param name="height">触点离开地图的实际高度。</param>
    private void DrawOpening(Vector2 contact, Vector2 axis, float age, float height)
    {
        float close = SmoothStep(0f, 1f, InverseLerp(.13f, HealFade, age));
        float alpha = 1f - close;
        float flash = 1f - InverseLerp(.025f, .095f, age);
        Vector2 wing = new(1f, axis.y * .15f);
        Vector2 lift = new(axis.x * .12f, -1f);
        float reachBack = PixelMotion.EaseOut(age / .12f);
        float reachFront = PixelMotion.EaseOut((age - .022f) / .115f);
        PaintFold(back, contact, -wing, lift, reachBack, close, flash * .85f);
        PaintFold(front, contact, wing, lift * .61f - axis * .19f, reachFront, close, flash);
        front.Disc(contact, 2.55f, 1.65f, White, flash);
        ground.Disc(contact, 5.7f, 2.05f, Honey,
            alpha * .46f / (1f + Max(0f, height)));
    }

    /// <summary>把一片受光面画成连着触点的短折片，错时起开并压窄回暗。</summary>
    /// <param name="canvas">按脚位关系选定的人物前层或后层。</param><param name="root">实际受光点。</param>
    /// <param name="side">这一片展开的横向。</param><param name="lift">沿原版屏幕向上翘起的方向。</param>
    /// <param name="opening">已经展开的比例。</param><param name="close">收回的比例。</param>
    /// <param name="flash">中心短亮的强度。</param>
    private static void PaintFold(PixelWorldCanvas canvas, Vector2 root, Vector2 side, Vector2 lift,
        float opening, float close, float flash)
    {
        float opacity = 1f - close;
        float length = Lerp(2.8f, 9.4f, opening) * Lerp(1f, .48f, close);
        float width = Lerp(1.1f, 3.6f, opening) * Lerp(1f, .30f, close);
        Vector2 tip = root + side * length + lift * (length * Lerp(.23f, .61f, opening));
        Vector2 fold = Vector2.Lerp(root, tip, .57f);
        canvas.Poly(Dark, opacity, root, fold + lift * width, tip, fold - lift * (width * .66f));
        canvas.Poly(Gold, opacity, root, fold + lift * (width * .72f), Vector2.Lerp(fold, tip, .86f), fold - lift * (width * .36f));
        canvas.Poly(flash > .4f ? White : Honey, opacity, root, fold + lift * (width * .52f),
            Vector2.Lerp(fold, tip, .65f), fold);
    }

    /// <summary>挡面只压出向来路合折的碎金，位置从真正接触面取得。</summary>
    /// <param name="contact">实际挡点在画布上的像素。</param><param name="axis">光带在屏幕上的来向。</param>
    /// <param name="age">从挡住到当前的世界秒数。</param>
    private void DrawBlockedLip(Vector2 contact, Vector2 axis, float age)
    {
        Vector3 inward = HeadAt(reach).ClosestAxisPoint(stop) - stop;
        Vector2 backTowardLight = new(inward.x, -inward.y - inward.z);
        backTowardLight = backTowardLight.sqrMagnitude > .0001f ? backTowardLight.normalized : -axis;
        Vector2 edge = new(-backTowardLight.y, backTowardLight.x);
        float fold = SmoothStep(0f, 1f, age / EmptyFade);
        Vector2 heel = contact + backTowardLight * Lerp(3.8f, 5.4f, fold);
        front.Poly(Dark, 1f - fold, contact, heel + edge * Lerp(3.5f, .8f, fold), heel - edge * Lerp(2.4f, .4f, fold));
        front.Poly(Cream, 1f - fold, contact, heel + edge * (1.9f * (1f - fold)), heel - edge * (1.1f * (1f - fold)));
    }
}
