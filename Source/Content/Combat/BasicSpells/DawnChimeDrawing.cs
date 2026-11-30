using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Content.Combat.BasicSpells.DawnChimeCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>画出由窄到宽的声羽、地面掠光和随收势散落的细屑。</summary>
internal sealed class DawnChimeDrawing : IDisposable
{
    /// <summary>单个羽尖附近的像素密度和画布大小。</summary>
    private const int Density = 16, Size = 88;
    /// <summary>远景声羽的画布要容纳离地的长羽身。</summary>
    private const int GrandSize = 352;
    /// <summary>限制羽枝增长，给羽尖和收势外沿留足画布空间。</summary>
    private const float MaxGrandGain = 6f;

    /// <summary>声羽背面、暗侧、亮面和受光前沿的颜色。</summary>
    private const string Edge = "#775231", Ochre = "#B48548", Gold = "#E6BD71", Ivory = "#FFF0C8";

    /// <summary>羽身和人物脚下的两层绘制。</summary>
    private readonly PixelWorldCanvas feather, ground;
    private Vector2 direction;
    private float bodyScale;

    /// <summary>将短命画层交给本次施放回收。</summary>
    internal DawnChimeDrawing(Transform root, bool large)
    {
        int size = large ? GrandSize : Size;
        ground = new PixelWorldCanvas(root, "晓声 · 地面掠光",
            RenderSortingLayerNames.EffectsBack_3, 1, size, size, Density);
        feather = new PixelWorldCanvas(root, "晓声 · 声羽",
            RenderSortingLayerNames.EffectsTop_5, 1, size, size, Density);
    }

    /// <summary>先画同一位置的地面掠光，再画带厚度的羽身和接触后的余屑。</summary>
    internal void Draw(Vector3 origin, Vector3 tip, Vector2 bearing, float scale, float time, float travel,
        float resolvedAt, bool awakened, bool unsealed, int recovered, SpellAppearance appearance)
    {
        direction = bearing;
        bodyScale = scale;
        float last = resolvedAt < 0f ? time : resolvedAt;
        float age = resolvedAt < 0f ? 0f : time - resolvedAt;
        if (appearance.Target > 1f)
        {
            DrawGrand(origin, tip, last, age, travel, awakened, appearance);
            return;
        }
        float gather = Clamp01(last / GatherTime);
        float closing = Clamp01(age / (awakened ? .15f : EmptyTime));
        float opacity = SmoothStep(0f, 1f, gather) * (1f - closing * closing);
        float spread = Lerp(.17f, .75f, SmoothStep(0f, 1f, travel)) * (1f - closing * .88f);
        float length = Lerp(.39f, 1.13f, Max(gather * .46f, travel)) * (1f - PixelMotion.EaseOut(closing) * .70f);
        Vector2 point = tip;
        float lift = awakened ? Sin(closing * PI * .5f) * .16f : 0f;
        ground.Place(Snap(point), false);
        feather.Place(Snap(point + Vector2.up * (tip.z + lift)), false);
        ground.Clear();
        feather.Clear();
        DrawGround(spread, length, opacity, awakened ? 1f - Clamp01(age / .17f) : 0f);
        if (opacity > 0f) DrawFeather(spread, length, opacity);
        if (awakened) DrawChaff(age);
        if (unsealed) DrawBrokenSeal(age);
        if (recovered > 0) DrawRecoveredBreath(age);
        ground.Publish();
        feather.Publish();
    }

