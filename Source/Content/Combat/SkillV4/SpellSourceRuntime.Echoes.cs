using Cultiway.Content.Crafting;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.WorldEffects;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Content.Visuals.PixelFx.ArtifactCombatDrawing;
using static Cultiway.Content.Combat.SkillV4.SpellV4Decorations;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class SpellSourceRuntime
{
    /// <summary>实伤、接力名单与各护面的独立间隔都从同一座阵器读取。</summary>
    private static void DrawEchoes(PixelWorldCanvas floor, PixelWorldCanvas sky, in InscribedDevice d, double now)
    {
        var f = d.Field;
        if (d.Locks != null)
            foreach (long id in d.Locks)
            {
                var actor = World.world.units.get(id);
                if (actor == null || actor.isRekt() || !actor.isAlive() || !f.Contains(d, actor.current_position)) continue;
                Vector2 p = Pixel(actor.current_position);
                for (int i = 0; i < 6; i++)
                {
                    Vector2 a = Radial(i * PI / 3 + (float)(now % 6));
                    Shard(floor, p + a * 17, a * 4, Vector2.Perpendicular(a) * 2, "#d9caff", .9f);
                }
            }
        if (d.BlockUntil != null)
            foreach (int i in f.Ring)
            {
                if (f.Next[i] == 0 || d.BlockUntil[i] <= now) continue;
                var a = Pixel(f.Points[i]);
                var b = Pixel(f.Points[f.Next[i]]);
                float light = Clamp01((float)(d.BlockUntil[i] - now) * 2);
                Vector2 lift = Vector2.down * d.Pattern.Height * Density * light;
                floor.Poly("#5ed5fc", .28f * light, a, b, b + lift, a + lift);
                floor.Bar(a + lift, b + lift, 1.6f, "#c3fcff", light);
                for (int k = 0; k <= 12; k++)
                {
                    var basePoint = Vector2.Lerp(a, b, k / 12f);
                    floor.Bar(basePoint, basePoint + lift, 1, "#92eeff", .72f * light);
                }
            }
        if (d.Pattern.Layers > 0 && d.Delivered > 0)
        {
            float wave = Clamp01((float)(now - d.LastSupply));
            Vector2 centre = Pixel(f.Points[0]);
            for (int r = d.Pattern.Layers; r >= 0; r--)
            {
                float size = (r + .9f + wave) * Density;
                floor.Disc(centre, size, size, "#85ffbd", .18f * (1 - wave));
                for (int i = 0; i < 9; i++)
                {
                    var mote = centre + Radial(i * 2 * PI / 9 + r * 2 + wave) * size;
                    mote.y -= wave * 34;
                    Shard(sky, mote, Vector2.down * 4, Vector2.right * 1.5f, "#deffc6", 1 - wave);
                }
            }
        }
        if (d.Momentum > 0 && now <= d.Expires)
            for (int i = 0; i < d.Momentum; i++)
            {
                var dir = Radial(i * PI * 2 / d.Pattern.Steps + (float)(now % (PI * 2)));
                var p = Pixel(f.Points[0]) + dir * 42;
                Shard(floor, p, dir * 10, Vector2.Perpendicular(dir) * 5, "#f3b35f", .94f);
                Shard(floor, p, dir * 7, Vector2.Perpendicular(dir) * 2, "#fffbd6", 1);
            }
        foreach (var echo in f.Echoes)
        {
            float t = Clamp01((float)((now - echo.Begin) / (echo.End - echo.Begin)));
            float fade = 1 - SmoothStep(0, 1, InverseLerp(.55f, 1, t));
            var p = Pixel(echo.Point);
            var ink = Palette(echo.Material);
            float reach = Density * echo.Radius;
            if (echo.Burst)
            {
                // 同心冲击波只到结算半径。五色分段保留各旗的实际颜色。
                float r = reach * (1 - Pow(1 - t, 4));
                floor.Disc(p, r, r, ink.Face, .34f * fade);
                for (int i = 0; i < 60; i++)
                {
                    var color = d.Colors == null ? ink : Palette(d.Colors[i * d.Colors.Length / 60]);
                    var a = Radial(i * PI / 30 + t);
                    var b = Radial((i + 1) * PI / 30 + t);
                    floor.Bar(p + a * r, p + b * r, 6, color.Face, .84f * fade);
                    floor.Bar(p + a * r, p + b * r, 1.8f, color.Flash, fade);
                    if (i % 3 == 0) Shard(sky, p + a * r * .84f, a * (12 + 18 * fade),
                        Vector2.Perpendicular(a) * 3, color.Wisp, fade);
                }
                if (echo.Material == Lightning)
                    for (int i = -1; i <= 1; i++)
                        Arc(sky, p + new Vector2(i * 58, -218), p, ink, fade, t + i, 2.6f);
                continue;
            }
            if (echo.Material == Lightning)
            {
                Arc(sky, Pixel(echo.From), p, ink, fade, t, 1);
                continue;
            }
            if (echo.Material == Metal)
            {
                var start = Pixel(echo.From);
                floor.Bar(start, p, 5, ink.Face, fade);
                floor.Bar(start, p, 1.5f, ink.Flash, fade);
                continue;
            }
            float size = reach * SmoothStep(.32f, 1, Clamp01(t * 5));
            floor.Disc(p, size, size, ink.Face, fade * .23f);
            for (int n = 0; n < 24; n++)
            {
                float phase = n * PI / 12;
                Vector2 dir = Radial(phase);
                Vector2 end = p + dir * size;
                Vector2 tangent = Vector2.Perpendicular(dir);
                float sway = Sin(phase * 7 + t * 19);
                switch (echo.Material)
                {
                    case Water:
                        floor.Bar(end, p + Radial(phase + .26f) * size, 2, ink.Flash, .8f * fade);
                        break;
                    case Wood:
                        var elbow = p + dir * size * .65f + tangent * (7 * sway);
                        floor.Bar(p, elbow, 1.6f, ink.Belly, fade);
                        floor.Bar(elbow, end, 1.4f, ink.Ridge, fade);
                        Shard(floor, elbow, dir * 8 + tangent * 5, tangent * 3, ink.Wisp, fade);
                        break;
                    case Fire:
                    case Earth:
                        bool flame = echo.Material == Fire;
                        var foot = flame ? p + dir * size * (.4f + .56f * Repeat(n * .618f, 1)) : end;
                        var tip = new Vector2(flame ? 4 * sway : dir.x * 6, flame ? -24 - 10 * sway : -28) * fade;
                        Shard(sky, foot + tip * .43f, tip * .65f, Vector2.right * 8, ink.Belly, .9f * fade);
                        Shard(sky, foot + tip * .48f, tip * .56f, Vector2.right * 5, ink.Ridge, fade);
                        Shard(sky, foot + tip * .35f, tip * .39f, Vector2.right * 2, ink.Wisp, fade);
                        break;
                }
            }
        }
    }

    /// <summary>从真实放电起点到受击者，折线两头固定。</summary>
    private static void Arc(PixelWorldCanvas c, Vector2 from, Vector2 to, Ink ink, float light, float phase, float size)
    {
        var perpendicular = Vector2.Perpendicular((to - from).normalized);
        var last = from;
        for (int n = 1; n <= 10; n++)
        {
            Vector2 next = Vector2.Lerp(from, to, n * .1f);
            if (n < 10) next += perpendicular * (Sin(n * 16 + Floor(phase * 10)) * 7 * size);
            c.Bar(last, next, 4 * size, ink.Face, .85f * light);
            c.Bar(last, next, 2 * size, ink.Wisp, light);
            c.Bar(last, next, size, ink.Flash, light);
            last = next;
        }
    }
}
