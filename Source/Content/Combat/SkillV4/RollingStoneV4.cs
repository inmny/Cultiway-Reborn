using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.RollingStoneCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class RollingStoneV4
{
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Ground;
    private static readonly HashSet<long> noExclusions = new();

    internal static SpellRecipe Recipe { get; } = new(new StoneShape())
    {
        SurfaceBound = true,
        Origin = FromFoot,
        Trajectory = Roll,
        Windup = ReleaseAt,
        Duration = ReachAt - ReleaseAt,
        Contact = new ContactRule(Stops, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Earth)],
    };

    private static Vector3 FromFoot(in CastAim aim, Vector3 slot) => (Vector2)aim.Source;

    private static Vector3 Roll(in CastStep step, float age) => step.Origin + (Vector3)(step.Forward * (Speed * age));

    private static AbilityCapsule Stone(Vector3 position, float radius)
    {
        Vector3 centre = position + Vector3.forward * radius;
        return new AbilityCapsule(0, centre, centre, radius, null);
    }

    private sealed class StoneShape : SpellShape, IWorldSpellLaunch, IWorldSpellContacts, ISpellPartArt
    {
        public void Bind(WorldSpellCast cast, SpellInstance part)
        {
            var art = Art(cast.Visuals, part.Step.Index);
            art.Part = part;
            art.Radius = part.Volume.Half.x;
        }

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            Art(cast.Visuals, part.Step.Index).Part = part;
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)FromFoot)
                part.MoveOrigin(cast.Caster.current_position, part.Step.Forward);
        }

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            StoneArt art = Art(cast.Visuals, part.Step.Index);
            SpellFrame previous = part.Frame;
            Vector3 from = previous.Position, to = next.Position;
            float length = Vector3.Distance(from, to), start = art.Distance, finish = start + length;
            float peak = Radius * next.Size.x;
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom,
                part.Step.TargetId);
            CombatTargeting.CaptureBodies((from + to) * .5f, length * .5f + peak + 2f, enemies,
                noExclusions, art.Bodies);
            var first = Stone(from, Mathf.Min(start, Radius * previous.Size.x));
            var last = Stone(to, Mathf.Min(finish, peak));
            if (start < peak && peak < finish)
            {
                float at = (peak - start) / length;
                AbilityCapsule formed = Stone(Vector3.Lerp(from, to, at), peak);
                art.Sweep(cast, first, formed, next.Forward, 0f, at, contacts);
                if (contacts.Count == 0) art.Sweep(cast, formed, last, next.Forward, at, 1f, contacts);
            }
            else art.Sweep(cast, first, last, next.Forward, 0f, 1f, contacts);
            art.Distance = contacts.Count == 0 ? finish : start + length * contacts[0].Fraction;
            art.Radius = Mathf.Min(peak, art.Distance);
            art.Before.Clear();
            foreach (var body in art.Bodies) art.Before[body.Id] = body.Boundary;
            if (contacts.Count == 0 && next.Progress >= 1f && to.z <= .025f && art.CanRoll(to))
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Ground, (Vector2)to,
                    direction: next.Forward)));
            return SpellEventKind.None;
        }

        public override SpellVolume Measure(in SpellFrame frame)
        {
            float radius = Radius * frame.Size.x;
            return new SpellVolume(frame.Position + Vector3.forward * radius, Vector3.one * radius, frame.Forward, true);
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world && frame.Size.z > frame.ContactSize.z)
                Art(world, frame.Seed).Draw(frame, frame.Progress * ReleaseAt, false);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(frame, ReleaseAt + frame.Age, true);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || (result.Kind & (Stops | SpellEventKind.Expired)) == 0) return;
            StoneArt art = Art(world, frame.Seed);
            SpellFrame stopped = frame;
            Vector3 point = result.Point;
            Vector2 normal = result.Kind == SpellEventKind.Obstacle ? result.Direction : Vector2.zero;
            bool hit = result.Kind == SpellEventKind.Actor;
            float clock = ReleaseAt + frame.Age;
            world.KeepArt(frame.Seed, DebrisTime, age => art.Draw(stopped, clock + age, true, clock, point, normal, hit));
        }

        private static StoneArt Art(WorldSpellBrush world, int index) => world.UseArt(index,
            root => new StoneArt(root, world.Cast, unchecked((int)world.Cast.Id - index)));
    }

    private sealed class StoneArt(Transform root, WorldSpellCast owner, int seed) : IDisposable
    {
        internal SpellInstance Part;
        internal readonly List<CombatTargeting.TargetBody> Bodies = new();
        internal readonly Dictionary<long, AbilityCapsule> Before = new();
        internal float Radius, Distance;
        private RollingStoneDrawing drawing;
        private float visual;

        internal bool CanRoll(Vector2 point) => owner.Local != null ? !owner.Local.Wall(Vector2Int.FloorToInt(point)) : owner.Allows(point) &&
            IsRollingGround(World.world.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)));

        internal void Sweep(WorldSpellCast cast, in AbilityCapsule first, in AbilityCapsule last, Vector2 direction,
            float start, float end, List<SpellContact> contacts)
        {
            bool blocked = FirstBlock(World.world, cast.Order.WorldScope, cast.WorldAbility, direction, first, last,
                out float blockAt, out Vector3 wall, out Vector2 normal);
            long target = 0;
            Vector3 point = default;
            float nearest = float.PositiveInfinity;
            foreach (var body in Bodies)
            {
                AbilityCapsule current = body.Boundary;
                if (!Before.TryGetValue(body.Id, out AbilityCapsule prior)) prior = current;
                var before = prior.At(current, start);
                var after = prior.At(current, end);
                if (!AbilityPairSweep.Find(first, last, before, after, out float at, out Vector3 hit, out _) ||
                    blocked && at >= blockAt - .00001f || at > nearest || at == nearest && body.Id >= target ||
                    !cast.Allows(hit) || !cast.Allows(Vector3.Lerp(before.A, after.A, at))) continue;
                (nearest, point, target) = (at, hit, body.Id);
            }
            if (target != 0)
                contacts.Add(new SpellContact(Mathf.Lerp(start, end, nearest),
                    new SpellEvent(SpellEventKind.Actor, point, target, direction: direction)));
            else if (blocked)
                contacts.Add(new SpellContact(Mathf.Lerp(start, end, blockAt),
                    new SpellEvent(SpellEventKind.Obstacle, wall, direction: normal)));
        }

        private Vector3 SampleAt(float clock) =>
            Part.Recipe.Trajectory(Part.Step, Mathf.Clamp(clock - ReleaseAt, 0f, Part.Duration));

        internal void Draw(in SpellFrame frame, float clock, bool launched, float stopped = -1f,
            Vector3 contact = default, Vector2 normal = default, bool hit = false)
        {
            float scale = frame.Size.z / frame.ContactSize.z;
            if (drawing == null || Mathf.Abs(scale - visual) > .025f)
            {
                drawing?.Dispose();
                visual = scale;
                drawing = new RollingStoneDrawing(root, seed, new SpellAppearance(scale, 0f), SampleAt,
                    _ => Radius, _ => Distance, CanRoll);
            }
            drawing.Draw(clock, Part.Step.Origin, frame.Forward, launched, stopped, contact, normal, hit);
        }

        public void Dispose() => drawing?.Dispose();
    }
}
