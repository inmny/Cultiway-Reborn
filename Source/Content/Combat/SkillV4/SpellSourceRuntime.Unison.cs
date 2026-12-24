using Cultiway.Content.Crafting;
using Cultiway.Core.Visuals.WorldEffects;
using UnityEngine;
using static Cultiway.Content.Visuals.PixelFx.ArtifactCombatDrawing;
using static UnityEngine.Mathf;
using static Cultiway.Content.Combat.SkillV4.SpellV4Decorations;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class SpellSourceRuntime
{
    /// <summary>旗印随命中逐枚点亮。阵势在地面汇合，空中的雷云只在蓄势和实际落雷时出现。</summary>
    private static void DrawUnison(PixelWorldCanvas floor, PixelWorldCanvas sky, in InscribedDevice d, double now, float clock)
    {
        var f = d.Field;
        var centre = Pixel(f.Points[0]);
        float radius = f.Extent * Density;
        float level = Clamp01((float)d.Momentum / d.Pattern.Steps);
        float load = d.Remaining > 0 ? Clamp01((float)(now - d.BeginAt) / Max(.01f, d.Pattern.Prepare)) : 0;
        float after = d.Released > 0 ? Clamp01(1 - (float)(now - d.LastRelease) * 2) : 0;
        float flash = 0;
        foreach (var echo in f.Echoes)
            if (echo.Burst) flash = Clamp01((float)((echo.End - now) / (echo.End - echo.Begin)));
        float strength = Max(level, Max(flash, Max(after, load * .48f)));
        if (strength <= 0) return;
        floor.Disc(centre, radius, radius, "#181732", .32f * strength);
        // 各旗向内托起对应材质的印。准备末招时，所有亮起的旗同时向本次瞄准点归拢。
        if (d.Colors != null)
        {
            float near = d.Momentum == d.Pattern.Steps - 1 ? load : 0;
            foreach (int i in f.Ring)
            {
                if ((f.Sources & 1 << i) == 0) continue;
                var ink = NodeInk(d, i);
                bool lit = i <= d.Momentum;
                float active = d.PreparingOutlet == i ? load : d.Outlet == i ? after : 0;
                float light = Max(active, Max(lit ? 1 : 0, flash));
                if (light <= 0) continue;
                var foot = Pixel(f.Points[i]);
                var dir = (foot - centre).normalized;
                var tangent = Vector2.Perpendicular(dir);
                var stamp = centre + (foot - centre) * .73f;
                float h = 30 + 16 * active + 5 * Sin(clock * 3 + i);
                var top = stamp + Vector2.down * h;
                floor.Disc(stamp, 31, 12, ink.Deep, .57f * light);
                sky.Bar(stamp, top, 13, ink.Face, light * .28f);
                sky.Bar(stamp, top, 2, ink.Wisp, light);
                if (near > 0) Spiral(sky, top, Pixel(d.AimPoint), ink, near, .73f, 12, near);
                Seal(sky, top, (23 + 7 * active) * light, 1, clock, light, ink, active);
                for (int n = -1; n <= 1; n++)
                {
                    var p = foot + tangent * (n * 12) + Vector2.down * (30 + h);
                    Shard(sky, p, Vector2.down * (23 - 8 * Abs(n)), Vector2.right * 5, ink.Face, light);
                    Shard(sky, p, Vector2.down * (19 - 8 * Abs(n)), Vector2.right * 2, ink.Wisp, light);
                }
            }
        }
        if (d.Material != Lightning || d.Pattern.Targets == 0) return;
        // 以阵眼上方为云心。云丘遮住远侧旗尖，露出近侧人物与各发落点。
        float rise = Max(load, Max(after, SmoothStep(0, 1, flash * 2)));
        if (rise <= 0) return;
        var eye = SkyEye(centre, radius);
        float span = radius * (.24f + .82f * rise);
        float roll = clock * 1.94f;
        var cloud = new Ink("#15162a", "#252342", "#413972", "#847ed1", "#c4d9ff", "#f7fcff");
        floor.Disc(centre, radius * 1.12f, radius, cloud.Deep, .35f * rise);
        CloudMass(sky, eye, span, 39 * rise, 22, roll, cloud, rise, after, 1 - rise, 19);
        var mouth = eye + new Vector2(0, 7);
        sky.Disc(mouth, span * .61f, 14 * rise, cloud.Deep, rise);
        for (int n = 0; n < 3; n++)
        {
            float phase = clock * (1 + .25f * n) + n * PI * .67f;
            Vector2 last = mouth;
            for (int k = 1; k <= 16; k++)
            {
                float u = k / 16f;
                var p = mouth + Radial(phase + u * 2.8f, .18f) * (u * span * .75f);
                sky.Bar(last, p, 3.7f * (1 - u) + 1, cloud.Ridge, rise);
                sky.Bar(last, p, 1.6f * (1 - u) + .5f, cloud.Wisp, rise * (.55f + after * .45f));
                last = p;
            }
        }
        sky.Disc(mouth, 21 * rise, 8 * rise, cloud.Flash, rise);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            var rim = mouth + Vector2.right * (sign * span * .81f);
            Fork(sky, mouth, rim, rise * (.38f + .62f * after), clock + sign, 2.2f);
        }
        if (after > .5f && flash <= 0)
            Fork(sky, mouth, Pixel(d.AimPoint), after * 2 - 1, clock, 4.3f);
    }

    /// <summary>给近处战场留出视野，云层高度随阵图变化。</summary>
    private static Vector2 SkyEye(Vector2 centre, float radius) =>
        centre + Vector2.down * Clamp(radius * .68f, 94, 205);

    /// <summary>由一次已结算的合击产生。旗光先贯入命中点，外圈沿结算半径展开，碎屑晚于亮芯落地。</summary>
    private static void DrawBurst(PixelWorldCanvas floor, PixelWorldCanvas sky, in InscribedDevice d,
        ArrayEcho echo, float t, float fade)
    {
        var f = d.Field;
        var p = Pixel(echo.Point);
        float reach = echo.Radius * Density;
        float shock = 1 - Pow(1 - t, 5);
        float r = reach * shock;
        float heat = Pow(1 - t, 2);
        bool thunder = echo.Material == Lightning;
        var ink = Palette(echo.Material);
        floor.Disc(p, reach * 1.05f, reach * 1.05f, ink.Deep, .57f * fade);
        floor.Disc(p, r, r, ink.Face, .55f * fade);
        foreach (int i in f.Ring)
        {
            if ((f.Sources & 1 << i) == 0) continue;
            var root = Pixel(f.Points[i]);
            var tint = NodeInk(d, i);
            if (thunder) Fork(floor, root, p, heat, t + i, 2.2f);
            else Spiral(floor, root, p, tint, t * 2, 1.18f + t * 1.6f, 24 * (1 - t), heat);
        }
        // 三层同心波的角速度和亮度各自衰减，五色沿用真实阵旗上的术式。
        for (int i = 0; i < 60; i++)
        {
            var color = d.Colors == null ? ink : Palette(d.Colors[i * d.Colors.Length / 60]);
            float a = i * PI / 30 + shock * 1.9f;
            var dir = Radial(a);
            var next = Radial(a + PI / 30);
            float height = (12 + 16 * Sin(i * 17)) * heat;
            var edge = p + dir * r;
            floor.Bar(edge, p + next * r, 7, color.Face, fade);
            floor.Bar(edge, p + next * r, 1.8f, color.Flash, fade);
            floor.Bar(p + dir * r * .81f, p + next * r * .81f, 1.3f, "#ffe7ac", fade);
            if (i % 2 != 0) continue;
            var tangent = Vector2.Perpendicular(dir);
            var shard = p + dir * (r * (.65f + Repeat(i * .257f, .32f))) +
                Vector2.down * (Sin(t * PI) * (19 + 28 * Abs(Sin(i * 3))) + height);
            Shard(sky, shard, dir * (6 + 29 * heat), tangent * 4, color.Ridge, fade);
            Shard(sky, shard, dir * (4 + 17 * heat), tangent * 2, color.Flash, fade);
        }
        if (thunder)
        {
            var crown = SkyEye(Pixel(f.Points[0]), f.Extent * Density);
            for (int i = -1; i <= 1; i++)
            {
                var origin = crown + Vector2.right * (i * f.Extent * Density * .53f);
                Fork(sky, origin, p, fade * (i == 0 ? 1 : .81f), t + i, (i == 0 ? 10 : 4) * (heat + .48f));
            }
        }
        else
        {
            var tip = p + Vector2.down * (reach * 1.53f * (1 - .46f * t));
            sky.Bar(p, tip, 16 * heat, "#fff2ba", heat);
            for (int i = 0; i < f.Ring.Length; i++)
            {
                var color = NodeInk(d, f.Ring[i]);
                var last = p;
                for (int n = 1; n <= 20; n++)
                {
                    float u = n / 20f;
                    var band = Radial(i * 2 * PI / f.Ring.Length + 6 * u - t * 11, .22f);
                    var end = Vector2.Lerp(p, tip, u) + band * reach * (.13f + .42f * u) * Sin(PI * u);
                    sky.Bar(last, end, 10 * fade, color.Face, fade * .86f);
                    sky.Bar(last, end, 5 * fade, color.Ridge, fade);
                    sky.Bar(last, end, 1.5f, color.Flash, fade);
                    last = end;
                }
            }
        }
        sky.Disc(p, reach * .74f, reach * .43f, ink.Wisp, .52f * heat);
        sky.Disc(p, 36 * heat, 23 * heat, ink.Flash, fade);
        Shard(sky, p, Vector2.right * (reach * .94f * heat), Vector2.down * 6, ink.Flash, fade);
    }

    /// <summary>电弧固定两端，主干分出更细的侧枝。折点按世界时间分段变化。</summary>
    private static void Fork(PixelWorldCanvas canvas, Vector2 from, Vector2 to, float opacity, float time, float width)
    {
        if (opacity < .03f) return;
        var axis = to - from;
        var normal = Vector2.Perpendicular(axis.normalized);
        float span = Min(27, axis.magnitude * .12f);
        float seed = Floor(time * 11) + from.x * .039f;
        Vector2 last = from;
        for (int n = 1; n <= 16; n++)
        {
            float u = n / 16f;
            float noise = Sin(n * 3.71f + seed) * .63f + Sin(n * 11.92f + seed * 5.2f) * .37f;
            var p = Vector2.Lerp(from, to, u) + normal * (noise * span * Sin(u * PI));
            float size = width * (.76f + .24f * noise);
            canvas.Lightning(last, p, new Vector4(size, size * 1.17f, opacity, .96f), new Vector4(1, size * .62f), false);
            if (n % 4 == 1 && width > 2)
            {
                var branch = normal * (n % 8 == 1 ? span : -span);
                var elbow = p + axis * .12f + branch;
                canvas.Lightning(p, elbow, new Vector4(size * .51f, 1, opacity, .5f), new Vector4(.6f, 1), false);
                canvas.Lightning(elbow, elbow + branch * 1.1f + axis * .04f,
                    new Vector4(1, .35f, opacity, .4f), new Vector4(.5f, 1), false);
            }
            last = p;
        }
    }
}
