using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core.PixelFx;
using Cultiway.Core.Skills.Spells;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>招式按接触方式选择的地面表现。实际地表还可以筛掉不适用的效果。</summary>
[Flags]
internal enum GroundImpactMarks
{
    Wave = 1,
    Fractures = 2,
    Dust = 4,
    Debris = 8,
    Sparks = 16,
    BladeCut = 32,
}

/// <summary>一次真实触地后的共用画法。地面留痕、离地碎屑与主体各自收尾。</summary>
internal sealed class GroundImpactDrawing : EffectInstance
{
    private const int Density = 16, Spokes = 28;
    private const float Duration = 1.12f;
    private static readonly Surface Soil = new("#392c20", "#845d3f", "#c4a172", "#d7bb8f");
    private static readonly Surface Paving = new("#393738", "#7e6e61", "#c5b4a0", "#c6ae95");
    private static readonly Surface Sand = new("#866340", "#ad8857", "#d3ad73", "#e6c793");
    private static readonly Surface Water = new("#26476a", "#418dc4", "#a4d8ea", "#a4d8ea");

    /// <summary>当地的深色、断面、亮棱和扩散尘色。</summary>
    private readonly struct Surface(string dark, string face, string rim, string dust)
    {
        internal readonly string Dark = dark, Face = face, Rim = rim, Dust = dust;
    }

    /// <summary>每个方向实际可铺到哪里，以及末端格子露出的材料。</summary>
    private readonly struct Ray(Vector2 edge, float limit, Surface material)
    {
        internal readonly Vector2 Edge = edge;
        internal readonly float Limit = limit;
        internal readonly Surface Material = material;
    }

    /// <summary>事先固定的一段裂口，按离落点的时间次序露出来。</summary>
    private readonly struct Fissure(Vector2 start, Vector2 end, float at, float until, float width, float rim,
        Surface material)
    {
        /// <summary>画布上的两个固定折点。</summary>
        internal readonly Vector2 Start = start, End = end;
        /// <summary>开始与结束显露的时间、宽度及断面朝向。</summary>
        internal readonly float At = at, Until = until, Width = width, Rim = rim;
        /// <summary>这段裂口的地表配色。</summary>
        internal readonly Surface Material = material;
    }

    private readonly PixelWorldCanvas ground, air;
    private readonly Vector2 groundOrigin, airOrigin;
    private readonly GroundImpactMarks marks;
    private readonly int seed;
    private readonly double began;
    private readonly Ray[] rays = new Ray[Spokes];
    /// <summary>按足下方向从远画到近，让近处土尘覆盖远处余势。</summary>
    private readonly int[] airOrder = new int[Spokes];
    /// <summary>裂口先确定走向，播放时只把画到的位置向外推。</summary>
    private readonly List<Fissure> fissures;
    private readonly float span;
    private float age;

    /// <summary>从已确认的触地开始。范围沿来向和横向取游戏实际使用的半径。</summary>
    /// <param name="contact">已确定的触地点与朝向。</param>
    /// <param name="half">沿来向的半径与横向半径。</param>
    /// <param name="marks">招式选择的地表效果。</param>
    /// <param name="seed">使同一次冲击的细节保持连贯。</param>
    /// <param name="allows">此次施放的任务范围检查。</param>
    internal static void Play(in SpellEvent contact, Vector2 half, GroundImpactMarks marks, int seed,
        Func<Vector2, bool> allows = null)
    {
        if (contact.Kind != SpellEventKind.Ground || half.x <= 0f || half.y <= 0f) return;
        Vector2 point = contact.Point;
        WorldTile tile = GroundCoverageV4.At(point);
        bool water = tile?.Type is { liquid: true, lava: false };
        if ((!water && !GroundCoverageV4.OpenGround(tile)) || allows?.Invoke(point) == false) return;
        if (water) marks &= GroundImpactMarks.Wave;
        else if (tile.Type == TileLibrary.sand) marks &= ~(GroundImpactMarks.Fractures | GroundImpactMarks.Debris);
        if (marks == 0) return;
        PixelFxPresentation.Play(new GroundImpactDrawing(contact, half, marks, seed, water, allows));
    }

