using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.RiceField;

internal static partial class RiceArtDrawing
{
    private static readonly string[] RidgeStone = { "#272830", "#584355", "#887064", "#c5a678" };

    /// <summary>由同一位人物起势。细粒先收向施术点，亮核随发力松开。</summary>
    internal static void CityFocus(PixelWorldCanvas ground, PixelWorldCanvas front, Vector2 point, float time, bool swords)
    {
        if (time > 1.8f) return;
        float charge = Ease(time, .1f, 1.05f) * (1f - Ease(time, 1.28f, 1.78f));
        string light = swords ? "#abeef2" : "#ffc282";
        Glow(ground, point, 24f, 13f, light, charge);
        for (int n = 0; n < 22; n++)
        {
            float step = (time * (1.05f + .5f * Noise(n, 301)) + Noise(n, 305)) % 1f;
            float angle = Noise(n, 309) * 2 * PI + time * .6f;
            float span = (1f - step) * (22f + 22f * Noise(n, 311));
            Vector2 mark = point + P(Cos(angle) * span, Sin(angle) * span * .44f - 2f);
            front.Box(mark.x, mark.y, 1f + Noise(n, 313) * 2f, 1f, light, charge * step);
        }
        if (time > 1.13f && time < 1.36f)
            Spark(front, point - P(0, 4f), Lerp(3f, 10f, Between(time, 1.13f, 1.36f)), "#fff3d8");
    }

    /// <summary>巨剑在半空成形，落点阴影先收紧。刃尖触地后留下切开的土和崩飞碎刃。</summary>
    internal static void CityBlade(PixelWorldCanvas ground, PixelWorldCanvas front, Vector2 point, CityArtBeat beat,
        float time, bool land)
    {
        float age = time - beat.At;
        float build = Ease(age, -1.46f, -.68f);
        if (build == 0f || age >= 2.15f) return;
        float fall = Pow(Between(age, -.44f, 0f), 2.65f);
        float rest = Ease(age, .02f, .31f);
        float dissolve = Ease(age, .48f, 1.34f);
        float angle = Lerp(1.08f + Noise(beat.Seed, 91) * .2f, 1.54f, fall);
        float reach = beat.Size * Lerp(.46f, 1f, build);
        Vector2 tip = point + P(16f * (1f - fall), -52f * (1f - fall) + 5f * rest);
        Vector2 grip = tip - P(Cos(angle), Sin(angle)) * reach;
        float radius = beat.Radius * 4f;
        Shade(ground, point, radius, radius * .58f, build * (.24f + fall) * (1f - dissolve));
        if (age < 0f)
        {
            for (int n = 0; n < 9; n++)
            {
                float p = Out(Between(age, -1.16f + n * .038f, -.38f));
                Vector2 at = Vector2.Lerp(grip + P((Noise(n, beat.Seed + 15) - .5f) * 56f,
                    (Noise(n, beat.Seed + 75) - .3f) * 48f), Vector2.Lerp(grip, tip, n / 10f), p);
                front.Bar(at, at - P(4f, 3f) * (1f - p), .6f + (n % 3) * .32f,
                    n % 2 == 0 ? "#abf4ef" : "#439fae", build * (1f - p));
            }
        }

        if (dissolve < 1f) Blade(front, grip, angle, reach, build * (1f - dissolve));
        if (age < 0f)
        {
            if (age > -.24f)
            {
                Vector2 a = grip - P(9f, 29f);
                front.Poly("#82c9d4", fall * .39f, a, a + P(10f, 4f), tip + P(4f, -16f), tip);
            }
            return;
        }

        if (land) Fracture(ground, front, point - P(11f, 0f), age, 26f, 19f, Earth, 551 + beat.Seed);
        float flash = 1f - Ease(age, .025f, .28f);
        Glow(front, point, radius * 1.6f, radius, "#72e7ea", flash);
        if (age < .13f)
        {
            float spread = Out(age / .13f);
            front.Poly("#cefff2", flash, point + P(-radius * spread, 0), point + P(-4, -7),
                point + P(2, -16), point + P(6, -3), point + P(radius * spread, 1), point + P(3, 4));
            Spark(front, point, 7f * flash + 2f, "#fffbdf");
        }

        Chips(ground, front, point, age, 13, 761 + beat.Seed, Steel, .82f, true);
        if (land) Chips(ground, front, point, age - .027f, 11, 501 + beat.Seed, Earth, .61f);
    }

    /// <summary>石层沿真实地面宽度裂开，暗色断面、亮色台阶和岩屑分别升沉。</summary>
    internal static void CityRidge(PixelWorldCanvas ground, PixelWorldCanvas front, Vector2 point, CityArtBeat beat, float time)
    {
        float age = time - beat.At;
        if (age < -.48f || age >= 2.35f) return;
        float width = beat.Radius * 4f;
        if (age < 0f)
        {
            float charge = Ease(age, -.48f, -.04f);
            ground.Bar(point + P(-width * charge, 3f), point + P(width * charge, -1f),
                1f + charge, "#5a312e", charge);
            return;
        }
        float open = Out(age * 6.6f);
        float exit = Ease(age, 1.33f, 2.32f);
        float alpha = 1f - exit;
        float rise = open * (1f - .21f * Ease(age, .27f, .75f)) * (1f - exit);
        float height = beat.Size * rise;
        float shear = (Noise(beat.Seed, 29) - .5f) * 10f;
        float lip = width * (.7f + .3f * open);
        Vector2 a = point + P(-lip, -3f), b = point + P(lip, -2f), c = point + P(lip * .7f, 6f);
        Vector2 d = point + P(-lip * .54f, 8f);
        ground.Poly("#311e29", alpha, a, b, c + P(4, 3), d + P(-6, 4));
        ground.Poly("#a64936", alpha, a, point + P(-4, 0), b, c, point + P(1, 3), d);
        ground.Bar(a, point + P(2, 1), .7f + open, "#f5a85f", alpha * (1f - .45f * Ease(age, .42f, 1)));
        ground.Bar(point + P(2, 1), c, 1.4f, "#d77a46", alpha);
        Shade(ground, point + P(6, 3), lip * 1.4f, 7f, .82f * alpha);
        Vector2 topA = a + P(shear, -height * .69f), topB = b + P(shear - 4f, -height * .88f);
        Vector2 topC = c + P(shear - 3f, -height * .58f), topD = d + P(shear, -height * .49f);
        Vector2 spine = point + P(shear - 3f, -height * 1.03f);
        front.Poly(RidgeStone[0], alpha, a, topA, spine, topB, b, c, d);
        front.Poly(RidgeStone[1], alpha, d, topD, topC, c, point + P(-1f, 4f));
        front.Poly("#3f3241", alpha, b, topB, topC, c);
        front.Poly(RidgeStone[2], alpha, topA, spine, topB, topC, topD);
        front.Poly(RidgeStone[3], alpha, topA, spine, topC, topD + P(-1, -2));
        front.Poly("#776057", alpha, topA, topD, d, a + P(2, 2));
        front.Bar(topD, c + P(-2, 0), 1.2f, "#b18368", alpha * .75f);
        front.Bar(spine, topC, .72f, "#e3bd82", alpha);
        if (age < .22f)
            Glow(front, point, width * 1.62f, 10f, "#f9a255", 1f - Ease(age, .04f, .22f));
        Chips(ground, front, point - P(0, 7f), age - .018f, 13, 145 + beat.Seed, RidgeStone, .79f);
    }
}