    /// <summary>把尖羽沿实际飞路舒开，左右羽枝依次挑高，触及时按结果向人物所在处回落。</summary>
    /// <param name="travel">羽尖沿真实路径行进的比例。</param>
    private void DrawGrand(Vector3 origin, Vector3 tip, float last, float age, float travel, bool awakened,
        SpellAppearance appearance)
    {
        float gather = SmoothStep(0f, 1f, Clamp01(last / GatherTime));
        float close = SmoothStep(0f, 1f, Clamp01(age / (awakened ? WakeTime : EmptyTime)));
        float gain = Min(MaxGrandGain, appearance.At(last, appearance.Seconds) - 1f);
        float gathered = Min(MaxGrandGain, appearance.Target - 1f) * gather;
        float openness = SmoothStep(0f, 1f, travel);
        float length = (.36f + .27f * gathered + Vector2.Distance(origin, tip) * .92f) * (1f - .85f * close);
        float width = (.13f + .12f * gathered + .27f * gain * openness) * (1f - .84f * close);
        float crown = (tip.z + .25f * gathered + .78f * gain * openness) * (1f - close);
        float opacity = gather * (1f - close * close);
        Vector2 point = tip;
        Vector2 centre = Vector2.one * (GrandSize * .5f);
        Vector2 axis = new(direction.x, -direction.y);
        Vector2 across = new(-axis.y, axis.x);

        Vector2 At(float back, float side, float height = 0f) =>
            centre + Density * (-axis * back + across * side - Vector2.up * height);

        ground.Place(Snap(point), false);
        feather.Place(Snap(point), false);
        ground.Clear();
        feather.Clear();
        ground.Poly(Edge, opacity * .58f, At(0f, 0f), At(length * .55f, -width),
            At(length, -width * .33f), At(length, width * .33f), At(length * .55f, width));
        ground.Bar(At(length, 0f), At(0f, 0f), 2f + 2f * openness, Gold, opacity * .7f);

        Vector2 Spine(float fraction) =>
            At(length * fraction, 0f, Lerp(tip.z * (1f - close), crown, Sin(fraction * PI)));

        const int Barbs = 9;
        for (int index = 0; index < Barbs; index++)
        {
            float opening = Clamp01(openness * 1.55f + .69f * gather - .13f * index);
            if (opening <= 0f) break;

            float fraction = .04f + index * .088f;
            float span = width * Sin(fraction * PI) * opening;
            Vector2 root = Spine(fraction);
            Vector2 next = Spine(fraction + .12f);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 shoulder = At(length * (fraction + .13f), side * span * .76f,
                    crown * Lerp(.58f, .88f, opening) * Sin(fraction * PI));
                Vector2 barb = At(length * (fraction + .24f), side * span, crown * .27f);
                Vector2 notch = Vector2.Lerp(barb, next, .31f) + Vector2.up * (2f + 3f * opening);
                feather.Poly(Edge, opacity, root, shoulder, barb, notch, next);
                feather.Poly(side < 0 ? Ochre : Gold, opacity, root, shoulder, barb, next);
                feather.Bar(root, shoulder, 2f + opening * 2f, Ivory, opacity * .90f);
            }
            feather.Bar(root, next, 3f + gain * .7f, Ivory, opacity);
        }

