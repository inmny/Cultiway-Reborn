using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.TailwindCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在原版脚位叠出前后两层暖风，行进时让尾迹从身后回落。</summary>
internal sealed partial class TailwindDrawing : IDisposable
{
    /// <summary>画布边长和每地块像素数。</summary>
    private const int Size = 80, Density = 12;

    /// <summary>气流的深褐边缘、赭色背面、暖金迎光面和短促亮芯。</summary>
    private const string Edge = "#594332", Fold = "#B87842", Air = "#EDBD72", Light = "#FFF2BA";

    /// <summary>人物挡住远侧气带；近侧亮面只掠过脚边。</summary>
    private readonly PixelWorldCanvas back, front;
    private readonly SpellAppearance appearance;

    /// <summary>人物高度换算成画布像素后的本次绘制尺度。</summary>
    private readonly float bodyPixels;

    /// <summary>起势时朝向的左右符号，用来固定启动风片的方向。</summary>
    private readonly float windFacing;

    /// <summary>建立前后两个画层，随这次短施法回收。</summary>
    internal TailwindDrawing(Transform root, SpellAppearance appearance, float bodyHeight, bool facingRight)
    {
        this.appearance = appearance;
        bodyPixels = Mathf.Clamp(bodyHeight * Density, 10f, 29f);
        windFacing = facingRight ? 1f : -1f;
        back = new PixelWorldCanvas(root, "顺风 · 身后风", RenderSortingLayerNames.Objects_4, -62,
            Size, Size, Density);
        front = new PixelWorldCanvas(root, "顺风 · 脚前风", RenderSortingLayerNames.EffectsTop_5, 1,
            Size, Size, Density);
        if (appearance.Target > 1f) CreateGrandWake(root);
    }

    public void Dispose()
    {
        back.Dispose();
        front.Dispose();
        grandGround?.Dispose();
        grandWake?.Dispose();
    }

    /// <summary>先在脚边聚风，确认生效后翻开两片暖风，有真实脚步时再拖出尾迹。</summary>
    /// <param name="after">实际结算后经过的世界秒数。</param>
    internal void DrawWind(Vector3 foot, float time, float after, bool applied, Vector2 stepDirection, float stepAge,
        float stepDistance)
    {
        Vector2 anchor = new(foot.x, foot.y + foot.z);
        back.Place(anchor, false);
        front.Place(anchor, false);
        back.Clear();
        front.Clear();

        Vector2 center = Vector2.one * (Size * .5f);
        if (applied && after < ReleaseTime)
        {
            float step = 1f - Mathf.InverseLerp(.025f, StepMemory, stepAge);
            float length = Mathf.Min(stepDistance * Density, bodyPixels * 1.25f) * step;
            if (length >= 2f)
                DrawWake(center, length, after / ReleaseTime, step, stepDirection);
            DrawOpening(center, after);
        }
        else if (!applied)
        {
            float charge = Mathf.Clamp01(time / GatherTime);
            float fade = 1f - Mathf.Clamp01(after / EmptyTime);
            Vector2 Point(float x, float y) => center + new Vector2(x * windFacing, y) * bodyPixels;
            float reach = Mathf.Lerp(.73f, .49f, charge);
            Ribbon(back, Point(-reach, -.11f), Point(-.37f, -.21f), Point(.12f, -.14f),
                bodyPixels * (.047f + .055f * charge), (.27f + .35f * charge) * fade, 0f);
            Ribbon(front, Point(reach * .83f, .04f), Point(.29f, .13f), Point(-.20f, .07f),
                bodyPixels * .057f, (.20f + .33f * charge) * fade, 0f);
        }

        back.Publish();
        front.Publish();
    }

