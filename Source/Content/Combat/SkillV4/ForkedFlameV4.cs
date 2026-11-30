using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.ForkedFlameCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class ForkedFlameV4
{
    private const SpellEventKind Stops = SpellEventKind.Expired | SpellEventKind.Interrupted;

    internal static SpellRecipe Recipe { get; } = new(new ForkShape())
    {
        Origin = SpellOrigins.AtSource,
        Windup = ReleaseAt,
        Duration = .01f,
        AfterTravel = RecoverAt - ReleaseAt + .025f,
        Contact = new ContactRule(SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Arrived | Stops, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Fire)],
    };

    private sealed class ForkShape : SpellShape, IWorldSpellBody, IWorldSpellLaunch
    {
        public bool CanSchedule(SpellRecipe recipe) => true;

        public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
        {
            FireArt art = Art(cast.Visuals, part.Step.Index);
            art.Axis = part.Step.Forward;
            Actor actor = cast.Caster;
            Vector3 foot = SpatialActorPose.Foot(actor);
            BodyControlLease stance = null;
            if (!part.IsFollowUp && part.Recipe.Count == 1 && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource)
            {
                stance = BodyControlState.TryAcquire(actor.id, BodyOccupancy.Stance, part.Step.Forward);
                if (stance == null) return null;
                actor.stopMovement();
            }
            return new FireControl(cast, part, art, stance, foot);
        }

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource)
                part.MoveOrigin(SpatialActorPose.Foot(cast.Caster), part.Step.Forward);
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(new Vector3(.33f, .35f, .23f), frame.Size), frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Prepare(frame, frame.Progress * ReleaseAt);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            FireArt art = Art(world, frame.Seed);
            if (frame.LandedAge >= 0f) art.DrawAt(ReleaseAt + frame.LandedAge);
            else art.Prepare(frame, ReleaseAt - .001f);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || result.Kind != SpellEventKind.Expired) return;
            FireArt art = Art(world, frame.Seed);
            float local = ReleaseAt + Mathf.Max(0f, frame.LandedAge);
            world.KeepArt(frame.Seed, art.Linger - local, elapsed => art.DrawAt(local + elapsed));
        }

        private static FireArt Art(WorldSpellBrush world, int index) =>
            world.UseArt(index, root => new FireArt(root, world.Cast, unchecked((int)world.Cast.Id - index)));
    }

    private sealed class FireControl(WorldSpellCast cast, SpellInstance part, FireArt art, BodyControlLease stance,
        Vector3 foot) : IWorldSpellControl
    {
        private bool Stable => stance == null || stance.IsHeld &&
            (SpatialActorPose.Foot(cast.Caster) - foot).sqrMagnitude <= .0225f;
        public bool CanRelease() => Stable && cast.Allows(part.Step.Origin) && cast.Allows(part.Step.Aim);

        public bool PaintBody(Actor actor, SpriteRenderer renderer, float elapsed)
        {
            if (actor != cast.Caster || stance?.IsHeld != true) return false;
            Vector2 axis = part.Step.Forward;
            bool right = Mathf.Abs(axis.x) > .01f ? axis.x > 0f : actor.flip;
            return PaintPose(renderer, axis, right, elapsed - (part.Step.Start - part.Recipe.Windup));
        }

        public void CollectContacts(in SpellFrame next, List<SpellContact> contacts, WorldSpellBrush brush)
        {
            if (!Stable || !cast.Allows(next.Position))
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, part.Frame.Position)));
            else if (next.LandedAge >= 0f) art.Sweep(next, contacts);
        }

        public void Dispose() => stance?.Dispose();
    }

    private sealed class FireArt(Transform root, WorldSpellCast cast, int seed) : IDisposable
    {
        internal Vector2 Axis;
        private Branch[] branches;
        private readonly List<CombatTargeting.TargetBody> bodies = new();
        private readonly Dictionary<long, AbilityCapsule> previous = new();
        private readonly Dictionary<long, (float Fraction, Meeting Meeting)> found = new();
        private readonly HashSet<long> touched = new();
        private readonly List<Meeting> sparks = new();
        private ForkedFlameDrawing drawing;
        private Vector3 foot;
        private float time = ReleaseAt;
        internal float Linger => Mathf.Max(branches[0].StopAt, branches[1].StopAt) + drawing.TailTime;

        private WorldTile Tile(Vector2 point) => World.world.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        private bool Allowed(WorldTile tile) => tile != null &&
            cast.Order.WorldScope?.Allows(cast.WorldAbility, tile) != false;

        private void Place(in SpellFrame frame)
        {
            foot = frame.Position;
            branches ??= CreateBranches(Axis);
            float scale = frame.Size.z / frame.ContactSize.z;
            drawing ??= new ForkedFlameDrawing(root, foot, Axis, seed, new SpellAppearance(scale, .28f), false,
                WorldSpellEffects.GroundScale(frame.ContactSize));
            drawing.Place(foot, true);
        }

        internal void Prepare(in SpellFrame frame, float age)
        {
            Place(frame);
            float extent = WorldSpellEffects.GroundScale(frame.ContactSize);
            float reach = ForkedFlameCast.Range * extent, radius = Radius * extent;
            Kingdom kingdom = cast.AttackKingdom ?? cast.Caster.kingdom;
            foreach (Branch branch in branches)
                branch.PreviewReach = FirstObstruction(foot, branch.Axis, reach - radius, radius, World.world,
                    kingdom, cast.Caster.id, Allowed, out _, out _, out float end) ? EdgeAt(end, radius) : reach;
            DrawAt(age);
        }

        internal void Sweep(in SpellFrame frame, List<SpellContact> contacts)
        {
            Place(frame);
            float present = ReleaseAt + frame.LandedAge;
            float scale = WorldSpellEffects.GroundScale(frame.ContactSize);
            float reach = ForkedFlameCast.Range * scale, radius = Radius * scale;
            Kingdom kingdom = cast.AttackKingdom ?? cast.Caster.kingdom;
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, kingdom);
            CombatTargeting.CaptureBodies(foot, reach, enemies, touched, bodies);
            found.Clear();
            foreach (Branch branch in branches)
            {
                if (!float.IsPositiveInfinity(branch.StopAt)) continue;
                float end = Mathf.Min(present, branch.ReachAt);
                float first = branch.TipAt(time, reach, radius), last = branch.TipAt(end, reach, radius);
                bool blocked = FirstObstruction(foot, branch.Axis, last, radius, World.world, kingdom, cast.Caster.id,
                    Allowed, out Vector3 stop, out string phase, out float limit);
                float cut = blocked ? Mathf.InverseLerp(first, last, limit) : float.PositiveInfinity;
                branch.Reach = blocked ? EdgeAt(limit, radius) : last + radius;
                if (blocked || end >= branch.ReachAt)
                {
                    branch.StopAt = blocked ? Mathf.Lerp(time, end, cut) : end;
                    branch.Clipped = blocked;
                    Vector3 point = blocked ? stop : At(foot, branch.Axis, reach);
                    if (blocked) sparks.Add(new Meeting(branch.StopAt, point, branch.Axis, 0, phase));
                    contacts.Add(new SpellContact(Mathf.InverseLerp(time, present, branch.StopAt),
                        new SpellEvent(blocked ? SpellEventKind.Obstacle : SpellEventKind.Arrived, point, direction: branch.Axis)));
                }
                if (cut <= 0f) continue;
                var from = Shape(foot, branch.Axis, first, radius);
                var to = Shape(foot, branch.Axis, last, radius);
                Bounds bounds = AbilityContactIndex.Swept(from, to);
                foreach (var body in bodies)
                {
                    AbilityCapsule old = previous.TryGetValue(body.Id, out AbilityCapsule prior) ? prior : body.Boundary;
                    AbilityCapsule after = old.At(body.Boundary, Mathf.InverseLerp(time, present, end));
                    if (!bounds.Intersects(AbilityContactIndex.Swept(old, after)) ||
                        !AbilityPairSweep.FindWithin(from, to, old, after, 0f, 1f, cut, out float at, out Vector3 hit, out _) ||
                        !Allowed(Tile(hit)) || !Allowed(Tile(Vector3.Lerp(old.A, after.A, at)))) continue;
                    float clock = Mathf.Lerp(time, end, at), fraction = Mathf.InverseLerp(time, present, clock);
                    if (found.TryGetValue(body.Id, out var priorHit) && priorHit.Fraction <= fraction) continue;
                    found[body.Id] = (fraction, new Meeting(clock, hit, branch.Axis, body.Id));
                }
            }
            foreach (var pair in found.Values)
            {
                var hit = pair.Meeting;
                touched.Add(hit.Target);
                sparks.Add(hit);
                contacts.Add(new SpellContact(pair.Fraction,
                    new SpellEvent(SpellEventKind.Actor, hit.Point, hit.Target, direction: hit.Axis)));
            }
            previous.Clear();
            foreach (var body in bodies)
                if (!touched.Contains(body.Id)) previous[body.Id] = body.Boundary;
            time = present;
        }

        internal void DrawAt(float age) => drawing.Draw(branches, sparks, age);
        public void Dispose() => drawing?.Dispose();
    }
}
