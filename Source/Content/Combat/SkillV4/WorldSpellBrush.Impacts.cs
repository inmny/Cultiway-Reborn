using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Content.Combat.SkillV4.SpellV4Decorations;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>能直接用画笔重绘的法体可留下一小段收势。独立画稿仍由 KeepArt 管理。</summary>
internal interface IFlightRemnant
{
    void DrawRemnant(ISpellBrush brush, Vector3 point, Vector2 forward, Vector3 size, float remaining);
}

internal sealed partial class WorldSpellBrush
{
    private enum ContactArt { Flight, Disperse, Skim, Ripple, Radial, Absorb, Strike, Trace, Furrow }

    /// <summary>同一次施放复用画布。只留触点和已裁出的地格，余势不持有目标人物。</summary>
    private readonly struct Impact(ContactArt art, Vector3 point, Vector3 from, Vector2 axis, float at,
        float power, int seed, string material, long target = 0, List<GroundCoverageV4.Site> sites = null,
        IFlightRemnant remnant = null, Vector3 size = default, HashSet<Vector2Int> cells = null)
    {
        internal readonly ContactArt Art = art;
        internal readonly HashSet<Vector2Int> Cells = cells;
        internal readonly IFlightRemnant Remnant = remnant;
        internal readonly Vector3 Size = size;
        internal readonly Vector3 Point = point, From = from;
        internal readonly Vector2 Axis = axis;
        internal readonly float At = at, Power = power;
        internal readonly int Seed = seed;
        internal readonly string Material = material;
        internal readonly long Target = target;
        internal readonly List<GroundCoverageV4.Site> Sites = sites;
        internal float Lifetime => Art switch
        {
            ContactArt.Trace => 1.28f,
            ContactArt.Furrow => 1.12f,
            ContactArt.Flight => .14f,
            ContactArt.Disperse => .40f,
            ContactArt.Skim or ContactArt.Ripple => .52f,
            _ => .38f,
        };
    }

    private readonly List<Impact> impacts = new();

