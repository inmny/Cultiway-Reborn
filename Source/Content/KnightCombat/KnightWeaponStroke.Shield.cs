using UnityEngine;

namespace Cultiway.Content.KnightCombat;

internal sealed partial class KnightWeaponStroke
{
    /// <summary>宽扫保留整面盾路，翻击和横跨更快收掉余光。</summary>
    private float ShieldTrailLife => maneuver switch
    {
        KnightManeuver.Sweep or KnightManeuver.Bash or KnightManeuver.Ground => .31f,
        KnightManeuver.Cover or KnightManeuver.Withdraw => .28f,
        _ => .22f
    };

    /// <summary>先铺实际盾路留下的短尾光，再点亮当前盾面和发力的边缘。</summary>
    private void DrawShield(float time, float linger)
    {
        if (path.Count == 0) return;
        float width = maneuver switch
        {
            KnightManeuver.Bash => 10.8f,
            KnightManeuver.Sweep => 11.5f,
            KnightManeuver.Ground => 10f,
            KnightManeuver.Cover => 7.4f,
            _ => 6.6f
        };
        for (int i = 1; i < path.Count; i++)
        {
            StrokeSample before = path[i - 1], after = path[i];
            if (before.Stage != after.Stage) continue;
            Vector2 a = Pixel(before.Tip), b = Pixel(after.Tip);
            Vector2 push = b - a;
            if (push.sqrMagnitude < .26f || maneuver == KnightManeuver.Guard) continue;
            float life = Mathf.Clamp01(1f - (time - after.At) / linger);
            if (maneuver == KnightManeuver.Counter && after.Stage == 0) continue;
            Vector2 side = new Vector2(-push.y, push.x).normalized * width;
            if (maneuver is KnightManeuver.Cover or KnightManeuver.Withdraw)
            {
                // 移动时留下两道边，间隙里还能看见人物和运动方向。
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Vector2 offset = side * (sign * .64f);
                    ShieldBand(a + offset * life, b + offset, 3.6f, life * .84f, air);
                }
                continue;
            }
            ShieldBand(a, b, width * (.40f + .60f * life), life * life * .86f, air);
            if (maneuver == KnightManeuver.Sweep)
            {
                fan[0] = Vector2.Lerp(a, Pixel(before.Hand), .83f);
                fan[1] = a;
                fan[2] = b;
                fan[3] = Vector2.Lerp(b, Pixel(after.Hand), .83f);
                air.Poly(colors.Body, life * life * .77f, fan);
            }
        }

        StrokeSample front = path[path.Count - 1];
        float head = 1f - Mathf.Clamp01((time - front.At) / .13f);
        if (head <= 0f || landedAt >= 0d) return;
        Vector2 tip = Pixel(front.Tip);
        Vector2 ahead = CanvasDirection(front.Forward).normalized;
        if (maneuver == KnightManeuver.Ground)
        {
            // 盾举高与下落都留亮脊，地影继续留在实际脚下。
            ShieldBand(tip + Vector2.up * 23f - ahead * 8f, tip, 8.5f, head, air);
            return;
        }
        if (maneuver == KnightManeuver.Counter && front.Stage > 0)
        {
            ShieldBand(tip + Vector2.down * 20f - ahead * 8f, tip, 6.5f, head, air);
            return;
        }
        if (maneuver == KnightManeuver.Sweep) return;

