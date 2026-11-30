using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.CrawlingBoltCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class CrawlingBoltV4
{
    private const SpellEventKind Stops = SpellEventKind.Arrived | SpellEventKind.Obstacle | SpellEventKind.Interrupted;

    internal static SpellRecipe Recipe { get; } = new(new BoltShape())
    {
        Origin = FromFoot,
        Windup = ReleaseAt,
        Duration = .01f,
        AfterTravel = .56f,
        Contact = new ContactRule(Stops | SpellEventKind.Actor, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Lightning)],
    };

    private static Vector3 FromFoot(in CastAim aim, Vector3 slot) => (Vector2)aim.Source;

    private sealed class BoltShape : SpellShape, IWorldSpellLaunch, IWorldSpellContacts, IWorldSpellPose
    {
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            Art(cast.Visuals, part.Step.Index).Forward = part.Step.Forward;
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)FromFoot)
                part.MoveOrigin(cast.Caster.current_position, part.Step.Forward);
        }

        public bool PaintCaster(Actor caster, SpriteRenderer renderer, Vector2 forward, float elapsed) =>
            CrawlingBoltCast.PaintCaster(caster, renderer, forward, elapsed);

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (next.LandedAge < 0f) return SpellEventKind.None;
            BoltArt art = Art(cast.Visuals, part.Step.Index);
            if (!art.Placed && (next.Position.z > .035f || !art.Open(next.Position)))
            {
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Interrupted, next.Position)));
                return SpellEventKind.None;
            }
            art.Advance(next, contacts);
            return SpellEventKind.None;
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.one * (HalfWidth * frame.Size.x), frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) => Draw(frame, brush);

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(frame);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            BoltArt art = Art(world, frame.Seed);
            if (result.Kind is SpellEventKind.Damage or SpellEventKind.Blocked)
                art.Flashes.Add((result.Point, result.Direction, art.Clock, result.Kind == SpellEventKind.Damage));
            if (result.Kind is SpellEventKind.Arrived or SpellEventKind.Obstacle)
            {
                SpellFrame stopped = frame;
                float keep = frame.Size.z > frame.ContactSize.z ? CrawlingBoltDrawing.GrandTrailLife : TrailLife;
                world.KeepArt(frame.Seed, keep, age => art.Draw(stopped, age));
            }
        }

        private static BoltArt Art(WorldSpellBrush world, int index) => world.UseArt(index,
            root => new BoltArt(root, world.Cast, unchecked((int)world.Cast.Id * 197 - index)));
    }

    private sealed class BoltArt(Transform root, WorldSpellCast cast, int seed) : IDisposable
    {
        internal Vector2 Forward;
        internal bool Placed;
        internal float Clock = ReleaseAt;
        internal readonly List<(Vector3 Point, Vector2 Direction, float At, bool Hurt)> Flashes = new();
        private readonly CrawlingBoltPath path = new();
        private readonly List<CombatTargeting.TargetBody> bodies = new();
        private readonly Dictionary<long, AbilityCapsule> before = new();
        private readonly HashSet<long> touched = new();
        private readonly ConstructionWorldScope scope = cast.Order.WorldScope is { } original
            ? new ConstructionWorldScope(original.IsValid, (_, tile) => original.Allows(cast.WorldAbility, tile)) : null;
        private CrawlingBoltDrawing drawing;
        private Vector2 origin;
        private int segment;
        private float stopAt = -1f;

        internal bool Open(Vector2 point) => OpenAt(World.world, scope, point);

        internal void Advance(in SpellFrame frame, List<SpellContact> contacts)
        {
            if (stopAt >= 0f) return;
            if (!Placed)
            {
                origin = frame.Position;
                path.Set(origin, Forward, seed, frame.Size.x, frame.Size.y);
                Placed = true;
            }
            float until = ReleaseAt + frame.LandedAge;
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom);
            CombatTargeting.CaptureBodies(origin, CrawlingBoltCast.Range * frame.Size.y, enemies, touched, bodies);
            float from = Clock;
            while (from < until && stopAt < 0f)
            {
                float knot = path.KnotTime(segment + 1);
                float to = Mathf.Min(until, knot);
                Sweep(from, to, until, contacts);
                from = to;
                if (stopAt >= 0f || to < knot) break;
                if (++segment != CrawlingBoltPath.Segments) continue;
                stopAt = path.EndAt;
                contacts.Add(new SpellContact(Mathf.InverseLerp(Clock, until, to),
                    new SpellEvent(SpellEventKind.Arrived, path.End, direction: Forward)));
            }
            Clock = until;
            before.Clear();
            foreach (var body in bodies)
                if (!touched.Contains(body.Id)) before[body.Id] = body.Boundary;
        }

        private void Sweep(float from, float to, float until, List<SpellContact> contacts)
        {
            var start = path.Sample(segment, from);
            var end = path.Sample(segment, to);
            AbilityCapsule first = Front(start.Point, start.Width), last = Front(end.Point, end.Width);
            float block = FirstBlock(World.world, scope, first, last, out Vector2 wall);
            float beginFrame = Mathf.InverseLerp(Clock, until, from), endFrame = Mathf.InverseLerp(Clock, until, to);
            Vector2 direction = (end.Point - start.Point).normalized;
            foreach (var body in bodies)
            {
                if (touched.Contains(body.Id)) continue;
                AbilityCapsule current = body.Boundary;
                if (!before.TryGetValue(body.Id, out AbilityCapsule previous)) previous = current;
                AbilityCapsule early = previous.At(current, beginFrame), late = previous.At(current, endFrame);
                if (FindBody(World.world, scope, first, last, early, late, block, out float fraction, out Vector3 point) &&
                    touched.Add(body.Id))
                    contacts.Add(new SpellContact(Mathf.Lerp(beginFrame, endFrame, fraction),
                        new SpellEvent(SpellEventKind.Actor, point, body.Id, direction: direction)));
            }
            if (block > 1f) return;
            stopAt = Mathf.Lerp(from, to, block);
            contacts.Add(new SpellContact(Mathf.Lerp(beginFrame, endFrame, block),
                new SpellEvent(SpellEventKind.Obstacle, wall, direction: direction)));
        }

        internal void Draw(in SpellFrame frame, float after = 0f)
        {
            drawing ??= new CrawlingBoltDrawing(root, Open, seed, frame.ContactSize.y,
                new SpellAppearance(frame.Size.z / frame.ContactSize.z, 0f));
            drawing.Draw(path, Placed ? origin : frame.Position, Forward,
                Placed ? Clock + after : Mathf.Min(frame.Age, ReleaseAt), stopAt, Placed, Flashes,
                Placed ? 0f : frame.Position.z);
        }

        public void Dispose() => drawing?.Dispose();
    }
}