    /// <summary>接触、实际扣血和挡实可以分属不同游戏帧。高速飞行的最后一截只延伸至确认位置。</summary>
    internal void ObserveImpact(SpellInstance part, in SpellEvent result)
    {
        var kind = result.Kind;
        if (kind is not (SpellEventKind.Damage or SpellEventKind.Blocked or SpellEventKind.Obstacle or
            SpellEventKind.Actor or SpellEventKind.Ground or SpellEventKind.Arrived or SpellEventKind.Expired)) return;
        var recipe = part.Recipe;
        if (string.IsNullOrEmpty(recipe.Material)) return;
        var frame = part.Frame;
        Vector2 axis = result.DirectionOr(frame.Forward);
        if (recipe.Shape is IRadialLanding && kind == SpellEventKind.Ground && result.Ground is { } circle)
        {
            float reach = circle.Volume.Half.x;
            if (Cast.Local != null || reach <= 1f) AddRadial(circle, part);
            else
            {
                const GroundImpactMarks marks = GroundImpactMarks.Wave | GroundImpactMarks.Sparks |
                    GroundImpactMarks.Dust | GroundImpactMarks.Fractures | GroundImpactMarks.Debris;
                GroundImpactDrawing.Play(result, Vector2.one * reach, marks, unchecked((int)Cast.Id - frame.Seed), Cast.Allows);
            }
            return;
        }
        if (kind == SpellEventKind.Ground && result.Ground is { } footprint && !recipe.SelfTarget &&
            recipe.Shape is not GroundAreaV4.AreaShape)
            GroundTrace(footprint, recipe.Material, frame.Seed);

        bool blocked = kind is SpellEventKind.Blocked or SpellEventKind.Obstacle;
        if (kind == SpellEventKind.Damage || blocked)
        {
            if (!blocked && result.Amount <= 0f) return;
            // 密集多段对同一人的同拍确认只画一次，仍逐笔处理结算与接续。
            ContactArt art = blocked ? ContactArt.Absorb : ContactArt.Strike;
            for (int i = impacts.Count - 1; i >= 0; i--)
            {
                var other = impacts[i];
                if (elapsed - other.At > .075f) break;
                if (other.Art == art && other.Target == result.Target && other.Material == recipe.Material &&
                    (other.Point - result.Point).sqrMagnitude < 1f) return;
            }
            Vector3 point = result.Point;
            if (result.RecipientFoot is { } foot)
            {
                point.x = foot.x;
                point.y = foot.y;
                point.z = Max(.52f, point.z);
            }
            float size = blocked ? 1f : Clamp(.52f + Sqrt(result.Amount) * .12f, .58f, 1.5f);
            if (!blocked && size >= .98f && point.z <= 1.32f && result.RecipientFoot.HasValue &&
                axis.sqrMagnitude > .001f && !Crowded(point, 2))
            {
                var floor = new Vector3(point.x, point.y);
                if (!(Cast.Local?.Wet(Vector2Int.FloorToInt(floor)) ?? SpellMaterialEffects.IsWater(floor)))
                    AddImpact(new Impact(ContactArt.Furrow, floor, floor, axis.normalized, elapsed, size, frame.Seed, recipe.Material));
            }
            AddImpact(new Impact(art, point, result.Point, axis, elapsed, size, frame.Seed, recipe.Material, result.Target));
            return;
        }
        if (!part.Released || part.InTransit || (recipe.Contact.Stop & SpellEventKind.Actor) == 0 ||
            recipe.Shape is IWorldSpellBody or IWorldSpellReturningProjectile) return;
        bool missed = kind is SpellEventKind.Expired or SpellEventKind.Arrived;
        if (!missed && kind is not (SpellEventKind.Actor or SpellEventKind.Ground)) return;
        Vector3 velocity = frame.Velocity;
        if (velocity.sqrMagnitude < .04f) return;
        if (missed && recipe.Shape is IRadialLanding && WorldSpellEffects.LandsAtEnd(Cast, part, result.Point)) return;
        if (!missed || WorldSpellEffects.Returns(recipe))
        {
            Vector3 tail = result.Point - Vector3.ClampMagnitude(velocity * Min(frame.Age, .09f), 1.65f);
            AddImpact(new Impact(ContactArt.Flight, result.Point, tail, axis, elapsed, 1f, frame.Seed, recipe.Material));
            return;
        }
        if (kind == SpellEventKind.Arrived && (recipe.Contact.Stop & kind) == 0) return;
        var volume = recipe.Shape.Measure(frame);
        float sizeFactor = Clamp(Sqrt(volume.Reach * recipe.VisualScale * 1.5f), .68f, 1.65f);
        var finish = ContactArt.Disperse;
        if (result.Point.z <= .08f && velocity.z <= 0f)
        {
            bool wet = Cast.Local?.Wet(Vector2Int.FloorToInt(result.Point)) ?? SpellMaterialEffects.IsWater(result.Point);
            finish = wet ? ContactArt.Ripple : ContactArt.Skim;
        }
        // 密集齐发时相邻同色的落点共用一份碎屑，避免遮住下一波剑身。
        for (int i = impacts.Count - 1; i >= 0; i--)
        {
            var other = impacts[i];
            if (elapsed - other.At > .06f) break;
            if (other.Art == finish && other.Material == recipe.Material &&
                (other.Point - result.Point).sqrMagnitude < .09f && Vector2.Dot(other.Axis, axis) > .75f) return;
        }
        Vector3 from = result.Point - Vector3.ClampMagnitude(velocity * Min(frame.Age, .155f), 2.45f * sizeFactor);
        AddImpact(new Impact(finish, result.Point, from, axis, elapsed, sizeFactor, frame.Seed, recipe.Material,
            remnant: recipe.Shape as IFlightRemnant, size: frame.Size * recipe.VisualScale));
    }

    /// <summary>近邻施放共用地图小区的装饰额度。实伤、预警和法体总是保留。</summary>
    private static readonly Dictionary<Vector2Int, int> density = new();
    private static int densityFrame;
    private bool Crowded(Vector3 point, int limit)
    {
        if (Cast.Local != null) return false;
        if (densityFrame != UnityEngine.Time.frameCount)
        {
            densityFrame = UnityEngine.Time.frameCount;
            density.Clear();
        }
        var cell = Vector2Int.FloorToInt((Vector2)point / 5f);
        density.TryGetValue(cell, out int load);
        density[cell] = load + 1;
        return load >= limit;
    }

    private void AddImpact(in Impact impact)
    {
        if (impacts.Count >= 48)
        {
            int extra = impacts.FindIndex(i => i.Art is ContactArt.Furrow or ContactArt.Trace or ContactArt.Flight);
            if (extra < 0 && impact.Art is not (ContactArt.Strike or ContactArt.Absorb or ContactArt.Radial)) return;
            impacts.RemoveAt(Max(0, extra));
        }
        impacts.Add(impact);
    }

