using System.Collections.Generic;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Core.Visuals.WorldEffects;
using UnityEngine;
using static Cultiway.Content.OpportunityWorld;
using static Cultiway.Content.Visuals.CultivationInk;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals;

internal static partial class OmenDrawing
{
    /// <summary>一处候选垂足。只存当地坐标，实际地表在作用时复查。</summary>
    private readonly struct Landing(Vector2Int cell, Vector2 point, float distance, int seed)
    {
        internal readonly Vector2Int Cell = cell;
        internal readonly Vector2 Delta = point;
        internal readonly float Fraction = distance;
        internal readonly int Seed = seed;
    }

    /// <summary>固定数目的同心采样，范围随世界规模，不随镜头变化。</summary>
    private sealed class SignTerrain
    {
        internal readonly Landing[] Samples;
        internal readonly float Radius;
        internal int Wet, Leaves, Stone, Structures, Reached;

        internal SignTerrain(Sign sign)
        {
            Radius = Max(sign.Span * .93f, sign.Radius * 1.36f);
            int count = 48 + sign.Strength * 18;
            var list = new List<Landing>(count);
            var from = new Vector2(sign.Source.X, sign.Source.Y);
            var seen = new HashSet<Vector2Int>();
            for (int n = 0; n < count; n++)
            {
                int key = unchecked(sign.Source.Seed + n * 179);
                float a = n * 2.39996f + (sign.Source.Seed & 255) * .025f;
                Vector2 delta = Orbit(a, Radius * Sqrt((n + .3f) / count), .79f);
                var tile = Vector2Int.FloorToInt(from + delta);
                if (!seen.Add(tile)) continue;
                var p = (Vector2)tile + Vector2.one * .5f - from;
                list.Add(new Landing(tile, p, Clamp01(p.magnitude / Radius), key & 65535));
            }
            Samples = list.ToArray();
        }
    }

