using UnityEngine;

namespace Cultiway.Content.KnightCombat;

internal sealed partial class KnightWeaponStroke
{
    /// <summary>只有真正接触的一小点亮到近白。</summary>
    private const string ShieldImpactCore = "#FFF0D1";

    /// <summary>横扫与冲撞的尾迹多留一拍，架盾与翻打更快收住。</summary>
    private float ShieldTrailLife => maneuver switch
    {
        KnightManeuver.Sweep or KnightManeuver.Bash => .33f,
        KnightManeuver.Cover or KnightManeuver.Withdraw or KnightManeuver.Ground => .29f,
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
            // 外缘随行进逐渐散开。两侧的尾光不填满经过的地面。
            float side = maneuver == KnightManeuver.Sweep && Vector2.Dot(across, after.RimSide) < 0f ? -1f : 1f;
            float sweep = maneuver == KnightManeuver.Sweep ? 1.28f : 1f;
            Vector2 feather = across * (side * sweep * (6.5f + 9f * (1f - life)));
            Vector2 outerA = ShieldRimPoint(before, a, ShieldRimAngle(before, across * side), 1.26f) + feather;
            Vector2 outerB = ShieldRimPoint(after, b, ShieldRimAngle(after, across * side), 1.26f) + feather;
            ShieldTrace(outerA, outerB, .75f + 2.65f * life, life * (.63f + life * .37f));

            Vector2 innerA = ShieldRimPoint(before, a, ShieldRimAngle(before, -across * side), .97f);
            Vector2 innerB = ShieldRimPoint(after, b, ShieldRimAngle(after, -across * side), .97f);
            if ((outerB - innerB).sqrMagnitude < 14f) continue;
            if (maneuver == KnightManeuver.Sweep)
            {
                // 横扫的第二道弧从同一边往里收，扫开的位置仍能看见兵器和人物。
                innerA = Vector2.Lerp(outerA, innerA, .34f);
                innerB = Vector2.Lerp(outerB, innerB, .34f);
            }
            else
            {
                innerA -= feather * .8f;
                innerB -= feather * .8f;
            }
            ShieldTrace(innerA, innerB, .72f + life * 2.15f, life * .94f);
            float lane = maneuver == KnightManeuver.Sweep ? .73f : .37f;
            Vector2 middleA = Vector2.Lerp(outerA, innerA, lane) - motion * (4f * (1f - life));
            Vector2 middleB = Vector2.Lerp(outerB, innerB, lane) - motion * (4f * (1f - life));
            ShieldTrace(middleA, middleB, .65f + 2.9f * life, life * life * .91f);
            if (maneuver is KnightManeuver.Ground or KnightManeuver.Counter or KnightManeuver.Bash)
                ShieldTrace(Vector2.Lerp(outerA, innerA, .69f), Vector2.Lerp(outerB, innerB, .69f),
                    .65f + 2.55f * life, life * life * .78f);
            if (life > .24f && Mathf.FloorToInt(after.At * 36f) % 3 == 0)
            {
                Vector2 ember = outerB + feather * .62f;
                ShieldTaper(air, ember - motion * (4f + 5f * life), ember + motion * (3f * life),
                    .95f + life * .45f, life * .84f, true);
            }
        }

        StrokeSample front = path[path.Count - 1];
        float head = 1f - Mathf.Clamp01((time - front.At) / .145f);
        if (head <= 0f || landedAt >= 0d) return;
        Vector2 facing = CanvasDirection(front.Forward).normalized;
        Vector2 presentation = maneuver is KnightManeuver.Ground or KnightManeuver.Sweep ||
            maneuver == KnightManeuver.Counter && front.Stage > 0 ? motion : facing;
        if (presentation == Vector2.zero) presentation = facing;
        Vector2 center = Pixel(front.Tip);
        float edge = ShieldRimAngle(front, (presentation + Vector2.up * .34f).normalized);
        Vector2 tangent = new(-presentation.y, presentation.x);
        if (Vector2.Dot(tangent, front.RimUp * Mathf.Cos(edge) - front.RimSide * Mathf.Sin(edge)) < 0f)
            tangent = -tangent;
        float spread = (maneuver == KnightManeuver.Sweep ? 25f : 19f) + 6f * (1f - head);
        // 大弧由错开的光片组成。两层错开亮处，间隙不会切断整个弧面。
        for (int i = 0; i < 7; i++)
        {
            float turn = -1.67f + i * .49f;
            float weight = 1f - Mathf.Abs(i - 3f) * .16f;
            float radius = spread + i % 3 * 1.5f;
            Vector2 a = OuterRim(turn, radius);
            Vector2 b = OuterRim(turn + (i % 3 == 1 ? .35f : .48f), radius);
            ShieldTaper(air, a, b, 1.7f + weight * 2.5f, head * (.80f + .20f * weight), true);
            if (i == 6) continue;
            float inner = radius * .52f;
            ShieldTaper(air, OuterRim(turn + .22f, inner), OuterRim(turn + .67f, inner),
                1.45f + weight * 2.2f, head * (.74f + .26f * weight), true);
        }

