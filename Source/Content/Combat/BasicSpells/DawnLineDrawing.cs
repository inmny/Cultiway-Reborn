using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.DawnLineCast;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从实际光沿和收势结果绘制原来的三层曙光。</summary>
internal sealed partial class DawnLineDrawing : IDisposable
{
    /// <summary>按原版人物像素大小画一截光带和两片短余光。</summary>
    private const int Density = 16, Size = 48;
    private const float BandLength = 1.04f;

    /// <summary>暗金轮廓包着金色折面，暖白只留在受光的一面。</summary>
    private const string Dark = "#78522D", Bronze = "#B2813F", Gold = "#E7B45F",
        Honey = "#F7CE82", Cream = "#FFE8B1", White = "#FFF7DA";

    /// <summary>地面反光、人物身后的短片和人物身前的光带。</summary>
    private readonly PixelWorldCanvas ground, back, front;

    /// <summary>巨相画布在接触点两侧留出折扇的展开空间。</summary>
    private readonly int drawingSize;

    /// <summary>当前这一拍的真实位置、朝向、外观倍率与路线。</summary>
    private Vector3 head, stop, size;
    private Vector2 forward;
    private Func<float, Vector3> path;

    /// <summary>当前画面的已走距离、阶段时钟和实收状态。</summary>
    private float reach, time, releasedAt, stoppedAt, crownExtent;
    private bool healed, blocked;

    /// <summary>创建本份独享的三层原版画布。</summary>
    /// <param name="root">画布所属的根物件。</param>
    /// <param name="grand">是否为巨相预留空间。</param>
    internal DawnLineDrawing(Transform root, bool grand)
    {
        drawingSize = grand ? 480 : Size;
        ground = new PixelWorldCanvas(root, "曙线 · 实地受光", RenderSortingLayerNames.Objects_4,
            -106, drawingSize, drawingSize, Density);
        back = new PixelWorldCanvas(root, "曙线 · 后片", RenderSortingLayerNames.Objects_4,
            -62, drawingSize, drawingSize, Density);
        front = new PixelWorldCanvas(root, "曙线 · 暖光", RenderSortingLayerNames.EffectsTop_5,
            1, drawingSize, drawingSize, Density);
    }

    /// <summary>在即将出光的位置聚起原有金面。</summary>
    /// <param name="head">即将出光的中心。</param>
    /// <param name="forward">本份的出手朝向。</param>
    /// <param name="progress">蓄光比例。</param>
    /// <param name="size">画面的横向、前向和高度倍率。</param>
    internal void Prepare(Vector3 head, Vector2 forward, float progress, Vector3 size)
    {
        this.head = head;
        this.forward = forward;
        this.size = size;
        reach = StartReach;
        time = progress * Windup;
        releasedAt = stoppedAt = -1f;
        path = null;
        healed = blocked = false;
        Draw();
    }

    /// <summary>沿实际光沿画暖金带，收势时在触点停住。</summary>
    /// <param name="head">最后到达的光沿中心。</param>
    /// <param name="forward">光沿朝向。</param>
    /// <param name="reach">光沿已走过的水平距离。</param>
    /// <param name="flight">从生发到当前的时间，包含余势。</param>
    /// <param name="size">画面的横向、前向和高度倍率。</param>
    /// <param name="crownExtent">巨相折棱的当前倍率。</param>
    /// <param name="path">按距离读取实际路线，直线可省略。</param>
    /// <param name="impact">结束时的实际触点。</param>
    /// <param name="age">从收光起经过的秒数。</param>
    /// <param name="healed">是否实际恢复生命。</param>
    /// <param name="blocked">是否被挡面截断。</param>
    internal void Flight(Vector3 head, Vector2 forward, float reach, float flight, Vector3 size, float crownExtent,
        Func<float, Vector3> path = null, Vector3? impact = null, float age = 0f, bool healed = false, bool blocked = false)
    {
        this.head = head;
        this.forward = forward;
        this.reach = reach;
        this.size = size;
        this.crownExtent = crownExtent;
        this.path = path;
        this.healed = healed;
        this.blocked = blocked;
        time = flight;
        releasedAt = 0f;
        stoppedAt = impact.HasValue ? Max(0f, flight - age) : -1f;
        stop = impact.GetValueOrDefault();
        Draw();
    }

    /// <summary>同一段路线上的实际位置，旧入口沿原直线取样。</summary>
    /// <param name="distance">从实际出光处量起的水平距离。</param>
    private Vector3 Along(float distance) => path?.Invoke(distance) ?? head + (Vector3)forward * (distance - reach);

