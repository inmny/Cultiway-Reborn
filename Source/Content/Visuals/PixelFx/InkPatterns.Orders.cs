using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class InkPatterns
{
    /// <summary>登记时冻结画法和顺序，各层共用时间、锚点与独占的笔画缓冲。</summary>
    internal static InkPattern Stack(params InkPattern[] strokes) =>
        (InkLines l, in InkPose p, in Pigment ink) =>
        {
            foreach (var stroke in strokes) stroke(l, p, ink);
        };

    /// <summary>把已有形体按身体比例收在组合内侧。</summary>
    internal static InkPattern Fit(InkPattern body, float scale, float offset = 0) =>
        (InkLines l, in InkPose p, in Pigment ink) =>
        {
            var pose = new InkPose(p.At + Vector2.right * (offset * p.Scale), p.X, p.Y, p.Time, p.Phase, p.Scale * scale, p.Seed, p.Extrusion, p.Motion, p.Behind, p.ActionAge, p.Flow, p.Ground, p.Working, p.Night);
            body(l, pose, ink);
        };

    private static Vector2 Pivot(in InkPose p) => p.At + p.Y * .84f + p.X * .24f;
    private static float Expand(in InkPose p) => p.Scale * (1 + .19f * p.Phase);

    /// <summary>同一轨道可以投成圆环、斜交星轨或收在身后的日轮。</summary>
    private static void Loop(InkLines l, Vector2 center, float r, float flat, float tilt, float time, in Pigment ink)
    {
        var axis = Ray(tilt) * r;
        var side = Vector2.Perpendicular(axis) * flat;
        int n = l.Detail > .45f ? 28 : 16;
        var prev = center + axis;
        for (int i = 1; i <= n; i++)
        {
            float a = 2 * PI * i / n;
            var end = center + axis * Cos(a) + side * Sin(a);
            float shine = Cos(a * 3 - time * 2);
            l.Line(prev, end, .144f, ink.Edge, .84f, true);
            l.Line(prev, end, .076f, shine > .52f ? ink.Core : ink.Lit, .98f, true);
            prev = end;
        }
    }

    internal static InkPattern Ring(float r) => (InkLines l, in InkPose p, in Pigment ink) =>
        Loop(l, Pivot(p), r * Expand(p), 1, 0, p.Time, ink);

    internal static void Planes(InkLines l, in InkPose p, in Pigment ink)
    {
        float s = Expand(p);
        for (int i = -1; i <= 1; i += 2)
        {
            var center = Pivot(p);
            float tilt = i * (.63f + .27f * Sin(p.Time));
            Loop(l, center, 1.56f * s, .32f, tilt, i * p.Time, ink);
            var axis = Ray(tilt) * (1.56f * s);
            float t = p.Time * 2 * i;
            var point = center + axis * Cos(t) + Vector2.Perpendicular(axis) * (.32f * Sin(t));
            l.Spot(point, .15f, ink.Fleck);
            l.Spot(point, .08f, ink.Core);
        }
    }

    /// <summary>依次连接每个顶点与相隔指定步长的顶点，可以得到三角、方印、多芒星和嵌套双阵。</summary>
    internal static InkPattern StarPolygon(int points, int skip, float radius, float speed) =>
        (InkLines l, in InkPose p, in Pigment ink) =>
        {
            float r = radius * Expand(p);
            var center = Pivot(p);
            for (int i = 0; i < points; i++)
            {
                float t = p.Time * speed + 2 * PI * i / points;
                var from = center + Ray(t) * r;
                var to = center + Ray(t + 2 * PI * skip / points) * r;
                l.Line(from, to, .155f, ink.Edge, .95f, true);
                l.Line(from, to, .078f, i % 2 == 0 ? ink.Lit : ink.Mid, 1, true);
                l.Spot(from, .145f, ink.Edge, 1, true);
                l.Spot(from, .095f, ink.Fleck, 1, true);
            }
        };

    /// <summary>切面始终沿轨道径向排列。单枚晶体悬停在肩外，不会横穿面部。</summary>
    internal static InkPattern Crystals(int count, float radius, float speed) =>
        (InkLines l, in InkPose p, in Pigment ink) =>
        {
            var axis = Pivot(p);
            float s = Expand(p);
            for (int i = 0; i < count; i++)
            {
                float angle = p.Time * speed + 2 * PI * i / count;
                var dir = count == 1 ? Vector2.up : Ray(angle);
                var at = count == 1 ? axis + new Vector2(radius, .24f + Sin(p.Time * 2) * .16f) * s :
                    axis + dir * (s * radius);
                var tip = dir * (s * (count > 3 ? .23f : .36f));
                var wing = Vector2.Perpendicular(tip) * .61f;
                l.Face(at - wing, at + wing, at + tip, ink.Lit, 1, true);
                l.Face(at - wing, at + wing, at - tip, ink.Base, 1, true);
                l.Face(at - tip, at + tip, at + wing, ink.Mid, 1, true);
                l.Line(at - wing, at + tip, .08f, ink.Core, 1, true);
                l.Line(at + wing, at - tip, .08f, ink.Edge, 1, true);
            }
        };

    internal static void Eclipse(InkLines l, in InkPose p, in Pigment ink)
    {
        var at = Pivot(p);
        float r = Expand(p);
        l.Spot(at, r * 1.17f, ink.Base, .64f, true);
        l.Spot(at, r * .98f, ink.Edge, .87f, true);
        Loop(l, at, r * 1.1f, 1, 0, -p.Time, ink);
        for (int i = 0; i < 12; i++)
        {
            float t = p.Time * .24f + i * 2.4f;
            l.Spot(at + Ray(t) * (r * (.56f + .04f * (i % 9))), .054f, ink.Core, .76f, true);
        }
    }

    internal static void SunWheel(InkLines l, in InkPose p, in Pigment ink)
    {
        float s = Expand(p);
        var at = Pivot(p) + Vector2.up * .19f;
        Loop(l, at, .91f * s, 1, 0, p.Time, ink);
        for (int i = 0; i < 8; i++)
        {
            float t = p.Time * .42f + PI * i / 4;
            var d = Ray(t) * s;
            var side = Vector2.Perpendicular(d) * .113f;
            var rim = at + d * .96f;
            var tip = at + d * (i % 2 == 0 ? 1.34f : 1.15f);
            l.Face(rim + side, rim - side, tip, ink.Base, 1, true);
            l.Line(rim, tip, .085f, ink.Core, 1, true);
        }
    }

    internal static void Aureole(InkLines l, in InkPose p, in Pigment ink)
    {
        float s = Expand(p);
        var at = p.At + Vector2.up * (1.88f * s) + p.X * .35f;
        Loop(l, at, 1.22f * s, 1, 0, p.Time, ink);
        for (int i = -5; i <= 5; i++)
        {
            var axis = Ray(PI * .5f + i * .323f) * s;
            float reach = 1.57f + .2f * Cos(i * 2.8f + p.Time * 2);
            l.Line(at + axis * 1.16f, at + axis * reach, .11f, ink.Mid, .87f, true);
            l.Spot(at + axis * reach, .073f, ink.Core, .92f, true);
        }
    }
}
