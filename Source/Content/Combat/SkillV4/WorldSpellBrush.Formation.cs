using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class WorldSpellBrush
{
    /// <summary>有实际挡面的两端之间露出细光与流动的亮节。</summary>
    internal void DrawGuardLink(Vector3 a, Vector3 b, string material, float age)
    {
        var ink = SpellSourceRuntime.Palette(material);
        var bed = BehindActors;
        bed.Line(a, b, .28f, ink.Deep, .60f);
        bed.Line(a, b, .14f, ink.Face, .88f);
        float t = Mathf.Repeat(age * 1.8f, 1f);
        Vector3 head = Vector3.Lerp(a, b, t);
        bed.Line(Vector3.Lerp(a, b, t - .24f), head, .08f, ink.Flash, .96f);
        bed.Disc(head, new Vector2(.12f, .085f), ink.Wisp);
    }

    /// <summary>沿真实飞行记录排列脊线、侧鳍和分叉尾。最前端保留原有形体，只有实际阵位参与碰撞。</summary>
    internal void DrawFormation(SpellInstance part, int stride)
    {
        var path = part.Sortie;
        if (path == null || path.Samples < 2) return;
        if (Crowded(part.Frame.Position, 8)) stride = 3;
        var bond = part.Recipe.Swarm.Bond;
        var ink = SpellSourceRuntime.Palette(part.Recipe.Material);
        var back = BehindActors;
        bool crest = part.Step.FormationIndex % part.Recipe.Swarm.Wave == 0;
        bool spine = bond == SwarmBond.Train;
        float width = (spine ? .64f : crest ? .39f : .22f) * Mathf.Clamp(part.Frame.Size.x, .68f, 1.6f);
        int count = Mathf.Min(path.Samples, spine ? 18 : crest ? 12 : 8);
        for (int i = count - 1; i > 0; i -= stride)
        {
            int next = Mathf.Max(0, i - stride);
            var a = path.Past(i);
            var b = next == 0 ? part.Frame.Position : path.Past(next);
            Vector3 axis = b - a;
            Vector3 side = new Vector3(-axis.y, axis.x).normalized;
            float weight = 1f - (float)i / count;
            float r = width * Mathf.Sqrt(weight);
            float alpha = .34f + .6f * weight;
            back.Line(a, b, r * 1.3f, ink.Deep, alpha * .78f);
            back.Line(a, b, r * .87f, ink.Face, alpha);
            back.Line(a, b, r * .38f, ink.Wisp, alpha);
            if (stride > 1 || i % 2 == 0 || (!spine && !crest)) continue;
            Vector3 fin = side * r * (spine ? 1.12f : .64f);
            Vector3 root = a - axis.normalized * (r * .70f);
            back.Line(root + fin, b, r * .24f, ink.Ridge, alpha);
            back.Line(root - fin, b, r * .17f, ink.Belly, alpha);
            back.Disc(b + side * (.18f * r), Vector2.one * (.16f * r), ink.Flash, alpha);
        }
        if (!spine || !crest || stride > 1) return;
        Vector3 tip = part.Frame.Position;
        Vector3 forward = part.Frame.Forward;
        Vector3 normal = Vector2.Perpendicular(part.Frame.Forward);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector3 brow = tip + normal * (.34f * sign);
            Vector3 horn = brow - forward * .78f + normal * (.52f * sign);
            back.Line(tip, brow, .34f, ink.Deep, .94f);
            back.Line(brow, horn, .15f, ink.Ridge, .92f);
            back.Line(horn, horn - forward * .44f, .075f, ink.Wisp, .8f);
            back.Disc(brow, new Vector2(.11f, .08f), ink.Flash);
        }
    }
}
