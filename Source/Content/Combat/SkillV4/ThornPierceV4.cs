using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.ThornPierceCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class ThornPierceV4
{
    internal static SpellRecipe Recipe { get; } = new(new ThornShape())
    {
        Origin = SpellOrigins.AtSource,
        Windup = Windup,
        Duration = .01f,
        AfterTravel = Grow + Hold + Scatter,
        Contact = new ContactRule(SpellEventKind.Actor | SpellEventKind.Obstacle, SpellEventKind.None),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Wood)],
    };

    private sealed class ThornShape : SpellShape, IWorldSpellLaunch, IWorldSpellContacts, ISpellPartArt
    {
        public void Bind(WorldSpellCast cast, SpellInstance part)
        {
            Art(cast.Visuals, part);
        }

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource)
                part.MoveOrigin(cast.Foot, part.Step.Forward);
            Art(cast.Visuals, part);
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(new Vector3(PointHalfWidth, PointHalfWidth, Lift), frame.Size),
                frame.Forward, false);

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (next.LandedAge >= 0f) Art(cast.Visuals, part).GrowTo(next, contacts);
            return SpellEventKind.None;
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) =>
            DrawAt(frame, brush, frame.Progress * Windup);

        public override void Draw(in SpellFrame frame, ISpellBrush brush) =>
            DrawAt(frame, brush, frame.LandedAge >= 0f ? Windup + frame.LandedAge : Windup - .001f);

        private static void DrawAt(in SpellFrame frame, ISpellBrush brush, float age)
        {
            if (brush is WorldSpellBrush world && world.ContinueArt<ThornArt>(frame.Seed) is { } art)
                art.Draw(frame.Position, age);
        }

        private static ThornArt Art(WorldSpellBrush world, SpellInstance part) =>
            world.UseArt(part.Step.Index, root => new ThornArt(root, world.Cast, part));
    }

    private sealed class ThornArt : IDisposable
    {
        private readonly WorldSpellCast cast;
        private readonly Vector2 axis, side;
        private readonly float size, reach;
        private readonly ThornPierceDrawing drawing;
        private readonly ThornPierceGrandDrawing grand;
        private readonly HashSet<long> touched = new();
        private readonly Dictionary<long, AbilityCapsule> previous = new();
        private readonly List<CombatTargeting.TargetBody> bodies = new();
        private readonly List<SpellContact> nearby = new();
        private Vector3 foot;
        private float front = RootAt, stoppedAt = -1f;
        private bool blocked;

        internal ThornArt(Transform root, WorldSpellCast cast, SpellInstance part)
        {
            this.cast = cast;
            axis = part.Step.Forward;
            side = new Vector2(-axis.y, axis.x);
            size = WorldSpellEffects.GroundScale(part.Recipe.Size);
            reach = ThornPierceCast.Range * part.Recipe.Size.y;
            drawing = new ThornPierceDrawing(root, axis, side, unchecked((int)cast.Id + part.Step.Index), reach,
                HalfWidth * size, PointHalfWidth * size);
            var appearance = new SpellAppearance(part.Recipe.VisualScale, part.Recipe.GrowthSeconds);
            if (appearance.NeedsScaleDrawing)
                grand = new ThornPierceGrandDrawing(root, axis, side, reach, HalfWidth * size, Scatter, appearance);
        }

        internal void GrowTo(in SpellFrame frame, List<SpellContact> contacts)
        {
            if (stoppedAt >= 0f) return;
            foot = frame.Position;
            float age = Windup + frame.LandedAge;
            float wanted = Mathf.Lerp(RootAt, reach, frame.LandedAge / Grow);
            Kingdom kingdom = cast.AttackKingdom ?? cast.Caster.kingdom;
            blocked = FirstBlock(World.world, Cross(RootAt, HalfWidth), Cross(wanted, HalfWidth),
                kingdom, cast.Caster.id, Open, out float blockAt, out Vector3 hit);
            float limit = blocked ? Mathf.Lerp(RootAt, wanted, blockAt) : wanted;
            if (touched.Count < MaxHits && limit >= front)
                GatherHits(wanted, limit, age, kingdom, contacts);
            if (blocked)
            {
                Touch(hit, age);
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Obstacle, hit, direction: axis)));
            }
            if (blocked || frame.LandedAge >= Grow) stoppedAt = age;
            front = limit;
        }

        private void GatherHits(float wanted, float limit, float age, Kingdom kingdom, List<SpellContact> contacts)
        {
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, kingdom);
            CombatTargeting.CaptureBodies(foot, reach, enemies, touched, bodies);
            nearby.Clear();
            AbilityCapsule from = Cross(front, PointHalfWidth), to = Cross(wanted, PointHalfWidth);
            foreach (var body in bodies)
            {
                AbilityCapsule last = body.Boundary;
                AbilityCapsule first = previous.TryGetValue(body.Id, out AbilityCapsule old) ? old : last;
                if (!AbilityPairSweep.Find(from, to, first, last, out float at, out Vector3 point, out _)) continue;
                Vector3 feet = Vector3.Lerp(first.A, last.A, at) -
                    Vector3.forward * Mathf.Lerp(first.Radius, last.Radius, at);
                float depth = Vector2.Dot((Vector2)(feet - foot), axis);
                if (depth < RootAt || blocked && Mathf.Max(depth, Mathf.Lerp(front, wanted, at)) >= limit - .00001f ||
                    !Open(World.world.GetTile(Mathf.FloorToInt(feet.x), Mathf.FloorToInt(feet.y)))) continue;
                nearby.Add(new SpellContact(at, new SpellEvent(SpellEventKind.Actor, point, body.Id, direction: axis)));
            }
            nearby.Sort(static (left, right) => left.Fraction != right.Fraction
                ? left.Fraction.CompareTo(right.Fraction) : left.Result.Target.CompareTo(right.Result.Target));
            foreach (SpellContact contact in nearby)
            {
                touched.Add(contact.Result.Target);
                Touch(contact.Result.Point, age);
                contacts.Add(contact);
                if (touched.Count == MaxHits) break;
            }
            previous.Clear();
            foreach (var body in bodies) previous[body.Id] = body.Boundary;
        }

        private bool Open(WorldTile tile) => SupportsGrowth(tile) &&
            cast.Order.WorldScope?.Allows(cast.WorldAbility, tile) != false;

        private AbilityCapsule Cross(float distance, float width)
        {
            Vector3 point = foot + (Vector3)(axis * distance) + Vector3.forward * Lift;
            Vector3 edge = side * (width * size);
            return new AbilityCapsule(0, point - edge, point + edge, 0f, null);
        }

        private void Touch(Vector3 point, float age)
        {
            drawing.Touch(point, age);
            grand?.Touch(point, age);
        }

        internal void Draw(Vector3 point, float age)
        {
            float broken = stoppedAt >= 0f && age >= stoppedAt + Hold ? stoppedAt + Hold : -1f;
            drawing.Draw(point, front, age, broken >= 0f ? age - broken : -1f, blocked);
            grand?.Draw(point, front, age, age >= Windup ? Windup : -1f, broken, blocked);
        }

        public void Dispose()
        {
            drawing.Dispose();
            grand?.Dispose();
        }
    }
}
