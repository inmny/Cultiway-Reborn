using Cultiway.Core.Visuals.Forms;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Content.OpportunityWorld;

namespace Cultiway.Content.Visuals.Nature;

internal sealed partial class NaturalModel
{
    /// <summary>抽象结构也用灵物的曲面和纹饰。参数只描述形体，不读取触发事件。</summary>
    internal NaturalModel(Icon form, int key, Color tint, bool miniature)
    {
        small = miniature;
        distant = miniature;
        static int Rgb(Color32 c) => c.r << 16 | c.g << 8 | c.b;
        var silk = FormPalette.Ramp(0x0c1025, Rgb(Color.Lerp(new Color(.13f, .08f, .2f), tint, .4f)),
            Rgb(tint * .86f), Rgb(Color.Lerp(tint, Color.white, .44f)), 0xfcffec);
        int rays = 5 + (key & 3);

        // 以中心路径与横截面放样。两侧合拢处分别成为花瓣、羽轴和晶尖。
        void Blade(Vector3 root, Vector3 tip, float width, float curl, Color32[] ramp, bool hard = false)
        {
            part++;
            var axis = (tip - root).normalized;
            var across = Vector3.Cross(axis, Vector3.forward).normalized;
            if (across.sqrMagnitude < .1f) across = Vector3.right;
            var normal = Vector3.Cross(across, axis);
            Surface(hard ? 4 : 10, hard ? 4 : 9, (u, v) =>
            {
                float swell = Sin(PI * v);
                float r = width * (hard ? 1 - Abs(2 * v - 1) : swell * (.65f + v * .69f));
                float x = Cos(Tau * u);
                return Vector3.Lerp(root, tip, v) + across * (r * x) +
                    normal * (curl * swell + r * (.36f * Sin(Tau * u) + .45f * x * x));
            }, ramp, hard ? Pattern.Prism : Pattern.Petal);
        }

        void OrbitBand(float distance, float thickness, float lean, Color32[] paint)
        {
            part++;
            var q = Quaternion.AngleAxis(lean, Vector3.right);
            Surface(48, 6, (u, v) => q * new Vector3(Cos(Tau * u) * (distance + thickness * Cos(Tau * v)),
                Sin(Tau * u) * (distance + thickness * Cos(Tau * v)), thickness * Sin(Tau * v)), paint, Pattern.Lacquer);
        }

        void Beam(Vector3 a, Vector3 b, float radius, Color32[] ramp)
        {
            part++;
            Stem(a, b, radius, ramp);
        }

        void Fork(Vector3 start, float angle, float extent, int depth)
        {
            var end = start + new Vector3(Sin(angle), Cos(angle), Sin(part * 7) * .32f) * extent;
            Beam(start, end, extent * .1f, depth == 0 ? Gold : Wood);
            if (depth == 0)
            {
                part++;
                Bud(end, .084f, .064f, silk, true);
                return;
            }
            Fork(end, angle * .77f + .48f + (key % 5) * .07f, extent * .74f, depth - 1);
            Fork(end, angle * .72f - .67f, extent * .8f, depth - 1);
        }

        switch (form)
        {
            case Icon.Tree:
                Fork(Vector3.down * .88f, .04f, .54f, 4);
                Fork(Vector3.down * .45f, -.87f, .4f, 3);
                Fork(Vector3.down * .41f, .94f, .43f, 3);
                break;
            case Icon.Gate:
                for (int j = -1; j <= 1; j += 2)
                {
                    var foot = new Vector3(.51f * j, -.79f, 0);
                    Beam(foot, foot + Vector3.up * 1.1f, .092f, Wood);
                    foreach (float y in new[] { 0f, .16f, .92f, 1.04f })
                        Beam(foot + Vector3.up * y, foot + Vector3.up * (y + .073f), .13f, Gold);
                    for (int n = 0; n < 3; n++)
                        Beam(new Vector3(j * (.64f + n * .07f), -.84f - n * .06f, -.23f),
                            new Vector3(j * (.64f + n * .07f), -.84f - n * .06f, .23f), .056f, Silver);
                }
                for (int n = 0; n < 3; n++)
                    Beam(new Vector3(-.68f - n * .07f, -.84f - n * .06f, .23f), new Vector3(.68f + n * .07f, -.84f - n * .06f, .23f), .055f, Silver);
                for (int level = 0; level < 2; level++)
                {
                    float w = .94f - level * .21f, y = .19f + level * .33f;
                    Beam(new Vector3(-w * .82f, y, 0), new Vector3(w * .82f, y, 0), .084f, Gold);
                    Vector3 Eave(float x, float z) => new(w * x * (1 - .29f * z), y + .04f + .34f * z + .21f * x * x * x * x * (1 - z), .31f * (1 - z));
                    part++;
                    Surface(32, 8, (u, v) => Eave(2 * u - 1, v), silk, Pattern.Lacquer);
                    for (int x = -12; x <= 12; x++)
                        Beam(Eave(x / 12f, 0), Eave(x / 12f, 1), .016f, x % 6 == 0 ? Gold : Ink);
                    Beam(Eave(-1, 1), Eave(1, 1), .042f, Gold);
                }
                // 斗拱、悬铃和匾额也是独立接合件，退场时可与梁柱分离。
                for (int side = -1; side <= 1; side += 2)
                {
                    Beam(new Vector3(side * .53f, .02f, .08f), new Vector3(side * .27f, .21f, .08f), .045f, Wood);
                    Beam(new Vector3(side * .52f, -.61f, .091f), new Vector3(side * .52f, .09f, .091f), .013f, Gold);
                    var bell = new Vector3(side * .91f, .02f, .31f);
                    Beam(bell, bell + Vector3.up * .39f, .012f, Gold);
                    part++;
                    Bud(bell, .055f, .076f, Amber, true);
                    Blade(bell, bell - Vector3.up * .23f, .03f, .021f, Ruby);
                }
                Beam(new Vector3(-.22f, .19f, .19f), new Vector3(.22f, .19f, .19f), .112f, Ink);
                for (int i = -1; i <= 1; i++)
                    Blade(new Vector3(i * .115f, .115f, .313f), new Vector3(i * .115f, .268f, .313f), .053f, 0, Gold, true);
                break;
            case Icon.Flower:
                for (int ring = 0; ring < 3; ring++)
                    for (int i = 0; i < rays; i++)
                    {
                        float a = Tau * (i + ring * .47f) / rays;
                        Blade(Radial(a, .09f, -.27f), Radial(a, 1 - .31f * ring, .07f + ring * .35f),
                            .33f - .047f * ring, .15f, ring == 2 ? Pearl : silk);
                    }
                Bud(Vector3.up * .14f, .26f, .22f, Gold, true);
                break;
            case Icon.Peak:
            case Icon.Shard:
            case Icon.Scale:
                int columns = form == Icon.Peak ? rays : 1;
                for (int i = 0; i < columns; i++)
                {
                    float x = i == 0 ? 0 : Sin(i * 2.4f) * .67f;
                    Blade(new Vector3(.57f * x, -.9f, -i * .08f), new Vector3(x, .94f - Abs(x) - i * .043f, -i * .08f),
                        form == Icon.Scale ? .74f : .32f, .06f, i % 2 == 0 ? silk : Silver, true);
                }
                break;
            case Icon.Wing:
            case Icon.Plume:
                int count = form == Icon.Wing ? 10 : 1;
                for (int i = 0; i < count; i++)
                {
                    float f = i / (float)count;
                    var root = new Vector3(-.25f, -.68f, i * .024f);
                    var end = new Vector3(.44f + f * .67f, .96f - 1.62f * f, .09f);
                    Blade(root, end, count == 1 ? .29f : .135f, .12f, i % 3 == 1 ? Silver : silk);
                    Beam(root, Vector3.Lerp(root, end, .72f), .013f, Gold);
                }
                break;
            default:
                bool orb = form == Icon.Pearl;
                bool empty = form == Icon.Portrait;
                if (!empty) Bud(Vector3.zero, orb ? .68f : .31f, orb ? .68f : .31f, silk, true);
                if (orb)
                {
                    // 丹纹按球面经纬绕行，在自转与聚散中保持贴合。
                    for (int n = 0; n < 3; n++)
                    {
                        part++;
                        Surface(64, 3, (u, v) =>
                        {
                            float a = u * Tau;
                            float phi = (n - 1) * .48f + .11f * Sin(a * rays + n) + .064f * Cos(a * 2 * rays) + (v - .5f) * .052f;
                            return Radial(a, .685f * Cos(phi), .685f * Sin(phi));
                        }, n == 1 ? Gold : Pearl);
                    }
                }
                OrbitBand(orb ? .8f : .55f, .035f, orb ? 54 : 0, Gold);
                OrbitBand(.76f, .021f, orb ? -58 : 15, silk);
                for (int i = 0; i < rays * 2; i++)
                {
                    float a = i * PI / rays;
                    var ray = new Vector3(Cos(a), Sin(a), 0);
                    part++;
                    Bud(ray * .755f, .059f, .056f, i % 2 == 0 ? Gold : silk);
                    if (!orb) Blade(ray * (empty ? .54f : .26f), ray * (i % 2 == 0 ? 1 : .72f),
                        .088f, .07f, i % 2 == 0 ? silk : Gold, form == Icon.Star);
                    if (form == Icon.Seal)
                    {
                        var v = new Vector3(Cos(a + PI / rays), Sin(a + PI / rays), 0);
                        Beam(ray * .55f, v * .55f, .022f, Gold);
                        Beam(ray * .49f, v * .49f, .014f, silk);
                    }
                }
                break;
        }
        Fit(form == Icon.Flower ? 32 : form == Icon.Gate ? -9 : 0, form == Icon.Gate ? 10 : 0);
    }
}