    /// <summary>触地时只采一次可达地面。后续每帧用同一批边界与材料推进余势。</summary>
    private GroundImpactDrawing(in SpellEvent contact, Vector2 half, GroundImpactMarks marks, int seed,
        bool water, Func<Vector2, bool> allows)
    {
        this.marks = marks;
        this.seed = seed;
        Vector2 centre = contact.Point;
        Vector2 forward = contact.DirectionOr(Vector2.right).normalized;
        began = World.world.getCurWorldTime();
        span = Max(half.x, half.y);
        Vector2 across = Vector2.Perpendicular(forward);
        Surface first = Material(GroundCoverageV4.At(centre));
        for (int index = 0; index < Spokes; index++)
        {
            float angle = index * (2f * PI / Spokes);
            Vector2 edge = forward * (Cos(angle) * half.x) + across * (Sin(angle) * half.y);
            float last = 0f;
            Surface color = first;
            int steps = Max(1, CeilToInt(edge.magnitude / .21f));
            for (int step = 1; step <= steps; step++)
            {
                float at = (float)step / steps;
                Vector2 point = centre + edge * at;
                WorldTile tile = GroundCoverageV4.At(point);
                bool open = water ? tile?.Type is { liquid: true, lava: false } : GroundCoverageV4.OpenGround(tile);
                if (!open || allows?.Invoke(point) == false) break;
                last = at;
                color = Material(tile);
            }
            rays[index] = new Ray(edge, last, color);
            airOrder[index] = index;
        }

        Transform root = PixelWorldCast.WorldEffectRoot(World.world);
        int side = CeilToInt((2f * span + .7f) * Density);
        int airSide = CeilToInt((2f * span + 3.2f) * Density);
        groundOrigin = Vector2.one * (side * .5f);
        airOrigin = Vector2.one * (airSide * .5f);
        ground = new PixelWorldCanvas(root, "触地 · 冲击波与裂痕", RenderSortingLayerNames.Objects_4, -101,
            side, side, Density);
        air = new PixelWorldCanvas(root, "触地 · 尘土与碎屑", RenderSortingLayerNames.EffectsTop_5, 2,
            airSide, airSide, Density);
        Array.Sort(airOrder, (firstIndex, secondIndex) =>
            (rays[secondIndex].Edge.y * rays[secondIndex].Limit).CompareTo(rays[firstIndex].Edge.y * rays[firstIndex].Limit));
        if (Has(GroundImpactMarks.Fractures)) fissures = BuildFissures();
        ground.Place(centre, false);
        air.Place(centre + Vector2.up * contact.Point.z, false);
    }

    public override void Update(double time) => age = Max(0f, (float)(time - began));

    public override bool Completed => age >= Duration;

    /// <summary>先画只扩开一次的浅冲击沿，再画原位裂纹与抛离地面的材料。</summary>
    public override void Draw(List<PixelDraw> output)
    {
        ground.Clear();
        air.Clear();
        if (Has(GroundImpactMarks.Wave) && age < .42f) DrawWave();
        if (Has(GroundImpactMarks.BladeCut)) DrawCut();
        if (fissures != null) DrawFissures();
        DrawAirDetails();
        ground.Publish();
        air.Publish();
    }

    /// <summary>沿不同来向分配扬尘、抛起的土片和接触火星。</summary>
    private void DrawAirDetails()
    {
        foreach (int index in airOrder)
        {
            Ray ray = rays[index];
            if (ray.Limit < .08f) continue;
            if (Has(GroundImpactMarks.Dust) && (((index + seed) & 1) == 0 || Grain(60 + index) > .76f))
                DrawDust(ray, index);
            if (Has(GroundImpactMarks.Debris)) DrawChip(ray, index);
            if (Has(GroundImpactMarks.Sparks) && index % 3 != 1) DrawSpark(ray, index);
        }
    }

