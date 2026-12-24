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
        float clock = (float)(now % (PI * 100));
        if (d.Pattern.Height > 0) DrawCurtain(floor, sky, d, now, clock);
        if (d.Pattern.Layers > 0 && d.Delivered > 0) DrawInflow(floor, sky, d, now, clock);
        if (d.Pattern.Combines)
        {
            if (f.Sources != 0) DrawFocus(floor, sky, d, now, clock);
            return;
        }
        if (d.Pattern.Steps > 0 && f.Sources != 0) DrawUnison(floor, sky, d, now, clock);
        foreach (var echo in f.Echoes)
        {
            float t = Clamp01((float)((now - echo.Begin) / (echo.End - echo.Begin)));
            float fade = 1 - SmoothStep(0, 1, InverseLerp(.55f, 1, t));
            var p = Pixel(echo.Point);
            var ink = Palette(echo.Material);
            float reach = Density * echo.Radius;
            if (echo.Burst)
            {
                DrawBurst(floor, sky, d, echo, t, fade);
                continue;
            }
            if (echo.Material == Lightning)
            {
                Fork(sky, Pixel(echo.From), p, (1 - t) * fade, FloorToInt(echo.Point.x * 7 + echo.Point.y));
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
                float grain = PixelFx.PixelMotion.Noise(23, n);
                float phase = n * PI / 12;
                Vector2 dir = Radial(phase);
                Vector2 end = p + dir * size * (.84f + .16f * grain);
                Vector2 tangent = Vector2.Perpendicular(dir);
                float sway = Sin(phase * 7 + t * 19);
                switch (echo.Material)
                {
                    case Water:
                        floor.Bar(end, p + Radial(phase + .12f + grain * .14f) * size, 1 + grain, ink.Wisp, .8f * fade);
                        break;
                    case Wood:
                        var elbow = p + dir * size * .65f + tangent * (7 * sway);
                        floor.Bar(p, elbow, 1.6f, ink.Belly, fade);
                        floor.Bar(elbow, end, 1.4f, ink.Ridge, fade);
                        Shard(floor, elbow, dir * 8 + tangent * 5, tangent * 3, ink.Wisp, fade);
                        break;
                    case Fire:
                        Vector2 ember = echo.Point + new Vector2(dir.x, -dir.y) * (size / Density * (.21f + .7f * grain));
                        ArtifactAreaDrawing.Flame(sky, ember, (.32f + .65f * grain) * fade,
                            (1.25f + 1.45f * grain + .56f * sway) * fade, sway * .4f, t * 2.5f + grain,
                            fade, WorldSpellBrush.Density);
                        break;
                    case Earth:
                        var foot = end;
                        var tip = new Vector2(dir.x * (4 + grain * 7), -19 - 21 * grain) * fade;
                        Shard(sky, foot + tip * .43f, tip * .65f, Vector2.right * 8, ink.Belly, .9f * fade);
                        Shard(sky, foot + tip * .48f, tip * .56f, Vector2.right * 5, ink.Ridge, fade);
                        Shard(sky, foot + tip * .35f, tip * .39f, Vector2.right * 2, ink.Wisp, fade);
                        break;
                }
            }
        }
    }
}
