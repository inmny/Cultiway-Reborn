using UnityEngine;
using static UnityEngine.Mathf;
using static PixelFx.PixelMotion;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class InkPatterns
{
    /// <summary>随身形体共用一条弯曲的脊线。粗细从根部收到末梢，内外色带一起弯曲。</summary>
    private static void Taper(InkLines l, Vector2 root, Vector2 control, Vector2 tip, float width,
        in Pigment ink, float opacity, bool rear, int steps = 6)
    {
        var last = root;
        for (int i = 1; i <= steps; i++)
        {
            float t = i / (float)steps;
            var point = root * ((1 - t) * (1 - t)) + control * (2 * t * (1 - t)) + tip * (t * t);
            float w = width * (1 - .87f * t);
            l.Line(last, point, w + .063f, ink.Edge, opacity, rear);
            l.Line(last, point, w, ink.Mid, opacity, rear);
            if (t < .83f) l.Line(last, point, w * .42f, ink.Lit, opacity, rear);
            last = point;
        }
    }

    /// <summary>脚边两绺云头托起，行走时云尾沿刚走过的路向后舒展。</summary>
    internal static void CloudTrain(InkLines l, in InkPose p, in Pigment ink)
    {
        float s = p.Scale * (1 + p.Phase * .42f);
        for (int i = -1; i <= 1; i += 2)
        {
            float t = p.Time * 2 + i;
            var root = p.At + new Vector2(i * .42f, .07f + .065f * Sin(t)) * s;
            var crest = root + new Vector2(.22f * i, .14f) * s;
            Taper(l, root, crest + new Vector2(.9f * i, -.24f) * s + p.X,
                crest + new Vector2(i * .62f, .31f + .23f * Cos(t)) * s + p.X, .31f * s, ink, .76f, true);
            for (int j = 0; j < 3; j++)
            {
                var at = root + new Vector2((j - 1) * .2f, j == 1 ? .1f : 0) * s;
                float r = s * (j == 1 ? .26f : .18f);
                l.Spot(at, r + .04f, ink.Base, .8f, true, .75f);
                l.Spot(at, r, ink.Lit, .95f, true, .72f);
                l.Spot(at + Vector2.up * r * .28f, r * .74f, ink.Core, .98f, true, .48f);
            }
        }
    }

    /// <summary>沿环身椭圆取两条残带，绕到身前时只经过腿部。</summary>
    internal static void Streamers(InkLines l, in InkPose p, in Pigment ink)
    {
        for (int side = 0; side < 2; side++)
        {
            float angle = p.Time * 1.8f + side * PI;
            float radius = p.Scale * (1.08f + p.Phase * .48f);
            var prev = p.At;
            for (int i = 0; i <= 9; i++)
            {
                float u = i / 9f;
                var ray = Ray(angle - u * 2.24f);
                var pt = p.At + new Vector2(radius * ray.x, .31f + .32f * ray.y + .16f * ray.x * Sin(p.Time)) + p.X * u;
                if (i != 0)
                {
                    l.Line(prev, pt, .126f * (1 - u), ink.Base, .88f * (1 - u), ray.y > 0);
                    l.Line(prev, pt, .07f, ink.Lit, .9f * (1 - u), ray.y > 0);
                }
                else l.Spot(pt, .09f, ink.Core, .95f, ray.y > 0);
                prev = pt;
            }
        }
    }

    /// <summary>重液离地后先拉长，接近肩头时缩成有反光的一滴。</summary>
    internal static void RisingDrops(InkLines l, in InkPose p, in Pigment ink)
    {
        float s = p.Scale * (1 + p.Phase * .26f);
        l.Spot(p.At, .91f * s, ink.Edge, .58f, true, .23f);
        for (int i = 0; i < 6; i++)
        {
            int side = i % 2 == 0 ? -1 : 1;
            float u = Repeat(p.Time * .54f + i * .167f, 1);
            float a = Sin(u * PI);
            float w = (.12f + .076f * Noise(p.Seed, i)) * s * Sqrt(a);
            var at = p.At + new Vector2(side * (.5f + .44f * a + .12f * Cos(p.Time * 4 + i)),
                u * (1.67f + p.Phase * .58f)) * s + p.X * (.75f - u * .5f);
            Taper(l, at, at + Vector2.down * .28f * s, at + new Vector2(-side * .18f, -.58f) * a * s + .3f * p.X,
                w * 1.38f, ink, a, true, 4);
            l.Spot(at, w + .04f, ink.Edge, a, true);
            l.Spot(at, w, ink.Mid, a, true);
            l.Spot(at + new Vector2(-.27f, .34f) * w, w * .55f, ink.Lit, a, true);
            l.Spot(at + Vector2.up * w * .55f, .044f, ink.Core, a, true);
        }
    }

    /// <summary>按本场时间取起势和收势。延迟只作用在部位上，无须逐帧保存关节。</summary>
    private static float Pulse(float age, float delay, float rise, float settle)
    {
        float t = age - delay;
        return SmoothStep(0, 1, Min(t / rise, 1 - (t - rise) / settle));
    }

    /// <summary>剑先蓄后挑，沿弧线掠过身侧。剑格、剑尖和剑穗按同一条路径回采。</summary>
    private static (Vector2 Hilt, Vector2 Axis) GuardPose(in InkPose p, int side, float lag)
    {
        float age = p.ActionAge - lag - (side > 0 ? .14f : 0);
        float t = (p.Time - lag) * 3 + side;
        float draw = Pulse(age, 0, .21f, .23f);
        float sweep = Pulse(age, .26f, .32f, .72f);
        float rise = Pulse(age, .11f, .31f, .49f);
        float recoil = Pulse(age, .65f, .29f, .52f);
        float tilt = .17f + .12f * Sin(t * .68f) - .58f * draw + 1.87f * sweep - .44f * recoil;
        var flow = p.Flow;
        float past = Saturate(lag * 5.3f);
        var trail = Vector2.Lerp(p.X, flow.Train, past);
        var reach = Vector2.Lerp(flow.Reach, flow.Follow, past);
        float speed = Saturate(trail.magnitude);
        float forward = Max(0, side * reach.x);
        tilt += .46f * flow.Gather + .31f * flow.Ready + 1.26f * forward;
        var axis = new Vector2(side * Sin(tilt) + trail.x * (.89f + side * .15f),
            Cos(tilt) + .48f * trail.y);
        axis += reach * (.54f + forward * .35f);
        var hilt = new Vector2(side * (.73f + .095f * Cos(t) + .57f * sweep - .17f * draw),
            .43f + .14f * Sin(t) + 1.25f * rise + .19f * sweep - .27f * recoil);
        hilt += new Vector2(-side * (.26f * flow.Gather + .23f * speed),
            .34f * speed + .61f * flow.Gather + .37f * flow.Drive + .31f * side * trail.x);
        return (p.At + hilt * p.Scale + .65f * trail + .57f * reach, axis.normalized * p.Scale);
    }

    internal static void Scabbard(InkLines l, in InkPose p, in Pigment ink)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            var (hilt, axis) = GuardPose(p, side, 0);
            var n = Vector2.Perpendicular(axis);
            var tip = hilt + axis * 1.42f;
            var baseAt = hilt + axis * .12f;
            var last = tip;
            var knot = hilt - axis * .31f;
            int steps = l.Detail > .5f ? 7 : 4;
            for (int j = 1; j <= steps; j++)
            {
                float u = j / (float)steps;
                var (old, dir) = GuardPose(p, side, u * .19f);
                var edge = old + dir * 1.42f;
                float light = Max(Pulse(p.ActionAge, .27f, .31f, .47f),
                    Saturate((edge - tip).magnitude * 1.7f)) * (1 - u);
                l.Line(last, edge, .19f * (1 - u), ink.Lit, .74f * light, true);
                l.Line(last, edge, .08f, ink.Core, light, true);
                last = edge;
                var end = old - dir * .31f + new Vector2(.14f * Sin(6 * p.Time - 4 * u + side), -.45f) * u;
                end = knot + Vector2.ClampMagnitude(end - knot, .82f * p.Scale / steps);
                l.Line(knot, end, .115f - .055f * u, "#db3043", 1, true);
                knot = end;
            }
            l.Line(hilt - axis * .33f, baseAt, .16f, ink.Edge, 1, true);
            l.Line(hilt - n * .26f, hilt + n * .26f, .14f, ink.Base, 1, true);
            l.Line(hilt - n * .22f, hilt + n * .22f, .07f, ink.Lit, 1, true);
            l.Face(baseAt - n * .18f, baseAt + n * .18f, tip, ink.Edge, 1, true);
            l.Face(baseAt - n * .12f, baseAt + n * .12f, tip, ink.Mid, 1, true);
            l.Line(baseAt, tip, .074f, ink.Core, 1, true);
            l.Line(tip - axis * .87f + n * .085f, tip, .08f, ink.Lit, 1, true);
            l.Spot(hilt - axis * .31f, .091f, ink.Core, 1, true);
            l.Spot(Vector2.Lerp(baseAt, tip, Repeat(p.Time * .81f + side * .2f, 1)), .09f, ink.Core, 1, true);
        }
    }

    /// <summary>符线连成内外逆转的两道方阵，外圈四角另有离体晶片。</summary>
    internal static void StarFrame(InkLines l, in InkPose p, in Pigment ink)
    {
        var center = p.At + p.Y * .87f + p.X * .21f;
        for (int j = 0; j < 2; j++)
        {
            float r = (.89f + .18f * j + p.Phase * .38f) * p.Scale;
            float t = (j == 0 ? .45f : -.32f) * p.Time + j * PI / 4;
            for (int i = 0; i < 4; i++)
            {
                var d = Ray(t + i * PI * .5f);
                var from = center + d * r;
                var to = center + Vector2.Perpendicular(d) * r;
                l.Line(from, to, .15f, ink.Edge, .91f, true);
                l.Line(from, to, .076f, j == 0 ? ink.Lit : ink.Mid, .94f, true);
                l.Spot(from, .1f, ink.Fleck, .95f, true);
            }
        }
    }

    internal static void Satellites(InkLines l, in InkPose p, in Pigment ink)
    {
        for (int i = 0; i < 3; i++)
        {
            var d = Ray(p.Time * 1.13f + 2.0944f * i);
            var at = p.At + .87f * p.Y + d * ((1.27f + p.Phase * .52f) * p.Scale) + p.X * .25f;
            var side = Vector2.Perpendicular(d) * .115f;
            l.Face(at - side, at + side, at + d * .24f, ink.Core, 1, true);
            l.Face(at - side, at + side, at - d * .24f, ink.Base, 1, true);
        }
    }

    /// <summary>由肩部向外叠起两列甲片，训练时开张，移动时曳向后方。</summary>
    internal static void Mantle(InkLines l, in InkPose p, in Pigment ink)
    {
        for (int side = -1; side <= 1; side += 2)
        for (int i = 0; i < 3; i++)
        {
            float s = p.Scale * (1 + .46f * p.Phase);
            var joint = p.At + p.Y * .61f + new Vector2(side * .23f, -.17f * i);
            var elbow = joint + new Vector2(side * .27f, -.27f) * s;
            var tip = joint + new Vector2(side * (1.04f - .14f * i), .55f - .22f * i + .09f * Sin(p.Time * 6 + i)) * s + .6f * p.X;
            l.Face(joint, elbow, tip, ink.Edge, 1, true);
            l.Face(joint, Vector2.Lerp(joint, elbow, .75f), tip, ink.Mid, 1, true);
            l.Line(joint, tip, .098f, ink.Lit, .97f, true);
            l.Spot(joint, .07f, ink.Core, 1, true);
        }
    }

    /// <summary>兽影从腰背伸出，根部随步，尾梢晚一拍扫过。</summary>
    internal static void Plumes(InkLines l, in InkPose p, in Pigment ink)
    {
        for (int i = -1; i <= 1; i++)
        {
            float t = p.Time * 2.75f + i;
            float s = p.Scale * (1 + .37f * p.Phase);
            var root = p.At + .36f * p.Y;
            var tip = root + new Vector2(i * 1.24f + .32f * Cos(t), 1.41f - Abs(i) * .57f + .23f * Sin(t)) * s + p.X;
            var bend = root + new Vector2(i * 1.22f - .32f * Sin(t), -.12f + .21f * Cos(t)) * s + p.X * .7f;
            Taper(l, root, bend, tip, .59f * s, ink, .98f, true, 9);
            l.Line(Vector2.Lerp(tip, bend, .19f), tip, .11f, ink.Core, 1, true);
        }
    }

    internal static void Drift(InkLines l, in InkPose p, in Pigment ink)
    {
        for (int i = 0; i < 9; i++)
        {
            float u = Repeat(p.Time * .92f + Noise(p.Seed, i), 1);
            var at = p.At + new Vector2((i % 2 == 0 ? -1 : 1) * (.47f + .59f * Noise(p.Seed, 12 + i)), u * (1.54f + p.Phase * .66f)) * p.Scale + p.X * u;
            l.Line(at, at + Vector2.up * .13f, .08f, ink.Lit, Sin(PI * u), true);
        }
    }
}