        // 挡和压分别保留大盾边。亮边两头回卷，中间始终露出实装盾。
        float spread = maneuver == KnightManeuver.Guard ? 16f : maneuver == KnightManeuver.Bash ? 15f : 12f;
        Vector2 across = new(-ahead.y, ahead.x);
        Vector2 peak = tip + ahead * 7f;
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector2 wing = across * sign;
            Vector2 end = tip + wing * spread - ahead * 3f;
            Vector2 knee = peak + wing * spread * .60f;
            ShieldBand(end, knee, 4.2f, head * .93f, air);
            ShieldBand(knee, peak + wing * 3.0f, 4.7f, head, air);
        }
    }

    /// <summary>沿一段真实运动或受力方向铺薄暗边、金色主体和窄亮芯。</summary>
    private void ShieldBand(Vector2 from, Vector2 to, float half, float alpha, PixelWorldCanvas canvas)
    {
        canvas.Bar(from, to, half + 1.6f, colors.Dark, alpha * .90f);
        canvas.Bar(from, to, half, colors.Body, alpha);
        canvas.Bar(Vector2.Lerp(from, to, .30f), to, Mathf.Max(1.1f, half * .38f), colors.Light, alpha);
    }

    /// <summary>命中才从真正触点压出亮面和飞屑。上下翻击与盾面横撞各有自己的出光方向。</summary>
    private void DrawShieldContact(Vector2 center, Vector2 forward, Vector2 side, float age, bool guard, bool exhausted)
    {
        float life = 1f - Mathf.Clamp01(age / .37f);
        if (life <= 0f || age < 0f) return;
        Vector2 across = !guard && maneuver == KnightManeuver.Counter
            ? (Vector2.up + forward * .32f).normalized : side;
        float width = guard || maneuver == KnightManeuver.Bash ? 23f : 16f;
        float flash = 1f - Mathf.Clamp01(age / .19f);
        if (flash > 0f)
        {
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector2 rim = center + across * (sign * width * (.64f + age * 2.6f));
                Vector2 elbow = Vector2.Lerp(center, rim, .61f) + forward * (guard ? 3.2f : 6.2f);
                Vector2 root = center + across * (exhausted ? sign * age * 42f : 0f);
                ShieldBand(root, elbow, 6.1f * flash + .6f, flash, air);
                ShieldBand(elbow, rim, 3.3f * flash + .5f, flash, air);
            }
        }
        for (int i = -4; i <= 4; i++)
        {
            Vector2 scatter = across * (i * 9.7f) + forward * ((guard ? -1f : 1f) * (22f + (i * i % 4) * 6f));
            Vector2 shard = center + scatter * (age + .075f) + Vector2.down * (35f * age * age);
            air.Bar(shard - scatter.normalized * (2f + life * 6f), shard, 1f + life * 1.35f,
                i % 2 == 0 ? colors.Light : colors.Body, life);
        }
    }

    /// <summary>盾底落地后画低矮前向压痕，实际被墙挡住的方向也裁掉尘浪。</summary>
    private void DrawShieldGround(float age)
    {
        float expansion = Mathf.Clamp01(age / .22f);
        float reach = KnightShieldImpact.Radius * (1f - (1f - expansion) * (1f - expansion));
        float opacity = 1f - Mathf.Clamp01((age - .035f) / .375f);
        const int segments = 12;
        for (int i = 0; i < segments; i++)
        {
            float angle = Mathf.Lerp(-KnightShieldImpact.HalfAngle, KnightShieldImpact.HalfAngle,
                (i + .5f) / segments) * Mathf.Deg2Rad;
            Vector2 outward = RotateShield(groundForward, angle);
            float length = reach * (.83f + i % 4 * .055f);
            Vector2 point = landing + outward * length;
            if (!KnightTechniqueRuntimeService.IsStraightPathClear(landing, point)) continue;
            stone[0] = Pixel(landing + RotateShield(groundForward, angle - .071f) * length);
            stone[1] = Pixel(landing + RotateShield(groundForward, angle + .071f) * length);
            stone[2] = Pixel(landing + outward * Mathf.Max(0f, length - .39f - i % 3 * .055f));
            ground.Poly("#715B4A", opacity * .91f, stone);
            ShieldBand(stone[0], stone[1], 3f, opacity * (1f - .52f * expansion), ground);
            if (i % 3 != 1 && expansion > .25f)
                ground.Bar(stone[2], Vector2.Lerp(stone[0], stone[1], .48f), 2.1f, "#F4C479", opacity * .82f);
            float drift = age * (3.2f + i % 3 * 1.4f);
            Vector2 shard = stone[1] + CanvasDirection(outward) * (drift * Density * .25f) +
                            Vector2.up * (-17f * age + 38f * age * age);
            ground.Disc(shard, 1.14f + i % 3 * .34f, .80f, i % 3 == 0 ? "#EEE0BE" : "#A08B73", opacity);
        }
        if (age < .12f)
        {
            Vector2 side = CanvasDirection(new Vector2(-groundForward.y, groundForward.x)) * 7.7f;
            Vector2 center = Pixel(landing);
            ShieldBand(center - side, center + side, 4.3f, 1f - age / .12f, ground);
        }
    }

    /// <summary>在地图平面绕盾前方向展开。</summary>
    private static Vector2 RotateShield(Vector2 vector, float angle)
    {
        float cosine = Mathf.Cos(angle), sine = Mathf.Sin(angle);
        return new Vector2(vector.x * cosine - vector.y * sine, vector.x * sine + vector.y * cosine);
    }
}
