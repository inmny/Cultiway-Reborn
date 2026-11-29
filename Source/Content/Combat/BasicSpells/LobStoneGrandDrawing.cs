using System;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>巨相在有实际撞击判定的岩心后方展开层叠页岩，遇到第一次接触便散开。</summary>
internal sealed partial class LobStoneDrawing
{
    /// <summary>两列错开的页岩沿飞行方向层层剥开，两侧依次露出断面。</summary>
    private const int PlateCount = 12;

    /// <summary>把外形倍率换算为额外铺开的距离，保住最大画布的边缘。</summary>
    /// <param name="time">本份飞岩自起手起经过的世界秒数。</param>
    private float GrandSpread(float time) =>
        Mathf.Clamp(appearance.At(time, appearance.Seconds) - 1f, 0f, 4.6f);

    /// <summary>用整块厚岩撑起轮廓，尾棱沿刚走过的抛线拖开，前端保留真实岩心。</summary>
    /// <param name="layer">当前人物前后层。</param>
    /// <param name="core">岩心在画布上的真实位置。</param>
    /// <param name="wake">上一段抛线相对岩心的屏幕位移，单位为格。</param>
    /// <param name="direction">当前飞行方向。</param>
    /// <param name="travel">飞行进度。</param>
    /// <param name="spread">岩体的外形增幅。</param>
    /// <param name="height">岩心离地高度。</param>
    /// <param name="alpha">当前成形或退场的可见程度。</param>
    /// <param name="press">撞击挤压程度。</param>
    private void DrawGrandMass(PixelWorldCanvas layer, Vector2 core, Vector2 wake, Vector2 direction, float travel,
        float spread, float height, float alpha, float press)
    {
        Vector2 rise = Vector2.up * (spread * (.40f - .28f * press));
        Vector2 back = wake * .65f - direction * (spread * .27f);
        float size = spread * (.70f - .22f * press);
        Vector2 at = core + InPixels(back + rise);
        Vector2 tail = core + InPixels(back + wake * .55f + rise * .9f);
        Vector2 wing = InPixels(new Vector2(-direction.y, direction.x) * size);
        Vector2 crest = InPixels(Vector2.up * size);
        layer.Poly(Stone[1], alpha, core - wing * .52f, core + wing * .62f,
            at + wing * .88f + crest * .5f, tail + crest * .72f, at - wing * .92f);
        Vector2 pressAxis = InPixels(back + rise).normalized;
        DrawRock(layer, at, Turning(direction, travel), size, alpha, pressAxis, press * .5f);
        // 石身旋过竖面也保留一块厚实可读的断面，断层随翻滚换高低。
        float roll = Mathf.Sin(travel * 8f);
        Vector2 face = new Vector2(size * Density, 0f);
        Vector2 riseFace = crest * (.78f - press * .36f);
        Vector2 left = at - face * .87f + riseFace * (.13f + .15f * roll);
        Vector2 crown = at - face * .37f + riseFace * .91f;
        Vector2 ridge = at + face * .39f + riseFace * .73f;
        Vector2 right = at + face * .89f - riseFace * .05f;
        Vector2 underside = at - riseFace * .57f + face * .19f;
        Vector2 seam = at + riseFace * (.19f + .11f * roll);
        layer.Poly(Stone[0], alpha, left, crown, ridge, right, underside, at - face * .53f - riseFace * .39f);
        layer.Poly(Stone[5], alpha, left, crown, ridge, right, seam);
        layer.Poly(Stone[3], alpha, left, seam, right, underside);
        layer.Poly(Stone[4], alpha, left, seam, right - riseFace * .15f, seam - riseFace * .16f);
        layer.Poly(Stone[6], alpha, crown, ridge, seam + face * .44f, crown - riseFace * .20f);
        if (press == 0f)
            Shadow(middle + InPixels(back), size * 1.15f, height * .42f, alpha);
    }