    /// <summary>一道向外退光的窄边。遇到不通的方向就断开。</summary>
    private void DrawWave()
    {
        float front = Lerp(.22f, 1f, PixelMotion.EaseOut(age / .39f));
        float fade = 1f - InverseLerp(.07f, .42f, age);
        for (int index = 0; index < Spokes; index++)
        {
            Ray ray = rays[index], next = rays[(index + 1) % Spokes];
            if (front > Min(ray.Limit, next.Limit) || (index + seed) % 8 == 0) continue;
            Vector2 a = Bed(ray.Edge * front), b = Bed(next.Edge * front);
            ground.Bar(a, b, Lerp(1.15f, 2.2f, fade), ray.Material.Dark, fade * .59f);
            ground.Bar(a, Vector2.Lerp(a, b, .81f), .67f, ray.Material.Rim, fade * .74f);
        }
    }

    /// <summary>铺出长短错开的几条裂口。每条有自己的折点和断面，外侧留出未破开的地面。</summary>
    private List<Fissure> BuildFissures()
    {
        List<Fissure> pieces = new(60);
        for (int order = 0; order < 8; order++)
        {
            int index = ((seed & 15) + order * Spokes / 8 + (int)(Grain(23 + order) * 3f)) % Spokes;
            Ray ray = rays[index], left = rays[(index + Spokes - 1) % Spokes], right = rays[(index + 1) % Spokes];
            float room = Min(ray.Limit, Min(left.Limit, right.Limit));
            if (room < .16f) continue;
            int noise = 200 + order * 17;
            float length = room * Lerp(.39f, .91f, Grain(noise));
            float start = length * Lerp(.08f, .28f, Grain(noise + 1));
            float delay = Lerp(0f, .064f, Grain(noise + 2));
            float width = Lerp(1.04f, 2.23f, InverseLerp(.5f, 5.5f, span)) * Lerp(.74f, 1.36f, Grain(noise + 3));
            Vector2 across = (right.Edge - left.Edge) * room * .43f;
            Vector2 from = Bed(ray.Edge * start);
            float at = delay;
            for (int step = 1; step <= 7; step++)
            {
                float portion = (step - .78f + Grain(noise + 3 + step) * .58f) / 7f;
                float distance = Lerp(start, length, portion);
                float turn = Lerp(-.68f, .68f, Grain(noise + 10 + step)) * portion;
                Vector2 to = Bed(ray.Edge * distance + across * turn);
                float until = delay + portion * Lerp(.15f, .27f, length);
                float shoulder = step is 2 or 4 ? (Grain(noise + step) > .48f ? 1f : -1f) : 0f;
                pieces.Add(new Fissure(from, to, at, until, width * Lerp(1f, .29f, portion), shoulder, ray.Material));
                if (step == 3 && length > .43f)
                {
                    float side = turn > 0f ? 1f : -1f;
                    Vector2 fork = Bed(ray.Edge * (distance + length * .16f) + across * side * .55f);
                    Vector2 tip = Bed(ray.Edge * (distance + length * .29f) + across * side * .91f);
                    pieces.Add(new Fissure(to, fork, until, until + .054f, width * .38f, 0f, ray.Material));
                    pieces.Add(new Fissure(fork, tip, until + .054f, until + .091f, width * .23f, 0f, ray.Material));
                }
                from = to;
                at = until;
            }
        }
        return pieces;
    }