    /// <summary>背风先向侧后方翻起，脚前暖面随后压亮，两个外尖各自断开。</summary>
    /// <param name="center">实际脚位在画布中的像素坐标。</param>
    /// <param name="after">成功加入状态后经过的世界秒数。</param>
    private void DrawOpening(Vector2 center, float after)
    {
        float opening = Mathf.Clamp01(after / .10f);
        float spread = Mathf.Lerp(.87f, 1.22f, opening * (2f - opening));
        float roll = .72f + .40f * opening;
        float drag = Mathf.InverseLerp(.018f, .11f, after);
        float nearSpread = .82f + .35f * drag;
        Vector2 Point(float x, float y) => center + new Vector2(x * windFacing, y) * bodyPixels;
        Vector2 Rear(float x, float y) => Point(x * spread, y * roll);
        Vector2 Near(float x, float y) => Point(x * nearSpread, y);

        float rear = 1f - Mathf.InverseLerp(.083f, .171f, after);
        back.Poly(Edge, rear, Rear(.23f, -.13f), Rear(-.29f, -.23f), Rear(-.55f, -.40f),
            Rear(-.97f, -.60f), Rear(-.88f, -.36f), Rear(-.67f, -.16f), Rear(-.39f, -.065f), Rear(-.06f, -.025f));
        back.Poly(Fold, rear, Rear(.05f, -.13f), Rear(-.33f, -.24f), Rear(-.88f, -.53f),
            Rear(-.81f, -.35f), Rear(-.62f, -.18f), Rear(-.34f, -.096f));
        back.Poly(Air, rear, Rear(-.22f, -.16f), Rear(-.51f, -.34f), Rear(-.85f, -.50f),
            Rear(-.74f, -.34f), Rear(-.52f, -.20f));
        back.Poly(Light, rear * (1f - Mathf.InverseLerp(.037f, .10f, after)),
            Rear(-.41f, -.24f), Rear(-.57f, -.35f), Rear(-.76f, -.43f), Rear(-.66f, -.32f), Rear(-.51f, -.25f));

        float near = (1f - Mathf.InverseLerp(.093f, .158f, after)) * Mathf.Lerp(.83f, 1f, drag);
        front.Poly(Edge, near, Near(-.37f, .04f), Near(.12f, .108f), Near(.44f, .07f), Near(.93f, -.075f),
            Near(.82f, .115f), Near(.61f, .23f), Near(.33f, .28f), Near(.04f, .216f));
        front.Poly(Fold, near, Near(-.21f, .084f), Near(.15f, .127f), Near(.47f, .09f), Near(.86f, -.027f),
            Near(.72f, .13f), Near(.55f, .21f), Near(.31f, .236f));
        front.Poly(Air, near, Near(-.02f, .131f), Near(.21f, .14f), Near(.51f, .097f), Near(.83f, -.01f),
            Near(.66f, .127f), Near(.43f, .20f), Near(.24f, .20f));
        front.Poly(Light, near * (1f - Mathf.InverseLerp(.063f, .126f, after)),
            Near(.20f, .157f), Near(.49f, .117f), Near(.72f, .049f), Near(.58f, .14f), Near(.40f, .18f));

        float drift = .13f * Mathf.InverseLerp(.050f, .18f, after);
        float fragment = Mathf.InverseLerp(.033f, .071f, after) * (1f - Mathf.InverseLerp(.127f, .227f, after));
        back.Poly(Fold, fragment, Point(-1.01f - drift, -.34f), Point(-1.20f - drift, -.48f),
            Point(-1.16f - drift, -.40f), Point(-1.06f - drift, -.33f));
        front.Poly(Air, fragment, Point(.95f + drift, .17f), Point(1.20f + drift, .10f),
            Point(1.14f + drift, .175f), Point(1.03f + drift, .20f));
    }

    /// <summary>让真实脚步拖出两缕长短错开的尾风，末段沿来路分开并下落。</summary>
    /// <param name="center">实际脚位在画布中的像素坐标。</param>
    /// <param name="length">从实际步长得到的尾风长度，单位为像素。</param>
    /// <param name="settle">收势经过的比例。</param>
    /// <param name="step">最近一步留下的余势。</param>
    private void DrawWake(Vector2 center, float length, float settle, float step, Vector2 stepDirection)
    {
        Vector2 direction = new(stepDirection.x, -stepDirection.y);
        Vector2 side = new(-direction.y, direction.x);
        if (side.y < 0f) side = -side;

        float spread = bodyPixels * (.14f + .10f * settle);
        float lift = bodyPixels * Mathf.Lerp(.30f, .13f, settle);
        float opacity = step * (1f - settle);
        float width = bodyPixels * Mathf.Lerp(.13f, .037f, settle);
        bool broken = length >= bodyPixels * .55f;
        Vector2 tip = center + new Vector2(0f, -lift) - direction * (length * .06f);
        Vector2 bend = center - direction * (length * .38f) - side * spread + new Vector2(0f, -lift * .55f);
        Vector2 tail = center - direction * (length * (broken ? .72f : 1f)) - side * (spread * .74f);
        Ribbon(back, tail, bend, tip, width, opacity, .58f * (1f - settle));
        if (broken)
        {
            Vector2 end = center - direction * length - side * (.58f * spread);
            back.Bar(end, end + direction * (.16f * length), .28f * width, Air, .72f * opacity);
        }

        Vector2 lowTip = center + new Vector2(0f, .08f * bodyPixels) - direction * (.19f * length);
        Vector2 lowBend = center - direction * (.43f * length) + side * spread;
        Vector2 lowTail = center - direction * (.82f * length) + side * (spread * 1.30f);
        Ribbon(back, lowTail, lowBend, lowTip, width * .66f, opacity * .8f, 0f);
    }

    /// <summary>先画暗缘，再在折面留下本色，亮芯聚在靠近前端的位置。</summary>
    /// <param name="canvas">实际承载这一缕气流的画层。</param>
    /// <param name="tail">低而细的末梢。</param>
    /// <param name="bend">主体最厚的折面。</param>
    /// <param name="tip">靠近人物的前端。</param>
    /// <param name="width">折面半宽，单位为像素。</param>
    /// <param name="opacity">本色不透明度。</param>
    /// <param name="glint">前端亮芯的强度。</param>
    private static void Ribbon(PixelWorldCanvas canvas, Vector2 tail, Vector2 bend, Vector2 tip,
        float width, float opacity, float glint)
    {
        Vector2 axis = tip - bend;
        Vector2 edge = new Vector2(-axis.y, axis.x).normalized * width;
        canvas.Poly(Edge, opacity, tail, bend + edge, tip, bend - edge * .72f);
        canvas.Poly(Fold, opacity, Vector2.Lerp(tail, bend, .19f),
            bend + edge * .70f, Vector2.Lerp(bend, tip, .93f), bend - edge * .44f);
        canvas.Poly(Air, opacity, Vector2.Lerp(tail, bend, .48f),
            bend + edge * .40f, Vector2.Lerp(bend, tip, .79f), bend - edge * .20f);
        if (glint > 0f)
            canvas.Poly(Light, opacity * glint, bend - edge * .12f, bend + edge * .22f,
                Vector2.Lerp(bend, tip, .63f));
    }
}
