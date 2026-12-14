using System.Collections.Generic;
using Cultiway.Core.Skills.Spells;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class GroundSurfaceV4
{
    /// <summary>每份区域保留自己的生长、出手和边缘，底层格子仍按同种材质合并。</summary>
    private readonly struct MaterialArea(GroundCoverageV4.Field field, float opacity, float age, float power,
        int seed, bool preparing, int beat)
    {
        internal readonly GroundCoverageV4.Field Field = field;
        internal SpellVolume Volume => Field.Volume;
        internal float Inner => Field.Inner;
        internal readonly float Opacity = opacity, Age = age, Power = power;
        internal readonly int Seed = seed, Beat = beat;
        internal readonly bool Preparing = preparing;
    }

    /// <summary>真实结算的位置、时点和结果。</summary>
    private readonly struct GroundHit(Vector2 point, Vector2 direction, float at, SpellEventKind kind)
    {
        internal readonly Vector2 Point = point;
        internal readonly Vector2 Direction = direction;
        internal readonly float At = at;
        internal readonly SpellEventKind Kind = kind;
    }

    /// <summary>本帧各区域、已生效地格和可暂存的短反馈。</summary>
    private readonly List<MaterialArea> materialAreas = new();
    private readonly HashSet<Vector2Int> activeMaterialCells = new();
    private readonly Dictionary<long, GroundHit> groundHits = new();
    private readonly List<long> finishedHits = new();
    private readonly Vector2[] triangle = new Vector2[3];

    /// <summary>同一次施放中同一人物的实际反馈共用一个位置和起始时点。</summary>
    /// <param name="result">已经确认的结算和脚点。</param>
    /// <param name="clock">当前施放用的世界时钟。</param>
    internal void NoteHit(in SpellEvent result, float clock) =>
        groundHits[result.Target] = new(result.Point, result.Direction, clock, result.Kind);

    /// <summary>先绘制裁剪过的底，再补材质、各阵位动势和实际人物反馈。</summary>
    /// <param name="clock">当前施放的世界时钟。</param>
    /// <param name="edge">轮廓的本色。</param>
    private void DrawMaterial(float clock, string edge)
    {
        switch (style)
        {
            case GroundSurfaceStyle.Lightning: DrawLightningWetTiles(); break;
            case GroundSurfaceStyle.Frost: DrawFrostTiles(); break;
            case GroundSurfaceStyle.Spring: DrawSpringLeaves(); break;
            case GroundSurfaceStyle.Ember: DrawEmberTiles(clock); break;
            case GroundSurfaceStyle.Mud: DrawMudTiles(clock); break;
        }
        foreach (MaterialArea area in materialAreas)
        {
            if (style == GroundSurfaceStyle.Lightning)
                DrawLightning(area);
            else if (area.Preparing)
                Rim(area.Volume, 1f, .15f, .085f, edge, area.Opacity * 2.1f, dashed: true);
            else
            {
                switch (style)
                {
                    case GroundSurfaceStyle.Frost: DrawFrostEdge(area); break;
                    case GroundSurfaceStyle.Spring: DrawSpringWater(area); break;
                    case GroundSurfaceStyle.Ember:
                        Rim(area.Volume, .87f, .19f, .16f, "#713426", area.Opacity, dashed: true);
                        break;
                    case GroundSurfaceStyle.Mud:
                        Rim(area.Volume, .94f, .262f, .28f, "#493126", area.Opacity * .92f);
                        Rim(area.Volume, .91f, .16f, .12f, "#b38a5c", area.Opacity * .78f, dashed: true);
                        break;
                }
            }
        }
        DrawMaterialHits(clock);
    }

    /// <summary>霜片和细裂固定在世界格子上，随扩张自然露出。</summary>
    private void DrawFrostTiles()
    {
        foreach (Vector2Int cell in activeMaterialCells)
        {
            int seed = unchecked(cell.x * 17389 ^ cell.y * 374761);
            float pattern = PixelMotion.Noise(seed, 1);
            Vector2 middle = (Vector2)cell + Vector2.one * .5f;
            float strength = MaterialOpacity(cell, middle);
            Vector2 split = middle + new Vector2(.11f, .19f) * (pattern - .5f);
            Vector2 corner = middle - Vector2.one * .5f;
            GroundTriangle(corner, split, corner + Vector2.right, "#5daace", strength * .64f);
            GroundTriangle(corner + Vector2.up, split, corner + Vector2.one, "#97ccdb", strength * .36f);
            if (pattern < .20f) continue;
            Vector2 root = (Vector2)cell + new Vector2(.37f + PixelMotion.Noise(seed, 2) * .25f, .29f + pattern * .20f);
            float opacity = MaterialOpacity(cell, root);
            float side = PixelMotion.Noise(seed, 3) < .5f ? -1f : 1f;
            Vector2 left = root + new Vector2(-.35f, -.10f);
            Vector2 right = root + new Vector2(.34f, .02f);
            Vector2 tip = root + new Vector2(.16f * side, .18f + .17f * pattern);
            GroundTriangle(left, right, tip, "#395975", opacity * .93f);
            GroundTriangle(left + new Vector2(.045f, .03f), tip, root + new Vector2(.05f, -.032f), "#8fcfe6", opacity);
            Line(root, tip, .077f, "#d6f0f8", opacity * .91f);
            if (pattern < .58f) continue;
            Vector2 crack = left + new Vector2(-.16f, -.12f);
            Line(left + Vector2.up * .038f, crack, .074f, "#28485c", opacity * .84f);
            Line(crack, crack + new Vector2(-.13f, .026f), .063f, "#6dacc5", opacity);
        }
    }

    /// <summary>新结霜的外沿由深壳和几段白晶组成，随后转成冷蓝。</summary>
    /// <param name="area">当前这份霜滩的真实边界。</param>
    private void DrawFrostEdge(in MaterialArea area)
    {
        float fresh = 1f - Mathf.InverseLerp(.68f, 1.21f, area.Age);
        Vector2 centre = area.Volume.Centre;
        // 从同一结晶中心生出分叉，整条裂缝的方向由阵位固定，生长与退场只改变长度和亮度。
        for (int i = 0; i < 9; i++)
        {
            float angle = i * 2.4f + area.Seed;
            Vector2 end = area.Volume.Rim(angle, 0f, .92f);
            Vector2 span = end - centre;
            Vector2 side = Vector2.Perpendicular(span);
            Vector2 joint = centre + span * (.31f + .19f * PixelMotion.Noise(area.Seed, i)) + side * .08f;
            Vector2 fork = joint + span * .19f - side * .17f;
            float a = area.Opacity * (.56f + .39f * fresh);
            Line(centre, joint, .17f, "#264e77", a);
            Line(joint, end, .16f, "#284a77", a);
            Line(joint, fork, .09f, "#d2f5ff", a);
            Line(joint + Vector2.up * .07f, end, .102f, "#c6faff", a);
            Line(fork, fork + span * .12f, .075f, "#8cdafc", a);
        }
        Rim(area.Volume, .95f, .264f, .215f, "#304969", area.Opacity * .88f);
        Rim(area.Volume, .96f, .161f, .113f, "#a7d9eb", area.Opacity * (.52f + .38f * fresh),
            turn: (area.Seed & 7) * .17f, dashed: true);
    }

    /// <summary>布置稀疏的深绿叶根和暖绿叶面，保留能透出原地图的空隙。</summary>
    private void DrawSpringLeaves()
    {
        foreach (Vector2Int cell in activeMaterialCells)
        {
            int seed = unchecked(cell.x * 3943 ^ cell.y * 52183);
            float pattern = PixelMotion.Noise(seed, 5);
            if (pattern < .71f) continue;
            Vector2 root = (Vector2)cell + new Vector2(.31f + .39f * PixelMotion.Noise(seed, 6), .31f + .24f * pattern);
            float opacity = MaterialOpacity(cell, root);
            Vector2 left = root + new Vector2(-.27f, .21f);
            Vector2 right = root + new Vector2(.25f, .29f);
            Line(root, left, .15f, "#305d3b", opacity);
            Line(root, right, .20f, "#305d3b", opacity);
            Line(Vector2.Lerp(root, left, .42f), left, .097f, "#b5cd71", opacity);
            Line(Vector2.Lerp(root, right, .38f), right, .124f, "#72af69", opacity);
        }
    }

    /// <summary>靠近圆泉或霜滩边缘的纹理变淡，使地表不会生出独立的格角。</summary>
    private float MaterialOpacity(Vector2Int cell, Vector2 point)
    {
        float opacity = cells[cell] / 12f;
        if (!IsRound) return opacity;
        Vector2 delta = point - (Vector2)roundArea.Centre;
        Vector2 axis = roundArea.Forward;
        Vector2 radii = OuterRadii;
        Vector2 local = new(Vector2.Dot(delta, new Vector2(-axis.y, axis.x)) / radii.x,
            Vector2.Dot(delta, axis) / radii.y);
        float edge = 1f - Mathf.InverseLerp(.79f, 1.02f, local.magnitude);
        if (roundInner > 0f) edge *= Mathf.InverseLerp(roundInner - .05f, roundInner + .33f, delta.magnitude);
        return opacity * edge;
    }

    /// <summary>泉眼冒出短水柱，水波按各自施放的节拍向外走。</summary>
    /// <param name="area">圆泉或环泉的实际范围及当前时点。</param>
    private void DrawSpringWater(in MaterialArea area)
    {
        float opacity = area.Opacity;
        float pulse = Mathf.InverseLerp(.36f, 1f, area.Power);
        float phase = 1f - pulse;
        Rim(area.Volume, .95f, .264f, .18f, "#235751", opacity * .79f);
        Rim(area.Volume, .94f, .165f, .105f, "#a0cd83", opacity * .61f, dashed: true);
        float inner = area.Inner / Mathf.Max(.01f, Mathf.Min(area.Volume.Half.x, area.Volume.Half.y));
        float wave = Mathf.Lerp(Mathf.Max(inner + .065f, .22f), .89f, phase);
        Rim(area.Volume, wave, .19f, .158f, "#a1edcf", opacity * (.48f + .43f * pulse), dashed: true);
        if (area.Inner > 0f)
        {
            Rim(area.Volume, inner + .045f, .264f, .13f, "#4e9e7e", opacity);
            return;
        }

        Vector2 centre = area.Volume.Centre;
        var pool = new Vector2(.55f, .34f) * Mathf.Clamp(area.Volume.Half.x / 3.1f, .5f, 1.7f);
        canvas.Disc(Pixel(centre), pool.x * density, pool.y * density, "#204d51", opacity);
        canvas.Disc(Pixel(centre + Vector2.up * .019f), pool.x * density * .78f, pool.y * density * .62f, "#71cbb1", opacity);
        Vector2 water = centre + Vector2.up * (.20f + .37f * pulse);
        Line(centre - Vector2.right * .26f, water, .16f, "#4e9d90", opacity);
        Line(centre + Vector2.right * .25f, water, .16f, "#7fceb1", opacity);
        Line(centre, water, .175f, "#e5f7bc", opacity * (.70f + .30f * pulse));
        canvas.Disc(Pixel(water + new Vector2(.1f, .05f)), .063f * density, .081f * density,
            "#e2f5d2", opacity * (.42f + .58f * pulse));
    }

    /// <summary>在共同裁边内画出一圈，可留开缝让地面纹理透出。</summary>
    private void Rim(in SpellVolume volume, float scale, float step, float width, string color, float opacity,
        float turn = 0f, bool dashed = false)
    {
        const int sectors = 24;
        for (int index = 0; index < sectors; index++)
        {
            if (dashed && index % 3 == 2) continue;
            float angle = turn + index * (2f * Mathf.PI / sectors);
            Line(volume.Rim(angle, 0f, scale), volume.Rim(angle + step, 0f, scale), width, color, opacity);
        }
    }

    /// <summary>把真实脚点的短反馈画进该材质的地面画层，到期后归还。</summary>
    /// <param name="clock">当前施放用的世界时钟。</param>
    private void DrawMaterialHits(float clock)
    {
        foreach (var entry in groundHits)
        {
            float progress = (clock - entry.Value.At) / (style == GroundSurfaceStyle.Lightning ? .21f : .34f);
            if (progress >= 1f)
            {
                finishedHits.Add(entry.Key);
                continue;
            }
            Vector2 foot = entry.Value.Point;
            if (style is GroundSurfaceStyle.Ember or GroundSurfaceStyle.Mud or GroundSurfaceStyle.Lightning)
            {
                DrawImpact(foot, entry.Value.Direction, progress, entry.Value.Kind == SpellEventKind.Blocked);
                continue;
            }
            float fade = 1f - progress;
            Vector2 span = new(.29f + .34f * progress, .09f + .19f * progress);
            if (style == GroundSurfaceStyle.Frost)
            {
                GroundTriangle(foot - span, foot - new Vector2(.14f, .14f), foot + new Vector2(-.45f, .26f * fade),
                    "#a2e0f6", fade);
                GroundTriangle(foot + new Vector2(.11f, -.18f), foot + new Vector2(span.x, -span.y),
                    foot + new Vector2(.43f, .35f * fade), "#e1f7ff", fade);
                continue;
            }
            var splash = new SpellVolume(foot, new Vector3(span.x, span.y, 0f), Vector2.right, true);
            Rim(splash, 1f, .188f, .135f, "#d1ca72", fade, dashed: true);
            Line(foot + new Vector2(-span.x, .02f), foot + new Vector2(-.29f, .42f * fade), .12f, "#f8f0ae", fade);
            Line(foot + new Vector2(span.x, .02f), foot + new Vector2(.25f, .52f * fade), .14f, "#e5f7be", fade);
        }
        foreach (long id in finishedHits) groundHits.Remove(id);
        finishedHits.Clear();
    }

    /// <summary>将一片会受地格遮挡的实色三角提交到共用画布。</summary>
    private void GroundTriangle(Vector2 a, Vector2 b, Vector2 c, string color, float opacity)
    {
        triangle[0] = Pixel(a);
        triangle[1] = Pixel(b);
        triangle[2] = Pixel(c);
        canvas.Poly(color, opacity, triangle);
    }
}