    /// <summary>裂口从内向外揭开，较宽的几处露出一小段被顶起的断面。</summary>
    private void DrawFissures()
    {
        float remain = 1f - InverseLerp(.52f, Duration, age);
        foreach (Fissure piece in fissures)
        {
            if (age <= piece.At) continue;
            float reveal = InverseLerp(piece.At, piece.Until, age);
            Vector2 end = Vector2.Lerp(piece.Start, piece.End, reveal);
            float width = piece.Width * Lerp(1f, .84f, InverseLerp(.38f, .86f, age));
            Vector2 tangent = (piece.End - piece.Start).normalized;
            Vector2 side = Vector2.Perpendicular(tangent);
            Vector2 root = piece.Start - tangent * width * .52f;
            ground.Poly(piece.Material.Dark, remain * .88f, root - side * width * .59f,
                root + side * width * .79f, end + side * width * .57f, end - side * width * .40f);
            if (piece.Rim == 0f || reveal < .25f) continue;
            side *= piece.Rim * width;
            Vector2 heel = Vector2.Lerp(piece.Start, end, .24f), lip = Vector2.Lerp(piece.Start, end, .68f);
            ground.Poly(piece.Material.Face, remain * .89f, piece.Start + side * .40f,
                heel + side * 1.51f, lip + side * 2.10f, end, lip + side * .39f);
            ground.Bar(heel + side * 1.52f, lip + side * 1.94f, .43f, piece.Material.Rim, remain * .63f);
        }
    }

    /// <summary>窄落刃沿真实刃口留下切线，冷钢与火星共用这条轴。</summary>
    private void DrawCut()
    {
        Ray left = rays[Spokes / 2], right = rays[0];
        Vector2 a = Bed(left.Edge * left.Limit), b = Bed(right.Edge * right.Limit);
        float linger = 1f - InverseLerp(.24f, .65f, age);
        float flash = 1f - InverseLerp(.023f, .15f, age);
        if (linger > 0f) ground.Bar(a, b, 2f, left.Material.Dark, linger);
        if (flash > 0f) ground.Bar(a, b, .86f, "#ffeac3", flash);
    }

    /// <summary>先由贴地的尘筋传力，再把深浅几片尘皮朝外翻散。</summary>
    private void DrawDust(in Ray ray, int index)
    {
        int grain = 400 + index * 9;
        float noise = Grain(grain);
        float delay = Lerp(.012f, .118f, noise);
        float phase = (age - delay) / Lerp(.36f, .72f, Grain(grain + 1));
        if (phase is < 0f or >= 1f) return;
        float drift = PixelMotion.EaseOut(phase);
        float fade = InverseLerp(0f, .13f, phase) * (1f - InverseLerp(.24f, 1f, phase));
        float spread = Lerp(.61f, 1f, InverseLerp(.75f, 3.5f, span));
        float travel = Lerp(.32f, .70f, Grain(grain + 2));
        Vector2 foot = ray.Edge * (ray.Limit * Lerp(travel * .33f, travel, drift));
        Vector2 outward = Plane(ray.Edge).normalized;
        float width = Lerp(4.7f, 12.4f, InverseLerp(.62f, 5.5f, span)) * Lerp(.57f, 1.17f, noise);
        float height = spread * Lerp(.22f, .66f, Grain(grain + 3)) * Sin(phase * PI * .75f);
        Vector2 root = Bed(foot), basePoint = Lift(foot, height);
        float thickness = width * Lerp(.54f, 1.03f, drift);
        float skirt = width * Lerp(.61f, 1.42f, drift);
        float weight = Lerp(.63f, 1f, Grain(grain + 4));

        // 地表暗根压着走向，边上一小片浅尘盖住纹理后先退下去。
        Vector2 trail = outward * skirt * .86f, flank = Vector2.Perpendicular(outward) * thickness * .23f;
        ground.Poly(ray.Material.Face, fade * .32f * weight, root - trail * 1.42f - flank * .61f,
            root - trail * .56f - flank, root + trail, root + trail * .47f + flank, root - trail * .22f + flank * .80f);
        ground.Bar(root - trail * .68f, root + trail * .52f, .57f, ray.Material.Rim, fade * .27f * weight);

        // 主尘边向外卷起，脱离的薄片晚一点才掠过前缘。
        Vector2 curl = basePoint + outward * (skirt * .45f);
        DrawDustFold(ray.Material, curl, outward, skirt, thickness, fade * weight, Grain(grain + 5));
        float after = InverseLerp(.19f, .40f, phase) * (1f - InverseLerp(.56f, 1f, phase));
        if (after <= 0f) return;
        Vector2 side = Vector2.Perpendicular(outward) * Lerp(-.53f, .53f, Grain(grain + 6));
        Vector2 wisp = curl + (outward * .87f + side) * skirt + Vector2.down * thickness * .49f;
        DrawDustFold(ray.Material, wisp, outward, skirt * .53f, thickness * .49f, after * weight * .48f,
            Grain(grain + 7));
    }

