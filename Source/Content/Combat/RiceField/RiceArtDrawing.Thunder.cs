using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.RiceField;

internal static partial class RiceArtDrawing
{
    internal static readonly Vector2 ThunderOrigin = P(47, 89);
    internal static readonly Vector2 HammerPoint = P(147, 86);
    internal const float CurrentDelay = .066f, CurrentSpeed = 111f;

    /// <summary>传播前沿来自凿点和实际经过的时间。</summary>
    internal static float CurrentFront(float time) => Clamp((time - Impact - CurrentDelay) * CurrentSpeed, 0, 51);

    /// <summary>锤面有厚重的冷灰暗面，凿向地面的边沿接住最亮的一拍。</summary>
    private static void Hammer(PixelWorldCanvas canvas, Vector2 grip, Vector2 face, float alpha)
    {
        Vector2 direction = (face - grip).normalized;
        Vector2 At(float x, float y) => face + P(direction.x * x - direction.y * y, direction.y * x + direction.x * y);
        canvas.Bar(grip, At(-10, 0), 2.6f, "#29323c", alpha);
        canvas.Bar(grip, At(-9, 0), 1f, "#ae9768", alpha);
        canvas.Poly("#253241", alpha, At(-18,-14), At(-4,-15), At(1,-11), At(1,10),
            At(-5,14), At(-18,12), At(-22,7), At(-22,-9));
        canvas.Poly("#597582", alpha, At(-19,-11), At(-5,-15), At(-5,11), At(-17,12), At(-20,7));
        canvas.Poly("#9fb5b7", alpha, At(-18,-11), At(-5,-14), At(-7,-8), At(-17,-5), At(-20,-7));
        canvas.Poly("#7eaeba", alpha, At(-5,-14), At(0,-10), At(0,10), At(-6,13), At(-7,8), At(-7,-8));
        canvas.Bar(At(-4,-8), At(-4,8), .7f, "#d0eee6", alpha);
        canvas.Poly("#264f63", alpha, At(-18,-1), At(-14,-6), At(-9,-1), At(-14,3));
        if (alpha > .6f) Spark(canvas, At(-14,-1), 3, "#bbfaff");
    }

    /// <summary>一条曲折电芯，粗暗底与细亮芯在同一位置抖动。</summary>
    private static void Bolt(PixelWorldCanvas canvas, Vector2 a, Vector2 b, int seed, string color, float alpha = 1f)
    {
        if (alpha <= 0f) return;
        int parts = Max(1, CeilToInt(Vector2.Distance(a, b) / 6f));
        Vector2 previous = a;
        for (int i = 1; i <= parts; i++)
        {
            Vector2 end = i == parts ? b : Vector2.Lerp(a, b, i / (float)parts) +
                P(Noise(i, seed) - .5f, Noise(i, seed + 1) - .5f) * 10;
            canvas.Bar(previous, end, 1.7f, "#4e91b2", alpha);
            canvas.Bar(previous, end, .7f, color, alpha);
            previous = end;
        }
    }

    /// <summary>石像在两脚之间卸力，锤面和地面雷路分两次出现。</summary>
    internal static void Thunder(PixelWorldCanvas ground, PixelWorldCanvas front, float t)
    {
        float age = t - Impact;
        float build = Ease(t, .14f, .84f);
        float load = Ease(t, .74f, 1.26f);
        float strike = Pow(Between(t, 1.28f, Impact), 2.6f);
        float recoil = Ease(age, .14f, .45f);
        float clear = 1f - Ease(age, 1.29f, 2.44f);
        float alpha = build * clear;
        float x = 92 + 8 * strike - 4 * recoil;
        const float feet = 88f;
        float head = feet - 53 * build - 5 * load + 10 * strike - 4 * recoil;
        float waist = feet - 23 * build + 6 * strike;
        Vector2 shoulder = P(x + 8, head + 12);
        Vector2 hammer = age < 0f
            ? Vector2.Lerp(Vector2.Lerp(P(106, 67), P(88, 17), load), HammerPoint, strike)
            : HammerPoint - P(8, 10) * recoil;
        Vector2 grip = P(x + 13 + 7 * strike, head + 12 - 10 * load + 18 * strike - 5 * recoil);

        Fracture(ground, front, HammerPoint, age, 62, 20, Flint, 198);
        if (alpha > 0f)
        {
            Shade(ground, P(x + 3, feet), 31, 6, 1.1f * alpha);
            front.Bar(P(x - 8, waist), P(84, feet - 4), 6, "#304552", alpha);
            front.Bar(P(x + 10, waist), P(115, feet - 4), 7, "#263b45", alpha);
            Stone(front, P(84, feet - 2), 9, -.12f, Flint, 13, alpha);
            Stone(front, P(115, feet - 2), 10, .12f, Flint, 20, alpha);
            Stone(front, P(x + 1, (waist + head) / 2 + 11), 20 * build, -.12f + .4f * strike, Flint, 27, alpha);
            Stone(front, P(x - 12, head + 13), 10 * build, .42f, Flint, 39, alpha);
            Stone(front, P(x + 10, head + 14), 12 * build, -.36f + .68f * strike, Flint, 74, alpha);
            front.Poly("#324955", alpha, P(x-8,head+7), P(x-9,head-3), P(x-5,head-9), P(x+5,head-10),
                P(x+11,head-3), P(x+10,head+7), P(x+4,head+11), P(x-4,head+9));
            front.Poly("#8499a0", alpha, P(x-8,head-3), P(x-4,head-9), P(x+5,head-10),
                P(x+10,head-4), P(x+3,head-3), P(x-1,head+3), P(x-6,head+1));
            front.Box(x + 2, head, 6, 2, "#bffaff", alpha);
            Vector2 elbow = Vector2.Lerp(shoulder, grip, .6f);
            front.Bar(P(x - 13, head + 16), grip + P(-5, 3), 5f, "#3d5157", alpha);
            front.Bar(shoulder, elbow, 5.8f, "#687f83", alpha);
            front.Bar(elbow, grip, 4.7f, "#94a5a1", alpha);
            Hammer(front, grip, hammer, alpha);
            Stone(front, grip, 5, .4f + strike, Flint, 32, alpha);
            if (load > .26f && age < 0f)
            {
                Glow(front, hammer, 11 + 8 * load, 10, "#68ccff", load);
                int spark = FloorToInt(t * 14f);
                Bolt(front, hammer + P(-18,-7), hammer + P(10,4), spark, "#d6f9fe", load * (.34f + .63f * Noise(spark, 34)));
            }
        }

        if (age < 0f) return;
        Chips(ground, front, HammerPoint, age - .023f, 42, 628, Flint);
        Glow(front, HammerPoint, 27, 19, "#69bfff", 1f - Ease(age, .075f, .46f));
        if (age < .087f)
        {
            Spark(front, HammerPoint, 10, "#effffe");
            Bolt(front, P(HammerPoint.x - 8, 5), HammerPoint, 49 + FloorToInt(age * 30), "#e4faff");
        }

        float distance = CurrentFront(t);
        if (distance <= 1f) return;
        float bright = 1f - Ease(age, .34f, .75f);
        Vector2 end = HammerPoint + P(distance, 0);
        Bolt(front, HammerPoint, end, 83 + FloorToInt(t * 19), "#dbffff", bright);
        if (distance > 11f)
            Bolt(front, Vector2.Lerp(HammerPoint, end, .42f), end + P(-6,12), 65 + FloorToInt(t * 17),
                "#99def9", .72f * bright);
    }
}
