using Cultiway.Core.Visuals.WorldEffects;
using PixelFx;
using Cultiway.Core.Skills.Spells;
using Vector3 = UnityEngine.Vector3;
using Mathf = UnityEngine.Mathf;
using Vector2 = UnityEngine.Vector2;
using static Cultiway.Content.Combat.SkillV4.SpellV4Decorations;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class SpellSourceRuntime
{
    /// <summary>同一种材质同时决定云腹、受光面和真实出手时的云口。</summary>
    internal static Ink Palette(string material) => material switch
    {
        Fire => new("#581e32", "#a43327", "#eb5721", "#ff9f31", "#ffda5f", "#fff9db"),
        Water => new("#123955", "#156592", "#229fc2", "#5cd9de", "#9bfff2", "#efffff"),
        Ice => new("#315688", "#669acd", "#a9d8f5", "#e3faff", "#bafaff", "#ffffff"),
        Lightning => new("#1d213c", "#353668", "#505fa0", "#8e9ced", "#93dcff", "#f3feff"),
        Wood => new("#153a36", "#216043", "#4b9945", "#9bcf51", "#d7ed74", "#ffffc5"),
        Metal => new("#4b392b", "#916536", "#d89d46", "#ffda83", "#ffefb1", "#fffff3"),
        Chaos => new("#291939", "#552768", "#8e429e", "#d97ad7", "#ffa3e4", "#fff0fe"),
        Earth => new("#442528", "#7d4730", "#b57349", "#de9a62", "#edc47e", "#ffefbf"),
        Wind => new("#254653", "#397e7c", "#72baaa", "#a1e2cb", "#c5f9df", "#f5fff9"),
        Poison => new("#2d173b", "#602860", "#965197", "#d588ac", "#bdec6f", "#eaffb7"),
        Yin => new("#161932", "#2c2b4a", "#50517d", "#7d88ac", "#aab8e0", "#e0edff"),
        Yang => new("#994529", "#d98037", "#ffba50", "#ffe7a6", "#fff4cd", "#ffffff"),
        Space => new("#171338", "#3b3072", "#6158bf", "#ae8df7", "#c6baff", "#f8f5ff"),
        Time => new("#174843", "#267767", "#5abb85", "#b6de9e", "#f3e0a9", "#fff4db"),
        _ => new("#313842", "#545e68", "#828e99", "#acbbc2", "#ccdde1", "#f5f9fa"),
    };

    /// <summary>只有投送中的那一段有下坠的流光，触到阻挡就停在真实触点。</summary>
    internal static void DrawDelivery(ISpellBrush brush, SpellInstance part)
    {
        SpellSource source = part.Recipe.Source;
        Ink ink = Palette(part.Recipe.Material);
        float age = part.TransitAge;
        float progress = age / source.Transit;
        Vector3 head = source.Position(part, age);
        float radius = .20f + .13f * progress;
        if (brush is WorldSpellBrush world) world.Shade.Shadow(head, radius, radius * .61f);
        for (int index = 0; index < 5; index++)
        {
            float phase = index * 2.4f + part.Step.Index;
            Vector3 offset = new(Mathf.Cos(phase), Mathf.Sin(phase), 0f);
            Vector3 tail = source.Position(part, Mathf.Max(0f, age - .09f - .015f * index));
            Vector3 root = tail + offset * (.55f + progress * .36f);
            Vector3 bend = Vector3.Lerp(root, head, .55f) + offset * .13f;
            brush.Line(root, bend, .07f, ink.Ridge, .72f);
            brush.Line(bend, head, .145f, ink.Wisp, .91f);
        }
        brush.Disc(head, new Vector2(radius, radius * 1.45f), ink.Deep);
        brush.Disc(head, new Vector2(radius * .8f, radius * 1.25f), ink.Face);
        brush.Disc(head, new Vector2(radius * .44f, radius * .88f), ink.Flash);
    }

    /// <summary>随云脊卷动的局部材质。每片亮纹按自己的相位出现和散去。</summary>
    private void DrawMaterial(PixelWorldCanvas canvas, Group group, Vector2 centre, Vector2 size,
        float density, float opacity, float roll, int seed)
    {
        Ink ink = group.Colors;
        int count = Mathf.Clamp(Mathf.RoundToInt(size.x / density * 2.5f), 5, 16);
        for (int index = 0; index < count; index++)
        {
            float noise = PixelMotion.Noise(seed, index + 71);
            float phase = Mathf.Repeat(roll * (.36f + noise * .19f) + index * .618f, 1f);
            float alpha = opacity * Mathf.Sin(phase * Mathf.PI);
            float across = ((index + .31f + .38f * noise) / count - .5f) * 1.64f;
            float wave = Mathf.Sin(roll + index * 2.4f);
            Vector2 point = centre + new Vector2(across * size.x, size.y * (.08f + wave * .16f));
            float unit = density * (.75f + .4f * noise);
            switch (group.Material)
            {
                case Fire:
                    point.y += size.y * .20f;
                    Paint(canvas, Curl, point, unit * .72f, unit * .45f, ink.Ridge, alpha, roll + index);
                    point += new Vector2(wave * .27f, -phase * 1.56f) * unit;
                    canvas.Disc(point, unit * .10f, unit * .19f, ink.Wisp, alpha);
                    canvas.Disc(point + Vector2.up * unit * .12f, unit * .06f, unit * .10f, ink.Flash, alpha);
                    break;
                case Lightning:
                    float charge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.60f, 1f, alpha));
                    if (charge < .02f) break;
                    point.y += (.14f + wave * .25f) * unit;
                    float side = (index & 1) == 0 ? 1f : -1f;
                    Vector2 bend = point + new Vector2(.095f * side, -.14f) * unit;
                    Vector2 corner = point + new Vector2(-.16f * side, -.18f) * unit;
                    Vector2 end = point + new Vector2(side * (.16f + noise * .41f), .14f + .12f * wave) * unit;
                    canvas.Disc(point, unit * .54f, unit * .27f, ink.Ridge, charge * .33f);
                    canvas.Bar(point + new Vector2(-.52f * side, -.54f) * unit, bend, .65f, ink.Wisp, charge);
                    canvas.Bar(bend, corner, .81f, ink.Flash, charge);
                    canvas.Bar(corner, end, .64f, ink.Wisp, charge);
                    break;
                case Water:
                case Wind:
                    point.x += (phase - .5f) * unit;
                    Paint(canvas, Curl, point, unit * .87f, unit * .35f, ink.Wisp, alpha * .91f, roll + index);
                    if (group.Material == Water)
                    {
                        point.y += phase * phase * unit * 1.18f;
                        canvas.Disc(point, unit * .105f, unit * .17f, ink.Wisp, alpha);
                    }
                    break;
                case Wood:
                    point += new Vector2(.39f * wave, .84f * phase - .51f) * unit;
                    Vector2 leaf = new Vector2(Mathf.Cos(roll + index), wave) * (unit * .31f);
                    canvas.Bar(point - leaf, point + leaf, unit * .115f, ink.Ridge, alpha);
                    canvas.Bar(point, point + leaf, unit * .062f, ink.Wisp, alpha);
                    break;
                case Ice:
                    point.y += size.y * .22f;
                    Vector2 tip = point + new Vector2(.10f * wave, .26f + .56f * phase) * unit;
                    canvas.Bar(point, Vector2.Lerp(point, tip, .61f), unit * .15f, ink.Ridge, alpha);
                    canvas.Bar(point, tip, unit * .074f, ink.Flash, alpha);
                    break;
                case Metal:
                    point.x += (phase - .5f) * unit * 1.35f;
                    Vector2 edge = new Vector2(.34f, -.42f) * unit;
                    canvas.Bar(point - edge, point + edge, unit * .09f, ink.Wisp, alpha);
                    canvas.Bar(point, point + edge, unit * .05f, ink.Flash, alpha);
                    break;
                default:
                    point += new Vector2(wave * .26f, .44f * Mathf.Cos(roll + index)) * unit;
                    canvas.Disc(point, unit * .19f, unit * .18f, ink.Ridge, alpha * .78f);
                    canvas.Disc(point, unit * .085f, unit * .085f, ink.Flash, alpha);
                    if (group.Material is Chaos or Space)
                    {
                        canvas.Disc(point, unit * .32f, .63f, ink.Wisp, alpha);
                        canvas.Disc(point, .63f, unit * .36f, ink.Flash, alpha);
                    }
                    break;
            }
        }
    }
}
