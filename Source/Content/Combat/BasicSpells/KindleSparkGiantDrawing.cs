using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>巨相的双尾火星、贴地卷边和落点火冠。</summary>
internal sealed partial class KindleSparkCast
{
    /// <summary>巨相拉开视野中的火星和落地火冠，原式仍沿用小画布。</summary>
    private bool Giant => giantAppearance.Target > 1f;
    /// <summary>宽画布包住双尾、火冠和上升的碎火。</summary>
    private int FlightCanvasSize => Giant ? 192 : AirSize;
    /// <summary>贴地画布留出格心两侧卷边的空间。</summary>
    private int GroundCanvasSize => Giant ? 112 : GroundSize;
    /// <summary>巨相火冠分成翻起与散尽两段，仍随实际火势提前结束。</summary>
    private float GlowDuration => Giant ? .80f : IgnitionDuration;
    /// <summary>把允许的巨相大小限制在画布能完整容纳的范围内。</summary>
    private float GiantSize(float time) => Mathf.Min(9f, giantAppearance.At(time, giantAppearance.Seconds));

    /// <summary>将真实离地轨迹的头部及历史位置投到宽画布上。</summary>
    /// <param name="progress">取样点所处的飞行进度。</param>
    /// <param name="anchor">本帧画布中心投到屏幕平面的位置。</param>
    private Vector2 GiantPixel(float progress, Vector2 anchor)
    {
        Vector3 point = FlightAt(progress);
        return Vector2.one * (FlightCanvasSize * .5f) +
               new Vector2(point.x - anchor.x, anchor.y - point.y - point.z) * Density;
    }

    /// <summary>亮芯领着两股分开的弧形火舌沿真实运动拉开，细火屑沿尾部退散。</summary>
    /// <param name="progress">从离手到触地的进度。</param>
    private void DrawGiantFlight(float progress)
    {
        Vector3 point = FlightAt(progress);
        Vector2 anchor = new(point.x, point.y + point.z);
        Vector2 head = GiantPixel(progress, anchor);
        Vector2 tangent = (GiantPixel(Mathf.Min(1f, progress + .035f), anchor) -
                           GiantPixel(Mathf.Max(0f, progress - .035f), anchor)).normalized;
        Vector2 side = new(-tangent.y, tangent.x);
        float size = GiantSize(progress * flightTime);
        air.Place(anchor, false);
        air.Clear();
        for (int strand = -1; strand <= 1; strand += 2)
        {
            Vector2 previous = head;
            for (int segment = 1; segment <= 8; segment++)
            {
                float tail = segment / 8f;
                float sample = Mathf.Max(0f, progress - .42f * tail);
                float spread = Mathf.Sin(tail * 2.65f) * size * 2.7f * Mathf.Clamp01(progress * 5f);
                Vector2 edge = GiantPixel(sample, anchor) + side * (strand * spread);
                float half = Mathf.Lerp(size * .66f, .55f, tail);
                air.Bar(previous, edge, half + 1f, "#8d351f", .95f - .52f * tail);
                air.Bar(previous, edge, half * .63f, strand < 0 ? "#fa7832" : "#ffb852", 1f - .66f * tail);
                if (segment > 3 && progress > .12f)
                {
                    float flick = PixelMotion.Noise(unchecked((int)Id), strand * 11 + segment);
                    Vector2 ember = edge + side * (strand * flick * size) - tangent * (flick * 6f);
                    air.Box(ember.x, ember.y, flick > .48f ? 2f : 1f, 1f, "#ffb760", .80f - .48f * tail);
                }
                previous = edge;
            }
        }
        air.Poly("#ac4122", 1f, head + tangent * size, head + side * size * .84f,
            head - tangent * size * 1.7f, head - side * size * .84f);
        air.Bar(head, head - tangent * size, size * .43f, "#ffab4a");
        air.Box(head.x, head.y, size * .65f, size * .65f, "#fff2bc");
        air.Publish();
    }

    /// <summary>只在原版确认着火后画出贴地的卷边与从格心翻出的多层火冠。</summary>
    /// <param name="age">原版点火后经过的世界秒数。</param>
    private void DrawGiantIgnition(float age)
    {
        float life = Mathf.Clamp01(age / GlowDuration);
        float size = GiantSize(flightTime + age);
        float opening = Mathf.SmoothStep(.12f, 1f, Mathf.Clamp01(life * 4f));
        float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.44f, 1f, life));
        Vector2 basePixel = Vector2.one * (GroundCanvasSize * .5f);
        Vector2 along = new(direction.x, -direction.y);
        Vector2 cross = new(-along.y, along.x);
        ground.Clear();
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 previous = basePixel;
            for (int step = 1; step <= 8; step++)
            {
                float arc = step / 8f;
                Vector2 edge = basePixel + (along * (arc * 2.1f - .2f) +
                    cross * (side * Mathf.Sin(arc * 2.75f) * 3f)) * (size * opening);
                ground.Bar(previous, edge, 1.9f - arc, "#853521", fade * (1f - arc * .45f));
                ground.Bar(previous, edge, .75f, "#fa9848", fade * (1f - arc * .6f));
                previous = edge;
            }
        }
        ground.Disc(basePixel, 3.4f, 2.35f, "#ffc671", fade);
        ground.Publish();

        air.Clear();
        Vector2 root = Vector2.one * (FlightCanvasSize * .5f);
        for (int branch = -3; branch <= 3; branch++)
        {
            float edge = Mathf.Abs(branch) / 3f;
            float reach = size * opening;
            float height = reach * (6.4f - edge * 2.5f);
            float turn = branch * reach * .96f + Mathf.Sin(life * 8f + branch) * reach * .28f;
            Vector2 baseOfFlame = root + Vector2.right * (branch * reach * .27f);
            Vector2 knee = baseOfFlame + new Vector2(turn * .59f, -height * .43f);
            Vector2 tip = baseOfFlame + new Vector2(turn, -height);
            float width = reach * (1.02f - edge * .29f);
            air.Poly("#9a3821", fade, baseOfFlame - Vector2.right * width, knee - Vector2.right * width,
                tip, knee + Vector2.right * width, baseOfFlame + Vector2.right * width);
            air.Bar(baseOfFlame, knee, width * .46f, "#ffaa50", fade);
            air.Bar(knee, tip, width * .24f, "#f47431", fade);
            if (branch == 0) air.Bar(baseOfFlame, knee, width * .18f, "#ffebac", fade);
        }
        for (int piece = 0; piece < 18; piece++)
        {
            float scatter = PixelMotion.Noise(unchecked((int)Id), piece + 20);
            float lift = PixelMotion.Noise(unchecked((int)Id), piece + 40);
            Vector2 ember = root + new Vector2((scatter - .5f) * size * (4f + life * 5f),
                -size * (2f + lift * 6f) * opening * (.45f + life * .6f));
            air.Box(ember.x, ember.y, scatter > .68f ? 2f : 1f, 1f, "#ffbc6a", fade * lift);
        }
        air.Publish();
    }
}
