using UnityEngine;

namespace Cultiway.Content.KnightCombat;

internal sealed partial class KnightWeaponStroke
{
    /// <summary>重斩和横扫保留大形，连斧较早让出下一拍的位置。</summary>
    private float AxeTrailLife => maneuver switch
    {
        KnightManeuver.Sweep or KnightManeuver.Withdraw => .30f,
        KnightManeuver.Split => .205f,
        KnightManeuver.Whirl => .43f,
        _ => .26f
    };

    /// <summary>把真实斧口和持斧手之间的厚度，沿每拍实际刃路画成铜面。</summary>
    private void DrawAxe(float time, float linger)
    {
        bool whirl = maneuver == KnightManeuver.Whirl;
        for (int i = 1; i < path.Count; i++)
        {
            var previous = path[i - 1];
            var next = path[i];
            if ((!whirl && previous.Stage != next.Stage) || maneuver == KnightManeuver.Guard) continue;
            Vector2 from = Pixel(previous.Tip), to = Pixel(next.Tip);
            Vector2 delta = to - from;
            if (delta.sqrMagnitude < .48f) continue;
            float life = Mathf.Clamp01(1f - (time - next.At) / linger);
            if (whirl)
            {
                // 宽铜面跟着新刃口推进，后半圈退成断开的暗锋和薄亮纹。
                DrawAxeWheel(previous, next, from, to, life);
                continue;
            }
            bool heavy = maneuver == KnightManeuver.Heavy || maneuver == KnightManeuver.Split && next.Stage == 2;
            float depth = heavy ? .73f : maneuver switch
            {
                KnightManeuver.Sweep => .66f, KnightManeuver.Pull => .42f, KnightManeuver.Advance => .68f,
                KnightManeuver.Lift => .51f, KnightManeuver.Withdraw => .45f, _ => .57f
            };
            Vector2 side = new(-delta.y, delta.x);
            Vector2 inFrom = Vector2.Lerp(from, Pixel(previous.Hand), depth);
            Vector2 inTo = Vector2.Lerp(to, Pixel(next.Hand), depth);
            if (Mathf.Abs(Vector2.Dot(inTo - to, side.normalized)) < 4f)
            {
                // 刃面侧着经过镜头时留窄暗面，快速上撩仍能看出斧头在升高。
                Vector2 inset = side.normalized * (heavy ? 6f : 4f);
                if (Vector2.Dot(inTo - to, side) < 0f) inset = -inset;
                inFrom += inset;
                inTo += inset;
            }
            AxeRibbon(from, to, inFrom, inTo, life, heavy);
        }

        if (path.Count == 0) return;
        var sample = path[path.Count - 1];
        float head = Mathf.Clamp01(1f - (time - sample.At) / .11f);
        if (head <= .05f) return;
        Vector2 blade = Pixel(sample.Tip), hand = Pixel(sample.Hand);
        Vector2 across = new(-(blade - hand).y, (blade - hand).x);
        across = across.normalized;
        if (maneuver == KnightManeuver.Guard)
        {
            // 架锋以斧柄的长边为主，碰撞火星另从真正的挡点画出。
            Vector2 far = blade + (blade - hand).normalized * 7f;
            air.Bar(hand - across * 2.3f, far - across * 2.3f, 2.25f, colors.Dark, head);
            air.Bar(hand, far, 1.85f, colors.Body, head);
            air.Bar(Vector2.Lerp(hand, blade, .35f), far, .85f, colors.Light, head);
            air.Bar(far - across * 4f, far + across * 3f, 1.2f, colors.Body, head);
            return;
        }
        // 厚亮处聚在刃口，余光的暗铜贴着真实走过的扇面。
        Vector2 root = Vector2.Lerp(blade, hand, .39f);
        air.Bar(root, blade, 2.3f, colors.Body, head * .94f);
        air.Bar(blade - across * 4.7f, blade + across * 2.4f, 1.3f, colors.Light, head);
    }

    /// <summary>亮面沿外缘移动，内侧很快退成暗铜。</summary>
    private void AxeRibbon(Vector2 from, Vector2 to, Vector2 inFrom, Vector2 inTo, float life, bool heavy)
    {
        fan[0] = inFrom;
        fan[1] = from;
        fan[2] = to;
        fan[3] = inTo;
        air.Poly(colors.Dark, .88f * life, fan);
        fan[0] = Vector2.Lerp(from, inFrom, heavy ? .58f : .47f);
        fan[3] = Vector2.Lerp(to, inTo, heavy ? .76f : .62f);
        air.Poly(colors.Body, life * (.45f + life * .49f), fan);
        air.Bar(from, to, .50f + (heavy ? 2.4f : 1.65f) * life, colors.Light, life);
        if (life > .62f)
            air.Bar(Vector2.Lerp(from, to, .36f), to, heavy ? .93f : .65f, Edge, life);
    }

