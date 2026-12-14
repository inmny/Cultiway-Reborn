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
        if (canvas.IsPreview) return;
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

    /// <summary>同一份放电状态按实际落区选描线，并用覆盖留下的墙前挡点收势。</summary>
    private void DrawLightning(in MaterialArea area)
    {
        if (area.Volume.Round) DrawLightningBranches(area);
        else DrawLightningStrip(area);
        if (area.Preparing) return;
        foreach (var stop in area.Field.Stops)
        {
            int beat = RecentBeat(area.Beat, stop.Section);
            if (beat < 0) continue;
            float age = area.Age - GroundCadenceV4.Time(beat);
            if (age >= .14f) continue;
            Vector2 forward = area.Volume.Round
                ? (stop.Point - (Vector2)area.Volume.Centre).normalized : area.Volume.Forward;
            Vector2 side = Vector2.Perpendicular(forward);
            Vector2 middle = stop.Point - forward * .10f;
            float glow = area.Opacity * (1f - age / .14f);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector2 bend = middle + side * (sign * .25f) - forward * .13f;
                Line(middle, bend, .143f, "#ddf5ff", glow);
                Line(bend, bend + side * (sign * .32f) - forward * .09f, .073f, "#78bdf6", glow);
            }
        }
    }

    /// <summary>从每段已导通的地格取真实支路末端。放电向外跑，暗纹留在走过的地面上。</summary>
    private void DrawLightningBranches(in MaterialArea area)
    {
        Vector2 centre = area.Volume.Centre;
        foreach (GroundCoverageV4.Site site in area.Field.Active)
        {
            int speck = unchecked(site.Cell.x * 541 ^ site.Cell.y * 1933 ^ area.Seed);
            float grain = PixelMotion.Noise(speck, 3);
            if (grain < .38f) continue;
            Vector2 root = site.Point, away = (root - centre).normalized;
            Vector2 kink = root + away * .20f + Vector2.Perpendicular(away) * ((grain - .68f) * .41f);
            float alpha = area.Opacity * (area.Preparing ? .72f : .51f);
            Line(root - away * .13f, kink, .10f, "#374968", alpha);
            Line(kink, kink + away * .18f, .06f, "#9fc7df", alpha * .76f);
        }
        if (area.Preparing) return;
        for (int section = 0; section < GroundCadenceV4.BeatsPerSweep; section++)
        {
            int beat = RecentBeat(area.Beat, section);
            if (beat < 0) continue;
            float age = area.Age - GroundCadenceV4.Time(beat);
            if (age >= .25f) continue;
            for (int arm = 0; arm < GroundCadenceV4.Branches; arm++)
            {
                if (!area.Field.TryBranch(section, arm, out Vector2 tip)) continue;
                int seed = unchecked(area.Seed * 7919 + arm * 797);
                Vector2 offset = tip - centre;
                Vector2 direction = offset.normalized;
                float length = offset.magnitude;
                float front = section == 0 ? length : Min(length, Max(.61f, area.Volume.Half.y * .34f));
                DrawLightningArc(tip - direction * front, direction, Vector2.Perpendicular(direction), front,
                    Lerp(.38f, .92f, PixelMotion.Noise(seed, 19)), age,
                    area.Opacity * Lerp(.71f, 1f, PixelMotion.Noise(seed, 31)), unchecked(seed + beat * 1999));
            }
        }
    }

    private static int RecentBeat(int beat, int section) =>
        beat - (beat + GroundCadenceV4.BeatsPerSweep - section) % GroundCadenceV4.BeatsPerSweep;

    /// <summary>地表留细碎的冷色导线，每个实拍点亮一段并留下短余电。</summary>
    private void DrawLightningStrip(in MaterialArea area)
    {
        Vector2 forward = area.Volume.Forward;
        Vector2 side = new(-forward.y, forward.x);
        Vector2 origin = (Vector2)area.Volume.Centre - forward * area.Volume.Half.y;
        float length = 2f * area.Volume.Half.y / GroundCadenceV4.BeatsPerSweep;
        float width = area.Volume.Half.x;
        for (int index = 0; index < GroundCadenceV4.BeatsPerSweep; index++)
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
            int beat = RecentBeat(area.Beat, index);
            if (beat < 0) continue;
            float age = area.Age - GroundCadenceV4.Time(beat);
            if (age >= .36f) continue;
            DrawLightningArc(start, forward, side, length, width, age, opacity, unchecked(seed + beat * 1999));
        }
    }

    /// <summary>主弧迅速铺满本段，先露白芯，随后只余蓝紫轮廓和向外窜的火星。</summary>
    private void DrawLightningArc(Vector2 start, Vector2 forward, Vector2 side, float length, float width,
        float age, float opacity, int seed)
    {
        const int segments = 7;
        float front = Lerp(.46f, 1f, PixelMotion.EaseOut(Clamp01(age / .044f)));
        float blue = opacity * (1f - SmoothStep(0f, 1f, InverseLerp(.11f, .36f, age)));
        float white = opacity * (1f - SmoothStep(0f, 1f, InverseLerp(.07f, .185f, age)));
        Vector2 previous = start;
        for (int link = 1; link <= segments; link++)
        {
            float from = (link - 1f) / segments, to = link / (float)segments;
            float offset = link == segments ? 0f : (PixelMotion.Noise(seed, link) - .5f) * (link % 2 == 0 ? .86f : 1.18f);
            Vector2 point = start + forward * (length * to) + side * (width * offset);
            Vector2 tip = Vector2.Lerp(previous, point, InverseLerp(from, to, front));
            Line(previous, tip, .60f, "#536eee", blue * .31f);
            Line(previous, tip, .34f, "#263d72", blue * .87f);
            Line(previous, tip, .216f, "#729cf4", blue);
            Line(previous, tip, .13f, "#edffff", white * Lerp(.69f, 1f, PixelMotion.Noise(seed, link + 21)));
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
