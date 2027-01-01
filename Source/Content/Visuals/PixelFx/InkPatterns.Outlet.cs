using UnityEngine;
using static UnityEngine.Mathf;
using static PixelFx.PixelMotion;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>开掌、纸边、绕心、固定阵位、活动关节和由内向外。只决定运动，不改变法术。</summary>
internal enum OutletMotion { Palm, Sheet, Orbit, Socket, Hinge, Inner }

internal static partial class InkPatterns
{
    /// <summary>准备时收成一点，确认出手后反卷成断弧。中心留给手、纸面或原件。</summary>
    internal static void Outlet(InkLines l, in InkPose p, in Pigment ink)
    {
        bool open = p.Phase >= 1;
        float t = open ? p.Phase - 1 : p.Phase;
        float light = open ? 1 - EaseOut(t) : SmoothStep(0, 1, t * 2.4f);
        float spread = open ? EaseOut(t) : 1 - t;
        // 保留纸边和阵槽的尺度，手边的聚气不盖住刚离手的小法体。
        bool hand = p.Motion == OutletMotion.Palm;
        float extent = (.41f + spread * .98f) * p.Scale * (hand ? .71f : 1);
        var x = p.X;
        var y = p.Y;
        int count = 2;
        float spin = open ? t * .45f : (t - 1) * .56f;
        float sweep = 1.65f;
        switch (p.Motion)
        {
            case OutletMotion.Socket:
                x = Vector2.right;
                y = Vector2.up * .52f;
                spin = PI * .25f;
                count = 4;
                sweep = 1.15f;
                break;
            case OutletMotion.Orbit:
                count = 3;
                spin *= 3;
                break;
            case OutletMotion.Sheet:
                x = Vector2.right * .65f;
                y = Vector2.up;
                spin = .24f;
                sweep = 1.1f;
                break;
            case OutletMotion.Hinge:
                spin = 0;
                sweep = 1.25f;
                break;
            case OutletMotion.Inner:
                x = Vector2.right;
                y = Vector2.up * .6f;
                count = 3;
                extent *= open ? 1 : .52f;
                break;
            default:
                spin += PI * .5f;
                break;
        }
        bool angular = p.Motion is OutletMotion.Sheet or OutletMotion.Socket or OutletMotion.Hinge;
        int steps = angular ? 2 : 3 + (int)(3 * l.Detail);
        for (int i = 0; i < count; i++)
        {
            float angle = spin + i * (2 * PI / count);
            Vector2 end = p.At;
            for (int j = 0; j <= steps; j++)
            {
                float f = (float)j / steps;
                var v = Ray(angle + (f - .5f) * sweep * (open ? 1 - .68f * t : 1));
                Vector2 dir = x * v.x + y * v.y;
                Vector2 next = p.At + dir * (extent * (angular ? 1 : .68f + .32f * f));
                if (j > 0)
                {
                    float width = (.065f + .125f * f) * p.Scale * (hand ? .76f : 1);
                    l.Line(end, next, width * 1.45f, ink.Base, .75f * light);
                    l.Line(end, next, width, ink.Mid, light);
                    l.Line(end, next, width * .48f, j == steps ? ink.Core : ink.Lit, light);
                }
                end = next;
            }
            if (l.Detail > .35f) l.Spot(end, .095f * p.Scale, ink.Core, light);
        }
        int flecks = (int)((hand ? 4 : 8) * l.Detail);
        for (int i = 0; i < flecks; i++)
        {
            var v = Ray(i * 2.4f + spin);
            var dir = x * v.x + y * v.y;
            float size = Noise(p.Seed, i);
            Vector2 tail = p.At + dir * (extent * (.56f + .7f * size));
            l.Line(tail, tail + dir * (.09f + .22f * size), .09f, i % 2 == 0 ? ink.Core : ink.Fleck, light);
        }
        if (hand)
        {
            var lead = p.At + x * (open ? .34f * spread : 0);
            l.Spot(lead, .14f * p.Scale, ink.Mid, .78f * light);
            l.Line(lead - x * .13f, lead + x * .12f, .095f * p.Scale, ink.Core, light);
        }
        else Glint(l, p.At, .22f * (1.12f - spread) * p.Scale, ink, light);
    }
}