    /// <summary>铜面、外缘飞光及内圈反光都取样已走过的斧刃。</summary>
    private void DrawAxeWheel(in StrokeSample previous, in StrokeSample next, Vector2 from, Vector2 to, float life)
    {
        Vector2 previousHand = Pixel(previous.Hand), hand = Pixel(next.Hand);
        float depth = (next.Stage == 0 ? .66f : .79f) * (.26f + life * .74f);
        Vector2 innerFrom = Vector2.Lerp(from, previousHand, depth * .85f);
        Vector2 innerTo = Vector2.Lerp(to, hand, depth);
        AxeRibbon(from, to, innerFrom, innerTo, life, next.Stage == 1 && life > .58f);

        // 留出连续可见的空隙。短弧跟斧头走，退到尾部时逐节消散。
        float facet = Mathf.Sin(next.At * 83f);
        if (facet > .05f && life > .23f)
        {
            Vector2 a = Vector2.Lerp(from, previousHand, .81f), b = Vector2.Lerp(to, hand, .82f);
            air.Bar(a, Vector2.Lerp(a, b, .62f), 1.1f + life * .9f, colors.Body, life * .76f);
        }
        if (facet < -.42f && life > .38f)
        {
            Vector2 outer = (to - hand).normalized;
            air.Bar(from + outer * 3.6f, Vector2.Lerp(from, to, .73f) + outer * 5.3f,
                .72f + life, colors.Light, life * .88f);
        }
    }

    /// <summary>实际接触决定亮峰方向，真被拉动时才添脚下擦痕。</summary>
    private void DrawAxeContact(Vector2 point, Vector2 forward, Vector2 side, float age, bool guard, bool armor,
        int stage, long dragged, Vector2 start)
    {
        if (age < 0f || age >= .34f) return;
        bool heavy = !guard && (maneuver == KnightManeuver.Heavy || maneuver == KnightManeuver.Split && stage == 2 ||
            maneuver == KnightManeuver.Whirl && stage == 1);
        Vector2 up = new(0f, -1f);
        Vector2 scatter = guard || maneuver is KnightManeuver.Sweep or KnightManeuver.Withdraw or KnightManeuver.Whirl ? side :
            heavy || maneuver == KnightManeuver.Lift ? (up + forward * .38f).normalized : forward;
        float flash = Mathf.Clamp01(1f - age / (heavy ? .17f : .125f));
        if (flash > 0f)
        {
            air.Disc(point, 4.2f + flash * 2f, 3.3f + flash, colors.Body, flash);
            air.Disc(point, 1.3f + flash * 1.4f, 1.1f + flash, Edge, flash);
            float span = guard ? 19f : heavy ? 24f : 16f;
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector2 mid = point + scatter * (sign * span * .42f);
                Vector2 end = point + scatter * (sign * (span + age * 44f)) + forward * (heavy ? 4f : 5.5f);
                air.Bar(point + scatter * sign * 2f, mid, 2.3f * flash + .6f, colors.Light, flash);
                air.Bar(Vector2.Lerp(mid, end, .12f), end, 1.7f * flash + .5f, colors.Body, flash);
            }
        }
        int count = heavy ? 11 : 7;
        for (int i = 0; i < count; i++)
        {
            float life = Mathf.Clamp01(1f - age / (.19f + i % 4 * .036f));
            if (life <= 0f) continue;
            float sideward = (i % 2 == 0 ? 1f : -1f) * (7f + i * 2.7f);
            Vector2 spread = scatter * sideward + forward * (6f + i % 4 * 3.8f);
            Vector2 end = point + spread * (.23f + age * 4.1f) + up * (age * (24f - 106f * age));
            if (armor && i % 3 == 0)
                air.Disc(end, 1.5f + life * 1.5f, .85f + life, "#FFE3A1", life);
            else
                air.Bar(end - spread.normalized * (3.5f + life * 4f), end, .82f + life * .84f,
                    i % 3 == 0 ? colors.Light : colors.Body, life);
        }
        if (dragged <= 0 || World.world.units.get(dragged) is not { } target || !target.isAlive()) return;
        Vector2 endFoot = target.current_position;
        if ((endFoot - start).sqrMagnitude < .015f) return;
        Vector2 a = Pixel(start), b = Pixel(endFoot);
        float dragLife = 1f - age / .34f;
        ground.Bar(a, b, 2.35f, "#78523A", dragLife * .88f);
        ground.Bar(Vector2.Lerp(a, b, .22f) + side * 2.2f, b + side * 2.2f, .89f, colors.Light, dragLife);
    }
}
