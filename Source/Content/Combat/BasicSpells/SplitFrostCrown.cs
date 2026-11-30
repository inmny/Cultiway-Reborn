using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.SplitFrostCast;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class SplitFrostDrawing
{
    /// <summary>从撞碎到最后一块浮冰回落的世界秒数。</summary>
    internal const float GrandBreakLife = .48f;

    /// <summary>离手前在脚前压出双道冰纹，给即将抬起的冰脊留出可见的根。</summary>
    /// <param name="point">冰叶即将离手的位置。</param>
    /// <param name="heading">当前发力方向。</param>
    /// <param name="gather">冰叶的成形进度。</param>
    private void DrawCrownBed(Vector3 point, Vector2 heading, float gather)
    {
        if (crest.Target <= 1f || gather <= 0f) return;
        Vector2 foot = GroundPixel(point), axis = Screen(heading) * (Density * gather);
        Vector2 cross = new(-axis.y, axis.x);
        for (int flank = -1; flank <= 1; flank += 2)
        {
            Vector2 heel = foot - axis * .9f + cross * (.2f * flank);
            Vector2 shoulder = foot - axis * .32f + cross * (2.25f * flank);
            Vector2 tip = foot + axis * 2.3f + cross * (.95f * flank);
            ground.Poly(Rim, gather * .82f, heel, shoulder, tip, foot);
            ground.Poly(ClearIce, gather * .8f, heel, shoulder, tip, foot + cross * (.31f * flank));
            ground.Bar(shoulder, tip, 2f, Glint, gather);
        }
    }

    /// <summary>在真实冰片上抬起带折面的脊，主叶成双脊，分裂后各带走一侧。</summary>
    /// <param name="centre">本帧冰片的中心和实际接触高度。</param>
    /// <param name="heading">冰片当前飞行方向。</param>
    /// <param name="half">冰片的半长。</param>
    /// <param name="radius">冰片的半宽。</param>
    /// <param name="side">主叶为零，裂片为自己所在的一侧。</param>
    /// <param name="at">从受理到这一帧的世界秒数。</param>
    /// <param name="gather">离手前冰脊的成形程度。</param>
    private void DrawRivenCrown(Vector3 centre, Vector2 heading, float half, float radius, int side,
        float at, float gather)
    {
        if (crest.Target <= 1f) return;
        float rise = (crest.At(at, crest.Seconds) - 1f) * gather;
        if (rise <= 0f) return;

        Vector2 root = AirPixel(centre), axis = Screen(heading) * ((half + rise * .49f) * Density);
        Vector2 across = Screen(new Vector2(-heading.y, heading.x)) * (radius * Density);
        Vector2 lift = Vector2.down * (rise * Density * 1.08f);
        float shoulder = 1f + .62f * rise;
        for (int ridge = -1; ridge <= 1; ridge += 2)
        {
            if (side != 0 && side != ridge) continue;
            Vector2 seam = root - axis * .68f + across * (.17f * ridge);
            Vector2 tip = root + axis * .97f;
            Vector2 heel = root - axis * .89f + across * (shoulder * ridge);
            Vector2 brow = root + axis * .31f + across * (.56f * shoulder * ridge);
            Vector2 peak = heel + axis * .58f + lift * (ridge == 1 ? 1f : .83f);
            Vector2 bevel = brow + lift * .32f;
            Vector2 spur = root - axis * 2.05f + across * (shoulder * .76f * ridge);
            Vector2 spurPeak = spur + axis * .31f + lift * .49f;
            Vector2 wingTip = root + axis * 1.99f + across * (shoulder * .51f * ridge);
            Vector2 wingShoulder = root + axis * .57f + across * (shoulder * 1.62f * ridge);
            Vector2 wingRidge = wingShoulder + lift * .37f;
            air.Poly(Rim, 1f, spur, wingShoulder, wingTip, wingRidge, peak, heel);
            air.Poly(DeepIce, 1f, spur, wingShoulder, wingTip, wingRidge, heel);
            air.Poly(BlueIce, 1f, heel, wingRidge, wingTip, peak);
            air.Poly(ClearIce, 1f, wingRidge, wingTip, Vector2.Lerp(wingRidge, peak, .62f));
            air.Bar(wingRidge, wingTip, 2.3f, BrightIce);
            air.Poly(Rim, 1f, spur, spurPeak, peak, heel, seam);
            air.Poly(BlueIce, 1f, spur, spurPeak, peak, heel);
            air.Poly(ClearIce, 1f, spurPeak, peak, Vector2.Lerp(spur, heel, .7f));
            air.Bar(spurPeak, peak, 2.1f, BrightIce);
            air.Poly(Rim, 1f, seam, heel, peak, bevel, tip);
            air.Poly(DeepIce, 1f, seam, peak, bevel, tip);
            air.Poly(BlueIce, 1f, heel, peak, bevel, brow);
            Vector2 facet = Vector2.Lerp(tip, seam, .35f);
            air.Poly(ClearIce, 1f, peak, bevel, facet);
            air.Poly(BrightIce, 1f, peak, Vector2.Lerp(peak, bevel, .58f), Vector2.Lerp(peak, facet, .76f));
            air.Bar(peak, bevel, 2.3f, Glint);
            air.Bar(Vector2.Lerp(heel, peak, .52f), Vector2.Lerp(brow, bevel, .7f), 1.1f, ClearIce);
        }
    }

    /// <summary>沿已经飞过的若干位置留下破碎冰鳞的余影，到实际飞止处便不再向前铺。</summary>
    /// <param name="path">主叶或裂片的真实轨迹。</param>
    /// <param name="at">当前世界秒数。</param>
    private void DrawFrostWake(Flight path, float at)
    {
        if (crest.Target <= 1f) return;
        const float cadence = .052f, life = .46f;
        float last = Mathf.Min(at, path.EndAt) - path.StartAt;
        int newest = Mathf.FloorToInt(last / cadence);
        Vector2 axis = Screen(path.Direction), across = new(axis.y, -axis.x);
        for (int mark = Mathf.Max(0, newest - 8); mark <= newest; mark++)
        {
            float placed = path.StartAt + mark * cadence;
            float age = (at - placed) / life;
            if (age >= 1f) continue;
            float growth = crest.At(placed, crest.Seconds) - 1f;
            if (growth <= 0f) continue;
            Vector3 atCentre = path.At(placed);
            Vector2 foot = GroundPixel(atCentre);
            float span = (path.Radius + growth * .51f) * Density * Mathf.Lerp(1f, .44f, age);
            float opacity = (1f - age * age) * .88f;
            float ribLength = (1f + growth * .67f) * Density * Mathf.Lerp(1f, .33f, age);
            Vector2 heel = foot - axis * ribLength;
            Vector2 leftEdge = foot - across * span - axis * 5f;
            Vector2 rightEdge = foot + across * span - axis * 9f;
            Vector2 split = foot - axis * 9f + across * (span * .13f);
            ground.Poly(Rim, opacity * .86f, heel, leftEdge, foot, rightEdge);
            ground.Poly(ClearIce, opacity * .83f, heel, leftEdge, foot, split);
            ground.Poly(BlueIce, opacity * .89f, heel, split, foot, rightEdge);
            ground.Bar(leftEdge, split, 2.4f, BrightIce, opacity);
            ground.Bar(split, rightEdge, 2.1f, ClearIce, opacity);
            float side = path.Side == 0 ? (mark % 2 == 0 ? 1f : -1f) : path.Side;
            Vector2 basePoint = AirPixel(atCentre) + across * (span * .6f * side);
            Vector2 crestPoint = basePoint - axis * 8f + Vector2.down * (growth * Density * .43f * (1f - age));
            air.Poly(BlueIce, opacity, basePoint + axis * 5f, basePoint - axis * 7f, crestPoint);
            air.Poly(ClearIce, opacity, basePoint, crestPoint, crestPoint + axis * 4f);
        }
    }

    /// <summary>从真实撞点放出向后折落的断棱，撞到墙时也都落在迎击一侧。</summary>
    /// <param name=\"meeting\">冰叶首次触敌或撞墙的位置。</param>
    /// <param name=\"age\">距冰叶撞碎经过的世界秒数。</param>
    private void DrawCrownBreak(Meeting meeting, float age)
    {
        if (crest.Target <= 1f || age >= GrandBreakLife) return;
        float progress = age / GrandBreakLife;
        float sizeAtStop = (crest.At(meeting.At, crest.Seconds) - 1f) * Density;
        Vector2 root = AirPixel(meeting.Point), axis = Screen(meeting.Path.Direction), cross = new(axis.y, -axis.x);
        for (int part = -2; part <= 2; part++)
        {
            Vector2 foot = root - axis * (progress * sizeAtStop * (.33f + Mathf.Abs(part) * .19f)) +
                cross * (part * progress * sizeAtStop * .29f);
            Vector2 top = foot + Vector2.down * (sizeAtStop * (.84f - Mathf.Abs(part) * .19f) *
                (1f - progress * progress));
            Vector2 heel = foot - axis * (sizeAtStop * .34f * (1f - progress));
            float opacity = 1f - Mathf.SmoothStep(0f, 1f, progress);
            air.Poly(Rim, opacity, foot, heel, top);
            air.Poly(ClearIce, opacity, Vector2.Lerp(heel, foot, .55f), foot, top);
            air.Bar(top, foot, 1.7f, Glint, opacity);
        }
    }
}
