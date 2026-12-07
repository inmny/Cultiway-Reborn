using UnityEngine;

namespace Cultiway.Content.KnightCombat;

internal sealed partial class KnightWeaponStroke
{
    /// <summary>扫过的边缘稍晚退光，承力和翻打更快收住。</summary>
    private float ShieldTrailLife => maneuver switch
    {
        KnightManeuver.Sweep or KnightManeuver.Bash => .29f,
        KnightManeuver.Cover or KnightManeuver.Withdraw or KnightManeuver.Ground => .25f,
        _ => .21f
    };

    /// <summary>运动中保留尖细的余光，最亮的一段随实装盾转过来。</summary>
    /// <param name="time">本次施放已经过的世界秒数。</param>
    /// <param name="linger">运动痕迹的寿命。</param>
    private void DrawShield(float time, float linger)
    {
        if (path.Count == 0) return;
        Vector2 motion = default;
        for (int i = 1; i < path.Count; i++)
        {
            StrokeSample before = path[i - 1], after = path[i];
            if (before.Stage != after.Stage) continue;
            Vector2 a = Pixel(before.Tip), b = Pixel(after.Tip);
            Vector2 delta = b - a;
            if (delta.sqrMagnitude < .82f || maneuver == KnightManeuver.Guard ||
                maneuver == KnightManeuver.Counter && after.Stage == 0) continue;

            motion = delta.normalized;
            Vector2 across = new(-motion.y, motion.x);
            float life = Mathf.Clamp01(1f - (time - after.At) / linger);
            // 每条线都取盾缘在这两帧的位置，内外两道之间留出原本的地面。
            float side = maneuver == KnightManeuver.Sweep && Vector2.Dot(across, after.RimSide) < 0f ? -1f : 1f;
            Vector2 feather = across * (side * (2.0f + 3.2f * (1f - life)));
            Vector2 outerA = ShieldRimPoint(before, a, ShieldRimAngle(before, across * side), 1.26f) + feather;
            Vector2 outerB = ShieldRimPoint(after, b, ShieldRimAngle(after, across * side), 1.26f) + feather;
            float width = maneuver == KnightManeuver.Sweep ? 2.6f : 1.9f;
            ShieldTrace(outerA, outerB, .53f + width * life, life * (.44f + life * .56f));

            Vector2 innerA = ShieldRimPoint(before, a, ShieldRimAngle(before, -across * side), .97f);
            Vector2 innerB = ShieldRimPoint(after, b, ShieldRimAngle(after, -across * side), .97f);
            if ((outerB - innerB).sqrMagnitude < 14f) continue;
            if (maneuver == KnightManeuver.Sweep)
            {
                // 横扫的第二道弧从同一边往里收，扫开的位置仍能看见兵器和人物。
                innerA = Vector2.Lerp(outerA, innerA, .34f);
                innerB = Vector2.Lerp(outerB, innerB, .34f);
            }
            ShieldTrace(innerA, innerB, .58f + life * 1.16f, life * .72f);
        }

        StrokeSample front = path[path.Count - 1];
        float head = 1f - Mathf.Clamp01((time - front.At) / .11f);
        if (head <= 0f || landedAt >= 0d) return;
        Vector2 facing = CanvasDirection(front.Forward).normalized;
        Vector2 presentation = maneuver is KnightManeuver.Ground or KnightManeuver.Sweep ||
            maneuver == KnightManeuver.Counter && front.Stage > 0 ? motion : facing;
        if (presentation == Vector2.zero) presentation = facing;
        Vector2 center = Pixel(front.Tip);
        float edge = ShieldRimAngle(front, (presentation + Vector2.up * .34f).normalized);
        // 盾缘受光分两折。每折只在中间擦亮，末端逐段变细。
        for (int i = 0; i < 7; i++)
        {
            float start = edge - 1.35f + i * .36f;
            Vector2 offset = presentation * 2.35f;
            Vector2 a = ShieldRimPoint(front, center, start, 1.37f) + offset;
            Vector2 b = ShieldRimPoint(front, center, start + .36f, 1.37f) + offset;
            float bevel = 1f - Mathf.Abs(i - 3f) * .21f;
            ShieldTaper(air, a, b, 1.3f + 1.95f * bevel, head * (.66f + .34f * bevel), i is >= 1 and <= 5);
        }
        Vector2 rim = ShieldRimPoint(front, center, edge + 1.61f, 1.38f);
        Vector2 end = ShieldRimPoint(front, center, edge + 2.05f, 1.38f);
        ShieldTaper(air, rim, end, 1.6f, .76f * head, true);
    }