    /// <summary>一片卷开的尘皮，厚根在下，轻薄边朝外，内部留出缺口。</summary>
    private void DrawDustFold(in Surface material, Vector2 point, Vector2 outward, float width, float height,
        float opacity, float grain)
    {
        float facing = outward.x < 0f ? -1f : 1f;
        Vector2 x = new(width * facing, 0f), y = Vector2.up * height;
        Vector2 push = outward * width * .43f;
        Vector2 tail = point - x * 1.13f + y * .20f;
        Vector2 rear = point - x * .89f - y * .17f;
        Vector2 shoulder = point - x * .62f - y * Lerp(.40f, .66f, grain);
        Vector2 notch = point - x * .36f - y * .32f;
        Vector2 neck = point - x * .18f - y * .75f + push * .38f;
        Vector2 crown = point + x * .14f - y * Lerp(.79f, 1.11f, grain) + push * .55f;
        Vector2 brow = crown + x * Lerp(.22f, .43f, 1f - grain) + y * .12f;
        Vector2 curl = point + x * .65f - y * .47f + push * .73f;
        Vector2 lead = point + x * .96f - y * .23f + push;
        Vector2 root = point + x * .35f + y * .31f;
        air.Poly(material.Dust, opacity * .60f, tail, rear, shoulder, notch, neck, crown, brow, curl,
            lead, root + x * .47f, root, point - x * .46f + y * .29f);
        air.Poly(material.Face, opacity * .54f, tail, rear + y * .18f, notch + y * .20f,
            neck + y * .57f, curl + y * .24f, lead, root + x * .40f, root, point - x * .44f + y * .33f);
        air.Poly(material.Rim, opacity * .43f, neck + y * .18f, crown, brow, curl,
            brow + y * .29f, crown + y * .33f, point - x * .13f);
        air.Disc(lead + push * .40f - y * .24f, width * .12f, height * .10f, material.Dust, opacity * .39f);
        air.Disc(brow - y * .25f + x * .19f, width * .13f, height * .08f, material.Rim, opacity * .27f);
    }