    /// <summary>只在真实落区的可达格留短暂余痕。密集重叠的同材质落点共用一次地面投影。</summary>
    private void GroundTrace(in SpellGroundFootprint area, string material, int seed)
    {
        float span = Max(area.Volume.Half.x, area.Volume.Half.y);
        if (span < .6f || span > 16f || area.Pieces != null) return;
        int count = 0;
        for (int i = impacts.Count - 1; i >= 0; i--)
        {
            var mark = impacts[i];
            if (mark.Art != ContactArt.Trace) continue;
            if (++count >= 8) return;
            if (elapsed - mark.At < .20f && material == mark.Material &&
                ((Vector2)mark.Point - area.Source).sqrMagnitude < .16f * span * span) return;
        }
        var field = new GroundCoverageV4.Field(Cast, area);
        field.Refresh();
        if (field.Active.Count != 0)
            AddImpact(new Impact(ContactArt.Trace, area.Source, default, area.Volume.Forward, elapsed, span,
                seed, material, sites: field.Active));
    }

    private void DrawImpacts()
    {
        for (int index = impacts.Count - 1; index >= 0; index--)
        {
            var hit = impacts[index];
            float t = (elapsed - hit.At) / hit.Lifetime;
            if (t >= 1f) { impacts.RemoveAt(index); continue; }
            if (PixelFxExport.Recording && Cast.Local == null)
                PixelFxExport.Drawn(Cast.Caster.id, Cast.Id, Cast.Definition, hit.Material,
                    "spell:impact/" + hit.Art, hit.Point, Vector3.one * hit.Power);
            var ink = SpellSourceRuntime.Palette(hit.Material);
            if (hit.Art == ContactArt.Furrow) PaintFurrow(hit, ink, t);
            else if (hit.Art == ContactArt.Trace) PaintTrace(hit, ink, t);
            else if (hit.Art == ContactArt.Radial) PaintRadial(hit, ink, t);
            else if (hit.Art == ContactArt.Flight) PaintWake(hit, ink, t);
            else if (hit.Art is ContactArt.Disperse or ContactArt.Skim or ContactArt.Ripple) PaintDissolve(hit, ink, t);
            else PaintStrike(hit, ink, t);
        }
    }

    /// <summary>小型落击和演武复用本场画布。齐发落在同一点时只画一道冲击沿。</summary>
    private void AddRadial(in SpellGroundFootprint circle, SpellInstance part)
    {
        float radius = circle.Volume.Half.x;
        for (int i = impacts.Count - 1; i >= 0; i--)
        {
            var other = impacts[i];
            if (elapsed - other.At > .06f) break;
            if (other.Art == ContactArt.Radial && other.Material == part.Recipe.Material &&
                Abs(other.Power - radius) < .05f && ((Vector2)other.Point - circle.Source).sqrMagnitude < .01f) return;
        }
        AddImpact(new Impact(ContactArt.Radial, circle.Source, default, circle.Volume.Forward, elapsed, radius,
            part.Frame.Seed, part.Recipe.Material, remnant: part.Recipe.Shape as IFlightRemnant,
            size: part.Frame.Size * part.Recipe.VisualScale, cells: circle.Cells as HashSet<Vector2Int>));
    }

    private void PaintRadial(in Impact hit, SpellSourceRuntime.Ink ink, float t)
    {
        if (t < .40f) hit.Remnant?.DrawRemnant(this, hit.Point, hit.Axis, hit.Size, 1f - t / .40f);
        float front = 1f - Pow(1f - t, 3f);
        float fade = 1f - t;
        float radius = hit.Power * front;
        var bed = BehindActors;
        int segments = Clamp(CeilToInt(hit.Power * 14f), 16, 40);
        for (int i = 0; i < segments; i++)
        {
            float angle = (i + hit.Seed * .39f) * (2f * PI / segments);
            Vector3 axis = new(Cos(angle), Sin(angle), 0f);
            Vector3 tip = hit.Point + axis * radius;
            if (hit.Cells != null && !hit.Cells.Contains(Vector2Int.FloorToInt(tip))) continue;
            Vector3 side = new Vector3(-axis.y, axis.x, 0f) * (radius * PI / segments);
            bed.Line(tip - side, tip + side, .14f, ink.Deep, fade * .8f);
            bed.Line(tip - side, tip + side * .81f, .067f, ink.Wisp, fade);
            if (i % 2 != 0) continue;
            float amount = .5f + .35f * Sin(i * 2.4f + hit.Seed);
            Vector3 spark = hit.Point + axis * (radius * amount);
            spark.z += amount * 2.8f * fade * t;
            Line(spark - axis * (.27f * fade), spark, .10f, ink.Ridge, fade);
            Disc(spark, Vector2.one * (.075f * fade), ink.Flash, fade);
        }
    }

