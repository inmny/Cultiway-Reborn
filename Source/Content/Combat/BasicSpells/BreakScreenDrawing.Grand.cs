using System.Collections.Generic;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class BreakScreenDrawing
{
    /// <summary>将外观倍率换算为钢楔展开量，放大到八倍时用足本术的画布。</summary>
    /// <param name="scale">当前外观倍率。</param>
    private static float GrandSize(float scale) => Clamp(scale - 1f, 0f, 7f);

    /// <summary>投影先展开，钢面随后翻到正面，顶脊比两肩更迟合拢。</summary>
    /// <param name="progress">聚楔进度。</param>
    private void GatherGrand(float progress)
    {
        float spread = GrandSize(appearance.At(progress * BreakScreenCast.GatherTime, appearance.Seconds));
        float turn = SmoothStep(0f, 1f, InverseLerp(.13f, .86f, progress));
        GrandShadow(3.5f + spread * 10.5f, .6f * SmoothStep(0f, 1f, InverseLerp(0f, .65f, progress)));
        if (turn <= 0f) return;

        float height = topHeight + (0.5f + spread * .3f) * (1f - progress * progress);
        Vector2 tip = PixelAt(centre, height);
        GrandPlates(tip, spread, turn, 0f, false, 1f);
        GrandWedge(tip, spread, turn, 0f, false, 1f);
    }

    /// <summary>主体沿触点收窄，余屑从实际受力处散出。空收时钢面向楔尖折入。</summary>
    /// <param name="progress">收束进度。</param>
    /// <param name="contacts">实际扣除屏障容量的位置和数值。</param>
    private void SettleGrand(float progress, IReadOnlyList<(Vector3 Point, float Absorbed)> contacts)
    {
        float spread = GrandSize(appearance.At(BreakScreenCast.GatherTime, appearance.Seconds));
        bool hit = contacts.Count > 0;
        float fold = SmoothStep(0f, 1f, InverseLerp(hit ? .22f : .06f, .76f, progress));
        float fade = 1f - SmoothStep(0f, 1f, InverseLerp(.38f, .93f, progress));
        GrandShadow((8f + spread * 10.5f) * (1f - .82f * fold), .56f * (1f - progress));
        if (fade > 0f)
        {
            Vector2 tip = hit ? PixelAt(contacts[0].Point, contacts[0].Point.z) :
                PixelAt(centre, Lerp(EmptyHeight, 1.12f, fold));
            GrandPlates(tip, spread, 1f, progress, hit, fade);
            GrandWedge(tip, spread, 1f - .78f * fold, hit ? progress : 0f, hit && progress < .37f, fade);
        }

        for (int index = 0; index < contacts.Count; index++)
        {
            var (point, absorbed) = contacts[index];
            Vector2 at = PixelAt(point, point.z);
            float load = Clamp01(absorbed / BreakScreenCast.Force);
            Crush(at, progress, load, unchecked(seed + index * 4099));
            GrandShards(at, progress, spread, load, unchecked(seed + index * 8191));
        }
    }

    /// <summary>从两翼向地面点选处折入的钢面投影，亮边随收束退回中线。</summary>
    /// <param name="span">投影半宽，单位为像素。</param>
    /// <param name="opacity">投影深浅。</param>
    private void GrandShadow(float span, float opacity)
    {
        Vector2 c = Vector2.one * (shadowSize * .5f);
        float depth = span * .24f;
        ground.Poly(Shade, opacity, c + new Vector2(-span, -depth * .21f),
            c + new Vector2(-span * .62f, -depth), c + new Vector2(span * .71f, -depth * .89f),
            c + new Vector2(span, depth * .12f), c + new Vector2(span * .48f, depth * .68f),
            c + new Vector2(0f, depth), c + new Vector2(-span * .48f, depth * .63f));
        ground.Bar(c + new Vector2(-span * .72f, -depth * .34f), c, 2.3f, Tin, opacity);
        ground.Bar(c, c + new Vector2(span * .72f, -depth * .34f), 2.3f, Tin, opacity);
    }

    /// <summary>把楔身两肩展成带接缝的长板列。抵幕后接缝从触点向两端逐片翻开，再折向楔尖。</summary>
    /// <param name="tip">点选通路的楔尖，抵幕时取第一处真实触点。</param>
    /// <param name="spread">外观展开量。</param>
    /// <param name="turn">钢面翻开程度。</param>
    /// <param name="settle">下压后的收束进度。</param>
    /// <param name="hit">是否抵过敌幕。</param>
    /// <param name="opacity">钢板的可见度。</param>
    private void GrandPlates(Vector2 tip, float spread, float turn, float settle, bool hit, float opacity)
    {
        float span = (10f + spread * 14.2f) * turn;
        float height = (8f + spread * 9f) * turn;
        for (int index = 2; index >= 0; index--)
        {
            float opening = hit ? SmoothStep(0f, 1f, InverseLerp(.09f + index * .085f, .33f + index * .085f, settle)) : 0f;
            float returnIn = SmoothStep(0f, 1f, InverseLerp(.43f + index * .04f, .81f + index * .04f, settle));
            float lower = span * (.16f + index * .285f);
            float upper = lower + span * .30f;
            float shift = opening * span * .04f;
            float width = (upper - lower) * (1f - .76f * returnIn);
            float anchor = (lower + shift) * (1f - .87f * returnIn);
            float lift = height * (.54f + index * .15f - opening * .46f + returnIn * .18f);
            float rise = height * (.74f - index * .12f) * (1f - .73f * opening + .14f * returnIn);
            float alpha = opacity * (1f - .55f * returnIn);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 near = tip + new Vector2(side * anchor, -lift);
                Vector2 edge = near + new Vector2(side * width, rise * .19f);
                Vector2 far = edge + new Vector2(side * width * .12f, -rise);
                Vector2 ridge = near + new Vector2(side * width * .24f, -rise * 1.07f);
                Vector2 seam = Vector2.Lerp(near, edge, .54f);
                air.Poly(Rim, alpha, near, edge + Vector2.down * 3f, far, ridge);
                air.Poly(Steel, alpha, near, seam, Vector2.Lerp(ridge, far, .45f), ridge);
                air.Poly(Bevel, alpha, seam, edge, far, Vector2.Lerp(ridge, far, .45f));
                air.Bar(ridge, far, 2.5f, Tin, alpha);
                air.Bar(near, edge, 2f, hit && opening is > .05f and < .8f ? Silver : Face, alpha);
                air.Bar(Vector2.Lerp(near, ridge, .35f), Vector2.Lerp(seam, far, .34f), 1.3f, Face, alpha);
            }
        }
    }

    /// <summary>将来势和抵幕连成整幅宽折面。两侧厚钢面沿斜筋把压力送到实际楔尖，受力后从尖端开缝。</summary>
    /// <param name="tip">实际压点在空中画布的位置。</param>
    /// <param name="spread">外观展开量。</param>
    /// <param name="turn">钢面翻开程度。</param>
    /// <param name="settle">抵幕后的收束进度，空收时为零。</param>
    /// <param name="loaded">当前是否顶住实际屏障。</param>
    /// <param name="opacity">钢楔可见度。</param>
    private void GrandWedge(Vector2 tip, float spread, float turn, float settle, bool loaded, float opacity)
    {
        float width = Lerp(4f, 12f + spread * 17f, turn);
        float depth = Lerp(5f, 13f + spread * 15f, turn * turn);
        float split = SmoothStep(0f, 1f, InverseLerp(.04f, .39f, settle));
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 At(float x, float y) => tip + new Vector2(
                side * (x + split * .12f * y) * width,
                -y * depth + split * x * (side < 0 ? .32f : .22f) * depth);
            Vector2 inner = At(.02f, .02f), neck = At(.10f, .27f), shoulder = At(.77f, .36f),
                outside = At(1f, .57f), cap = At(.94f, .80f), rib = At(.49f, .91f),
                crown = At(.025f, 1f), hinge = At(.025f, .65f);
            air.Poly(Rim, opacity, inner, neck, shoulder, outside, cap, rib, crown, hinge);
            air.Poly(side < 0 ? Face : Steel, opacity, inner, neck, shoulder, outside, rib, hinge);
            air.Poly(Bevel, opacity, outside, cap, rib, crown, hinge);
            air.Poly(Steel, opacity, hinge, At(.35f, .67f), At(.89f, .59f), rib);
            air.Poly(loaded ? Silver : Tin, opacity, inner, At(.22f, .32f), At(.86f, .57f),
                At(.79f, .63f), At(.17f, .37f));
            air.Bar(crown, rib, 2.4f, Tin, opacity);
            air.Bar(rib, cap, 2.4f, Tin, opacity);
            air.Bar(hinge, inner, 2.2f, loaded ? Silver : Tin, opacity);
            for (int index = 1; index <= FloorToInt(1f + spread * turn * .58f); index++)
            {
                float across = .19f + index * .13f;
                float rise = .24f + across * .2f;
                air.Bar(At(across, rise), At(across + .10f, rise + .15f), 1.3f, Rim, opacity);
            }
        }
    }

    /// <summary>将加大的锡片沿实际触点两侧甩出，再逐片折落。</summary>
    /// <param name="at">屏障受力点。</param>
    /// <param name="progress">收束进度。</param>
    /// <param name="spread">外观展开量。</param>
    /// <param name="load">本次实际扣除的容量比例。</param>
    /// <param name="contactSeed">触点的固定种子。</param>
    private void GrandShards(Vector2 at, float progress, float spread, float load, int contactSeed)
    {
        int count = FloorToInt(spread * (1f + load));
        for (int index = 0; index < count; index++)
        {
            float side = index % 2 == 0 ? -1f : 1f;
            float noise = PixelMotion.Noise(contactSeed, index);
            float age = InverseLerp(.18f * noise, .66f + noise * .34f, progress);
            if (age >= 1f) continue;

            Vector2 point = at + new Vector2(side * age * (9f + spread * (2f + 3f * noise)),
                age * (age - .75f) * (13f + spread * 8f));
            float span = (2f + spread * noise * .7f) * (1f - age * .62f);
            Vector2 edge = new(side * span, span * (age - .5f));
            air.Poly(index % 3 == 0 ? Silver : Tin, 1f - age, point - edge,
                point - Vector2.up * span * .48f, point + edge, point + Vector2.up * span * .27f);
        }
    }
}
