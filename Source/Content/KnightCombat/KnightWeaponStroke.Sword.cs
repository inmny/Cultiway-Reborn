using UnityEngine;

namespace Cultiway.Content.KnightCombat;

internal sealed partial class KnightWeaponStroke
{
    /// <summary>宽斩留出刃面，连斩余光要给下一拍留白。</summary>
    private float SwordTrailLife => maneuver switch
    {
        KnightManeuver.Sweep or KnightManeuver.Heavy => .22f,
        KnightManeuver.Flurry or KnightManeuver.Split => .127f,
        _ => .175f
    };

    /// <summary>剑锋扫出来的面和锋尖当拍亮光共用真实持物位置。</summary>
    private void DrawSword(float time, float linger)
    {
        if (path.Count == 0) return;
        bool thrust = maneuver is KnightManeuver.Point or KnightManeuver.Advance;
        bool hold = maneuver is KnightManeuver.Guard or KnightManeuver.Withdraw;
        for (int i = 1; i < path.Count; i++)
        {
            StrokeSample before = path[i - 1], after = path[i];
            if (before.Stage != after.Stage) continue;
            Vector2 a = Pixel(before.Tip), b = Pixel(after.Tip);
            if ((b - a).sqrMagnitude < .18f) continue;
            float life = Mathf.Clamp01(1f - (time - after.At) / linger);
            if (thrust || hold)
            {
                float width = maneuver == KnightManeuver.Advance ? 2.75f : 1.75f;
                air.Bar(a, b, width * life, colors.Dark, life * .79f);
                air.Bar(a, b, width * .46f * life, colors.Body, life * .91f);
                continue;
            }
            float span = maneuver == KnightManeuver.Heavy || maneuver == KnightManeuver.Flurry && after.Stage == 2
                ? .88f : maneuver == KnightManeuver.Sweep || maneuver == KnightManeuver.Split && after.Stage == 1 ? .76f : .58f;
            fan[0] = Vector2.Lerp(a, Pixel(before.Hand), span);
            fan[1] = a;
            fan[2] = b;
            fan[3] = Vector2.Lerp(b, Pixel(after.Hand), span);
            air.Poly(colors.Dark, life * .91f, fan);
            fan[0] = Vector2.Lerp(a, fan[0], .73f);
            fan[3] = Vector2.Lerp(b, fan[3], .81f);
            air.Poly(colors.Body, life * .88f, fan);
            air.Bar(a, b, 1.06f * life, colors.Light, life * .90f);
        }

        StrokeSample front = path[path.Count - 1];
        float power = Mathf.Clamp01(1f - (time - front.At) / linger);
        Vector2 tip = Pixel(front.Tip), hand = Pixel(front.Hand);
        Vector2 axis = (tip - hand).normalized;
        if (axis.sqrMagnitude < .01f) return;
        Vector2 side = new(-axis.y, axis.x);
        Vector2 root = Vector2.Lerp(hand, tip, thrust ? .43f : .16f);
        Vector2 ridge = Vector2.Lerp(root, tip, .64f);
        float edge = (thrust ? 2.5f : hold ? 2.3f : maneuver == KnightManeuver.Heavy ? 4f : 3.1f) * power;
        fan[0] = root;
        fan[1] = ridge + side * (edge + .8f);
        fan[2] = tip;
        fan[3] = ridge - side * (edge * .50f + .5f);
        air.Poly(colors.Dark, power * .96f, fan);
        fan[0] = Vector2.Lerp(root, ridge, .19f);
        fan[1] = ridge + side * edge;
        fan[2] -= axis * .6f;
        fan[3] = Vector2.Lerp(ridge, fan[3], .61f);
        air.Poly(colors.Body, power, fan);
        air.Bar(Vector2.Lerp(root, tip, .45f), tip - axis, (thrust ? .92f : 1.35f) * power, colors.Light, power);
    }
}
