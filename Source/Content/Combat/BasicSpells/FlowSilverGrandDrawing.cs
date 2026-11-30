using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.FlowSilverCast;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class FlowSilverDrawing
{
    /// <summary>卷脊依次塌回银带的余势时间和从暗到亮的折面材料色。</summary>
    internal const float GrandFade = .79f;
    private const int GrandCanvasSide = 640, Pleats = 16;
    private const string DeepSilver = "#39455C", BlueSilver = "#637D98", PaleSilver = "#BACDD7";

    /// <summary>宽影和竖起的金属褶各用一层，给原术的小银带留出读点。</summary>
    private PixelWorldCanvas grandBed, grandSheet;

    /// <summary>巨相和原术共用像素密度。更大的画布容纳片面和离地折脊。</summary>
    private void CreateGrandDrawing(Transform root)
    {
        grandBed = new PixelWorldCanvas(root, "流银巨相 · 展底", RenderSortingLayerNames.Objects_4, -109,
            GrandCanvasSide, GrandCanvasSide, Density);
        grandSheet = new PixelWorldCanvas(root, "流银巨相 · 卷脊", RenderSortingLayerNames.Objects_4, -68,
            GrandCanvasSide, GrandCanvasSide, Density);
    }

    /// <summary>银面从带头向来路展开长尾，再沿横向卷起折脊。触点确定后，银面向带头收回。</summary>
    /// <param name="pose">本路实际带头的姿态。</param>
    /// <param name="at">本路施放以来的世界秒数。</param>
    private void DrawGrand(in RibbonPose pose, float at)
    {
        grandBed.Place(canvasCentre, false);
        grandSheet.Place(canvasCentre, false);
        grandBed.Clear();
        grandSheet.Clear();

        float clock = stoppedAt >= 0f ? stoppedAt : at;
        float fade = stoppedAt >= 0f ? Mathf.Clamp01((at - stoppedAt) / GrandFade) : 0f;
        float swell = Mathf.Min(12f, ribbonAppearance.At(clock, ribbonAppearance.Seconds)) - 1f;
        float opening = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(clock / OpenAt));
        float travelled = Vector2.Distance(origin, pose.Tip);
        float length = travelled + swell * .97f * opening;
        float breadth = (.28f + swell * .47f) * opening;
        float lift = swell * 1.30f * opening;
        float opacity = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(swell)) * (1f - fade * fade);
        if (opacity > 0f && length > 0f)
        {
            DrawPleats(pose.Tip, at, fade, length, breadth, lift, opacity);
            if (confirmedHit) DrawGrandFragments(at - stoppedAt, lift);
        }

        grandBed.Publish();
        grandSheet.Publish();
    }

    /// <summary>沿横向铺出一串有底面、竖折和回卷上沿的银褶，再给相邻折面一条移动的亮纹。</summary>
    /// <param name="tip">实际带头。放大的片面向带头后方铺开。</param>
    /// <param name="at">推进面上明暗时使用的时钟。</param>
    /// <param name="fade">挡停或命中后的收束进度。</param>
    /// <param name="length">银面沿来路伸展的长度。</param>
    /// <param name="breadth">银面横向的半宽。</param>
    /// <param name="lift">卷脊最高处的离地量。</param>
    /// <param name="opacity">当前整体可见度。</param>
    private void DrawPleats(Vector2 tip, float at, float fade, float length, float breadth, float lift, float opacity)
    {
        var previous = PleatAt(tip, 0, at, fade, length, breadth, lift);
        for (int index = 1; index <= Pleats; index++)
        {
            var current = PleatAt(tip, index, at, fade, length, breadth, lift);
            bool brightFold = index % 2 == 0;
            grandBed.Poly(brightFold ? DeepSilver : Shadow, opacity * .78f,
                previous.Tail, current.Tail, current.Foot, previous.Foot);
            grandSheet.Poly(brightFold ? Silver : BlueSilver, opacity,
                previous.Tail, current.Tail, current.Ridge, previous.Ridge);
            grandSheet.Poly(brightFold ? Rim : PaleSilver, opacity,
                previous.Ridge, current.Ridge, current.Lip, previous.Lip);
            grandSheet.Poly(brightFold ? DeepSilver : Edge, opacity,
                previous.Lip, current.Lip, current.Foot, previous.Foot);

            float glint = .53f + .28f * Mathf.Sin(13f * at - index * .72f);
            grandSheet.Bar(Vector2.Lerp(previous.Ridge, previous.Lip, glint),
                Vector2.Lerp(current.Ridge, current.Lip, glint), brightFold ? 3.2f : 1.6f,
                brightFold ? Rim : Silver, opacity * .90f);
            grandSheet.Bar(current.Tail, Vector2.Lerp(current.Tail, current.Ridge, .75f),
                brightFold ? 2.3f : 1f, Heel, opacity);
            previous = current;
        }
    }

    /// <summary>横向折脊高低交错，中心先拱起，两翼随后翻出。收势从两翼向中间落低。</summary>
    /// <param name="tip">该路银带的真实带头。</param>
    /// <param name="index">当前横向折脊编号。</param>
    /// <param name="at">本路施放以来的世界秒数。</param>
    /// <param name="fade">收束阶段已经经过的比例。</param>
    /// <param name="length">银面沿行程的长度。</param>
    /// <param name="breadth">银面横向的半宽。</param>
    /// <param name="lift">卷脊的最大高度。</param>
    private (Vector2 Tail, Vector2 Foot, Vector2 Ridge, Vector2 Lip) PleatAt(
        Vector2 tip, int index, float at, float fade, float length, float breadth, float lift)
    {
        float across = 2f * index / Pleats - 1f;
        float wing = Mathf.Abs(across);
        float tilt = Mathf.Sin(16f * at - 4.5f * wing);
        float collapse = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(fade * (1f + .55f * wing)));
        float rise = lift * Mathf.Pow(Mathf.Max(0f, 1f - wing * wing), .72f) * (1f - collapse);
        rise *= index % 2 == 0 ? .87f + .13f * tilt : .62f + .14f * tilt;
        float width = across * breadth * (1f - .62f * collapse);
        float leading = .06f + .27f * wing * wing;
        Vector2 foot = tip - forward * (length * leading) + side * width;
        float trailing = Mathf.Lerp(.97f - .22f * wing, leading + .04f, collapse);
        Vector2 tail = tip - forward * (length * trailing) + side * (width * .56f);
        Vector2 ridge = Vector2.Lerp(tail, foot, .69f + .10f * tilt);
        Vector2 lip = Vector2.Lerp(ridge, foot, .73f);
        return (GrandPixel(tail), GrandPixel(foot), GrandPixel(ridge, rise), GrandPixel(lip, rise * .59f));
    }

    /// <summary>只从扣血触点迸出一把高处银片，逐一落回贴地银面。</summary>
    /// <param name="age">自这条银带停在真实触点以来的时间。</param>
    /// <param name="lift">接触前的卷脊高度。</param>
    private void DrawGrandFragments(float age, float lift)
    {
        for (int index = 0; index < 12; index++)
        {
            float flight = Mathf.Clamp01(age / (.30f + .02f * index));
            if (flight >= 1f) continue;
            float scatter = (index - 5.5f) * .37f;
            Vector2 point = (Vector2)contact + (side * scatter - forward * (1f + .12f * index)) * flight;
            float height = lift * (1f - .035f * index) * 4f * flight * (1f - flight);
            Vector2 centre = GrandPixel(point, height);
            Vector2 edge = new(2.2f + index % 3, -1.4f + index % 4);
            grandSheet.Poly(index % 3 == 0 ? Rim : PaleSilver, 1f - flight,
                centre - edge, centre + edge * .7f, centre + new Vector2(2f, 2.5f));
        }
    }

    /// <summary>把地面点和离地高度换到银潮共用的原版像素坐标。</summary>
    /// <param name="point">真正的地图平面位置。</param>
    /// <param name="height">可见折面在该位置的高度。</param>
    private Vector2 GrandPixel(Vector2 point, float height = 0f) =>
        new(GrandCanvasSide * .5f + (point.x - canvasCentre.x) * Density,
            GrandCanvasSide * .5f - (point.y + height - canvasCentre.y) * Density);
}