    private void PaintWake(in Impact hit, SpellSourceRuntime.Ink ink, float t)
    {
        Vector3 root = Vector3.Lerp(hit.From, hit.Point, t);
        Line(root, hit.Point, .16f, ink.Face, .73f * (1f - t));
        Line(root, hit.Point, .072f, ink.Flash, 1f - t);
    }

    /// <summary>落空后只收拢最后一段残光。端点固定，碎屑没有碰撞体，也不产生触地回执。</summary>
    private void PaintDissolve(in Impact hit, SpellSourceRuntime.Ink ink, float t)
    {
        Vector3 point = hit.Point;
        Vector3 axis = hit.Axis, side = Vector2.Perpendicular(hit.Axis);
        float scale = hit.Power;
        float fade = 1f - t;
        float core = Clamp01(1f - t * 2.45f);
        float distance = 1f - fade * fade;
        bool hard = hit.Material is Metal or Ice or Earth;
        bool low = hit.Art is ContactArt.Skim or ContactArt.Ripple;
        bool water = hit.Art == ContactArt.Ripple;
        string light = water ? "#bcfaff" : ink.Wisp;
        Vector3 wake = hit.From - point;
        if (core > 0f)
        {
            Vector3 tail = point + wake * core;
            if (hit.Remnant != null)
                hit.Remnant.DrawRemnant(this, point, hit.Axis, hit.Size, core);
            else
            {
                Line(tail, point, .19f * scale, ink.Face, core * .76f);
                Line(tail, point, .083f * scale, ink.Flash, core);
            }
        }
        if (low)
        {
            Vector3 start = point - axis * (scale * (1.25f - .92f * distance));
            BehindActors.Line(start, point, .24f * scale, water ? "#205575" : "#553d34", .78f * fade);
            BehindActors.Line(start, point, .082f * scale, light, .87f * fade);
        }
        int count = low ? 8 : 6;
        for (int i = 0; i < count; i++)
        {
            float seed = hit.Seed * 1.73f + i * 2.4f;
            float lane = Sin(seed);
            float speed = .72f + .32f * Cos(seed * 2.3f);
            float age = Min(1f, t * (1.25f - .22f * lane));
            float opacity = 1f - age * age;
            if (opacity <= 0f) continue;
            Vector3 offset = side * lane * (low ? 1.04f : .62f) - axis * (.66f - .38f * Cos(seed));
            Vector3 p = point + offset * (distance * scale * speed);
            if (low && i % 2 == 0)
            {
                float r = scale * (.095f + .245f * age) * speed;
                if (water) BehindActors.Line(p - axis * r, p + axis * r, .09f, light, opacity * .84f);
                else BehindActors.Disc(p, new Vector2(r, r * .62f), "#c0a274", opacity * .53f);
            }
            float lift = low ? (water ? 4.1f : 3.25f) * age * (1f - age) :
                .63f * lane * distance + (hard ? -.49f * age * age : .94f * age);
            p.z = Max(0f, p.z + lift * speed * scale);
            Vector3 streak = low ? offset + Vector3.forward * (1.1f - 2.1f * age) : axis + side * (.32f * lane);
            Vector3 root = p - streak * (scale * (.13f + .24f * speed) * opacity);
            root.z = Max(0f, root.z);
            Line(root, p, .144f * scale, water ? "#469dca" : ink.Belly, opacity * .86f);
            Line(root, p, .08f * scale, light, opacity);
            if (i % 2 == 1) Disc(p, Vector2.one * (.084f * opacity * scale), ink.Flash, opacity);
        }
    }

    /// <summary>沿真实来势吹开脚下细土，短裂口从内侧亮起后逐渐熄灭。</summary>
    private void PaintFurrow(in Impact hit, SpellSourceRuntime.Ink ink, float t)
    {
        float fade = (1f - t) * hit.Power;
        Vector3 axis = hit.Axis, side = Vector2.Perpendicular(hit.Axis);
        var bed = BehindActors;
        for (int i = -1; i <= 1; i++)
        {
            float spacing = i * (.19f + .08f * Cos(hit.Seed + i));
            Vector3 start = hit.Point - axis * .28f + side * spacing;
            Vector3 bend = start + axis * .35f + side * (spacing * .42f);
            Vector3 end = bend + (axis + side * spacing) * ((i == 0 ? .89f : .54f) * hit.Power);
            if (!Cast.Allows(end)) continue;
            bed.Line(start, bend, .17f, "#3b3029", fade * .74f);
            bed.Line(bend, end, .13f, ink.Deep, fade * .8f);
            bed.Line(bend, end, .063f, ink.Ridge, Clamp01(1f - 3f * t));
            if (t >= .52f) continue;
            Vector3 dust = Vector3.Lerp(bend, end, t * 2f) + Vector3.forward * (t * (.52f - t) * 6f);
            bed.Disc(dust, new Vector2(.18f, .12f) * (1f + t), "#d4b080", (.52f - t) * .88f);
        }
    }