    /// <summary>只在真实落地点翻起两层断开的碎石浪，取每段实际地面高度落位。</summary>
    /// <param name="contact">实际地表触点。</param>
    /// <param name="direction">岩石落地前的平面飞行方向。</param>
    /// <param name="spread">岩体落地时的外形增幅。</param>
    /// <param name="age">触地后的世界秒数。</param>
    /// <param name="floor">读取碎浪下实际地面高度的方法。</param>
    private void DrawGroundBreak(Vector3 contact, Vector2 direction, float spread, float age, Func<Vector2, float> floor)
    {
        float progress = Mathf.Clamp01(age / .46f);
        float alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.26f, .46f, age));
        float reach = spread * Mathf.Lerp(.30f, 1.58f, PixelMotion.EaseOut(progress));
        float crest = spread * Mathf.Sin(Mathf.PI * progress) * .52f;
        Vector2 side = new(-direction.y, direction.x);
        for (int index = 0; index < PlateCount; index++)
        {
            float grain = PixelMotion.Noise(seed, 249 + index);
            float angle = index * (2f * Mathf.PI / PlateCount);
            Vector2 outward = direction * Mathf.Cos(angle) + side * Mathf.Sin(angle);
            Vector2 lat = new(-outward.y, outward.x);
            // 斜着入地的岩块在两侧翻起更宽的地浪，沿来向保留落点缺口。
            float wing = Mathf.Abs(Mathf.Sin(angle));
            float distance = reach * (.59f + .20f * grain + .20f * wing);
            float width = spread * (.18f + .15f * grain);
            Vector2 edge = outward * distance;
            Vector2 left = edge * .80f - lat * width;
            Vector2 right = edge * .75f + lat * width;
            Vector2 heel = edge * Mathf.Lerp(.29f, .63f, progress);
            ground.Poly(Stone[1], alpha * .90f, middle + InPixels(heel),
                middle + InPixels(left), middle + InPixels(edge), middle + InPixels(right));
            ground.Poly(Stone[3], alpha * .80f, middle + InPixels(heel),
                middle + InPixels(left * .83f), middle + InPixels(edge * .89f), middle + InPixels(right * .83f));
            Vector2 top = Edge(edge, crest * (.46f + grain * .53f));
            Vector2 shoulder = Edge(left, crest * .42f);
            Vector2 foot = Edge(heel, 0f);
            front.Poly(Stone[2], alpha, foot, shoulder, top, Edge(right, crest * .18f));
            front.Poly(Stone[5], alpha, shoulder, top, Edge(edge * .88f, crest * .36f), foot);
            front.Poly(Stone[4], alpha, Edge(left * .60f, crest * .18f), foot, Edge(right * .54f, crest * .27f));
            front.Poly(Stone[6], alpha * .83f, shoulder, top, Edge(edge * .96f, crest * .53f));
        }

        /// <summary>把碎浪的脚点和起伏投影到画布。</summary>
        /// <param name="offset">距实际落点的地图位移。</param>
        /// <param name="lift">碎浪这一角离地的高度。</param>
        Vector2 Edge(Vector2 offset, float lift)
        {
            float rise = floor((Vector2)contact + offset) - contact.z + lift;
            return middle + InPixels(offset + Vector2.up * rise);
        }
    }

    /// <summary>手边先有岩心，离手后岩片在后方拓开，脚下能看到各片独立投影。</summary>
    /// <param name="layer">当前人物前后层。</param>
    /// <param name="direction">真实出手方向。</param>
    /// <param name="travel">当前飞行进度。</param>
    /// <param name="spread">岩片铺开的额外距离。</param>
    /// <param name="height">岩心离地高度。</param>
    /// <param name="form">岩心成形程度。</param>
    private void DrawShaleWake(PixelWorldCanvas layer, Vector2 direction, float travel, float spread, float height, float form)
    {
        float alpha = form * Mathf.SmoothStep(0f, .96f, Mathf.Clamp01(spread * 1.8f));
        for (int index = PlateCount - 1; index >= 0; index--)
        {
            PlatePose(index, direction, travel, spread, out Vector2 offset, out float rise, out float span);
            Vector2 at = middle + InPixels(offset + Vector2.up * rise);
            Shadow(middle + InPixels(offset), span, height + rise, alpha * 1.25f);
            DrawShale(layer, index, at, direction, span, travel, alpha);
        }
    }

    /// <summary>碎裂从实际触点开始，外片延续接触前的位置，上抛后各自落回地形表面。</summary>
    /// <param name="centre">首次接触时的真实岩心。</param>
    /// <param name="contact">真实碎裂触点。</param>
    /// <param name="normal">离开触面的方向。</param>
    /// <param name="direction">实际来向。</param>
    /// <param name="travel">接触时的飞行进度。</param>
    /// <param name="age">首次接触以来的时间。</param>
    /// <param name="spread">接触时页岩云的展开程度。</param>
    /// <param name="landed">首次接触是否为地表。</param>
    /// <param name="surface">触点下方的地表高度。</param>
    /// <param name="floor">读取每片岩片下方的实际地面。</param>
    private void DrawShaleFall(Vector3 centre, Vector3 contact, Vector3 normal, Vector2 direction, float travel,
        float age, float spread, bool landed, float surface, Func<Vector2, float> floor)
    {
        Vector2 along = normal;
        along = landed || along.sqrMagnitude < .04f ? direction : along.normalized;
        Vector2 side = new(-along.y, along.x);
        for (int index = PlateCount - 1; index >= 0; index--)
        {
            PlatePose(index, direction, travel, spread, out Vector2 offset, out float rise, out float span);
            float grain = PixelMotion.Noise(seed, 143 + index * 7);
            float drift = age * Mathf.Lerp(1.3f, 4.0f, grain) * (1f - age);
            Vector2 point = (Vector2)centre + offset + drift * (along * .43f + side * ((index & 1) == 0 ? -1f : 1f));
            float groundHere = floor(point);
            float height = Mathf.Max(groundHere, centre.z + rise + 1.9f * age - (18f + 8f * grain) * age * age);
            float lift = Mathf.Max(0f, height - groundHere);
            float ageEnd = Mathf.Lerp(.36f, .47f, grain);
            float alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.17f, ageEnd, age));
            if (alpha <= 0f) continue;
            Vector2 shift = point - (Vector2)contact;
            Vector2 projected = shift + Vector2.up * (lift - (contact.z - surface));
            Shadow(middle + InPixels(shift), span, lift, alpha * 1.35f);
            DrawShale(front, index, middle + InPixels(projected), along, span * (1f - age * .7f),
                travel + age * 2f, alpha);
        }
    }

    /// <summary>同一片岩的飞行位置、抬起高度和尺寸同时供投影及散开动画使用。</summary>
    /// <param name="index">稳定岩片编号。</param>
    /// <param name="direction">实际投掷方向。</param>
    /// <param name="travel">飞行进度。</param>
    /// <param name="spread">额外铺开的距离。</param>
    /// <param name="offset">相对岩心的平面位置。</param>
    /// <param name="rise">相对岩心的高度。</param>
    /// <param name="span">岩片的实色轮廓尺寸。</param>
    private void PlatePose(int index, Vector2 direction, float travel, float spread, out Vector2 offset,
        out float rise, out float span)
    {
        int row = index / 2;
        float side = (index & 1) == 0 ? -1f : 1f;
        float grain = PixelMotion.Noise(seed, 86 + index);
        float fan = Mathf.Sqrt(Mathf.Clamp01(travel));
        Vector2 across = new(-direction.y, direction.x);
        offset = spread * (
            across * side * (.13f + .042f * row) * (.60f + fan * .40f) -
            direction * (.10f + .078f * row + .044f * grain) * (.52f + fan * .48f));
        rise = spread * (.10f + .16f * (row % 3) + .09f * grain) *
            (.77f + .23f * Mathf.Sin(travel * 7f + grain * 4f));
        span = spread * (.115f + .042f * grain - .009f * row);
    }

    /// <summary>画出扁宽的断面、翻动的明侧和嵌在前缘的窄沉积层。</summary>
    /// <param name="layer">当前世界画层。</param>
    /// <param name="index">稳定岩片编号。</param>
    /// <param name="at">岩片在画布上的重心。</param>
    /// <param name="direction">岩片的运动来向。</param>
    /// <param name="span">轮廓尺寸，单位为格。</param>
    /// <param name="turn">随飞行和散开连续变化的翻转时钟。</param>
    /// <param name="alpha">当前可见程度。</param>
    private void DrawShale(PixelWorldCanvas layer, int index, Vector2 at, Vector2 direction, float span,
        float turn, float alpha)
    {
        Vector2 across = InPixels(new Vector2(-direction.y, direction.x)).normalized;
        float roll = Mathf.Sin(7f * turn + index * 1.2f);
        Vector2 edge = (across + new Vector2(.27f, roll * .65f)) * (span * Density * 1.45f);
        Vector2 face = new Vector2(-edge.y, edge.x) * (.34f + .28f * Mathf.Abs(roll));
        Vector2 backEdge = at - edge;
        Vector2 shoulder = at + face * 1.2f - edge * .4f;
        Vector2 tip = at + edge * 1.26f + face * .14f;
        Vector2 heel = at - face * .72f + edge * .32f;
        layer.Poly(Stone[1], alpha, backEdge, shoulder, tip, heel, at - edge * .66f - face * .69f);
        layer.Poly(Stone[roll > 0f ? 5 : 4], alpha, backEdge, shoulder, tip, at - face * .12f);
        layer.Poly(Stone[roll > 0f ? 3 : 2], alpha, at - face * .12f, tip, heel);
        layer.Bar(Vector2.Lerp(backEdge, shoulder, .6f), Vector2.Lerp(heel, tip, .74f),
            Mathf.Max(.5f, span * Density * .05f), Stone[6], alpha * .73f);
    }
}