        if (awakened) DrawWakeArch(age, gain);
        ground.Publish();
        feather.Publish();
    }

    public void Dispose()
    {
        ground.Dispose();
        feather.Dispose();
    }

    /// <summary>每个真实醒点撑起一道羽拱，外翼先折向地面，最后才落下拱顶。</summary>
    /// <param name="age">确认该人物醒来后经过的世界秒数。</param>
    /// <param name="gain">接触时已展开的巨相增量。</param>
    private void DrawWakeArch(float age, float gain)
    {
        float rise = PixelMotion.EaseOut(Clamp01(age / .14f));
        float span = Min(8.1f, 6.45f + .28f * gain) * rise;
        float height = (3.55f + .32f * gain) * rise;
        // 羽拱转面迎光，横边与离地高度沿不同方向展开。
        Vector2 axis = new Vector2(direction.y * .34f, -1f).normalized;
        Vector2 across = new(-axis.y, axis.x);
        Vector2 centre = Vector2.one * (GrandSize * .5f);

        Vector2 At(float fore, float side, float lift = 0f) =>
            centre + Density * (axis * fore + across * side - Vector2.up * lift);

        float Rim(float position) => height * (.17f + .83f * Cos(position * PI * .5f));

        const int Feathers = 10;
        for (int index = 0; index < Feathers; index++)
        {
            float left = (2f * index / Feathers) - 1f;
            float right = (2f * (index + 1) / Feathers) - 1f;
            float middle = (left + right) * .5f;
            float foldStart = .21f + .16f * (1f - Abs(middle));
            float progress = Clamp01((age - foldStart) / (GrandWakeTime - .05f - foldStart));
            float fold = SmoothStep(0f, 1f, progress);
            float opacity = rise * (1f - progress * progress);
            if (opacity <= 0f) continue;

            float reach = span * (1f + .18f * fold);
            float drift = .65f * fold;
            float raised = 1f - fold;
            float high = Rim(middle) * raised;
            float depth = (1.25f + 1.15f * Abs(middle)) * rise;
            float landing = 1.54f * rise + drift;
            Vector2 rimLeft = At(-depth + drift, left * reach, Rim(left) * raised);
            Vector2 rimRight = At(-depth + drift, right * reach, Rim(right) * raised);
            Vector2 chine = At(-.17f * rise + drift, middle * reach, high * .94f);
            Vector2 edge = At(landing, middle * reach * 1.07f, high * .31f);
            Vector2 serration = At(.48f * rise + drift,
                Lerp(middle, right, .78f) * reach, high * .59f);
            Vector2 thickness = Vector2.up * (2f + 3f * raised);

            ground.Poly(Edge, opacity * .70f, At(-depth + drift, left * reach),
                At(-depth + drift, right * reach), At(landing, middle * reach * 1.07f),
                At(.30f * rise + drift, left * reach));
            ground.Bar(At(.14f + drift, middle * reach), At(.61f * rise + drift, middle * reach * 1.07f),
                2f, Gold, opacity * (.33f + .42f * fold));
            float strike = Sin(PI * SmoothStep(0f, 1f, Clamp01((progress - .48f) / .49f)));
            ground.Poly(Ivory, strike * opacity, At(landing, left * reach),
                At(landing + .44f, middle * reach * 1.07f), At(landing, right * reach),
                At(landing - .22f, middle * reach));
            feather.Poly(Edge, opacity, rimLeft, rimRight, serration, edge, chine + thickness);
            feather.Poly(Ochre, opacity, rimLeft, chine, edge, chine + thickness);
            feather.Poly(Gold, opacity, rimLeft, rimRight, serration, edge, chine);
            feather.Bar(rimLeft, rimRight, 4f, Ivory, opacity);
            feather.Bar(chine, edge, 3f, Ivory, opacity * .87f);
        }
    }

    /// <summary>确实破禁后，两截横线从声羽触点上方断开。</summary>
    /// <param name="age">确认醒来后经过的世界秒数。</param>
    private void DrawBrokenSeal(float age)
    {
        float progress = Clamp01(age / .22f);
        float gap = Lerp(.05f, .60f, PixelMotion.EaseOut(progress));
        float rise = .58f + progress * .16f;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 inner = Pixel(-.1f, side * gap, rise);
            Vector2 outer = Pixel(-.1f, side * (gap + .29f), rise - .09f);
            feather.Bar(inner, outer, 2f, Ivory, 1f - progress);
        }
    }

    /// <summary>体力确实回复才从醒者身旁升起两道短光。</summary>
    /// <param name="age">确认醒来后经过的世界秒数。</param>
    private void DrawRecoveredBreath(float age)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            float progress = Clamp01((age - (side > 0 ? .04f : 0f)) / .20f);
            float rise = .17f + .61f * progress;
            Vector2 lower = Pixel(-.12f, side * .31f, rise);
            Vector2 upper = Pixel(-.12f, side * .25f, rise + .24f);
            feather.Bar(lower, upper, 1.5f, Gold, Sin(progress * PI));
        }
    }

    /// <summary>投下一束短而低的暖光，接触时略亮一拍。</summary>
    /// <param name="spread">羽身当前的半宽。</param>
    /// <param name="length">羽身当前的长度。</param>
    /// <param name="opacity">羽身当前的显色程度。</param>
    /// <param name="contact">从实际接触起衰减的光。</param>
    private void DrawGround(float spread, float length, float opacity, float contact)
    {
        float width = (spread + contact * .25f) * .57f;
        ground.Poly(Gold, opacity * .19f + contact * .16f,
            Pixel(.15f, 0f), Pixel(-.19f, -width), Pixel(-length, -.12f),
            Pixel(-length - .18f, .04f), Pixel(-.25f, width));
        ground.Bar(Pixel(-.45f, .03f), Pixel(.04f, .03f), .69f * bodyScale,
            Ivory, opacity * .13f + contact * .21f);
    }

    /// <summary>以弯曲的实色前沿围住浅金亮面，让后缘的短齿收向同一处。</summary>
    /// <param name="spread">羽身当前的半宽。</param>
    /// <param name="length">羽身当前的长度。</param>
    /// <param name="opacity">当前的显色程度。</param>
    private void DrawFeather(float spread, float length, float opacity)
    {
        Vector2 At(float back, float side, float rise = 0f) =>
            Pixel(-back * length, side * spread, rise * spread);

        feather.Poly(Edge, opacity,
            At(0f, -.02f, .60f), At(.12f, -.58f, .58f), At(.38f, -1f, .46f),
            At(.66f, -.78f, .24f), At(.55f, -.53f, .18f), At(.87f, -.46f, .04f),
            At(.70f, -.28f), At(1f, -.06f), At(.77f, .16f), At(.90f, .35f, -.03f),
            At(.60f, .34f), At(.69f, .70f, -.13f), At(.38f, .82f, -.04f), At(.12f, .47f, .24f));
        feather.Poly(Ochre, opacity,
            At(.06f, -.10f, .61f), At(.34f, -.82f, .41f), At(.56f, -.67f, .27f),
            At(.47f, -.37f, .17f), At(.85f, -.08f), At(.60f, .18f),
            At(.62f, .57f, -.06f), At(.39f, .74f, -.05f), At(.13f, .44f, .26f));
        feather.Poly(Gold, opacity,
            At(.05f, -.04f, .64f), At(.17f, -.58f, .61f), At(.42f, -.89f, .43f),
            At(.32f, -.51f, .34f), At(.57f, -.30f, .14f), At(.38f, -.05f, .24f),
            At(.57f, .55f, -.04f), At(.34f, .69f, .01f), At(.14f, .39f, .31f));
        feather.Poly(Ivory, opacity,
            At(.06f, .01f, .66f), At(.15f, -.51f, .60f), At(.32f, -.72f, .53f),
            At(.25f, -.34f, .53f), At(.19f, -.03f, .52f), At(.35f, .46f, .22f),
            At(.36f, .60f, .07f), At(.17f, .38f, .35f));
    }

    /// <summary>从前沿两侧错时抖落细屑，贴着实际触点短暂浮起再暗下。</summary>
    /// <param name="age">确认醒来后经过的世界秒数。</param>
    private void DrawChaff(float age)
    {
        for (int index = 0; index < 6; index++)
        {
            float drift = Clamp01((age - index * .012f) / (WakeTime - index * .012f));
            if (age < index * .012f) continue;
            float side = (index % 2 == 0 ? -1f : 1f) * Lerp(.29f + index * .043f, .64f + index * .047f, drift);
            Vector2 spot = Pixel(-.26f + drift * (.34f + index * .043f), side,
                .07f + drift * (.25f + index * .034f) - drift * drift * .24f);
            feather.Box(Floor(spot.x), Floor(spot.y), index < 2 ? 2 : 1, 1,
                index % 3 == 0 ? Ivory : Gold, 1f - drift);
        }
    }

    /// <summary>将沿来向、横向和高度的局部位置投到俯视画布。</summary>
    /// <param name="along">沿送羽方向的偏移。</param>
    /// <param name="side">与送羽方向垂直的偏移。</param>
    /// <param name="rise">比当前画布中心高出的距离。</param>
    private Vector2 Pixel(float along, float side, float rise = 0f)
    {
        Vector2 across = new(-direction.y, direction.x * .62f);
        Vector2 offset = direction * along + across * side + Vector2.up * rise;
        return Vector2.one * (Size * .5f) + new Vector2(offset.x, -offset.y) * (Density * bodyScale);
    }

    /// <summary>将画层贴到整像素位置，保留清楚的边缘。</summary>
    /// <param name="point">画布中心的地图投影位置。</param>
    private static Vector2 Snap(Vector2 point) =>
        new Vector2(Round(point.x * Density), Round(point.y * Density)) / Density;
}