    private void PaintStrike(in Impact hit, SpellSourceRuntime.Ink ink, float t)
    {
        bool guard = hit.Art == ContactArt.Absorb;
        Vector3 axis = hit.Axis, side = Vector2.Perpendicular(hit.Axis);
        float fade = 1f - t, flash = Clamp01(1.26f - 3.5f * t);
        Vector3 centre = hit.Point;
        if (flash > 0f)
        {
            Line(hit.From, centre, .13f, ink.Wisp, flash);
            Disc(centre, new Vector2(.85f, .66f) * hit.Power, ink.Face, flash * .40f);
            Disc(centre, new Vector2(.51f, .39f) * (flash * hit.Power), ink.Flash, flash);
            Vector3 cut = (guard ? side : (axis + side * .6f).normalized) * (hit.Power * (1.36f - flash * .41f));
            Line(centre - cut, centre + cut, .25f * flash, ink.Face, flash);
            Line(centre - cut * .81f, centre + cut * .81f, .12f, ink.Flash, flash);
            if (guard)
            {
                var bend = axis * (.48f * flash);
                Line(centre + cut, centre + bend, .16f, ink.Wisp, flash);
                Line(centre - cut, centre + bend, .16f, ink.Wisp, flash);
            }
        }
        bool solid = hit.Material is Ice or Earth or Metal;
        float travel = (1f - fade * fade) * hit.Power;
        int sparks = Crowded(centre, 4) ? 3 : 10;
        for (int i = 0; i < sparks; i++)
        {
            float angle = i * 2.4f + hit.Seed;
            float reach = 1.15f + .32f * (i % 5);
            Vector3 ray = axis * (guard ? -.16f - .54f * Abs(Cos(angle)) : .52f + Cos(angle)) + side * Sin(angle);
            Vector3 tip = centre + ray * (reach * travel);
            tip.z += (solid ? 2.1f * t * (.74f - t) : t * .9f) * (i % 3);
            Vector3 tail = tip - ray * (.57f * fade * hit.Power);
            if (hit.Material == Lightning)
            {
                var kink = (tip + tail) * .5f + side * (.21f * fade);
                Line(tail, kink, .10f, ink.Ridge, fade);
                Line(kink, tip, .07f, ink.Flash, fade);
                continue;
            }
            Line(tail, tip, solid ? .21f : .17f, ink.Belly, fade);
            Line(tail, tip, .112f, ink.Wisp, fade);
            Disc(tip, Vector2.one * (.09f * fade), (i & 1) == 0 ? ink.Flash : ink.Wisp, fade);
        }
    }

    private void PaintTrace(in Impact hit, SpellSourceRuntime.Ink ink, float t)
    {
        var layer = BehindActors;
        bool hot = hit.Material is SpellV4Decorations.Fire or Lightning or Yang;
        int stride = Max(1, hit.Sites.Count / 80);
        for (int i = 0; i < hit.Sites.Count; i += stride)
        {
            Vector3 point = hit.Sites[i].Point;
            Vector3 delta = point - hit.Point;
            float phase = t - delta.magnitude / hit.Power * .19f;
            if (phase < 0f) continue;
            float fade = Clamp01((1f - t) * 1.65f);
            float front = Clamp01(1f - phase * 3.8f);
            float angle = i * 2.39996f + hit.Seed;
            Vector3 ray = delta.normalized;
            Vector3 offset = new(Cos(angle) * .18f, Sin(angle) * .17f, 0f);
            point += offset;
            Vector3 start = point - ray * .36f, end = point + ray * .32f;
            layer.Line(start, end, .42f, ink.Deep, .63f * fade);
            layer.Line(start, point + offset, .20f, hot ? ink.Belly : ink.Face, fade);
            layer.Line(point + offset, end, .10f, ink.Ridge, .93f * fade);
            if (front > 0f)
                layer.Line(point, end, .16f, ink.Flash, front);
            if (i % 3 == 0) continue;
            Vector3 tip = point + ray * (.25f * phase) + Vector3.forward * (hot ? phase * 1.7f : 2.8f * phase * (.8f - phase));
            layer.Line(tip - Vector3.forward * (.28f * fade), tip, .12f, ink.Face, fade);
            layer.Disc(tip, Vector2.one * (.094f * fade), ink.Wisp, fade);
        }
    }
}