    /// <summary>地面先聚合，主体贯通后余波逐格向外走。只读当前空间，不登记实际伤害。</summary>
    private static void GroundResponse(MapSpriteEffects ground, MapSpriteEffects air, WorldIllumination light,
        SignView view, Sign sign, SubWorldGrid grid, Vector2 foot, Vector2 summit, float t, Color tone, int detail)
    {
        var terrain = view.Ground;
        var beat = view.Timing[0];
        var energy = SmoothStep(0, 1, t * 8) * SmoothStep(0, 1, (1 - t) * 5);
        var formed = beat.Grow(t) * (1 - beat.Leave(t));
        var height = summit.y - foot.y;
        float r = terrain.Radius;
        float flash = Pow(Clamp01(1 - Abs(t - beat.Ready) * 10), 2);
        float wave = Clamp01((t - beat.Ready) * 2.8f);
        var lit = Color.Lerp(tone, Color.white, .48f);
        float amount = energy * (.37f + .49f * formed + .3f * flash);
        light.Add(foot, Vector2.right, r * (.5f + .5f * wave), r * .72f, Color.white * .81f + tone * .51f, amount);
        float width = sign.Span * view.Plan[0].Size;
        var axis = view.Body.Tip;
        var shadow = new PixelShadow(new Vector3(foot.x, foot.y, height),
            new Vector2(axis.x, axis.y * .45f), width * .54f, width * .18f, formed * .89f,
            view.Body.Slim ? PixelShadow.Outline.Blade : PixelShadow.Outline.Round).Project();
        ground.Add(shadow.Image, shadow.Centre, shadow.Size, shadow.Tint, shadow.Rotation);
        // 光首先贴着实际地面收束，闭合时只在波前扫出数段亮边。
        if (wave > 0 && wave < 1)
        {
            for (int j = 0; j < 6; j++)
            {
                float a = j * PI / 3 + (sign.Source.Seed & 31) * .2f;
                Arc(ground, foot, r * wave, .79f, a, .72f, 9, .145f, Fade(lit, (1 - wave) * .92f));
                Arc(ground, foot, r * wave * .94f, .79f, a + .13f, .44f, 6, .07f, Fade(Gold, (1 - wave) * .83f));
            }
        }
        var network = sign.Source.Connections ?? sign.Source.Nodes;
        if (network != null)
        {
            bool inward = beat.Motion == Gesture.Gather;
            for (int i = 0; i < network.Length; i++)
            {
                var end = foot + new Vector2(network[i].x + .5f - sign.Source.X, network[i].y + .5f - sign.Source.Y);
                var ray = end - foot;
                float f = Clamp01((t - i * .013f) * 2.25f);
                if (ray.sqrMagnitude < 1 || f <= 0) continue;
                var here = Vector2.Lerp(foot, end, inward ? 1 - f : f);
                var start = inward ? end : foot;
                Filament(ground, start, here, .11f, Fade(lit, energy * .78f));
                Glint(air, here, lit, energy * (1 - f), 1.85f);
                if (f > .94f) ground.Stamp(RealmSeal(sign.Strength), end, 2.6f, Fade(tone, energy * .63f));
            }
        }
        terrain.Wet = terrain.Leaves = terrain.Stone = terrain.Structures = terrain.Reached = 0;
        bool marks = WorldInfluence.Allows(WorldImpact.Marks);
        foreach (var hit in terrain.Samples)
        {
            var cell = hit.Cell;
            WorldTile native = null;
            TileTypeBase type;
            if (grid != null)
            {
                if (!grid.Contains(cell.x, cell.y)) continue;
                int k = grid.GetIndex(cell.x, cell.y);
                if (grid.GetTile(k).AirOnly) continue;
                type = grid.GetMainType(k);
            }
            else
            {
                native = World.world.GetTile(cell.x, cell.y);
                if (native == null) continue;
                type = native.Type;
            }
            bool water = native != null ? WorldInfluence.IsWet(native) : type.liquid && !type.lava;
            var building = native?.building;
            bool leaves = building?.asset.flora == true;
            bool rock = type.rocks || type.mountains;
            if (water) terrain.Wet++;
            if (leaves) terrain.Leaves++;
            if (rock) terrain.Stone++;
            if (building != null && !leaves) terrain.Structures++;
            float d = hit.Fraction;
            Vector2 p = foot + hit.Delta, dir = hit.Delta.normalized;
            float arrive = beat.Ready + .32f * d;
            float pulse = Clamp01(1 - Abs(t - arrive) * 12) * energy;
            float age = Clamp01((t - arrive) * 5.8f);
            float fall = Sin(PI * age);
            if (pulse > 0) terrain.Reached++;
            if (water)
            {
                Reflection(ground, p, hit.Seed, foot, t * 8, amount * .9f, r * .24f, lit, 0, 0);
                if (pulse > 0 || fall > 0)
                {
                    float radius = .18f + .63f * age;
                    ground.Add(Shade, p, new Vector2(radius * 2, .4f), Fade(lit, pulse * .83f), Quaternion.identity);
                    Arc(ground, p, radius, .38f, 0, PI * 1.86f, 8, .09f, Fade(Color.white, .82f * fall));
                }
                if (sign.Source.Heat > .2f || view.Plan[0].Surface == Patina.Ember)
                    Updraft(ground, air, p, hit.Seed, t * 6, energy * (.32f + fall * .6f), false, true);
            }
            if (type.lava) Updraft(ground, air, p, hit.Seed, t * 4, energy, false, false);
            if (building != null && detail != 2 && building.current_tile == native && amount > .1f)
            {
                TwoShadows(ground, building, p, dir, t, amount * .64f);
                if (pulse > 0) air.Stamp(Shade, p + Vector2.up, 3, Fade(lit, pulse * .52f));
            }
            if (rock && pulse > 0)
                Filament(ground, p - dir * .4f, p + dir * .49f, .18f, Fade(lit, pulse));
            if (marks && age > 0 && age < 1 && detail != 2 && (leaves || water || rock || hit.Seed % 3 == 0))
            {
                var chip = SurfaceAftermath.ReflectedColor(water, leaves, native?.top_type == TopTileLibrary.road);
                Vector2 q = p + dir * (age * (.5f + d)) + Vector2.up * (fall * (leaves ? 2.1f : water ? 1.22f : .56f));
                air.Add(Stream, q, new Vector2(leaves ? .68f : .4f, leaves ? .27f : .19f), Fade(chip, fall),
                    Quaternion.Euler(0, 0, hit.Seed % 360 + age * (leaves ? 250 : 70)));
                if (water) air.Stamp(Star, q, .27f, Fade(lit, fall));
                else ground.Stamp(Shade, p, 1.32f, Fade(chip, .44f * fall));
            }
            if (hit.Seed % 4 != 0) continue;
            // 牵引起于各自的地块。余势则从主体沿原路径回落。
            float offset = (hit.Seed % 41) / 410f;
            bool returning = t > beat.Release;
            float along = returning ? (t - beat.Release - offset) / (1 - beat.Release) : (t - offset) / beat.Ready;
            if (along <= 0 || along >= 1) continue;
            float power = Sin(PI * along);
            var point = Vector2.Lerp(p, summit, returning ? 1 - along : along);
            var tangent = new Vector2(-dir.y, dir.x);
            point += tangent * (power * r * .086f * Sin(hit.Seed));
            var origin = Vector2.Lerp(point, returning ? summit : p, .16f);
            Filament(air, origin, point, .11f, Fade(lit, power * .66f));
            air.Stamp(Star, point, .17f + power * .31f, Fade(hit.Seed % 3 == 0 ? Gold : lit, power));
        }
    }
}
