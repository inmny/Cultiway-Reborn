using Cultiway.Content.Crafting;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.WorldEffects;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class SpellSourceRuntime
{
    /// <summary>旗面取实际所用术式，搬运净灵与承伤分别用木、水色。未指定用途的部件保留原色。</summary>
    private static Ink NodeInk(in InscribedDevice d, int node)
    {
        if (d.CastMaterial != null && d.Pattern?.Spells == null) return Palette(d.CastMaterial);
        if (WorkSpells.All.TryGetValue(d.Work, out var operation)) return Palette(operation.Material);
        if (d.Pattern == null) return Palette(d.Material);
        if (node > 0 && d.Colors != null) return Palette(d.Colors[node - 1]);
        return Palette(d.Work switch
        {
            DeviceWork.Gather => SpellV4Decorations.Wood,
            DeviceWork.Ward => SpellV4Decorations.Water,
            _ => d.CastMaterial ?? d.Material
        });
    }

    /// <summary>先铺完整扇区，再描正在供能的线、实际出口和接触。破损后不跨过缺口补线。</summary>
    private static void DrawPattern(PixelWorldCanvas c, in InscribedDevice d, double now, float energy, float opened)
    {
        var field = d.Field;
        if (field == null || field.Sources == 0 || opened < .68f) return;
        var plan = d.Pattern;
        Vector2 centre = ArtifactCombatDrawing.Pixel(field.Points[0]);
        float clock = (float)(now % (PI * 100));
        float age = (float)(now - d.LastRelease);
        float flash = opened < 1 || d.Released == 0 || age < 0f ? 0 : 1 - Clamp01(age / .64f);
        float load = d.Remaining == 0 ? 0 : Clamp01((float)(now - d.BeginAt) / Max(.01f, plan.Prepare));
        bool barrier = d.Defends && plan.Height <= 0;
        float strength = d.Work == DeviceWork.Gather ? .65f : energy;
        float tension = load * Clamp01(plan.Prepare);
        if (d.RelayPoint is { } relay && plan.Mount != ArrayMount.Fixed && d.Remaining > 0)
            Flow(c, ArtifactCombatDrawing.Pixel(field.Points[d.PreparingOutlet]), ArtifactCombatDrawing.Pixel(relay),
                NodeInk(d, d.PreparingOutlet), Repeat(clock * 2, 1));
        foreach (int i in field.Ring)
        {
            if ((field.Sources & 1 << i) == 0) continue;
            Ink ink = NodeInk(d, i);
            Vector2 foot = ArtifactCombatDrawing.Pixel(field.Points[i]);
            Vector2 axis = foot - centre;
            float fire = i == d.Outlet ? flash : 0;
            float warm = d.Remaining > 0 && d.PreparingOutlet == i ? 1f : 0;
            int j = field.Next[i];
            if (j > 0)
            {
                Vector2 next = ArtifactCombatDrawing.Pixel(field.Points[j]);
                float active = Max(fire, warm * load);
                float join = InverseLerp(.70f, .88f, opened);
                float spread = SmoothStep(0, 1, InverseLerp(.80f, 1, opened));
                if (plan.Zone == ArrayZone.Interior)
                {
                    Vector2 a = Vector2.Lerp(centre, foot, spread), b = Vector2.Lerp(centre, next, spread);
                    c.Poly(ink.Deep, .11f + .08f * strength, centre, a, b);
                    if (spread > .01f && spread < 1)
                    {
                        c.Bar(a, b, 6, ink.Face, .6f);
                        c.Bar(a, b, 1.6f, ink.Flash, .9f);
                    }
                    c.Poly(ink.Face, .07f + active * .28f, Vector2.Lerp(centre, a, .26f), a, b,
                        Vector2.Lerp(centre, b, .26f));
                }
                if (plan.Zone is ArrayZone.Interior or ArrayZone.Border || plan.Links == ArrayLinks.Wheel)
                {
                    if (join >= 1) DrawEdge(c, foot, next, centre, ink, strength, barrier, flash, clock);
                    else if (join > 0)
                    {
                        var mid = (foot + next) * .5f;
                        TraceEdge(c, foot, mid, join, ink);
                        TraceEdge(c, next, mid, join, ink);
                    }
                }
                // 内圈刻线按每片有效角度分段绘制，缺口处连内圈也断开。
                float angle = Atan2(axis.y, axis.x);
                float arc = Repeat(angle - Atan2(next.y - centre.y, next.x - centre.x), 2 * PI);
                float radius = Min(axis.magnitude, (next - centre).magnitude) * .66f;
                int steps = Clamp(CeilToInt(arc * radius / 8), 3, 36);
                float carve = InverseLerp(.68f, .94f, opened);
                float sweep = arc;
                arc *= carve;
                bool wide = radius >= 100;
                Vector2 last = centre + Radial(angle) * radius;
                for (int n = 1; arc > 0 && n <= steps; n++)
                {
                    float phase = angle - arc * n / steps;
                    Vector2 dir = Radial(phase);
                    Vector2 p = centre + dir * radius;
                    c.Bar(last, p, 1.55f, ink.Deep, .72f);
                    c.Bar(last, p, .7f, ink.Ridge, .54f + .4f * strength);
                    if ((n & 1) == 0)
                    {
                        float glint = .5f + .5f * Cos(phase * 3 + clock * 2);
                        c.Bar(p + dir * 2, p + dir * (4 + 4 * glint), .72f, ink.Wisp, .42f + .47f * glint);
                    }
                    if (wide)
                    {
                        // 较大扇区在内沿补一圈分段铜轨，留出地面给人物与法体。
                        Vector2 inner = centre + dir * (radius - 14);
                        Vector2 previous = centre + (last - centre) * (1 - 14 / radius);
                        c.Bar(previous, inner, 1.45f, ink.Deep, .74f);
                        c.Bar(previous, inner, .74f, "#edc681", .82f);
                        if ((n & 3) == 0)
                            c.Bar(p - dir * 4, inner + dir * 4, 1.25f, ink.Wisp, .65f);
                    }
                    if (n == steps && carve < 1) TraceTip(c, p, new Vector2(dir.y, -dir.x), ink);
                    last = p;
                }
                if (wide && sweep * radius >= 60)
                {
                    // 光笔写到扇区中点时嵌入该阵位的卦纹。当前蓄势或出手的一面翻亮。
                    float reveal = SmoothStep(0, 1, InverseLerp(.43f, .67f, carve));
                    if (reveal > 0)
                        DrawGlyph(c, centre, angle - sweep * .5f, radius - 7, ink, i, reveal, active);
                }
                if (plan.Prepare > 0 && tension > .05f)
                {
                    // 按蓄势进度把外缘的光带向心压缩，全程保留明暗两层。
                    Vector2 u = Vector2.Lerp(foot, centre, .58f * tension);
                    Vector2 v = Vector2.Lerp(next, centre, .58f * tension);
                    c.Bar(u, v, 3.4f, ink.Face, .27f + tension * .46f);
                    c.Bar(u, v, 1.25f, ink.Wisp, tension);
                }
            }
            if (d.Collects && plan.Layers == 0 && d.Delivered > 0 && d.SupplyPath != 0 &&
                (d.SupplyPath & d.Edge(i)) != 0 && now - d.LastSupply is >= 0 and < 1.14)
            {
                // 每一段向当前实际父节点回流，弧线的两侧依次收束。
                var sink = ArtifactCombatDrawing.Pixel(field.Points[d.Parents[i]]);
                DrawStream(c, foot, sink, ink, (float)(now - d.LastSupply));
            }
            // 真实旗座旁留出短促的菱形笔画，提示哪一位正在准备或刚刚工作。
            Vector2 outward = axis.normalized;
            Vector2 across = Vector2.Perpendicular(outward);
            float lift = .4f + fire + warm * .6f;
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector2 p = foot + across * (sign * (10 + lift * 2));
                Shard(c, p, outward * (5 + lift * 3), across * 3, ink.Deep, .9f);
                Shard(c, p, outward * (4 + lift * 2), across * 1.7f, ink.Wisp, .84f);
            }
            if (load > 0f)
            {
                float t = Repeat(clock * 1.6f + i * .23f, 1);
                if (plan.Links == ArrayLinks.Spokes)
                    Flow(c, foot, centre, ink, t);
                if (tension > .1f)
                {
                    Vector2 root = foot - outward * 10, tip = centre + outward * 19;
                    Vector2 mid = Vector2.Lerp(root, tip, .58f) + across * (5 * Sin(clock * 11 + i));
                    c.Bar(root, mid, 2.8f, ink.Face, tension);
                    c.Bar(mid, tip, 2.8f, ink.Face, tension);
                    c.Bar(root, mid, 1.03f, ink.Flash, tension);
                    c.Bar(mid, tip, 1.03f, ink.Flash, tension);
                }
                Vector2 end = centre + outward * (CoreSize(field.Extent) + 2 + 17 * (1 - load));
                c.Bar(end, end + outward * 11, 2.4f, ink.Face, load);
                c.Bar(end, end + outward * 9, .8f, ink.Flash, load);
            }
        }
        if (d.Remaining > 0 && d.PreparingOutlet != 0)
        {
            var ink = NodeInk(d, d.PreparingOutlet);
            var target = ArtifactCombatDrawing.Pixel(d.AimPoint);
            // 只标追踪点，原术负责预警真正的命中范围。
            for (int i = 0; i < 4; i++)
            {
                var dir = Radial(clock * 2 + i * PI * .5f);
                var p = target + dir * (24 - load * 13);
                Shard(c, p, dir * 5, Vector2.Perpendicular(dir) * 3, ink.Deep, .92f);
                Shard(c, p, dir * 4, Vector2.Perpendicular(dir) * 1.6f, ink.Wisp, 1);
            }
        }
    }

    /// <summary>三道阴阳爻的断续由旗位序号决定，铜边与阵盘用同一笔色。</summary>
    private static void DrawGlyph(PixelWorldCanvas c, Vector2 centre, float angle, float radius,
        Ink ink, int node, float reveal, float active)
    {
        var dir = Radial(angle);
        var side = Vector2.Perpendicular(dir);
        var p = centre + dir * radius;
        float r = (17 + active * 4) * reveal;
        Shard(c, p, dir * (r + 5), side * (r + 6), ink.Deep, reveal);
        Shard(c, p, dir * (r + 3), side * (r + 4), "#e8b96b", reveal);
        Shard(c, p, dir * r, side * (r + 1), ink.Belly, reveal);
        for (int j = 0; j < 3; j++)
        {
            var at = p + dir * ((j - 1) * 4.7f * reveal);
            var end = side * (8 * reveal);
            var gap = (node & 1 << j) == 0 ? Vector2.zero : end * .27f;
            string color = active > .1f ? ink.Flash : ink.Wisp;
            c.Bar(at - end, at - gap, 1.32f, color, reveal);
            c.Bar(at + gap, at + end, 1.32f, color, reveal);
        }
    }

    /// <summary>支路实收后在两侧卷起灵屑，后半拍只留向阵心缩短的尾光。</summary>
    private static void DrawStream(PixelWorldCanvas c, Vector2 from, Vector2 to, Ink ink, float age)
    {
        Vector2 dir = (to - from).normalized, side = Vector2.Perpendicular(dir);
        for (int n = -2; n <= 2; n++)
        {
            float t = Clamp01((age - Abs(n) * .105f) / .92f);
            float wave = Sin(PI * t);
            if (wave <= 0) continue;
            Vector2 p = Vector2.Lerp(from, to, t) + side * (n * 10f * wave);
            Vector2 tail = p - dir * (18f * wave) + side * (n * 5 * Sin(t * PI * 2));
            c.Bar(tail, p, 2f, ink.Belly, wave);
            c.Bar(Vector2.Lerp(tail, p, .32f), p, .9f, ink.Wisp, wave);
            Shard(c, p, dir * 8, side * 3.3f, ink.Deep, wave);
            Shard(c, p, dir * 6, side * 2.2f, ink.Wisp, wave);
            c.Disc(p, 1.5f, 1.5f, ink.Flash, wave);
        }
    }

    /// <summary>沿有效阵边画铜扣和通光槽，承伤的护面只在储灵可用时立起。</summary>
    private static void DrawEdge(PixelWorldCanvas c, Vector2 a, Vector2 b, Vector2 centre, Ink ink,
        float energy, bool barrier, float flash, float time)
    {
        var side = (b - a).normalized;
        var normal = Vector2.Perpendicular(side);
        if (Vector2.Dot(normal, centre - a) < 0) normal = -normal;
        c.Bar(a, b, 2.7f, ink.Deep, .74f);
        c.Bar(a, b, 1.3f, ink.Ridge, .51f + energy * .42f);
        c.Bar(a + normal * 5, b + normal * 5, .67f, "#ffd476", .74f);
        var mid = (a + b) * .5f;
        Shard(c, mid, side * 9, normal * 6, ink.Deep, .98f);
        Shard(c, mid, side * 6, normal * 4, ink.Face, 1);
        Shard(c, mid, side * 4, normal * 2, ink.Wisp, .95f);
        if (!barrier || energy <= 0) return;
        Vector2 prev = a;
        for (int n = 1; n <= 8; n++)
        {
            Vector2 root = Vector2.Lerp(a, b, n / 8f);
            float height = (15 + 9 * energy + flash * 15 + 2 * Sin(time * 3 + n)) * Sin(PI * n / 8);
            Vector2 top = root + Vector2.up * height;
            c.Poly(ink.Belly, .34f + flash * .35f, Vector2.Lerp(a, b, (n - 1) / 8f), prev, top, root);
            c.Bar(prev, top, 1.5f, ink.Face, .92f);
            c.Bar(prev, top, .66f, ink.Wisp, .86f);
            if ((n & 1) == 0) c.Bar(root, top, .7f, ink.Wisp, .36f + flash * .5f);
            prev = top;
        }
    }
}
