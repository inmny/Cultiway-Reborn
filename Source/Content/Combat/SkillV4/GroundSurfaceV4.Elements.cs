using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class GroundSurfaceV4
{
    /// <summary>炭片留在原地，火星从裂口间错时抬起。</summary>
    private void DrawEmberTiles(float clock)
    {
        foreach (Vector2Int cell in activeMaterialCells)
        {
            int seed = unchecked(cell.x * 17011 ^ cell.y * 38269);
            float grain = PixelMotion.Noise(seed, 2);
            Vector2 root = (Vector2)cell + new Vector2(.35f + grain * .25f, .40f + .19f * PixelMotion.Noise(seed, 3));
            float opacity = MaterialOpacity(cell, root);
            Vector2 left = root + new Vector2(-.43f, -.15f), right = root + new Vector2(.41f, -.09f);
            Vector2 back = root + new Vector2(.19f * (grain - .5f), .30f);
            GroundTriangle(left, right, back, "#342627", opacity);
            GroundTriangle(left + Vector2.up * .07f, right - Vector2.right * .13f, root + Vector2.up * .08f,
                "#874331", opacity);
            float timing = Repeat(clock * (1.33f + .33f * grain) + grain, 1f);
            float glow = Clamp01(1f - Abs(timing - .26f) / .62f);
            Vector2 crack = root + new Vector2(.21f, -.075f);
            Line(left + Vector2.right * .10f, root, .10f, "#ec773a", opacity * glow);
            Line(root, crack, .08f, "#f9ae56", opacity * glow);
            if (timing >= .62f || grain < .24f) continue;
            float lift = timing / .62f;
            Vector2 tip = root + new Vector2((grain - .5f) * .54f, Lerp(.24f, .62f, lift));
            GroundTriangle(root - Vector2.right * .18f, crack, tip, "#ba4b2b", opacity * (1f - lift * .75f));
            Line(root, Vector2.Lerp(root, tip, .77f), .092f, "#ffc661", opacity * (1f - lift));
        }
    }

    /// <summary>深色泥槽沿地格相连，较宽的地方积出有不同深浅的滑泥。</summary>
    private void DrawMudTiles(float clock)
    {
        foreach (Vector2Int cell in activeMaterialCells)
        {
            int seed = unchecked(cell.x * 2699 ^ cell.y * 52051);
            float grain = PixelMotion.Noise(seed, 3);
            if (grain < .14f) continue;
            Vector2 root = (Vector2)cell + new Vector2(.28f + grain * .36f, .33f + .32f * PixelMotion.Noise(seed, 6));
            float opacity = MaterialOpacity(cell, root);
            Vector2 left = root + new Vector2(-.62f, .12f - .36f * grain);
            Vector2 right = root + new Vector2(.67f, -.23f + .39f * grain);
            Vector2 lip = root + new Vector2(-.14f, -.16f - .12f * grain);
            float width = Lerp(.19f, .43f, grain);
            Line(left, lip, width, "#432e27", opacity);
            Line(lip, right, width * .87f, "#432e27", opacity);
            GroundTriangle(lip, right, root + new Vector2(.26f, .13f * grain), "#77503a", opacity);
            float shine = .55f + .26f * Sin(clock * 2.9f + grain * 8f);
            Line(Vector2.Lerp(lip, right, .29f), Vector2.Lerp(lip, right, .76f), .095f, "#c39d70", opacity * shine);
            if (grain > .68f)
                canvas.Disc(Pixel(root + new Vector2(.11f, .12f)), .22f * density, .11f * density, "#352824", opacity * .81f);
        }
    }

    /// <summary>湿地的短青光贴在有效地格上，直接读取本来就用于导电的水渍。</summary>
    private void DrawLightningWetTiles()
    {
        foreach (Vector2Int cell in activeMaterialCells)
        {
            WorldTile tile = World.world.GetTileSimple(cell.x, cell.y);
            if (!WetSurface.Contains(World.world, tile)) continue;
            Vector2 middle = (Vector2)cell + new Vector2(.49f, .42f);
            float opacity = cells[cell] / 12f;
            Line(middle + new Vector2(-.31f, .04f), middle + new Vector2(.35f, .04f), .18f, "#4a8187", opacity * .68f);
            Line(middle + new Vector2(-.15f, .10f), middle + new Vector2(.23f, .10f), .075f, "#a5ecdd", opacity * .66f);
        }
    }

    /// <summary>地表留细碎的冷色导线，每个实拍点亮一段并留下短余电。</summary>
    private void DrawLightningStrip(in MaterialArea area)
    {
        Vector2 forward = area.Volume.Forward;
        Vector2 side = new(-forward.y, forward.x);
        Vector2 origin = (Vector2)area.Volume.Centre - forward * area.Volume.Half.y;
        float length = 2f * area.Volume.Half.y / GroundAreaV4.LightningSections;
        float width = area.Volume.Half.x;
        for (int index = 0; index < GroundAreaV4.LightningSections; index++)
        {
            Vector2 start = origin + forward * (index * length);
            int seed = unchecked(area.Seed * 7919 + index * 557);
            float opacity = area.Opacity;
            float approach = area.Preparing ? .42f + .58f * Clamp01(area.Age * 7f - index * .18f) : .72f;
            for (int mark = 0; mark < 5; mark++)
            {
                float along = .09f + mark * .18f + PixelMotion.Noise(seed, mark) * .09f;
                float offset = (PixelMotion.Noise(seed, mark + 8) - .5f) * 1.2f;
                Vector2 root = start + forward * (along * length) + side * (offset * width);
                Vector2 kink = root + forward * .17f + side * (offset < 0f ? -.16f : .16f);
                Line(root, kink, .12f, "#30466c", opacity * approach);
                Line(kink, kink + forward * .22f - side * (offset * .10f), .069f, "#94b8db", opacity * approach * .67f);
            }
            if (area.Preparing)
            {
                Vector2 edge = side * (width * .80f);
                float mark = opacity * approach * 1.7f;
                Line(start + edge, start + edge * .79f + forward * (length * .18f), .090f, "#a8d4ff", mark);
                Line(start - edge, start - edge * .79f + forward * (length * .18f), .090f, "#a8d4ff", mark);
                continue;
            }
            int beat = area.Beat - (area.Beat + GroundAreaV4.LightningSections - index) % GroundAreaV4.LightningSections;
            if (beat < 0) continue;
            float age = area.Age - beat * GroundAreaV4.LightningInterval;
            if (age >= .25f) continue;
            DrawLightningArc(start, forward, side, length, width, age, opacity, unchecked(seed + beat * 1999));
            DrawLightningWall((Vector2)area.Volume.Centre, start, forward, side, length, age, opacity);
        }
    }

    /// <summary>主弧迅速铺满本段，先露白芯，随后只余蓝紫轮廓和向外窜的火星。</summary>
    private void DrawLightningArc(Vector2 start, Vector2 forward, Vector2 side, float length, float width,
        float age, float opacity, int seed)
    {
        const int segments = 7;
        float front = Lerp(.46f, 1f, PixelMotion.EaseOut(Clamp01(age / .044f)));
        float blue = opacity * (1f - SmoothStep(0f, 1f, InverseLerp(.07f, .25f, age)));
        float white = opacity * (1f - SmoothStep(0f, 1f, InverseLerp(.036f, .135f, age)));
        Vector2 previous = start;
        for (int link = 1; link <= segments; link++)
        {
            float from = (link - 1f) / segments, to = link / (float)segments;
            float offset = link == segments ? 0f : (PixelMotion.Noise(seed, link) - .5f) * (link % 2 == 0 ? .86f : 1.18f);
            Vector2 point = start + forward * (length * to) + side * (width * offset);
            Vector2 tip = Vector2.Lerp(previous, point, InverseLerp(from, to, front));
            Line(previous, tip, .33f, "#263d72", blue * .87f);
            Line(previous, tip, .216f, "#729cf4", blue);
            Line(previous, tip, .094f, "#edffff", white * Lerp(.69f, 1f, PixelMotion.Noise(seed, link + 21)));
            if (front <= to) break;
            if (link is 2 or 4 or 5)
            {
                float sign = link == 4 ? 1f : -1f;
                float reach = Lerp(.28f, .56f, PixelMotion.Noise(seed, link + 38));
                Vector2 fork = point + side * (sign * width * reach) + forward * (length * .08f);
                Vector2 twig = fork + forward * (length * .11f) - side * (sign * width * .11f);
                Line(point, fork, .137f, "#9acedf", blue * .96f);
                Line(fork, twig, .077f, "#addeff", blue * .81f);
                Line(point, Vector2.Lerp(point, fork, .61f), .083f, "#e5fcff", white * .86f);
                Vector2 spark = twig + side * (sign * (.06f + age * 1.05f));
                Line(spark, spark + forward * .103f, .075f, "#b4d9ff", blue * .84f);
            }
            previous = point;
        }
    }

    /// <summary>当亮弧所在的一段碰到地形墙，电光在墙前的有效地格上摊开。</summary>
    private void DrawLightningWall(Vector2 centre, Vector2 start, Vector2 forward, Vector2 side,
        float length, float age, float opacity)
    {
        if (age >= .14f) return;
        float begin = Vector2.Dot(start - centre, forward);
        float end = begin + length;
        float limit = Abs(begin) > Abs(end) ? begin : end;
        int samples = CeilToInt(Abs(limit) * 7f);
        Vector2 open = centre;
        for (int step = 1; step <= samples; step++)
        {
            float along = limit * step / samples;
            Vector2 point = centre + forward * along;
            WorldTile tile = GroundCoverageV4.At(point);
            if (GroundCoverageV4.OpenGround(tile))
            {
                open = point;
                continue;
            }
            if (tile?.top_type?.wall != true || along < begin || along > end) return;
            float glow = opacity * (1f - age / .14f);
            Vector2 middle = open - forward * (Sign(limit) * .10f);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector2 bend = middle + side * (sign * .25f) - forward * (Sign(limit) * .13f);
                Line(middle, bend, .143f, "#ddf5ff", glow);
                Line(bend, bend + side * (sign * .32f) - forward * (Sign(limit) * .09f), .073f, "#78bdf6", glow);
            }
            return;
        }
    }

    /// <summary>作用点上的短反馈，区分扣血、格挡与减速。</summary>
    private void DrawImpact(Vector2 foot, Vector2 direction, float progress, bool blocked)
    {
        float fade = 1f - progress;
        float spread = PixelMotion.EaseOut(progress);
        if (style == GroundSurfaceStyle.Lightning)
        {
            DrawLightningImpact(foot, direction, progress, blocked);
            return;
        }
        if (blocked)
        {
            Vector2 width = Vector2.right * Lerp(.20f, .59f, spread);
            Line(foot - width, foot + width, .20f, "#4d526b", fade);
            Line(foot - width, foot + Vector2.up * (.29f + spread * .13f), .13f, "#f1e3ac", fade);
            Line(foot + width, foot + Vector2.up * (.29f + spread * .13f), .13f, "#f1e3ac", fade);
            return;
        }

        switch (style)
        {
            case GroundSurfaceStyle.Ember:
                GroundTriangle(foot + new Vector2(-.49f, -.08f), foot + new Vector2(.45f, -.10f),
                    foot + new Vector2(.10f, .77f * fade), "#b7472b", fade);
                GroundTriangle(foot + new Vector2(-.25f, -.10f), foot + new Vector2(.21f, -.04f),
                    foot + new Vector2(-.08f, .59f * fade), "#ffc45f", fade);
                Line(foot + new Vector2(.14f + spread * .25f, .18f),
                    foot + new Vector2(.25f + spread * .45f, .56f * fade), .11f, "#ffe3a0", fade);
                break;
            case GroundSurfaceStyle.Mud:
                canvas.Disc(Pixel(foot), Lerp(.33f, .67f, spread) * density, Lerp(.14f, .31f, spread) * density,
                    "#322122", fade);
                MudWing(-1f);
                MudWing(1f);
                break;
        }

        void MudWing(float sign)
        {
            Vector2 low = foot + new Vector2(sign * (.16f + .32f * spread), -.13f);
            Vector2 tip = foot + new Vector2(sign * (.46f + .35f * spread), .42f * fade);
            GroundTriangle(foot, low, tip, "#865538", fade);
            Line(Vector2.Lerp(low, tip, .37f), tip, .12f, "#d7a678", fade);
        }
    }

    /// <summary>真实扣血在脚下聚亮，护盾吸收则把光沿拦截线散开。</summary>
    private void DrawLightningImpact(Vector2 foot, Vector2 direction, float progress, bool blocked)
    {
        Vector2 side = new(-direction.y, direction.x);
        float fade = 1f - progress;
        float spread = PixelMotion.EaseOut(progress);
        string halo = blocked ? "#b6a377" : "#93b2ff";
        string core = blocked ? "#fff3c8" : "#ecffff";
        Vector2 root = blocked ? foot - direction * .16f : foot;
        Vector2 tip = root - direction * (.20f + .16f * spread) + Vector2.up * (blocked ? .36f : .56f);
        Line(root, tip, .19f, halo, fade);
        Line(root, Vector2.Lerp(tip, root, progress * .30f), .11f, core, fade);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector2 outward = side * sign;
            Vector2 bend = root + outward * (.21f + .20f * spread) - direction * (.10f * sign);
            Vector2 end = bend + (outward - direction * .52f) * (.16f + spread * .19f);
            Line(root, bend, .105f, halo, fade);
            Line(bend, end, .075f, core, fade * .82f);
            Vector2 spark = end + outward * (.09f + .14f * spread);
            Line(spark, spark - direction * .10f, .083f, halo, fade * .78f);
        }
    }

}