        if (maneuver == KnightManeuver.Ground || maneuver == KnightManeuver.Counter && front.Stage > 0)
        {
            Vector2 rise = maneuver == KnightManeuver.Ground ? Vector2.up : Vector2.down;
            // 跃落和翻击沿竖向疏开几道长光，方向跟随实际举盾和下压。
            for (int i = -1; i <= 1; i++)
            {
                Vector2 start = center + rise * (37f - Mathf.Abs(i) * 9f) - facing * 11f + facing * (i * 10f);
                Vector2 finish = center - rise * (5f + i * 3f) + facing * (i * 8f);
                ShieldTaper(air, start, finish, 2.45f + (1f - Mathf.Abs(i)) * 1.1f, head, true);
            }
        }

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

        Vector2 OuterRim(float turn, float radius) =>
            ShieldRimPoint(front, center, edge + turn, 1.22f) +
            (presentation * Mathf.Cos(turn) + tangent * Mathf.Sin(turn)) * radius;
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
        air.Bar(from, to, width + .85f, colors.Dark, life * .78f);
        air.Bar(from, to, width, colors.Body, life * .95f);
        if (life > .44f)
            air.Bar(from, to, .65f + width * .39f, colors.Light, life);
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
            canvas.Bar(Vector2.Lerp(from, thick, .46f), Vector2.Lerp(thick, to, .64f),
                .65f + width * .25f, colors.Light, life);
    }

    /// <summary>碰撞先在触点闪白，细火星沿承力或反击方向甩出去。</summary>
    private void DrawShieldContact(Vector2 center, Vector2 forward, Vector2 side, float age, bool guard, bool exhausted)
    {
        if (age < 0f || age >= .37f) return;
        Vector2 across = !guard && maneuver == KnightManeuver.Counter
            ? (Vector2.up + forward * .27f).normalized : side;
        float speed = guard || maneuver == KnightManeuver.Bash ? 122f : 96f;
        float burst = 1f - Mathf.Clamp01(age / .18f);
        if (burst > 0f)
        {
            air.Disc(center, 3.1f + 1.8f * burst, 3.1f + 1.8f * burst, colors.Body, burst * .71f);
            air.Disc(center, 1.5f + 1.4f * burst, 1.5f + 1.4f * burst, ShieldImpactCore, burst);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector2 along = across * sign;
                Vector2 point = center + along * (exhausted ? age * 30f : 0f);
                Vector2 knee = center + along * (10f + age * speed * .46f);
                Vector2 end = center + along * (28f + age * speed) + forward * (7f + sign * 4f);
                ShieldTaper(air, point, knee, 1.6f + 2.1f * burst, burst, true);
                ShieldTaper(air, Vector2.Lerp(knee, end, .17f), end, 1.3f + burst, burst * .96f, true);
                Vector2 branch = knee + forward * (9f + age * 24f);
                ShieldTaper(air, Vector2.Lerp(point, branch, .38f), branch,
                    1.5f + 1.25f * burst, burst, true);
            }
        }
        for (int i = 0; i < 13; i++)
        {
            float time = age - i % 3 * .012f;
            float life = Mathf.Clamp01(1f - time / (.18f + i % 4 * .042f));
            if (time < 0f || life <= 0f) continue;
            float travel = 1f - Mathf.Exp(-time * (6.2f + i % 3));
            float along = (i % 2 == 0 ? -1f : 1f) * (7f + i * 3.4f);
            Vector2 scatter = across * along + forward * ((guard ? -1f : 1f) * (5.5f + i % 4 * 7f));
            Vector2 tip = center + scatter * (.21f + travel) + Vector2.down * (50f * time * time);
            Vector2 tail = tip - scatter.normalized * ((4f + i % 3 * 2f) * life);
            ShieldTaper(air, tail, tip, .87f + life * .87f, life, i % 3 != 1);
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

            float fade = 1f - Mathf.Clamp01((age - i % 4 * .009f) / .36f);
            float half = angleWidth * (.33f + i % 3 * .056f);
            Vector2 a = Pixel(landing + RotateShield(groundForward, angle - half) * length);
            Vector2 b = Pixel(landing + RotateShield(groundForward, angle + half) * length);
            Vector2 back = Pixel(landing + outward * Mathf.Max(0f, length - .24f - i % 3 * .076f));
            stone[0] = back;
            stone[1] = a;
            stone[2] = b;
            ground.Poly(i % 3 == 1 ? "#AD7650" : "#8E4E32", fade * .78f, stone);
            ShieldTaper(ground, a, b, 2.4f + (1f - expansion) * 1.15f, fade, i % 3 != 1);
            if (i % 3 == 1) continue;
            Vector2 inside = Pixel(landing + outward * length * (.53f + i % 3 * .07f));
            Vector2 crack = Vector2.Lerp(a, b, .35f + i % 4 * .10f);
            ShieldTaper(ground, inside, Vector2.Lerp(inside, crack, .74f), 1.85f, fade * .87f, true);
            Vector2 lifted = CanvasDirection(outward) * (age * 18f) + Vector2.up * (116f * age - 234f * age * age);
            Vector2 shard = crack + lifted;
            ShieldTaper(air, shard - lifted * .63f, shard + new Vector2(1.6f, -2.5f), 1.2f + i % 3 * .36f,
                fade, true);
        }
        if (age < .10f)
        {
            Vector2 contact = Pixel(landing);
            float flash = 1f - age / .10f;
            ground.Disc(contact, 3.3f, 2.3f, ShieldImpactCore, flash);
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
