using UnityEngine;

namespace Cultiway.Content.KnightCombat;

internal sealed partial class KnightWeaponStroke
{
    /// <summary>大幅身法留下能看清来向的尾势，连点在下一拍之前分开。</summary>
    private float SpearTrailLife => maneuver switch
    {
        KnightManeuver.Flurry => .13f,
        KnightManeuver.CloseSweep or KnightManeuver.Guard => .18f,
        KnightManeuver.Sweep or KnightManeuver.Charge or KnightManeuver.Skyfall => .26f,
        _ => .21f
    };

    /// <summary>先画走过的刃面，再沿仍可见的枪杆点亮当前发力处。</summary>
    /// <param name="time">本次施放已经过的秒数。</param>
    /// <param name="linger">尾势的寿命。</param>
    private void DrawSpear(float time, float linger)
    {
        if (path.Count == 0) return;
        for (int i = 1; i < path.Count; i++)
        {
            StrokeSample from = path[i - 1], to = path[i];
            if (from.Stage != to.Stage) continue;
            Vector2 a = Pixel(from.Tip), b = Pixel(to.Tip);
            if ((b - a).sqrMagnitude < .12f) continue;
            float opacity = 1f - Mathf.Clamp01((time - to.At) / linger);
            switch (maneuver)
            {
                case KnightManeuver.CloseSweep:
                case KnightManeuver.CheckAdvance:
                case KnightManeuver.Sweep:
                case KnightManeuver.Lift when to.Stage == 0:
                    float span = maneuver == KnightManeuver.Sweep ? .78f : .60f;
                    fan[0] = Vector2.Lerp(a, Pixel(from.Hand), span);
                    fan[1] = a;
                    fan[2] = b;
                    fan[3] = Vector2.Lerp(b, Pixel(to.Hand), span);
                    air.Poly(colors.Dark, .82f * opacity, fan);
                    fan[0] = Vector2.Lerp(a, fan[0], .68f);
                    fan[3] = Vector2.Lerp(b, fan[3], .68f);
                    air.Poly(colors.Body, .76f * opacity, fan);
                    // 两道随扫面收拢的锋纹，亮脊留在实际枪尖，内侧以浅色碎芒断开。
                    Vector2 innerA = Vector2.Lerp(a, Pixel(from.Hand), .26f + .19f * (1f - opacity));
                    Vector2 innerB = Vector2.Lerp(b, Pixel(to.Hand), .26f + .19f * (1f - opacity));
                    air.Bar(innerA, innerB, .70f, "#d3f5ff", .74f * opacity);
                    if ((i & 1) == 0)
                        air.Bar(Vector2.Lerp(innerA, a, .34f), Vector2.Lerp(innerB, b, .62f), .58f,
                            "#9ce6ff", .88f * opacity);
                    DrawBlueEdge(a, b, 4.3f, opacity);
                    break;
                case KnightManeuver.Charge:
                    Vector2 lateral = Vector2.Perpendicular((b - a).normalized);
                    for (int flank = -1; flank <= 1; flank += 2)
                    {
                        Vector2 offset = lateral * flank * (2f + (1f - opacity) * 4.8f);
                        air.Bar(a + offset, b + offset * .9f, .65f, "#82d8ff", .85f * opacity);
                    }
                    DrawBlueEdge(a, b, 4.8f, opacity);
                    break;
                case KnightManeuver.RushStop:
                case KnightManeuver.Skyfall:
                    DrawBlueEdge(a, b, 6.4f, opacity);
                    break;
                case KnightManeuver.Guard:
                case KnightManeuver.Intercept:
                case KnightManeuver.Withdraw:
                    DrawBlueEdge(a, b, 3.9f, .73f * opacity);
                    break;
                default:
                    DrawBlueEdge(a, b, maneuver == KnightManeuver.Flurry && to.Stage < 2 ? 4.5f : 5.5f, opacity);
                    break;
            }
        }

        StrokeSample front = path[path.Count - 1];
        float life = 1f - Mathf.Clamp01((time - front.At) / linger);
        if (life <= 0f) return;
        Vector2 tip = Pixel(front.Tip), hand = Pixel(front.Hand);
        Vector2 along = (tip - hand).normalized;
        if (along.sqrMagnitude < .01f) along = CanvasDirection(front.Forward);
        if (along.sqrMagnitude < .01f) return;
        // 拨挡与近摆取杆上的挂点，震枪取枪尾，其余从实际枪尖向握点收短。
        float length = maneuver switch
        {
            KnightManeuver.Guard or KnightManeuver.CloseSweep => 14f,
            KnightManeuver.Intercept or KnightManeuver.Withdraw => 19f,
            KnightManeuver.Sweep or KnightManeuver.CheckAdvance => 11f,
            KnightManeuver.RushStop or KnightManeuver.Skyfall => 18f,
            KnightManeuver.Flurry when front.Stage < 2 => 9f,
            _ => 13f
        };
        float width = maneuver switch
        {
            KnightManeuver.RushStop or KnightManeuver.Skyfall => 7.7f,
            KnightManeuver.Guard or KnightManeuver.Intercept or KnightManeuver.Ground => 6.3f,
            KnightManeuver.Flurry when front.Stage < 2 => 4.8f,
            _ => 5.9f
        };
        Vector2 across = new(-along.y, along.x);
        Vector2 tail = tip - along * length * (.58f + .42f * life);
        Vector2 ridge = Vector2.Lerp(tail, tip, .62f);
        float half = width * (.22f + .34f * life);
        DrawPoint(tail, tip, half + .9f, colors.Dark, .94f * life);
        DrawPoint(Vector2.Lerp(tail, ridge, .29f), tip - along * .6f, half, colors.Body, life);
        DrawPoint(Vector2.Lerp(tail, ridge, .72f), tip - along * 1.05f, half * .50f, colors.Light, life);

        void DrawPoint(Vector2 basePoint, Vector2 point, float spread, string color, float opacity)
        {
            fan[0] = basePoint;
            fan[1] = ridge + across * spread;
            fan[2] = point;
            fan[3] = ridge - across * (spread * .72f);
            air.Poly(color, opacity, fan);
        }
    }

    /// <summary>用暗边、本色和短亮芯在草地和泥路上勾出同一条真实轨迹。</summary>
    /// <param name="from">画布上的起点。</param>
    /// <param name="to">画布上的终点。</param>
    /// <param name="width">暗边的像素宽度。</param>
    /// <param name="life">这一段尾势的可见程度。</param>
    private void DrawBlueEdge(Vector2 from, Vector2 to, float width, float life)
    {
        Vector2 delta = to - from;
        float half = width * (.16f + .21f * life);
        Vector2 side = new Vector2(-delta.y, delta.x).normalized * half;
        fan[0] = from + side * .57f;
        fan[1] = to + side;
        fan[2] = to - side;
        fan[3] = from - side * .57f;
        air.Poly(colors.Dark, .77f * life, fan);
        air.Bar(from, to, half * .61f, colors.Body, .88f * life);
        air.Bar(from, to, half * .28f, colors.Light, .79f * life);
    }
}
