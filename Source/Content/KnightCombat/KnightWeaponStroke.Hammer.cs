using UnityEngine;

namespace Cultiway.Content.KnightCombat;

internal sealed partial class KnightWeaponStroke
{
    /// <summary>回轮保留半圈余势，急停与倒柄留下更短的锤影。</summary>
    private float HammerTrailLife => maneuver switch
    {
        KnightManeuver.Whirl => .36f, KnightManeuver.Sweep => .29f, KnightManeuver.Withdraw => .135f, _ => .22f
    };

    /// <summary>重挥把亮面和后坐集中在实际最重的一拍。</summary>
    private bool HammerHeavy(int stage) => maneuver is KnightManeuver.Heavy or KnightManeuver.Skyfall or KnightManeuver.Ground ||
        stage == 1 && maneuver is KnightManeuver.Whirl or KnightManeuver.Split;

    /// <summary>画布按行向下数，真实器物立起时高度也要加在平面纵向。</summary>
    private Vector2 HammerCanvasVector(Vector3 vector) => new Vector2(vector.x, -vector.y - vector.z) * CanvasDensity;

    /// <summary>实体挡面接触只出一次短反馈，回收仍由正式动作处理。</summary>
    internal static void HammerBlocked(Actor source, long cast, Vector3 point, Vector2 forward, double at, bool stopped)
    {
        if (!active.TryGetValue(cast, out var stroke) || stroke.weapon != "hammer") return;
        if (stroke.sparks.Exists(spark => spark.Guard && at - spark.At < .075d)) return;
        Contact(source, cast, point, forward, at, true, opposed: true);
        if (stopped) stroke.readEnd = true;
    }

    /// <summary>锤头用宽短的分层铁影，影子只留在实际走过的锤路上。</summary>
    private void DrawHammer(float time, float linger)
    {
        for (int i = 1; i < path.Count; i++)
        {
            var old = path[i - 1];
            var sample = path[i];
            if (sample.Stage != old.Stage && maneuver != KnightManeuver.Whirl) continue;
            Vector2 a = Pixel(old.Tip), b = Pixel(sample.Tip);
            Vector2 travel = b - a;
            if (travel.sqrMagnitude < .85f) continue;
            if (maneuver == KnightManeuver.Skyfall && sample.Tip.z >= old.Tip.z - .025f) continue;
            float fade = Mathf.Clamp01(1f - (time - sample.At) / linger);
            bool heavy = HammerHeavy(sample.Stage);
            Vector2 side = new Vector2(-travel.y, travel.x).normalized;
            float breadth = Mathf.Clamp(Mathf.Abs(Vector2.Dot(sample.RimUp + sample.RimSide, side)) + 2.1f, 2.9f, 5.4f);
            if (maneuver == KnightManeuver.Withdraw) breadth *= .53f;
            if (maneuver == KnightManeuver.Counter && sample.Stage == 0) breadth *= .63f;
            float half = breadth * (.31f + fade * .69f) * (heavy ? 1.45f : 1.12f);
            float notch = Mathf.Sin((sample.At * 97f)) > .55f ? .57f : 1f;
            fan[0] = a - side * half * .76f;
            fan[1] = a + side * half * notch;
            fan[2] = b + side * half * .91f;
            fan[3] = b - side * half * .91f;
            air.Poly(colors.Dark, fade * .91f, fan);
            fan[0] = Vector2.Lerp(a, fan[0], .44f);
            fan[1] = Vector2.Lerp(a, fan[1], .64f);
            fan[2] = Vector2.Lerp(b, fan[2], .73f);
            fan[3] = Vector2.Lerp(b, fan[3], .61f);
            air.Poly(colors.Body, fade * (.50f + fade * .48f), fan);
            if (fade > .44f)
                air.Bar(a + side * half * .50f, b + side * half * .58f, (heavy ? 2f : 1.25f) * fade,
                    colors.Light, fade * notch);
            if (maneuver is KnightManeuver.Whirl or KnightManeuver.Sweep && notch < 1f)
                air.Bar(a - side * (half + 2.5f), Vector2.Lerp(a, b, .64f) - side * (half + 3.8f),
                    .72f + fade, colors.Light, fade * .76f);
        }

        if (path.Count == 0) return;
        var head = path[path.Count - 1];
        float glow = 1f - Mathf.Clamp01((time - head.At) / .09f);
        if (glow <= .1f || maneuver == KnightManeuver.Skyfall && Source.position_height > 1.9f) return;
        Vector2 center = Pixel(head.Tip);
        Vector2 edge = head.RimSide + head.RimUp * .45f;
        if (edge.sqrMagnitude < 1f) edge = new Vector2(-head.Forward.y, head.Forward.x) * 2.3f;
        if (maneuver == KnightManeuver.Withdraw) edge *= .52f;
        air.Bar(center - edge * 1.65f, center + edge * 1.65f, 3.4f, colors.Dark, glow * .85f);
        air.Bar(center - edge * 1.33f, center + edge * 1.33f, HammerHeavy(head.Stage) ? 2.15f : 1.52f, colors.Light, glow);
        air.Bar(center, center + edge * .83f, .85f, Edge, glow);
    }

    /// <summary>锤面撞击先亮成一块，碎屑沿实际接触的相对方向散开。</summary>
    private void DrawHammerContact(Vector2 point, Vector2 forward, float age, bool blocked, int stage)
    {
        if (age < 0f || age >= .37f) return;
        bool heavy = !blocked && HammerHeavy(stage);
        Vector2 side = new(-forward.y, forward.x);
        float flash = 1f - Mathf.Clamp01(age / (heavy ? .16f : .104f));
        float lift = !blocked && maneuver == KnightManeuver.Counter ? -1f : heavy ? 1f : 0f;
        if (flash > 0f)
        {
            float width = (heavy ? 11.5f : 7.2f) * (.56f + .44f * flash);
            air.Bar(point - side * width, point + side * width, (heavy ? 5f : 3.8f) * flash,
                blocked ? "#A76A37" : colors.Body, flash);
            air.Bar(point - side * width * .62f, point + side * width * .62f, 2.85f * flash, Edge, flash);
            air.Bar(point + side * width * .54f, point + side * width * 1.3f + forward * 4f,
                1.25f * flash, colors.Light, flash);
        }
        int count = heavy ? 12 : 8;
        for (int i = 0; i < count; i++)
        {
            float life = 1f - Mathf.Clamp01(age / (.20f + i % 4 * .044f));
            if (life <= 0f) continue;
            Vector2 line = forward * (3.5f + i % 4 * 8.1f) + side * ((i % 2 == 0 ? 1f : -1f) * (5f + 2.7f * i));
            Vector2 tip = point + line * (.22f + age * 3.5f) + Vector2.up * (age * (29f * lift - age * 99f));
            air.Bar(tip - line.normalized * (2.5f + life * (heavy ? 6.6f : 3.8f)), tip,
                .62f + life * 1.28f, i % 3 == 0 ? Edge : colors.Body, life);
        }
    }

}
