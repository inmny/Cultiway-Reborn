using Cultiway.Content.Crafting;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.WorldEffects;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class SpellSourceRuntime
{
    /// <summary>大阵只略放大铜盘，给实际旗位和阵中的人物留出空间。</summary>
    private static float CoreSize(float extent) => 30 + 17 * InverseLerp(6, 18, extent);

    /// <summary>按原部件次序错开发旗。零为起飞，一为落座，随后竖杆展旗。</summary>
    private static float FlagFlight(int index, int count, float opened) =>
        (opened - .105f - .18f * (index - 1) / Max(1, count - 2)) / .205f;

    /// <summary>从阵眼沿实际供能路径向外刻线。多段串联时后段等前段到达才起笔。</summary>
    private static float LineProgress(in InscribedDevice d, int node, float opened)
    {
        int depth = 0;
        for (int parent = d.Parents[node]; parent != 0; parent = d.Parents[parent]) depth++;
        float step = .23f / (d.Field?.Depth ?? 1);
        return Clamp01((opened - .465f) / step - depth);
    }

    /// <summary>同一束旗令沿抛物线飞出；地面投影与空中令牌共用水平位置。</summary>
    private static void DrawDeployment(PixelWorldCanvas ground, PixelWorldCanvas air, in InscribedDevice d, float opened)
    {
        var field = d.Field;
        var centre = ArtifactCombatDrawing.Pixel(field.Points[0]);
        var ink = NodeInk(d, 0);
        float size = CoreSize(field.Extent);
        float ignition = InverseLerp(0, .25f, opened);
        if (ignition < 1)
        {
            float light = Sin(PI * ignition);
            for (int n = 0; n < 12; n++)
            {
                Vector2 axis = Radial(n * PI / 6 + .75f * ignition, .8f);
                Vector2 p = centre + axis * (size * (.4f + 1.6f * ignition));
                Shard(ground, p, axis * (13 * light), Vector2.Perpendicular(axis) * 4, ink.Ridge, light);
                Shard(ground, p, axis * (9 * light), Vector2.Perpendicular(axis) * 2, ink.Flash, light);
            }
        }
        for (int i = 1; i < field.Points.Length; i++)
        {
            float flight = FlagFlight(i, field.Points.Length, opened);
            if (flight <= 0 || flight >= 1) continue;
            Vector2 foot = ArtifactCombatDrawing.Pixel(field.Points[i]);
            Vector2 path = foot - centre;
            float height = Clamp(path.magnitude * .34f, 33, 105);
            float altitude = 4 * flight * (1 - flight);
            Vector2 shadow = centre + path * flight;
            Vector2 pos = shadow + Vector2.down * (height * altitude);
            ground.Disc(shadow, 8, 4, ink.Deep, .65f - .4f * altitude);
            DrawWrit(air, centre, path, pos, flight, height, NodeInk(d, i));
        }
        // 收阵纹时由各个仍然存在的旗座向内应和。断路的一侧没有亮起的合缝。
        if (opened < .84f || field.Sources == 0) return;
        float finish = InverseLerp(.84f, 1, opened);
        foreach (int i in field.Ring)
        {
            if ((field.Sources & 1 << i) == 0) continue;
            Vector2 foot = ArtifactCombatDrawing.Pixel(field.Points[i]);
            var edgeInk = NodeInk(d, i);
            if (field.Next[i] > 0)
            {
                var next = ArtifactCombatDrawing.Pixel(field.Points[field.Next[i]]);
                var middle = (foot + next) * .5f;
                Discharge(ground, middle, edgeInk, 1 - finish);
            }
            if ((d.Connected & (1 << i)) != 0)
                Flow(ground, foot, ArtifactCombatDrawing.Pixel(field.Points[d.Parents[i]]), edgeInk, finish);
        }
    }

    /// <summary>短令牌随飞行方向转动，暗面托住金边，尾光沿同一条弧线依次收细。</summary>
    private static void DrawWrit(PixelWorldCanvas c, Vector2 from, Vector2 path, Vector2 pos, float t, float height, Ink ink)
    {
        Vector2 dir = (path + Vector2.down * (4 * height * (1 - 2 * t))).normalized;
        Vector2 wing = Vector2.Perpendicular(dir);
        Vector2 prev = pos;
        for (int n = 1; n <= 7; n++)
        {
            float at = Max(0, t - n * .041f);
            Vector2 p = from + path * at + Vector2.down * (4 * height * at * (1 - at));
            float w = (8 - n) / 7f;
            c.Bar(prev, p, 5.5f * w, ink.Belly, w * .86f);
            c.Bar(prev, p, 3f * w, ink.Ridge, w);
            c.Bar(prev, p, 1.25f * w, ink.Flash, w);
            prev = p;
            if (at <= 0) break;
        }
        float scale = .62f + .54f * Sin(t * PI);
        Vector2 a = dir * (15 * scale), b = wing * (7.5f * scale);
        Shard(c, pos, a * 1.28f, b * 1.23f, ink.Deep, 1);
        Shard(c, pos, a * 1.15f, b, "#ffcf72", 1);
        Shard(c, pos, a * .88f, b * .74f, ink.Face, 1);
        Shard(c, pos, a * .58f, b * .4f, ink.Flash, 1);
    }

    /// <summary>闭合边从两端相向成形。</summary>
    private static void TraceEdge(PixelWorldCanvas c, Vector2 a, Vector2 b, float progress, Ink ink)
    {
        Vector2 head = Vector2.Lerp(a, b, progress);
        c.Bar(a, head, 3, ink.Deep, .9f);
        c.Bar(a, head, 1.5f, ink.Ridge);
        TraceTip(c, head, (b - a).normalized, ink);
    }

    /// <summary>刻线的亮头标出当前写到的位置。</summary>
    private static void TraceTip(PixelWorldCanvas c, Vector2 p, Vector2 dir, Ink ink)
    {
        Vector2 side = Vector2.Perpendicular(dir);
        c.Disc(p, 11, 9, ink.Ridge, .35f);
        Shard(c, p, dir * 13, side * 4, ink.Wisp, 1);
        Shard(c, p, dir * 3, side * 8, ink.Flash, .94f);
    }
}