    /// <summary>器物的方向与离地高度一起投到画面。</summary>
    private Vector2 ShieldCanvasVector(Vector3 direction) =>
        CanvasDirection(new Vector2(direction.x, direction.y + direction.z)) * CanvasDensity;

    /// <summary>找盾缘朝画面给定方向伸得最远的那一处。</summary>
    private static float ShieldRimAngle(in StrokeSample sample, Vector2 outward) =>
        Mathf.Atan2(Vector2.Dot(sample.RimUp, outward), Vector2.Dot(sample.RimSide, outward));

    /// <summary>用已经投影后的两条轴，取实际转动中的盾缘位置。</summary>
    private static Vector2 ShieldRimPoint(in StrokeSample sample, Vector2 center, float angle, float radius) =>
        center + (sample.RimSide * Mathf.Cos(angle) + sample.RimUp * Mathf.Sin(angle)) * radius;

    /// <summary>衔接相邻帧的细线，让高速位移仍然留下连续边缘。</summary>
    private void ShieldTrace(Vector2 from, Vector2 to, float width, float life)
    {
        if ((to - from).sqrMagnitude < .36f || life < .06f) return;
        air.Bar(from, to, width + .65f, colors.Dark, life * .68f);
        air.Bar(from, to, width, colors.Body, life * .88f);
        if (life > .44f)
            air.Bar(from, to, .53f + width * .31f, colors.Light, life * .92f);
    }

    /// <summary>一段光从较厚处收成尖端，亮芯局限在本段中间。</summary>
    private void ShieldTaper(PixelWorldCanvas canvas, Vector2 from, Vector2 to, float width, float life, bool bright = false)
    {
        Vector2 delta = to - from;
        if (delta.sqrMagnitude < .18f || life < .04f) return;
        Vector2 wing = new Vector2(-delta.y, delta.x).normalized * width;
        Vector2 thick = Vector2.Lerp(from, to, .43f);
        fan[0] = from;
        fan[1] = thick + wing * 1.6f;
        fan[2] = to;
        fan[3] = thick - wing * 1.6f;
        canvas.Poly(colors.Dark, life * .64f, fan);
        fan[1] = thick + wing;
        fan[3] = thick - wing;
        canvas.Poly(colors.Body, life * .95f, fan);
        if (bright)
            canvas.Bar(Vector2.Lerp(from, thick, .66f), Vector2.Lerp(thick, to, .67f),
                .53f + width * .17f, colors.Light, life);
    }

