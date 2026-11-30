using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.FishLeapCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>以真实起跳、飞行和落岸脚点画出向两翼翻卷的巨相水唇。</summary>
internal sealed partial class FishLeapDrawing
{
    /// <summary>水唇与贴地湿纹共用的画布尺寸与每格像素数。</summary>
    private const int WakeSize = 640;
    private const float WakeDensity = 12f;

    /// <summary>贴地的水影和抬升的水瓣分别画在人物前后。</summary>
    private PixelWorldCanvas wakeGround, wakeCrest;

    /// <summary>上次巨相已经绘制的世界时刻。</summary>
    private float wakeDrawnAt = -1f;

    /// <summary>巨相画布沿用原术路线的实际中点。</summary>
    private void CreateGrandDrawing(Transform root)
    {
        wakeGround = new PixelWorldCanvas(root, "鱼跃 · 双翼水影", RenderSortingLayerNames.Objects_4,
            -109, WakeSize, WakeSize, WakeDensity);
        wakeGround.Place(drawingCenter, false);
        if (returning) return;
        wakeCrest = new PixelWorldCanvas(root, "鱼跃 · 翻岸水唇", RenderSortingLayerNames.EffectsTop_5,
            0, WakeSize, WakeSize, WakeDensity);
        wakeCrest.Place(drawingCenter, false);
    }

    /// <summary>从水面收紧起势，跟随走过的路线抬起水翼，落岸后由内向外逐段拍平。</summary>
    /// <param name="look">配方指定的增长和最终体量。</param>
    private void DrawGrandWake(SpellAppearance look)
    {
        if (wakeDrawnAt == time) return;
        wakeDrawnAt = time;
        wakeGround.Clear();
        wakeCrest.Clear();
        Vector2 side = new(-forward.y, forward.x);
        float recovery = landedAt < 0f ? 0f : Mathf.Clamp01((time - landedAt) / Recovery);
        float flight = launchedAt < 0f ? 0f : Mathf.Clamp01((time - launchedAt) / flightTime);
        float windup = Mathf.Clamp01(time / Windup);
        float launch = launchedAt < 0f ? .36f * windup : .42f + .58f * PixelMotion.EaseOut(flight);
        float swell = Mathf.Min(12f, look.At(time, look.Seconds));
        Vector2 centre = Vector2.Lerp(origin, foot, .72f);
        float halfWidth = (.35f + .96f * launch) * swell;
        float liftHeight = launchedAt < 0f ? 0f : WakeDensity * swell * (.24f + .62f * launch);
        const int segments = 16;
        if (launchedAt < 0f) DrawWakeGather(side, windup, Mathf.Min(12f, look.Target));
        for (int wing = -1; wing <= 1; wing += 2)
        for (int index = 0; index < segments; index++)
        {
            float inner = index / (float)segments, outer = (index + 1) / (float)segments;
            float foldAway = Mathf.Clamp01((recovery - inner * .30f) / .70f);
            float opacity = (1f - foldAway * foldAway) * launch;
            float thickness = (.19f + .56f * (1f - inner)) * swell * (.64f + .36f * foldAway);
            Vector2 root = WakeRoot(centre, side, wing, inner, halfWidth, swell);
            Vector2 edge = WakeRoot(centre, side, wing, outer, halfWidth, swell);
            Vector2 swept = new(-forward.x, forward.y);
            Vector2 runout = swept * (thickness * WakeDensity);
            Vector2 foamRoot = Vector2.Lerp(root, root + runout, foldAway * .72f);
            Vector2 foamEdge = Vector2.Lerp(edge, edge + runout, foldAway * .72f);
            wakeGround.Poly(WaterEdge, .84f * opacity, root, edge, edge + runout, root + runout);
            wakeGround.Poly(Water, .62f * opacity, root, edge, edge + runout * .72f, root + runout * .52f);
            wakeGround.Bar(foamRoot, foamEdge, 2f + 3f * foldAway, Rim, .84f * opacity);
            if (landedAt >= 0f)
            {
                float survivingFoam = Mathf.Sin(Mathf.PI * Mathf.Sqrt(recovery)) * (.85f - .37f * inner);
                wakeGround.Bar(root + runout * .94f, edge + runout * .94f, 2.5f + 3f * survivingFoam,
                    Glint, survivingFoam);
            }

            float rootHeight = CrestProfile(inner) * liftHeight * (1f - foldAway);
            float edgeHeight = CrestProfile(outer) * liftHeight * (1f - foldAway);
            Vector2 rootCrown = root + new Vector2(forward.x * rootHeight * .34f, -rootHeight);
            Vector2 edgeCrown = edge + new Vector2(forward.x * edgeHeight * .34f, -edgeHeight);
            Vector2 crestBend = new(forward.x, -forward.y);
            Vector2 rootCurl = rootCrown + crestBend * (.45f + rootHeight * .24f) + Vector2.up * (rootHeight * .24f);
            Vector2 edgeCurl = edgeCrown + crestBend * (.45f + edgeHeight * .24f) + Vector2.up * (edgeHeight * .24f);
            if (launchedAt < 0f) continue;
            wakeCrest.Poly(WaterEdge, opacity, root, edge, edgeCrown, rootCrown);
            wakeCrest.Poly(Water, opacity, Vector2.Lerp(root, rootCrown, .25f), Vector2.Lerp(edge, edgeCrown, .20f),
                edgeCrown, rootCrown);
            Vector2 belly = new(-forward.x, forward.y);
            belly *= WakeDensity * swell * (.28f - .18f * inner) * (1f - foldAway);
            wakeCrest.Poly("#286E99", opacity * .88f, root, edge, edgeCrown + belly, rootCrown + belly);
            wakeCrest.Poly(Water, opacity, rootCrown + belly, edgeCrown + belly, edgeCrown, rootCrown);
            wakeCrest.Poly(Rim, opacity, rootCrown, edgeCrown, edgeCurl, rootCurl);
            wakeCrest.Poly("#ECFFF6", opacity, rootCrown, edgeCrown,
                Vector2.Lerp(edgeCrown, edgeCurl, .48f), Vector2.Lerp(rootCrown, rootCurl, .62f));
            wakeCrest.Bar(rootCrown, edgeCrown, 3.4f, Glint, opacity);
            float drift = PixelMotion.Noise(seed, index + (wing + 1) * segments);
            Vector2 ribbonStart = Vector2.Lerp(root, edge, .25f + .5f * drift);
            Vector2 ribbonCrest = Vector2.Lerp(rootCrown, edgeCrown, .30f + .5f * drift);
            wakeCrest.Bar(Vector2.Lerp(ribbonStart, ribbonCrest, .26f), ribbonCrest,
                1.1f + drift * 2.5f, Rim, opacity * .61f);
            Vector2 spray = Vector2.Lerp(rootCurl, edgeCurl, drift) -
                Vector2.up * (rootHeight * .19f + 2f) + runout * (foldAway * .55f);
            wakeCrest.Box(spray.x, spray.y, 2f + drift * 2f, 2f, Glint, opacity);
            if (index % 3 != 1)
            {
                Vector2 bead = Vector2.Lerp(rootCrown, edgeCrown, drift) + Vector2.up * (4f + 4f * drift);
                wakeCrest.Box(bead.x, bead.y, 2.2f + drift * 2f, 2.4f, Glint, opacity);
            }
        }
        wakeGround.Publish();
        wakeCrest.Publish();
    }

