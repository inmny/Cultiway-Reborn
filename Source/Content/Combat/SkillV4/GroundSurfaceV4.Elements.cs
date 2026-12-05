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

    /// <summary>细暗槽贯穿有效雷路，亮雷只在实际通电的那一段沿槽分叉。</summary>
    private void DrawLightningStrip(in MaterialArea area)
    {
        Vector2 forward = area.Volume.Forward;
        Vector2 side = new(-forward.y, forward.x);
        Vector2 origin = (Vector2)area.Volume.Centre - forward * area.Volume.Half.y;
        float sectionLength = 2f * area.Volume.Half.y / area.Sections;
        float width = area.Volume.Half.x;
        for (int index = 0; index < area.Sections; index++)
        {
            Vector2 start = origin + forward * (sectionLength * index);
            Vector2 end = start + forward * sectionLength;
            Vector2 outward = side * (index % 2 == 0 ? 1f : -1f);
            Vector2 elbow = Vector2.Lerp(start, end, .37f) + outward * (width * .32f);
            Vector2 bend = Vector2.Lerp(start, end, .63f) - outward * (width * .27f);
            float opacity = area.Opacity;
            for (int sign = -1; sign <= 1; sign += 2)
            {
                float edge = sign * .83f;
                Vector2 rail = side * (width * edge);
                Vector2 railEnd = Vector2.Lerp(start, end, .94f) + rail;
                Line(Vector2.Lerp(start, end, .06f) + rail, railEnd, .18f, "#2c3549", opacity);
                Line(railEnd, railEnd - side * (width * edge * .25f), .095f, "#92a9c4", opacity);
            }
            Line(start, elbow, .28f, "#242f47", opacity);
            Line(elbow, bend, .28f, "#242f47", opacity);
            Line(bend, end, .28f, "#242f47", opacity);
            if (area.Preparing || index != area.Section) continue;

            float beat = opacity * (.24f + .76f * area.Power);
            Trace(start, elbow);
            Trace(elbow, bend);
            Trace(bend, end);
            Vector2 fork = elbow + forward * (sectionLength * .15f) + outward * (width * .37f);
            Line(elbow, fork, .19f, "#74aaff", beat);
            Line(fork, fork + forward * (sectionLength * .19f), .115f, "#b9e6ff", beat);
            Line(bend, bend - outward * (width * .44f), .13f, "#bdeaff", beat * .84f);

            void Trace(Vector2 from, Vector2 to)
            {
                Line(from, to, .48f, "#343f81", beat);
                Line(from, to, .30f, "#7195eb", beat);
                Line(from, to, .135f, "#e4fcff", beat);
            }
        }
    }

    /// <summary>作用点上的短反馈，区分扣血、格挡与减速。</summary>
    private void DrawImpact(Vector2 foot, float progress, bool blocked)
    {
        float fade = 1f - progress;
        float spread = PixelMotion.EaseOut(progress);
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
            case GroundSurfaceStyle.Lightning:
                Line(foot + new Vector2(-.64f * spread, -.09f), foot + new Vector2(.69f * spread, .12f), .28f,
                    "#727cda", fade);
                Vector2 kink = foot + new Vector2(.14f, .36f + .20f * spread);
                Line(foot, kink, .21f, "#a7d3ff", fade);
                Line(kink, foot + new Vector2(-.17f, .73f * fade), .15f, "#edfdff", fade);
                Line(kink, foot + new Vector2(.53f * spread, .27f), .10f, "#b9eaff", fade);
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

}
