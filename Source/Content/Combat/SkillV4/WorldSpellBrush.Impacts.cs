using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>能直接用画笔重绘的法体可留下一小段收势。独立画稿仍由 KeepArt 管理。</summary>
internal interface IFlightRemnant
{
    void DrawRemnant(ISpellBrush brush, Vector3 point, Vector2 forward, Vector3 size, float remaining);
}

internal sealed partial class WorldSpellBrush
{
    private enum ContactArt { Flight, Disperse, Skim, Ripple, Radial, Absorb, Strike, Residue, Wet }

    /// <summary>同一次施放复用画布。只留触点和已裁出的地格，余势不持有目标人物。</summary>
    private readonly struct Impact(ContactArt art, Vector3 point, Vector3 from, Vector2 axis, float at,
        float power, int seed, string material, long target = 0,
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
        internal float Lifetime => Art switch
        {
            ContactArt.Residue or ContactArt.Wet => 1.12f,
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
        // 瞬时附身术可能在一次推进内完成，没有可画的飞行帧。只在真正写入状态或恢复后表现。
        if (kind is SpellEventKind.StatusApplied or SpellEventKind.StatusCleared or SpellEventKind.Healed
            or SpellEventKind.ResourceRestored or SpellEventKind.Grown or SpellEventKind.Repaired)
        {
            if (part.Recipe.Material == null || part.Recipe.Shape is FieldOperation ||
                part.Recipe.Extent == SpellExtent.Surface || Crowded(result.Point, 5)) return;
            var skin = SpellSkin.For(part.Recipe.Material);
            Vector2 foot = result.RecipientFoot ?? (Vector2)result.Point;
            var pose = new InkPose(foot, Vector2.right * .46f, Vector2.up * .4f, 0, 0,
                Mathf.Sqrt(part.Frame.DetailScale), Seed + part.Step.Index);
            After(InkPatterns.Bloom, pose, skin.Color, .28f);
            return;
        }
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
            // 地面术已有受裁切的底纹。其它法术只在实际低处受击的脚点留下一份短痕。
            if (!blocked && recipe.Shape is not GroundAreaV4.AreaShape && point.z <= 1.32f &&
                result.RecipientFoot is { } floor && Cast.Allows(floor) && !Crowded(floor, 3))
            {
                bool wet = Cast.Local?.Wet(Vector2Int.FloorToInt(floor)) ?? SpellMaterialEffects.IsWater(floor);
                if (SpellSkin.Ground(recipe.Material, wet).Pattern != null)
                    AddImpact(new Impact(wet ? ContactArt.Wet : ContactArt.Residue, floor, floor, axis, elapsed,
                        size, frame.Seed, recipe.Material));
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
        float sizeFactor = Clamp(Sqrt(volume.Reach * 1.5f), .68f, 1.65f);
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
            remnant: recipe.Shape as IFlightRemnant, size: frame.Size));
    }

    /// <summary>用本场时钟下的局部额度控制装饰密度。</summary>
    private bool Crowded(Vector3 point, int limit) => Cast.Batch?.Ink.Crowded(point, limit) == true;

    private void AddImpact(in Impact impact)
    {
        if (impacts.Count >= 48)
        {
            int extra = impacts.FindIndex(i => i.Art is ContactArt.Residue or ContactArt.Wet or ContactArt.Flight);
            if (extra < 0 && impact.Art is not (ContactArt.Strike or ContactArt.Absorb or ContactArt.Radial)) return;
            impacts.RemoveAt(Max(0, extra));
        }
        impacts.Add(impact);
    }

    private void DrawImpacts()
    {
        for (int index = impacts.Count - 1; index >= 0; index--)
        {
            var hit = impacts[index];
            float t = (elapsed - hit.At) / hit.Lifetime;
            if (t >= 1f) { impacts.RemoveAt(index); continue; }
            if (PixelFxExport.Recording && Cast.Local == null)
                PixelFxExport.Drawn(Cast.AuthorId, Cast.Id, Cast.Definition, hit.Material,
                    "spell:impact/" + hit.Art, hit.Point, Vector3.one * hit.Power);
            if (hit.Art == ContactArt.Radial) PaintRadial(hit, SpellSourceRuntime.Palette(hit.Material), t);
            else if (hit.Art == ContactArt.Flight) PaintWake(hit, SpellSourceRuntime.Palette(hit.Material), t);
            else PaintContact(hit, t);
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
            size: part.Frame.Size, cells: circle.Cells as HashSet<Vector2Int>));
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

    /// <summary>命中与拦截保留触点。落空只收回旧路线。地面的余色根据接触时的水陆分别退去。</summary>
    /// <param name="hit">本次已确认的接触记录。</param>
    /// <param name="t">该层经过的寿命比例。</param>
    private void PaintContact(in Impact hit, float t)
    {
        Vector2 at = InkPose.Project(hit.Point);
        Vector2 axis = hit.Axis.sqrMagnitude > .0001f ? hit.Axis : Vector2.right;
        Vector2 side = Vector2.Perpendicular(axis);
        float age = elapsed - hit.At, power = hit.Power;
        int seed = unchecked(Seed + hit.Seed * 37 + (int)hit.Target);
        var pose = new InkPose(at, axis, side, age, t, power, seed, at - (Vector2)hit.Point);
        var skin = SpellSkin.For(hit.Material);
        if (hit.Art == ContactArt.Absorb)
        {
            Paint(InkPatterns.Deflect, pose, skin.Color, 1.6f);
            return;
        }
        if (hit.Art == ContactArt.Strike)
        {
            Paint(InkPatterns.Contact, pose, skin.Color);
            if (Crowded(at, 4)) return;
            Paint(skin.Strike, pose, skin.Color, 2.2f * power);
            return;
        }
        if (hit.Art is ContactArt.Disperse or ContactArt.Skim or ContactArt.Ripple)
        {
            float remaining = 1 - t * 2.45f;
            if (hit.Remnant != null && remaining > 0)
                hit.Remnant.DrawRemnant(this, hit.Point, axis, hit.Size, remaining);
            Vector2 back = InkPose.Project(hit.From) - at;
            Paint(InkPatterns.Unravel, new(at, back, side, age, t, power, seed), skin.Color);
            Paint(skin.Texture, new(at + back * (.39f * (1 - t)), back * .41f, side * .31f,
                age, 1 - t, power, seed), skin.Color, decoration: true);
            if (hit.Art == ContactArt.Disperse) return;
        }
        var ground = SpellSkin.Ground(hit.Material, hit.Art is ContactArt.Ripple or ContactArt.Wet);
        if (ground.Pattern == null) return;
        Paint(ground.Pattern, new(at, axis * power, side * (.67f * power), age, t, power, seed),
            ground.Color, 1.2f, decoration: true);
    }
}