    /// <summary>中段实际触水后，以贴地低沫交代回水和第二次起跳之间的距离。</summary>
    /// <param name="look">本次鱼跃的水翼规模。</param>
    private void DrawGrandReturn(SpellAppearance look)
    {
        if (wakeDrawnAt == time) return;
        wakeDrawnAt = time;
        wakeGround.Clear();
        if (IsShallow(TileAt(map, foot)))
        {
            float settle = landedAt < 0f ? 0f : Mathf.Clamp01((time - landedAt) / ReturnRecovery);
            float span = Mathf.Min(12f, look.Target) * (.23f + settle * .23f);
            Vector2 side = new(-forward.y, forward.x);
            Vector2 centre = WakePixel(foot);
            for (int wing = -1; wing <= 1; wing += 2)
            {
                Vector2 shoulder = WakePixel(foot + side * (wing * span * .53f) - forward * (.65f + settle));
                Vector2 tip = WakePixel(foot + side * (wing * span) - forward * (1.4f + settle));
                Vector2 root = WakePixel(foot - forward * .63f);
                wakeGround.Poly(Water, .82f * (1f - settle), centre, shoulder, tip, root);
                wakeGround.Bar(centre, shoulder, 5f, Glint, .88f * (1f - settle));
                wakeGround.Bar(shoulder, tip, 3f, Rim, .80f * (1f - settle));
            }
        }
        wakeGround.Publish();
    }

    /// <summary>起跳前从两侧把浅水收向脚下，横纹越靠近脚点越短越亮。</summary>
    /// <param name="side">路线的横向。</param>
    /// <param name="windup">收身进度。</param>
    /// <param name="size">完整水唇的规模。</param>
    private void DrawWakeGather(Vector2 side, float windup, float size)
    {
        for (int wing = -1; wing <= 1; wing += 2)
        for (int row = 1; row <= 5; row++)
        {
            float reach = size * (.14f + .13f * row) * (1f - .42f * windup);
            Vector2 root = origin - forward * (reach * .38f);
            Vector2 far = WakePixel(root + side * (wing * reach));
            Vector2 near = WakePixel(root + side * (wing * reach * .40f) + forward * (reach * .31f));
            wakeGround.Bar(far, near, 4f, WaterEdge, windup * .82f);
            wakeGround.Bar(Vector2.Lerp(far, near, .27f), near, 1.8f, Rim, windup * .78f);
        }
    }

    /// <summary>翼端向来路弯回，使水面留下宽底和前突的中央水舌。</summary>
    /// <param name="centre">贴着真实位移的水唇中心。</param>
    /// <param name="side">横向。</param>
    /// <param name="wing">左右翼的符号。</param>
    /// <param name="across">从中央到翼端的位置比例。</param>
    /// <param name="halfWidth">单翼展幅。</param>
    /// <param name="swell">这一拍的实际水唇规模。</param>
    private Vector2 WakeRoot(Vector2 centre, Vector2 side, int wing, float across, float halfWidth, float swell) =>
        WakePixel(centre + side * (wing * across * halfWidth) - forward * (across * across * swell * .58f));

    /// <summary>中央先起厚脊，翼端比翼肩更早贴回水面。</summary>
    /// <param name="across">从中央到翼端的位置比例。</param>
    private static float CrestProfile(float across) =>
        Mathf.Lerp(.57f, .08f, across) + .54f * Mathf.Sin(across * Mathf.PI);

    /// <summary>把地图坐标换成巨相画布上向下数行的位置。</summary>
    /// <param name="point">真实轨迹附近的绘制位置。</param>
    private Vector2 WakePixel(Vector2 point) => new(
        WakeSize * .5f + (point.x - drawingCenter.x) * WakeDensity,
        WakeSize * .5f - (point.y - drawingCenter.y) * WakeDensity);
}
