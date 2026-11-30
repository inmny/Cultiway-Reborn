using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.LightningLinkCast;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed class LightningLinkDrawing(Transform root, int seed, SpellAppearance appearance) : IDisposable
{
    /// <summary>每地块像素数、掌前小画布的尺寸及弧光两端的留白。</summary>
    private const int Density = 12, ChargeSize = 28, ArcPadding = 14;

    /// <summary>主弧回暗和接触余势的时长，单位为世界秒。</summary>
    internal const float ArcTime = .135f, ImpactTime = .17f;

    /// <summary>巨相主弧断成碎段之前的可见时间。</summary>
    internal const float GrandArcTime = .56f;

    /// <summary>巨相的表现尺度。上限只约束镜头中展开的电纹大小。</summary>
    internal bool HasGrandArc => appearance.Target > 1f;
    private float GrandScale => Min(appearance.Target, 8f);

    /// <summary>蓝紫暗缘在亮地上提供对比，电光由饱和的蓝青过渡到短暂的近白亮芯。</summary>
    private const string Rim = "#242755", Blue = "#4D78D6", Cyan = "#72CBF4", Core = "#EAFBFF";

    /// <summary>跟随掌前起势的小画层，出手后交给各段独立画层。</summary>
    private PixelWorldCanvas chargeCanvas;
    private int chargeSize;

    /// <summary>固定的施放种子，用来改变折点和余屑。</summary>
    private int Seed => unchecked(seed * 167);
    private readonly List<PixelWorldCanvas> canvases = new();

    /// <summary>给掌前聚电创建一张独立的像素画布。</summary>
    private void CreateChargeDrawing()
    {
        chargeSize = HasGrandArc ? ChargeSize + CeilToInt(GrandScale * Density * 2.8f) : ChargeSize;
        chargeCanvas = new PixelWorldCanvas(root, "牵雷 · 蓄势", RenderSortingLayerNames.EffectsTop_5,
            1, chargeSize, chargeSize, Density);
        canvases.Add(chargeCanvas);
    }

    /// <summary>按两个实际触点的屏幕距离安排画布，在原版高度上直接连通。</summary>
    /// <param name="arc">需要建立画层的实际放电段。</param>
    internal void CreateArc(Discharge arc)
    {
        Vector2 start = Project(arc.From), end = Project(arc.To);
        Vector2 centre = Snap((start + end) * .5f);
        float drawSize = HasGrandArc ? GrandScale * Density : 0f;
        int sideMargin = ArcPadding + CeilToInt(drawSize * (arc.Jump ? 1.35f : 3f));
        int heightMargin = ArcPadding + CeilToInt(drawSize * (arc.Jump ? 1.35f : 3.8f));
        int width = CeilToInt(Abs(start.x - end.x) * Density) + sideMargin * 2;
        int height = CeilToInt(Abs(start.y - end.y) * Density) + heightMargin * 2;
        arc.Canvas = new PixelWorldCanvas(root, arc.Jump ? "牵雷 · 跳闪" : "牵雷 · 首闪",
            RenderSortingLayerNames.EffectsTop_5, arc.Jump ? 3 : 2, width, height, Density);
        canvases.Add(arc.Canvas);
        arc.Canvas.Place(centre, false);
        Vector2 offset = new(width * .5f, height * .5f);
        arc.StartPixel = offset + Vector2.Scale(start - centre, new Vector2(Density, -Density));
        arc.EndPixel = offset + Vector2.Scale(end - centre, new Vector2(Density, -Density));
        if (HasGrandArc)
        {
            arc.Ground = new PixelWorldCanvas(root, "牵雷 · 地上分叉", RenderSortingLayerNames.Objects_4,
                -102, width, height, Density);
            canvases.Add(arc.Ground);
            arc.Ground.Place(centre, false);
        }
    }

    /// <summary>在原版俯视画面中，把真实离地高度加到世界纵向位置。</summary>
    /// <param name="point">带离地高度的真实位置。</param>
    private static Vector2 Project(Vector3 point) => new(point.x, point.y + point.z);

    /// <summary>将画布中心对齐到世界像素格。</summary>
    /// <param name="point">未对齐的画布中心。</param>
    private static Vector2 Snap(Vector2 point) => new(Round(point.x * Density) / Density, Round(point.y * Density) / Density);

    /// <summary>出手前轻收，放电时整身向前送，随后回正。掌前挂点与贴图共用这段位移。</summary>
    internal static Vector3 BodyShift(Actor actor, Vector2 forward, float time, float releasedAt)
    {
        float weight = releasedAt < 0f ? -SmoothStep(0f, .16f, time / ChargeTime) :
            .19f * (1f - PixelMotion.EaseOut((time - releasedAt) / RecoveryTime));
        return (Vector3)forward * (SpatialActorPose.Height(actor) * weight);
    }

    /// <summary>只改变原版整身贴图的朝向和姿态。</summary>
    /// <param name="actor">本帧将要绘制的人物。</param>
    /// <param name="renderer">原版整身贴图的绘制器。</param>
    internal static bool PaintPose(Actor actor, SpriteRenderer renderer, Vector2 forward, float time, float releasedAt)
    {
        if (renderer.sprite == null ||
            releasedAt >= 0f && time >= releasedAt + RecoveryTime) return false;
        float scale = Max(.03f, Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .64f;
        bool right = Abs(forward.x) > .01f ? forward.x > 0f : actor.flip;
        FormNativeSpriteDeformation.SetAction(renderer, BodyShift(actor, forward, time, releasedAt), shoulder, renderer.transform.position,
            scale, null, Vector2.zero, flipX: right);
        return true;
    }

    /// <summary>两侧短碎光往掌前收拢。落空时只在掌前短闪并退暗。</summary>
    internal void DrawCharge(Vector3 hand, Vector2 forward, float time, float releasedAt, bool connected)
    {
        if (chargeCanvas == null) CreateChargeDrawing();
        chargeCanvas.Place(Snap(Project(hand)), false);
        chargeCanvas.Clear();
        Vector2 centre = Vector2.one * (chargeSize * .5f);
        Vector2 axis = new(forward.x, -forward.y);
        Vector2 side = new(-axis.y, axis.x);
        if (releasedAt < 0f)
        {
            float gather = Clamp01(time / ChargeTime);
            if (HasGrandArc) DrawGrandCharge(centre, axis, side, gather);
            float gap = Lerp(7f, 1.5f, gather);
            Vector2 left = centre + side * gap - axis * 2f;
            Vector2 right = centre - side * (gap * .75f) + axis * 2f;
            chargeCanvas.Bar(left - axis * 2.2f, left, .8f, Blue, Lerp(.42f, .95f, gather));
            chargeCanvas.Bar(right + axis * 1.5f, right, .8f, Cyan, Lerp(.35f, .92f, gather));
            chargeCanvas.Disc(centre, Lerp(1f, 2.9f, gather), Lerp(1f, 2.2f, gather), Rim, 1f);
            if (gather > .35f) chargeCanvas.Disc(centre, 1.5f, 1f, gather > .78f ? Core : Cyan, 1f);
        }
        else if (!connected)
        {
            float fade = 1f - InverseLerp(0f, .088f, time - releasedAt);
            chargeCanvas.Disc(centre, 2.8f * fade, 1.7f * fade, Blue, fade);
            chargeCanvas.Box(centre.x, centre.y, 1f, 1f, Cyan, fade);
        }
        chargeCanvas.Publish();
    }

    /// <summary>放电的折线先收细，再留下触点的小范围闪光和脱落的短火花。</summary>
    /// <param name="arc">当前绘制的实际放电段。</param>
    internal void DrawArc(Discharge arc, float time)
    {
        float age = time - arc.At;
        float impactAge = arc.ImpactAt < 0f ? -1f : time - arc.ImpactAt;
        arc.Canvas.Clear();
        if (HasGrandArc)
        {
            arc.Ground.Clear();
            if (age < GrandArcTime) DrawGrandArc(arc, age);
            arc.Ground.Publish();
        }
        else if (age < ArcTime)
        {
            DrawSpine(arc, age);
            float launch = 1f - InverseLerp(.022f, .077f, age);
            Vector2 axis = (arc.EndPixel - arc.StartPixel).normalized;
            if (launch > 0f) Flash(arc.Canvas, arc.StartPixel, axis, launch * (arc.Jump ? .77f : 1f));
        }
        if (impactAge >= 0f && impactAge < ImpactTime) DrawImpact(arc, impactAge);
        arc.Canvas.Publish();
    }

    public void Dispose()
    {
        foreach (PixelWorldCanvas canvas in canvases) canvas.Dispose();
    }

    /// <summary>巨弧出手前，几束折光从掌边不同高度向掌心合拢。</summary>
    /// <param name="centre">掌前在画布上的位置。</param>
    /// <param name="axis">沿实际瞄准方向的画布向量。</param>
    /// <param name="side">与瞄准方向垂直的画布向量。</param>
    /// <param name="gather">蓄势已经过的比例。</param>
    private void DrawGrandCharge(Vector2 centre, Vector2 axis, Vector2 side, float gather)
    {
        float reach = GrandScale * Density * Lerp(1.05f, .43f, gather);
        for (int index = 0; index < 5; index++)
        {
            float reveal = SmoothStep(0f, 1f, Clamp01((gather + .13f - index * .10f) * 4f));
            if (reveal <= 0f) continue;
            float offset = (index - 2) * .49f;
            Vector2 tip = centre - axis * (reach * .72f) + side * (reach * offset) + Vector2.down * (reach * .52f);
            Vector2 bend = centre - axis * (reach * .30f) + side * (reach * offset * .60f);
            Vector2 fold = (tip + bend) * .5f - axis * (reach * .15f);
            chargeCanvas.Poly(Rim, reveal, tip, fold - axis * 6f, bend, fold + axis * 6f);
            chargeCanvas.Poly(Blue, reveal, tip, fold - axis * 3f, bend, fold + axis * 3f);
            Stroke(chargeCanvas, bend, centre, 2.8f, Rim, reveal);
            Stroke(chargeCanvas, bend, centre, 1.65f, Cyan, reveal);
        }
    }

    /// <summary>主弧离地折起，两侧的贴地分叉沿同一组真实触点展开，随后逐段断光。</summary>
    /// <param name="arc">本段的实际触点、高度和绘制层。</param>
    /// <param name="age">从这段放电起经过的世界秒数。</param>
    private void DrawGrandArc(Discharge arc, float age)
    {
        const int segments = 11;
        Vector2 lift = Vector2.down;
        Vector2 across = new(arc.Direction.x, -arc.Direction.y);
        Vector2 side = new(-arc.Direction.y, -arc.Direction.x);
        float scale = Min(GrandScale, appearance.At(ChargeTime + age, appearance.Seconds));
        float span = scale * Density * (arc.Jump ? .52f : 1f);
        float fade = 1f - InverseLerp(.12f, GrandArcTime, age);
        float raise = SmoothStep(.70f, 1f, Clamp01(age / .08f)) *
            Lerp(.56f, 1f, 1f - InverseLerp(.22f, GrandArcTime, age));
        Vector2 footFrom = arc.StartPixel - lift * (arc.From.z * Density);
        Vector2 footTo = arc.EndPixel - lift * (arc.To.z * Density);
        Vector2 previous = arc.StartPixel;
        Vector2 previousFoot = footFrom;
        int seed = Seed + (arc.Jump ? 491 : 93);
        for (int index = 0; index < segments; index++)
        {
            float along = (index + 1f) / segments;
            float belly = index == segments - 1 ? 0f : Sin(along * PI);
            float zig = PixelMotion.Noise(seed, index) * 2f - 1f;
            // 首闪从掌前翻出两翼，急折回同一实际触点。脚下投影跟着折线展开。
            float fold = arc.Jump || index == segments - 1 ? 0f :
                -Sin(along * PI * 2f) * span * Lerp(1.35f, 2.52f, raise);
            Vector2 sweep = across * fold;
            Vector2 feet = Vector2.Lerp(footFrom, footTo, along) + sweep;
            Vector2 node = Vector2.Lerp(arc.StartPixel, arc.EndPixel, along) + sweep +
                (side * (zig * .51f) + lift * (1.43f + zig * .29f)) * (span * belly * raise);
            float together = fade - .22f * PixelMotion.Noise(seed, index + 30) - .12f * (1f - along);
            if (together > 0f)
            {
                float width = Lerp(1.5f, 6.4f, together) * (arc.Jump ? .60f : 1.15f);
                Vector2 ridge = (previous + node) * .5f + lift * (width * 1.8f);
                arc.Canvas.Poly(Rim, fade, previous, ridge, node, (previous + node) * .5f - lift * width);
                arc.Canvas.Poly(Blue, fade, previous, ridge, node);
                Stroke(arc.Canvas, previous, node, width * .55f, Cyan, fade);
                if (age < .15f || index % 3 != 1)
                    Stroke(arc.Canvas, previous, node, width * .23f, Core, fade * fade);
                if (!arc.Jump)
                    Stroke(arc.Ground, previousFoot, feet, width * .50f, Rim, fade * .58f);
            }
            if (index < segments - 1 && index % 2 == 1 && together > .07f)
            {
                float split = index % 4 == 1 ? 1f : -1f;
                float grows = SmoothStep(0f, 1f, Clamp01((age + .035f - along * .04f) / .09f));
                Vector2 root = feet + side * (split * span * .35f * belly * grows);
                Vector2 edge = Vector2.Lerp(feet, footTo, .29f) + side * (split * span * .96f * belly * grows);
                Vector2 fork = Vector2.Lerp(root, edge, .45f) + (footTo - footFrom) * .13f;
                float forkWidth = arc.Jump ? 1.8f : 3.5f;
                Stroke(arc.Ground, feet, root, forkWidth + 1.2f, Rim, fade * .87f);
                Stroke(arc.Ground, root, fork, forkWidth + 1.2f, Rim, fade);
                Stroke(arc.Ground, root, fork, forkWidth, Blue, fade);
                Stroke(arc.Ground, fork, edge, forkWidth * .55f, Cyan, fade);
                Vector2 knee = Vector2.Lerp(node, root, .53f) + side * (split * span * .20f);
                Stroke(arc.Canvas, node, knee, forkWidth, Blue, fade);
                Stroke(arc.Canvas, knee, root, forkWidth * .60f, Cyan, fade);
            }
            previous = node;
            previousFoot = feet;
        }
    }

    /// <summary>以暗缘托住弧身，发力时加一层高亮。暗拍按小段先后断开。</summary>
    /// <param name="arc">有固定端点和画布的放电段。</param>
    /// <param name="age">从实际放电起经过的世界秒数。</param>
    private void DrawSpine(Discharge arc, float age)
    {
        Vector2 delta = arc.EndPixel - arc.StartPixel;
        float length = delta.magnitude;
        if (length < 1f) return;
        Vector2 axis = delta / length;
        Vector2 side = new(-axis.y, axis.x);
        int seed = Seed + (arc.Jump ? 59 : 0);
        int count = Clamp(CeilToInt(length / 8f), 2, 14);
        float thinning = InverseLerp(.029f, ArcTime, age);
        float amplitude = Min(arc.Jump ? 3.6f : 5.2f, length * .14f) * (1f - thinning * .55f);
        float phase = age * 23f;
        int step = FloorToInt(phase);
        float blend = SmoothStep(0f, 1f, phase - step);
        var points = new Vector2[count + 1];
        points[0] = arc.StartPixel;
        points[count] = arc.EndPixel;
        for (int index = 1; index < count; index++)
        {
            float along = (float)index / count;
            float offset = Lerp(PixelMotion.Noise(seed + step * 31, index),
                PixelMotion.Noise(seed + (step + 1) * 31, index), blend) * 2f - 1f;
            points[index] = arc.StartPixel + delta * along + side * (offset * amplitude);
        }

        if (length > 17f && thinning < .74f)
        {
            DrawBranch(arc.Canvas, points[count / 2], axis, side, 1f - thinning, seed);
            if (!arc.Jump && count >= 6)
                DrawBranch(arc.Canvas, points[count - 2], -axis, -side, .72f * (1f - thinning), seed + 9);
        }

        float width = arc.Jump ? .79f : 1f;
        bool hot = age < (arc.Jump ? .034f : .044f);
        for (int index = 0; index < count; index++)
        {
            if (thinning > .45f + .48f * PixelMotion.Noise(seed, index + 51)) continue;
            Stroke(arc.Canvas, points[index], points[index + 1], Lerp(2.2f, .75f, thinning) * width,
                Rim, 1f - thinning * .67f);
        }
        for (int index = 0; index < count; index++)
        {
            if (thinning > .45f + .48f * PixelMotion.Noise(seed, index + 51)) continue;
            Stroke(arc.Canvas, points[index], points[index + 1], Lerp(1.35f, .58f, thinning) * width,
                hot ? Cyan : Blue, 1f - thinning * .60f);
            if (hot)
                Stroke(arc.Canvas, points[index], points[index + 1], .64f * width,
                    index == 0 || index == count - 1 || (index & 1) == 0 ? Core : Cyan, 1f);
        }
    }

    /// <summary>从主弧分出一根很短的两折岔线，随主弧变细回暗。</summary>
    /// <param name="canvas">本段的像素画层。</param>
    /// <param name="start">从主弧分岔的像素点。</param>
    /// <param name="axis">沿弧的前向。</param>
    /// <param name="side">分岔的横向。</param>
    /// <param name="strength">剩余的分岔长度与亮度。</param>
    /// <param name="seed">该岔线的固定种子。</param>
    private static void DrawBranch(PixelWorldCanvas canvas, Vector2 start, Vector2 axis, Vector2 side,
        float strength, int seed)
    {
        Vector2 turn = start + (axis * 2.5f + side * 3f) * strength;
        Vector2 end = turn + (axis * 2f + side * Lerp(2f, 4f, PixelMotion.Noise(seed, 19))) * strength;
        Stroke(canvas, start, turn, .78f, Blue, strength * .95f);
        Stroke(canvas, turn, end, .57f, Cyan, strength * .63f);
    }

    /// <summary>短实边和折点像素连起来，保留阶梯轮廓。</summary>
    /// <param name="canvas">本段的像素画层。</param>
    /// <param name="start">这一截的像素起点。</param>
    /// <param name="end">这一截的像素终点。</param>
    /// <param name="halfWidth">这一截的像素半宽。</param>
    /// <param name="color">所用色板。</param>
    /// <param name="alpha">颜色的不透明度。</param>
    private static void Stroke(PixelWorldCanvas canvas, Vector2 start, Vector2 end,
        float halfWidth, string color, float alpha)
    {
        canvas.Bar(start, end, halfWidth, color, alpha);
        canvas.Disc(start, halfWidth, halfWidth, color, alpha);
        canvas.Disc(end, halfWidth, halfWidth, color, alpha);
    }

    /// <summary>短亮芯沿真正发力或受力的方向张开，蓝边在白芯前后仍看得见。</summary>
    /// <param name="canvas">本段的像素画层。</param>
    /// <param name="at">局部闪光的真实像素点。</param>
    /// <param name="axis">本段的来向。</param>
    /// <param name="strength">这一拍的亮度和范围。</param>
    private static void Flash(PixelWorldCanvas canvas, Vector2 at, Vector2 axis, float strength)
    {
        Vector2 side = new(-axis.y, axis.x);
        canvas.Disc(at, 4.2f * strength, 3.4f * strength, Rim, strength);
        Stroke(canvas, at - axis * (2.8f * strength), at + axis * (3.8f * strength),
            1.5f * strength, Cyan, strength);
        Stroke(canvas, at - side * (2.2f * strength), at + side * (3f * strength),
            .72f, Cyan, strength);
        canvas.Disc(at, 1.65f * strength, 1.4f * strength, Core, strength);
    }

    /// <summary>确认受击后才在触点加闪光，护盾全吸收时只留短促的偏蓝火花。</summary>
    /// <param name="arc">带正式受击结果的放电段。</param>
    /// <param name="age">从结算确认起经过的世界秒数。</param>
    private void DrawImpact(Discharge arc, float age)
    {
        Vector2 axis = (arc.EndPixel - arc.StartPixel).normalized;
        Vector2 side = new(-axis.y, axis.x);
        float flash = 1f - InverseLerp(.025f, .082f, age);
        if (flash > 0f)
        {
            if (arc.Hurt) Flash(arc.Canvas, arc.EndPixel, axis, flash * (arc.Jump ? .85f : 1f));
            else Stroke(arc.Canvas, arc.EndPixel - side * 3f * flash, arc.EndPixel + side * 3f * flash,
                1f, Cyan, flash);
        }

        int seed = Seed + (arc.Jump ? 89 : 41);
        int count = arc.Hurt ? 4 : 2;
        for (int index = 0; index < count; index++)
        {
            float delay = .012f * index;
            float life = Lerp(.080f, .129f, PixelMotion.Noise(seed, index));
            float progress = (age - delay) / life;
            if (progress < 0f || progress >= 1f) continue;
            float sign = (index & 1) == 0 ? 1f : -1f;
            Vector2 drift = axis * Lerp(-2f, 7f, PixelMotion.Noise(seed, index + 4)) +
                side * (sign * Lerp(3.8f, 7.2f, PixelMotion.Noise(seed, index + 8)));
            Vector2 step = arc.EndPixel + drift * PixelMotion.EaseOut(progress);
            arc.Canvas.Box(step.x, step.y, progress < .40f ? 2f : 1f, 1f,
                progress < .45f ? Cyan : Blue, (1f - progress) * (arc.Hurt ? 1f : .72f));
        }
    }
}