    /// <summary>碰撞先在触点闪白，细火星沿承力或反击方向甩出去。</summary>
    private void DrawShieldContact(Vector2 center, Vector2 forward, Vector2 side, float age, bool guard, bool exhausted)
    {
        if (age < 0f || age >= .37f) return;
        Vector2 across = !guard && maneuver == KnightManeuver.Counter
            ? (Vector2.up + forward * .27f).normalized : side;
        float speed = guard || maneuver == KnightManeuver.Bash ? 84f : 68f;
        float burst = 1f - Mathf.Clamp01(age / .121f);
        if (burst > 0f)
        {
            air.Disc(center, 3.1f + 1.8f * burst, 3.1f + 1.8f * burst, colors.Body, burst * .71f);
            air.Disc(center, 1.5f + 1.4f * burst, 1.5f + 1.4f * burst, colors.Light, burst);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector2 along = across * sign;
                Vector2 point = center + along * (exhausted ? age * 30f : 0f);
                Vector2 knee = center + along * (8.5f + age * speed * .46f);
                Vector2 end = center + along * (14f + age * speed) + forward * (4f + sign * 2.4f);
                ShieldTaper(air, point, knee, 1.6f + 2.1f * burst, burst, true);
                ShieldTaper(air, knee, end, 1.3f + burst, burst * .86f, true);
            }
        }
        for (int i = 0; i < 9; i++)
        {
            float time = age - i % 3 * .012f;
            float life = Mathf.Clamp01(1f - time / (.18f + i % 4 * .042f));
            if (time < 0f || life <= 0f) continue;
            float travel = 1f - Mathf.Exp(-time * (6.2f + i % 3));
            float along = (i % 2 == 0 ? -1f : 1f) * (6f + i * 2.65f);
            Vector2 scatter = across * along + forward * ((guard ? -1f : 1f) * (4.8f + i % 4 * 5.2f));
            Vector2 tip = center + scatter * (.12f + travel) + Vector2.down * (50f * time * time);
            Vector2 tail = tip - scatter.normalized * ((3.5f + i % 3 * 1.3f) * life);
            ShieldTaper(air, tail, tip, .78f + life * .75f, life, i % 3 != 1);
        }
    }

    /// <summary>落盾压出贴地尘片，碎裂高光沿实际冲击扇面错开向前。</summary>
    private void DrawShieldGround(float age)
    {
        float expansion = Mathf.Clamp01(age / .21f);
        float reach = KnightShieldImpact.Radius * (1f - (1f - expansion) * (1f - expansion));
        const int segments = 12;
        float span = KnightShieldImpact.HalfAngle * Mathf.Deg2Rad;
        float angleWidth = 2f * span / segments;
        for (int i = 0; i < segments; i++)
        {
            float angle = -span + angleWidth * (i + .5f);
            Vector2 outward = RotateShield(groundForward, angle);
            float length = reach * (.83f + i % 4 * .055f);
            Vector2 point = landing + outward * length;
            if (!KnightTechniqueRuntimeService.IsStraightPathClear(landing, point)) continue;

            float fade = 1f - Mathf.Clamp01((age - i % 4 * .009f) / .32f);
            float half = angleWidth * (.33f + i % 3 * .056f);
            Vector2 a = Pixel(landing + RotateShield(groundForward, angle - half) * length);
            Vector2 b = Pixel(landing + RotateShield(groundForward, angle + half) * length);
            Vector2 back = Pixel(landing + outward * Mathf.Max(0f, length - .24f - i % 3 * .076f));
            stone[0] = back;
            stone[1] = a;
            stone[2] = b;
            ground.Poly(i % 3 == 1 ? "#90806B" : "#67594C", fade * .67f, stone);
            ShieldTaper(ground, a, b, 1.3f + (1f - expansion) * .7f, fade * .83f, i % 3 != 1);
            if (i % 3 == 1) continue;
            Vector2 shard = Vector2.Lerp(a, b, .24f + i % 4 * .15f) + Vector2.up * (30f * age - 82f * age * age);
            ground.Disc(shard, 1.15f + i % 3 * .39f, .85f, "#AF9275", fade);
            ground.Bar(shard + Vector2.up, shard + new Vector2(1.6f, -.4f), .54f, "#EBD5AD", fade * .88f);
        }
        if (age < .10f)
        {
            Vector2 contact = Pixel(landing);
            float flash = 1f - age / .10f;
            ground.Disc(contact, 3.3f, 2.3f, colors.Light, flash);
            ground.Disc(contact, 6.3f * flash, 3.4f * flash, colors.Body, flash * .41f);
        }
    }

    /// <summary>在地图平面绕盾前方向展开。</summary>
    private static Vector2 RotateShield(Vector2 vector, float angle)
    {
        float cosine = Mathf.Cos(angle), sine = Mathf.Sin(angle);
        return new Vector2(vector.x * cosine - vector.y * sine, vector.x * sine + vector.y * cosine);
    }
}
