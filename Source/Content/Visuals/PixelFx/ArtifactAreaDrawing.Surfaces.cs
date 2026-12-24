using Cultiway.Core.Visuals;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Visuals.PixelFx.ArtifactCombatDrawing;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class ArtifactAreaDrawing
{
    private static readonly Vector2[] facet = new Vector2[7];

    /// <summary>用同一次过光扫过相邻镜片，破开处留暗缝。</summary>
    private static void PaintMirror(PixelWorldCanvas ground, Area area, float age, float opacity, float beat)
    {
        float radius = area.Radius * SmoothStep(.18f, 1f, Clamp01(age * 3.5f));
        float sweep = Repeat(age * .68f, 1f) * 2.6f - 1.30f;
        const int Sectors = 14;
        const int Rings = 3;
        for (int ring = 0; ring < Rings; ring++)
        for (int sector = 0; sector < Sectors; sector++)
        {
            int seed = sector * 17 + ring * 511;
            float grain = PixelMotion.Noise(seed, 21);
            float turn = PI * 2f / Sectors;
            float start = (sector + .026f) * turn, stop = (sector + .974f) * turn;
            float inner = (ring + .027f) / Rings, outer = (ring + .966f) / Rings;
            Vector2 cut = Polar((start + stop) * .5f + .21f * ring, (inner + outer) * .5f);
            float glare = 1f - Clamp01(Abs(Vector2.Dot(cut, new Vector2(.86f, .51f)) - sweep) / .35f);
            float shine = Max(glare, beat * .69f);
            // 靠近原镜只留较暗的托底，亮折面主要扫到外圈。
            float light = ring == 0 ? .36f : 1f;
            Vector2 a = area.Center + Polar(start + .21f * ring, radius * inner);
            Vector2 b = area.Center + Polar(stop + .21f * ring, radius * inner);
            Vector2 c = area.Center + Polar(stop + .21f * (ring + 1), radius * outer);
            Vector2 d = area.Center + Polar(start + .21f * (ring + 1), radius * outer);
            Quad(ground, a, b, c, d, grain < .38f ? Glass.Dark : Glass.Mid, opacity * (.44f + grain * .31f));
            Triangle(ground, a, b, c, Glass.Bright, opacity * (.074f + .65f * shine) * light);
            Triangle(ground, a, Vector2.Lerp(d, c, .17f + grain * .26f), d, Glass.Core, opacity * (.11f + shine * .59f) * light);
            Line(ground, d, c, Min(radius * .022f, .11f), Glass.Core, opacity * (.27f + .68f * shine) * light);
        }
    }

    /// <summary>镜片的缺角、厚边和斜切反光也用于人物身边的立镜。</summary>
    private static void Lens(PixelWorldCanvas canvas, Vector3 center, Vector2 scale, Vector2 up, ArtPalette colors,
        float opacity, float light)
    {
        Vector2 right = -Vector2.Perpendicular(up);
        Vector3 A(float x, float y) => center + (Vector3)(right * (scale.x * x) + up * (scale.y * y));
        facet[0] = Pixel(A(-.90f, -.68f));
        facet[1] = Pixel(A(-1f, .28f));
        facet[2] = Pixel(A(-.56f, .94f));
        facet[3] = Pixel(A(.32f, 1f));
        facet[4] = Pixel(A(.90f, .54f));
        facet[5] = Pixel(A(.94f, -.54f));
        facet[6] = Pixel(A(.26f, -.98f));
        canvas.Poly(colors.Dark, opacity, facet);
        Quad(canvas, A(-.84f, -.55f), A(-.61f, .58f), A(.29f, .91f), A(.71f, -.48f), colors.Mid, opacity * .84f);
        Quad(canvas, A(-.83f, .25f), A(-.38f, -.59f), A(.70f, .14f), A(.49f, .59f), colors.Bright,
            opacity * (.22f + light * .62f));
        Line(canvas, A(-.6f, .64f), A(.28f, .91f), .074f, colors.Core, opacity * (.35f + .63f * light));
        if (light > .52f)
            Line(canvas, A(-.52f, .33f), A(.39f, .76f), .056f, colors.Core, opacity * light);
    }

    /// <summary>把印纹压进地面。远处的印记随后续压强逐片显出。</summary>
    private static void PaintSeal(PixelWorldCanvas ground, Area area, float age, float opacity, float beat)
    {
        float radius = area.Radius;
        float spread = SmoothStep(.18f, 1f, Clamp01(age / .38f));
        var colors = area.Palette;
        float power = opacity * (.71f + .28f * beat);
        Stamp(ground, area.Center, radius * .29f * spread, colors, power);
        float spreadOuter = radius * .72f * spread;
        for (int index = 0; index < 8; index++)
        {
            if (age < .042f * (index + 1)) continue;
            Vector2 offset = Polar((index + .50f) * PI / 4f, spreadOuter);
            float strength = power * (index % 2 == 0 ? .91f : .60f);
            Stamp(ground, area.Center + offset, radius * .118f, colors, strength);
            Vector2 across = Vector2.Perpendicular(offset) * .10f;
            Vector2 start = area.Center + offset * .44f;
            Vector2 end = area.Center + offset * .82f;
            Quad(ground, start - across, start + across, end + across * .52f, end - across * .52f,
                colors.Dark, .64f * strength);
            Line(ground, Vector2.Lerp(start, end, .42f), end, .10f, colors.Bright, strength * (.61f + .36f * beat));
        }
    }

    /// <summary>实体压痕与弯折的暖色刻纹。</summary>
    internal static void Stamp(PixelWorldCanvas canvas, Vector3 origin, float size, ArtPalette colors, float opacity)
    {
        Vector3 X(float x, float y) => origin + new Vector3(x * size, y * size * .72f);
        Quad(canvas, X(-1.05f, -.91f), X(.91f, -.91f), X(1.05f, .86f), X(-.91f, .99f), colors.Dark, opacity);
        Quad(canvas, X(-.87f, -.66f), X(.80f, -.70f), X(.84f, .82f), X(-.79f, .86f), colors.Mid, opacity * .86f);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector3 top = X(sign * .77f, sign * .45f);
            Vector3 corner = X(sign * .21f, sign * .62f);
            Vector3 turn = X(sign * .18f, sign * .13f);
            float width = Max(.068f, size * .12f);
            Line(canvas, top, corner, width, colors.Core, opacity * .91f);
            Line(canvas, corner, turn, width, colors.Bright, opacity);
            Line(canvas, turn, X(-sign * .39f, sign * .15f), width, colors.Bright, opacity);
            Spark(canvas, X(sign * .55f, -sign * .34f), width, colors.Core, opacity);
        }
        Line(canvas, X(-.92f, .88f), X(.86f, .79f), Max(.063f, size * .091f), colors.Bright, opacity * .80f);
    }

    /// <summary>镇狱按实际域边生起墙墩，界障的檐片沿边向上折。</summary>
    private static void PaintRampart(PixelWorldCanvas ground, PixelWorldCanvas air, Area area, float age, float opacity,
        float beat, bool ward)
    {
        float radius = area.Radius;
        int count = ward ? Clamp(CeilToInt(radius * 1.17f), 8, 19) : Clamp(CeilToInt(radius * 1.8f), 11, 32);
        float step = PI * 2f / count;
        for (int index = 0; index < count; index++)
        {
            // 从镜头远侧排到近侧，叠起的墙趾不会盖住前排墙顶。
            float angle = -PI / 2f + (index % 2 == 0 ? 1f : -1f) * ((index + 1) / 2) * step;
            Vector2 radial = Polar(angle, 1f);
            Vector2 across = Vector2.Perpendicular(radial);
            Vector3 foot = area.Center + radial * radius * (ward ? .88f : .93f);
            float stone = PixelMotion.Noise(index, 57);
            float rise = SmoothStep(0f, 1f, Clamp01((age - .17f - (1f + radial.x) * .08f) / .26f));
            if (rise <= 0f) continue;
            float width = radius * step * (ward ? .51f : .40f);
            if (ward)
            {
                Roof(air, foot, across, -radial, width * .90f, (1.25f + .75f * beat) * rise,
                    area.Palette, opacity * rise * (.71f + stone * .27f));
            }
            else
            {
                Vector3 side = (Vector3)across * width;
                Vector3 stepIn = (Vector3)radial * width * .43f;
                Quad(ground, foot - side, foot + side - stepIn * .53f, foot + side + stepIn, foot - side + stepIn,
                    "#462b2f", opacity * rise * .48f);
                StoneBlock(air, foot, across, -radial, width,
                    (1f + stone * .57f + (index % 3 == 0 ? .62f : 0f)) * rise, area.Palette, opacity * rise);
            }
        }
    }

    private static void StoneBlock(PixelWorldCanvas canvas, Vector3 foot, Vector2 across, Vector2 inward, float width,
        float height, ArtPalette colors, float opacity)
    {
        if (height < .08f) return;
        Vector3 side = (Vector3)across * width;
        if (side.x < 0f) side = -side;
        Vector3 back = (Vector3)inward * (width * .44f);
        if (back.y < 0f) back = -back;
        Vector3 a = foot - side, b = foot + side;
        Vector3 cap = Vector3.forward * height;
        Quad(canvas, a, b, b + cap, a + cap, colors.Dark, opacity);
        Quad(canvas, a + cap, b + cap, b + back + cap, a + back + cap, colors.Bright, opacity * .83f);
        Quad(canvas, b, b + back, b + back + cap, b + cap, colors.Mid, opacity);
        for (int row = 0; row < 3; row++)
        {
            Vector3 low = cap * (row * .31f + .047f), high = cap * (row * .31f + .29f);
            Vector3 divider = Vector3.Lerp(a, b, row % 2 == 0 ? .40f : .65f);
            Quad(canvas, a + side * .09f + low, divider - side * .043f + low, divider - side * .063f + high,
                a + side * .14f + high, colors.Mid, opacity * .90f);
            Quad(canvas, divider + side * .08f + low, b - side * .09f + low, b - side * .075f + high,
                divider + side * .12f + high, row == 2 ? colors.Bright : colors.Mid, opacity * .69f);
            Line(canvas, a + side * .17f + high, divider - side * .12f + high, .061f, colors.Bright, opacity * .68f);
        }
    }

    private static void Roof(PixelWorldCanvas canvas, Vector3 foot, Vector2 across, Vector2 inward, float width,
        float height, ArtPalette colors, float opacity)
    {
        if (height < .06f) return;
        Vector3 side = (Vector3)across * width;
        Vector3 up = Vector3.forward * height;
        Vector3 back = (Vector3)inward * width * .84f;
        for (int layer = 0; layer < 3; layer++)
        {
            float scale = 1f - layer * .21f;
            Vector3 basePoint = foot + up * (.34f + layer * .24f);
            Vector3 a = basePoint - side * scale, b = basePoint + side * scale;
            Vector3 crown = basePoint + up * .28f + back;
            Quad(canvas, a, b, crown + side * scale * .58f, crown - side * scale * .58f, colors.Dark, opacity * .73f);
            Quad(canvas, Vector3.Lerp(a, b, .09f), Vector3.Lerp(a, b, .94f), crown + side * scale * .44f, crown,
                colors.Mid, opacity * .80f);
            Line(canvas, a, b, .087f, colors.Bright, opacity);
            Line(canvas, crown - side * scale * .53f, crown + side * scale * .49f, .067f, colors.Core, opacity * .79f);
        }
    }

    /// <summary>远处的塔影从脚点向同一方向铺出有层檐的倒影。</summary>
    private static void PaintShadow(PixelWorldCanvas ground, Area area, Vector3 anchor, float age, float opacity, float beat)
    {
        Vector2 cast = area.Center - (Vector2)anchor;
        Vector2 along = new Vector2(cast.x < -.15f ? -.38f : .38f, -.925f);
        Vector2 across = Vector2.Perpendicular(along);
        float radius = area.Radius;
        float reach = radius * SmoothStep(.22f, 1f, Clamp01(age / .46f));
        Vector2 foot = area.Center - along * reach * .39f;
        var colors = area.Palette;
        float power = opacity * (.71f + .29f * beat);
        for (int tier = 0; tier < 5; tier++)
        {
            float start = .23f * tier;
            float width = radius * (.40f - tier * .064f);
            Vector2 root = foot + along * reach * start;
            Vector2 taper = root + along * reach * .24f;
            Vector2 side = across * width;
            Quad(ground, root - side * .64f, root + side * .64f, taper + side * .54f, taper - side * .54f,
                colors.Dark, power * .87f);
            Vector2 eave = taper - along * reach * .044f;
            Quad(ground, eave - side * .85f, eave + side * .85f, taper + side, taper - side,
                colors.Mid, power * .89f);
            Line(ground, taper - side * .93f, taper + side * .82f, .10f, colors.Bright, power * (.44f + .31f * beat));
            if (tier % 2 == 0)
                Mist(ground, root, along, width * .93f, width * .63f, age + tier * 2f, colors, power * .51f);
        }
        Vector2 spire = foot + along * reach * 1.16f;
        Triangle(ground, spire - across * (radius * .092f), spire + across * (radius * .092f),
            spire + along * (reach * .11f), colors.Mid, power);

    }

    private static void Quad(PixelWorldCanvas canvas, Vector3 a, Vector3 b, Vector3 c, Vector3 d, string color, float alpha)
    {
        panel[0] = Pixel(a);
        panel[1] = Pixel(b);
        panel[2] = Pixel(c);
        panel[3] = Pixel(d);
        canvas.Poly(color, alpha, panel);
    }
}
