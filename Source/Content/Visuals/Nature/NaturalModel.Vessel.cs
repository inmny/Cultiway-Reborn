using Cultiway.Core.Visuals.Forms;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Content.OpportunityWorld;

namespace Cultiway.Content.Visuals.Nature;

internal sealed partial class NaturalModel
{
    /// <summary>以同一圈经纬线放样承托盘和半壳。半壳有内壁和断面，开合时仍使用完整三维表面。</summary>
    internal NaturalModel(Role role, int seed, Color color)
    {
        int sides = 6 + (seed & 3);
        var tint = SurfaceRamp(color);
        if (role == Role.Foundation)
        {
            for (int level = 0; level < 3; level++)
            {
                float height = level * .13f;
                float width = 1 - level * .105f;
                part++;
                Surface(sides * 3, 4, (u, v) => Radial(u * Tau, width * (1 - .08f * Sin(v * PI)), height + .107f * v), level == 1 ? Ink : tint);
                part++;
                Surface(sides, 2, (u, v) => Radial(u * Tau, width * (1 - .17f * v), height + .11f), Gold);
            }
            part++;
            Surface(32, 4, (u, v) => Radial(Tau * u, v * .72f, .36f), tint, Pattern.Prism);
            for (int i = 0; i < sides; i++)
            {
                part++;
                var p = Radial(i * Tau / sides, .72f, .415f);
                Stem(p, p + Vector3.up * .13f, .041f, Gold);
                Bud(p + Vector3.up * .18f, .056f, .086f, Pearl);
            }
            Fit(-23, 8);
            return;
        }

        Vector3 Shell(float u, float v, float radius)
        {
            float a = u * Tau;
            float b = v * 1.552f + .065f * (1 - v) * Cos(a * sides);
            return Radial(a, Cos(b) * radius, Sin(b) * radius);
        }
        part++;
        Surface(48, 14, (u, v) => Shell(u, v, 1), tint, Pattern.Fruit);
        part++;
        Surface(48, 10, (u, v) => Shell(u, v, .93f), Gold);
        part++;
        Surface(48, 3, (u, v) => Shell(u, 0, .925f + v * .079f), Pearl);
        for (int i = 0; i < 3; i++)
        {
            part++;
            Surface(48, 2, (u, v) => Shell(u, .13f + i * .16f + v * .038f, 1.018f), i == 1 ? Pearl : Gold);
        }
        Fit(-9, 0);
    }

    /// <summary>同一套色阶为器皿和纹饰着色。</summary>
    private static Color32[] SurfaceRamp(Color tint)
    {
        static int Rgb(Color32 c) => c.r << 16 | c.g << 8 | c.b;
        return FormPalette.Ramp(0x0c1025, Rgb(Color.Lerp(new Color(.13f, .08f, .2f), tint, .4f)),
            Rgb(tint * .86f), Rgb(Color.Lerp(tint, Color.white, .44f)), 0xfcffec);
    }
}
