using UnityEngine;
using static UnityEngine.Mathf;
using static PixelFx.PixelMotion;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class InkPatterns
{
    /// <summary>环身、随肩和穿梭共用同一套挂点。近侧掠过腰下，避免从脸上穿过。</summary>
    private enum Course { Shoulder, Orbit, Weave, Sweep }

    /// <summary>同一轨迹可回看短暂的来路，给尾迹和转身提供方向。队形按固定种子错峰。</summary>
    private static Vector2 Station(in InkPose p, Course path, int i, int count, float radius,
        float lift, float speed, float lag, out float depth)
    {
        float time = p.Time - lag;
        float t = time * speed + i * (2 * PI / count);
        float side = i % 2 == 0 ? 1 : -1;
        float x = Cos(t), y = depth = Sin(t);
        switch (path)
        {
            case Course.Shoulder:
                x = side * (.91f + .11f * x);
                y = y * .22f + (i / 2) * .82f;
                break;
            case Course.Orbit:
                y = .53f * y + .16f * Sin(time * 4 + i);
                break;
            case Course.Sweep:
                float age = p.ActionAge - lag - i * .085f;
                float arc = Pulse(age, .04f, .52f, 1.02f);
                x = side * (.95f + .18f * x + .92f * Sin(PI * arc) - .39f * arc);
                y = .29f * y + 1.25f * arc - .56f * Pulse(age, .58f, .46f, .51f);
                break;
            case Course.Weave:
                float seed = Noise(p.Seed, i);
                float flight = p.ActionAge - lag - seed * .24f;
                float spread = Pulse(flight, .19f, .32f, .96f);
                // 一整圈结束后衔接原有轨道，前后两群分高低穿行。
                t += .33f * Sin(time * 3 + i) + 2 * PI * SmoothStep(0, 1, flight / 1.42f);
                depth = Sin(t);
                x = Cos(t) * (.91f + seed * .33f + spread * .54f);
                y = depth * (.59f + .43f * spread) + .21f * Sin(t * 3 + i) + .39f * (seed - .4f);
                break;
        }
        var flow = p.Flow;
        float back = Saturate(.49f + .31f * depth + lag * 2);
        var pathLag = Vector2.Lerp(p.X, flow.Train, back);
        var reach = Vector2.Lerp(flow.Reach, flow.Follow, back);
        float close = flow.Gather;
        var station = new Vector2(x * radius * (1 - .41f * close), y + lift + close * (.83f + depth * .27f));
        return p.At + station * Expand(p) + pathLag * (.65f + .43f * depth) + reach * (1 - .35f * depth);
    }

    private static InkPattern Escort(Emblem stamp, Course path, int count, float radius, float lift, float speed) =>
        (InkLines l, in InkPose p, in Pigment ink) =>
        {
            for (int i = 0; i < count; i++)
            {
                var at = Station(p, path, i, count, radius, lift, speed, 0, out float depth);
                var drift = Vector2.zero;
                if (path is Course.Sweep or Course.Weave)
                    drift = Station(p, path, i, count, radius, lift, speed, .16f, out _) - at + p.X * .35f;
                bool rear = path is Course.Shoulder or Course.Sweep || depth > -.42f || at.y > p.At.y + .36f;
                stamp(l, at, p.Time + i * 1.31f, .9f - .1f * depth, rear, ink, drift);
            }
        };

    internal static readonly InkPattern Attendants = Choir(2, 1.16f);
    internal static InkPattern Choir(int count, float r) => Escort(Mask, Course.Sweep, count, r, 1.31f, 2.7f);
    internal static InkPattern Scriptures(int count) => Escort(Seal, Course.Shoulder, count, 1.03f, .93f, 2.3f);
    internal static InkPattern Flight(int count) => Escort(Wings, Course.Weave, count, 1.29f, .98f, 1.82f);
    internal static InkPattern FortuneCoins(int count, float y = .62f) => Escort(Cash, Course.Orbit, count, 1.15f, y, 1.9f);

    /// <summary>其他修法里仍在驾驭的寄念只显一缕，不覆盖主形。</summary>
    internal static readonly InkPattern Wisp = Choir(1, 1.35f);

    /// <summary>铜钱翻动时方孔和暗沿一起变窄。</summary>
    private static void Cash(InkLines l, Vector2 at, float time, float a, bool rear, in Pigment ink, Vector2 drift = default)
    {
        float w = .28f + .09f * Cos(time * 4);
        l.Spot(at, w + .05f, ink.Edge, a, rear, .38f / (w + .05f));
        l.Spot(at, w, ink.Lit, a, rear, .33f / w);
        l.Spot(at, w * .76f, ink.Mid, a, rear, .33f / w);
        l.Line(at - Vector2.up * .055f, at + Vector2.up * .055f, w * .74f, ink.Edge, a, rear);
        l.Line(at + new Vector2(-w * .63f, .21f), at + Vector2.up * .26f, .082f, ink.Core, a, rear);
    }

    /// <summary>花瓣从两边向内合拢。行功时绽放，花心始终给身体留出空间。</summary>
    internal static InkPattern Bloom(int count, float lift = 0) =>
        (InkLines l, in InkPose p, in Pigment ink) =>
        {
            float s = Expand(p);
            var root = p.At + Vector2.up * (lift - .08f) * s + p.X * .24f;
            for (int i = 0; i < count; i++)
            {
                float lane = 2f * i / (count - 1) - 1;
                float t = p.Time * 2.8f - lane * 2.2f;
                float wave = Pulse(p.ActionAge, .16f * (1 - Abs(lane)), .42f, .93f);
                wave = Max(wave, Max(p.Flow.Rise, p.Flow.Drive));
                float close = p.Flow.Gather;
                float open = .91f + .16f * Sin(t) + .35f * wave;
                var tip = new Vector2(lane * 1.31f * (open - .42f * close) + .095f * Sin(t),
                    1.17f - Abs(lane) * .79f + .23f * Cos(t) + (.41f - .56f * Abs(lane)) * wave + .5f * close) * s
                    + p.Flow.Train * (.57f + .24f * lane) + p.Flow.Reach * .52f;
                var bend = tip * .47f + new Vector2((.13f + .22f * Cos(t - .9f)) * lane, -.28f - .24f * wave) * s;
                Leaf(l, root, bend, tip, (.24f + .067f * Sin(t)) * s, ink, .93f, true);
            }
        };

    /// <summary>弧形列阵中每柄兵刃各有起伏，锋线随呼吸一明一暗。</summary>
    internal static InkPattern Armory(int count, float lift = 0) =>
        (InkLines l, in InkPose p, in Pigment ink) =>
        {
            float s = Expand(p);
            for (int i = 0; i < count; i++)
            {
                float lane = i - (count - 1) * .5f;
                var axis = Ray(PI * .5f + lane * (.46f - .22f * p.Flow.Gather) + .066f * Sin(p.Time * 2));
                axis = (axis + p.Flow.Train * .44f + p.Flow.Reach * .81f).normalized;
                var side = Vector2.Perpendicular(axis);
                float u = .5f + .5f * Sin(p.Time * 3.7f - lane);
                var hilt = p.At + Vector2.up * (lift - .1f) * s + axis * (.54f + .14f * u) * s + p.X * .38f;
                var tip = hilt + axis * (1.45f - .16f * Abs(lane) + .11f * u) * s;
                var shoulder = hilt + axis * .24f;
                l.Line(hilt - axis * .34f, hilt, .14f, ink.Edge, 1, true);
                l.Line(hilt - side * .26f, hilt + side * .26f, .13f, ink.Edge, 1, true);
                l.Line(hilt - side * .21f, hilt + side * .21f, .075f, ink.Lit, .87f, true);
                l.Face(hilt - side * .145f, hilt + side * .145f, tip, ink.Edge, 1, true);
                l.Face(shoulder, shoulder + side * .13f, tip, ink.Mid, 1, true);
                l.Line(shoulder - side * .08f, tip, .08f, ink.Lit, .62f + u * .38f, true);
                l.Spot(Vector2.Lerp(shoulder, tip, u), .072f, ink.Core, 1, true);
            }
        };

    /// <summary>暗线从两侧穿过背后，游光沿丝线往复，不指向任何其他人物。</summary>
    internal static void Silk(InkLines l, in InkPose p, in Pigment ink)
    {
        for (int j = -1; j <= 1; j += 2)
        {
            var last = p.At;
            for (int i = 0; i <= 12; i++)
            {
                float u = i / 12f;
                var point = p.At + new Vector2((u - .5f) * 2.5f,
                    .71f + j * .43f * Sin(2 * PI * u + p.Time * 2.4f)) * Expand(p) + .3f * p.X;
                if (i > 0) l.Line(last, point, .081f, ink.Fleck, .84f, true);
                if (Abs(u - Repeat(p.Time + j * .28f, 1)) < .046f)
                    l.Spot(point, .11f, ink.Core, .96f, true);
                last = point;
            }
        }
    }

    /// <summary>成对骨弧从地面翻起，关节在外侧透出冷光。</summary>
    internal static void Ribs(InkLines l, in InkPose p, in Pigment ink)
    {
        float s = Expand(p);
        for (int j = -1; j <= 1; j += 2)
        for (int i = 0; i < 3; i++)
        {
            var root = p.At + new Vector2(j * .21f, -.07f + i * .19f) * s;
            var joint = root + new Vector2(j * (.82f - .09f * i), .21f) * s;
            var end = joint + new Vector2(-j * .34f, .43f + .16f * i + .08f * Sin(p.Time * 3 + i)) * s;
            l.Line(root, joint, .2f, ink.Edge, 1, true);
            l.Line(root, joint, .105f, ink.Core, .95f, true);
            l.Face(joint + Vector2.right * .13f, joint - Vector2.right * .13f, end, ink.Edge, 1, true);
            l.Line(joint, end, .09f, ink.Core, 1, true);
            l.Spot(joint, .11f, ink.Lit, 1, true);
        }
    }
}
