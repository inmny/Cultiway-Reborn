using Cultiway.Content.Crafting;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.Nature;

internal sealed partial class NaturalModel
{
    private readonly float grit;

    /// <summary>整丸沿经线分为两瓣。剖视只取后瓣并封住切口，分层则沿局部轴移开两瓣。</summary>
    internal NaturalModel(ElixirInterior pill, bool section, bool small)
    {
        this.small = small;
        grit = pill.Dose.Impurity;
        Color32[] Paint(ElixirInterior.Core core) => core.Color ?? core.Kind switch
        {
            MedicineKind.Blood => Ruby, MedicineKind.Mind => Violet, MedicineKind.Storm => Snow,
            MedicineKind.Marrow => Pearl, _ => Emerald
        };
        var shell = Paint(pill.Cores[0]);
        float inner = pill.Dose.Sustained ? .78f : .89f;
        int steps = small ? 20 : 64;
        Vector3 Shell(float a, float t, float r) => new Vector3(Cos(a) * Cos(t), Sin(t), Sin(a) * Cos(t)) * r;
        for (int side = 0; side < (section ? 1 : 2); side++)
        {
            float start = side == 0 ? PI : 0;
            part = 1;
            separation = new Vector3(side == 0 ? -1.38f : 1.38f, 0, side == 0 ? -.14f : .14f);
            Surface(steps, steps / 2, (u, v) => Shell(start + u * PI, (v - .5f) * PI * .999f, 1), shell, Pattern.Lacquer);
            if (small) continue;
            Surface(32, 20, (u, v) => Shell(start + u * PI, (v - .5f) * PI * .999f, inner), Pearl, Pattern.Marrow);
            for (int band = 0; band < 3; band++)
            {
                float r = inner + (1 - inner) * band / 3;
                Surface(steps, 2, (u, v) => new Vector3(Cos(Tau * u), Sin(Tau * u), 0) * (r + v * (1 - inner) / 3),
                    band == 1 ? Gold : band == 2 ? shell : Pearl, Pattern.Marrow);
            }
            // 贯穿表面的金脉随导灵强弱改变数量，在剖口处自然终止。
            int traces = 1 + RoundToInt(3 * pill.Conduction);
            for (int j = 0; j < traces; j++)
            {
                float latitude = .91f * (j - (traces - 1) * .5f) / traces;
                Surface(80, 2, (u, v) =>
                {
                    float a = start + PI * u;
                    float curve = latitude + .24f * Sin(2 * a + latitude * 6) + .041f * Cos(9 * a + latitude * 16);
                    return Shell(a, curve + .032f * (v - .5f), 1.005f);
                }, Gold);
            }
        }
        if (!small)
        {
            if (section)
            {
                part = 1;
                separation = new Vector3(-.72f, 0, -.55f);
                Surface(64, 24, (u, v) => new Vector3(Cos(Tau * u), Sin(Tau * u), -.01f) * (inner * v), shell, Pattern.Marrow);
            }
            int count = pill.Cores.Length;
            float offset = count == 1 ? 0 : inner / (1 + Sin(PI / count));
            float largest = count == 1 ? inner * .86f : (inner - offset) * .95f;
            for (int i = 0; i < count; i++)
            {
                var core = pill.Cores[i];
                float angle = Tau * i / count + .5f;
                var direction = new Vector3(Cos(angle), Sin(angle), 0);
                float radius = largest * Pow(core.Fraction / pill.Cores[0].Fraction, 1f / 3);
                var position = direction * offset;
                part = i + 2;
                separation = new Vector3(0, (.5f * (count - 1) - i) * Min(.94f, 3.2f / count), .1f) - position;
                for (int band = section ? 0 : 2; band < 3; band++)
                {
                    float fraction = band == 0 ? 1 : band == 1 ? .92f : .84f;
                    var color = band == 0 ? Gold : band == 1 ? Pearl : Paint(core);
                    if (band == 2) Surface(36, 18, (u, v) =>
                    {
                        float phi = (v - .5f) * PI * .998f;
                        float theta = (section ? PI : Tau) * u + PI;
                        return position + Shell(theta, phi, fraction * radius);
                    }, color, Pattern.Marrow);
                    if (section)
                        Surface(48, 22, (u, v) => position + new Vector3(Cos(Tau * u) * v, Sin(Tau * u) * v,
                            .012f * (band + 1) + (band == 2 ? .36f * (1 - v * v) : 0)) * radius * fraction,
                            color, Pattern.Marrow);
                }
            }
        }
        Fit(section ? 12 : 16, section ? -22 : -15);
        radius *= 1.12f;
        expandedSpan = 5.25f;
    }
}
