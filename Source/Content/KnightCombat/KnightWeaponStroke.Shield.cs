using UnityEngine;

namespace Cultiway.Content.KnightCombat;

internal sealed partial class KnightWeaponStroke
{
    /// <summary>宽扫保留整面盾路，翻击和横跨更快收掉余光。</summary>
    private float ShieldTrailLife => maneuver switch
    {
        KnightManeuver.Sweep => .235f,
        KnightManeuver.Bash or KnightManeuver.Ground => .20f,
        _ => .15f
    };

    /// <summary>盾路从当前铁盾取样，暗边和亮面分别沿扫、翻、顶、落的实路张开。</summary>
    private void DrawShield(float time, float linger)
    {
        for (int i = 1; i < path.Count; i++)
        {
            StrokeSample before = path[i - 1], after = path[i];
            if (before.Stage != after.Stage) continue;
            Vector2 a = Pixel(before.Tip), b = Pixel(after.Tip);
            Vector2 push = b - a;
            if (push.sqrMagnitude < .26f || maneuver == KnightManeuver.Guard) continue;
            float life = Mathf.Clamp01(1f - (time - after.At) / linger);
            if (maneuver == KnightManeuver.Counter && after.Stage == 0 || maneuver == KnightManeuver.Withdraw)
            {
                air.Bar(a, b, life * 2.05f, colors.Body, life * .65f);
                continue;
            }
            Vector2 across = new(-push.y, push.x);
            float width = maneuver switch
            {
                KnightManeuver.Bash => 6.7f,
                KnightManeuver.Sweep => 6.3f,
                KnightManeuver.Counter => 3.3f,
                KnightManeuver.Cover => 4.0f,
                _ => 4.8f
            };
            Vector2 side = across.normalized * width;
            fan[0] = a - side * (.35f + .42f * life);
            fan[1] = a + side * (.35f + .42f * life);
            fan[2] = b + side;
            fan[3] = b - side;
            air.Poly(colors.Dark, life * .87f, fan);
            fan[0] = Vector2.Lerp(a, fan[0], .61f);
            fan[1] = Vector2.Lerp(a, fan[1], .61f);
            fan[2] = b + side * .73f;
            fan[3] = b - side * .73f;
            air.Poly(colors.Body, life * ((maneuver == KnightManeuver.Cover) ? .53f : .79f), fan);
            air.Bar(a + side * .48f, b + side * .74f, 1.27f, colors.Light, life);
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
            ground.Bar(stone[0], stone[1], 2.4f, "#CEBA9D", opacity * .91f);
            float drift = age * (3.2f + i % 3 * 1.4f);
            Vector2 shard = stone[1] + CanvasDirection(outward) * (drift * Density * .25f) +
                            Vector2.up * (-17f * age + 38f * age * age);
            ground.Disc(shard, 1.14f + i % 3 * .34f, .80f, i % 3 == 0 ? "#EEE0BE" : "#A08B73", opacity);
        }
        if (age < .12f)
        {
            Vector2 side = CanvasDirection(new Vector2(-groundForward.y, groundForward.x)) * 7.7f;
            Vector2 center = Pixel(landing);
            ground.Bar(center - side, center + side, 3.7f, "#E5CEAA", 1f - age / .12f);
        }
    }

    /// <summary>在地图平面绕盾前方向展开。</summary>
    private static Vector2 RotateShield(Vector2 vector, float angle)
    {
        float cosine = Mathf.Cos(angle), sine = Mathf.Sin(angle);
        return new Vector2(vector.x * cosine - vector.y * sine, vector.x * sine + vector.y * cosine);
    }
}