    /// <summary>小屑先飞开。较大的土片翻出断面，有的触地弹一下再停住。</summary>
    private void DrawChip(in Ray ray, int index)
    {
        int grain = 680 + index * 11;
        float noise = Grain(grain);
        bool clod = ((index + seed) & 3) == 1;
        float flight = Lerp(.23f, clod ? .58f : .43f, Grain(grain + 1));
        float phase = (age - Lerp(0f, .095f, Grain(grain + 2))) / flight;
        if (phase < 0f || phase > 1.7f) return;
        float jump = Clamp01(phase);
        float bounce = InverseLerp(1f, 1.30f, phase);
        float fade = 1f - InverseLerp(1.15f, 1.70f, phase);
        float distance = Lerp(.37f, .91f, Grain(grain + 3));
        Vector2 foot = ray.Edge * (ray.Limit * distance * Lerp(.22f, .94f, jump * (2f - jump)));
        if (clod) foot += ray.Edge * (ray.Limit * distance * .06f * bounce);
        float size = (clod ? Lerp(2.2f, 4.8f, noise) : Lerp(.72f, 1.90f, noise)) *
                     Lerp(.68f, 1.22f, InverseLerp(.8f, 5f, span));
        float peak = (clod ? Lerp(.38f, 1.04f, noise) : Lerp(.14f, .64f, noise)) *
                     Lerp(.67f, 1f, InverseLerp(.75f, 3f, span));
        float height = peak * (4f * jump * (1f - jump) + (clod ? .62f * bounce * (1f - bounce) : 0f));
        Vector2 point = Lift(foot, height);
        if (clod)
            ground.Disc(Bed(foot), size * .68f, size * .29f, ray.Material.Dark, fade * Lerp(.48f, .17f, height));
        if (!clod)
        {
            Vector2 tail = Plane(ray.Edge).normalized * (size * Lerp(1.22f, .52f, jump));
            air.Bar(point - tail, point, size * .51f, ray.Material.Face, fade * .84f);
            air.Bar(point - tail * .38f, point + tail * .22f, size * .28f, ray.Material.Rim, fade * .80f);
            return;
        }

        float roll = Grain(grain + 4) * 2f * PI + Min(phase, 1.30f) * Lerp(4f, 9f, Grain(grain + 5));
        Vector2 x = new Vector2(Cos(roll), Sin(roll)) * size;
        Vector2 y = Vector2.Perpendicular(x) * Lerp(.50f, .88f, Grain(grain + 6));
        Vector2 a = point - x * .77f - y * .16f, b = point - x * .35f - y * .68f;
        Vector2 c = point + x * Lerp(.25f, .70f, Grain(grain + 7)) - y * .58f;
        Vector2 d = point + x * .87f + y * .09f, e = point + x * .19f + y * .62f;
        Vector2 f = point - x * .62f + y * Lerp(.18f, .47f, Grain(grain + 8));
        Vector2 ridge = point + x * .18f - y * .07f;
        air.Poly(ray.Material.Dark, fade, a, b, c, d, e, f);
        air.Poly(ray.Material.Face, fade, a, b, c, ridge, f);
        air.Poly(ray.Material.Rim, fade * Lerp(.41f, .92f, (1f + Sin(roll)) * .5f), b, c, d, ridge);
    }

    /// <summary>明确选了金属接触时才画短促的暖火星。</summary>
    private void DrawSpark(in Ray ray, int index)
    {
        float noise = Grain(index + 107);
        float phase = (age - Lerp(0f, .045f, noise)) / Lerp(.12f, .23f, noise);
        if (phase is < 0f or >= 1f) return;
        Vector2 foot = ray.Edge * (ray.Limit * Lerp(.24f, .95f, PixelMotion.EaseOut(phase)));
        float height = Lerp(.09f, .40f, noise) * 4f * phase * (1f - phase);
        Vector2 end = Lift(foot, height);
        Vector2 start = end - Plane(ray.Edge.normalized * Lerp(.13f, .034f, phase) + Vector2.up * .04f);
        float fade = 1f - phase;
        air.Bar(start, end, 1.12f, "#df783d", fade);
        air.Bar(Vector2.Lerp(start, end, .45f), end, .61f, "#fff1bd", fade);
    }

    private bool Has(GroundImpactMarks mark) => (marks & mark) != 0;
    private float Grain(int index) => PixelMotion.Noise(seed, index);
    private static Surface Material(WorldTile tile) => tile.Type.liquid ? Water :
        tile.top_type == TopTileLibrary.road ? Paving : tile.Type == TileLibrary.sand ? Sand : Soil;
    private static Vector2 Plane(Vector2 offset) => new(offset.x * Density, -offset.y * Density);
    private Vector2 Bed(Vector2 offset) => groundOrigin + Plane(offset);
    private Vector2 Lift(Vector2 offset, float height) => airOrigin + Plane(offset + Vector2.up * height);

    public override void Dispose()
    {
        ground.Dispose();
        air.Dispose();
    }
}