    /// <summary>在实际地图位置重画这一拍，离地部分按原版高度上移。</summary>
    private void Draw()
    {
        Vector3 anchor = stoppedAt >= 0f ? stop : head;
        Vector2 projected = new(anchor.x, anchor.y + anchor.z);
        ground.Place(anchor, false);
        back.Place(projected, false);
        front.Place(projected, false);
        ground.Clear();
        back.Clear();
        front.Clear();

        Vector2 axis = new(forward.x, -forward.y);
        Vector2 middle = Vector2.one * (drawingSize * .5f);
        if (drawingSize > Size) DrawCrown(anchor, middle);
        if (releasedAt < 0f)
        {
            float pull = SmoothStep(0f, 1f, time / Windup);
            DrawBand(middle, axis, Lerp(2.3f, 4.4f, pull) * size.y, Lerp(.28f, .70f, pull), .80f * pull, pull * .25f);
        }
        else
        {
            float age = stoppedAt < 0f ? 0f : time - stoppedAt;
            float fold = SmoothStep(0f, 1f, InverseLerp(0f, .12f, age));
            float flight = Clamp01((time - releasedAt) / .14f);
            Vector3 offset = head - anchor;
            Vector2 center = middle + new Vector2(offset.x, -offset.y - offset.z) * Density;
            float visibleReach = path == null ? reach : Max(reach, StartReach);
            float trail = Min(visibleReach, Lerp(.42f, BandLength, flight) * size.y) * Density;
            float flare = 1f - InverseLerp(.035f, .17f, time - releasedAt);
            if (trail >= .65f && fold < 1f)
            {
                DrawBand(center, axis, trail * Lerp(1f, .48f, fold), Lerp(1f, .53f, fold),
                    1f - fold, Max(flare, healed ? 1f - fold * 2f : 0f));
                Vector2 under = middle + new Vector2(offset.x, -offset.y) * Density;
                ground.Bar(under - axis * (trail * .91f), under, Lerp(2.3f, .7f, fold) * size.x, Bronze,
                    .26f * (1f - fold) / (1f + Max(0f, anchor.z)));
            }

            if (stoppedAt >= 0f && healed)
                DrawOpening(middle, axis, age, anchor.z);
            else if (blocked)
                DrawBlockedLip(middle, axis, age);
        }

        ground.Publish();
        back.Publish();
        front.Publish();
    }

    /// <summary>释放本份曙光的画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        back.Dispose();
        front.Dispose();
    }

    /// <summary>用整个金面生发，前沿保留钝角，后沿卷成较窄的暗边。</summary>
    /// <param name="center">光沿中心在画布上的像素位置。</param><param name="axis">屏幕上的来向。</param>
    /// <param name="length">光沿向后拖出的可见长度。</param><param name="spread">收尖时的横向宽度比例。</param>
    /// <param name="opacity">当前金面的不透明度。</param><param name="heat">当拍亮白面的强度。</param>
    private void DrawBand(Vector2 center, Vector2 axis, float length, float spread, float opacity, float heat)
    {
        Vector2 side = new(-axis.y, axis.x);
        float rim = Rim * Max(size.y, size.z);
        Vector2 wide = side * ((HalfSpan * size.x + rim) * Density * spread);
        Vector2 lip = center + axis * (rim * Density * .58f);
        Vector2 edge = center + axis * (rim * Density);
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
        Vector3 side = new(-forward.y * HalfSpan * size.x, forward.x * HalfSpan * size.x, 0f);
        var boundary = new AbilityCapsule(0, head - side, head + side, 0f, null);
        Vector3 inward = boundary.ClosestAxisPoint(stop) - stop;
        Vector2 backTowardLight = new(inward.x, -inward.y - inward.z);
        backTowardLight = backTowardLight.sqrMagnitude > .0001f ? backTowardLight.normalized : -axis;
        Vector2 edge = new(-backTowardLight.y, backTowardLight.x);
        float fold = SmoothStep(0f, 1f, age / EmptyFade);
        Vector2 heel = contact + backTowardLight * Lerp(3.8f, 5.4f, fold);
        front.Poly(Dark, 1f - fold, contact, heel + edge * Lerp(3.5f, .8f, fold), heel - edge * Lerp(2.4f, .4f, fold));
        front.Poly(Cream, 1f - fold, contact, heel + edge * (1.9f * (1f - fold)), heel - edge * (1.1f * (1f - fold)));
    }
}
