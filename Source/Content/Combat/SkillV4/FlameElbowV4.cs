using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.FlameElbowCast;
using FlameContact = Cultiway.Content.Combat.BasicSpells.FlameElbowCast.Contact;
using FlameEnd = Cultiway.Content.Combat.BasicSpells.FlameElbowCast.End;

namespace Cultiway.Content.Combat.SkillV4;

internal static class FlameElbowV4
{
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Interrupted |
        SpellEventKind.Expired;
    private static readonly float[] beats = [ReleaseAt, PinchAt, TurnAt, LeaveAt, ReachAt];
    private static readonly HashSet<long> noExclusions = new();

    internal static SpellRecipe Recipe { get; } = new(new ElbowShape())
    {
        Origin = AtMouth,
        Windup = ReleaseAt,
        Duration = .01f,
        AfterTravel = ReachAt - ReleaseAt + .012f,
        Contact = new ContactRule(Stops | SpellEventKind.Ground, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Fire)],
    };

    private static Vector3 AtMouth(in CastAim aim, Vector3 slot) =>
        aim.Source + (Vector3)(aim.Forward * Lead) + Vector3.forward * Lift;

    private sealed class ElbowShape : SpellShape, IWorldSpellLaunch, ISceneContacts, ISpellPartArt, IStrikeReach
    {
        public (float Min, float Max) StraightReach(Vector3 size)
        {
            float scale = WorldSpellEffects.GroundScale(size);
            return (0f, Lead + InboundReach * ScaleRoute(scale) + ScaleRadius(scale));
        }

        public void Bind(WorldSpellCast cast, SpellInstance part)
        {
            Art(cast.Visuals, part.Step.Index).Inbound = part.Step.Forward;
        }

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            ElbowArt art = Art(cast.Visuals, part.Step.Index);
            art.Inbound = part.Step.Forward;
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtMouth)
                part.MoveOrigin(cast.Foot + (Vector3)(part.Step.Forward * Lead) +
                    Vector3.forward * Lift, part.Step.Forward);
        }

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (next.LandedAge < 0f) return SpellEventKind.None;
            Art(cast.Visuals, part.Step.Index).Advance(next, contacts);
            return SpellEventKind.None;
        }

        public override SpellVolume Measure(in SpellFrame frame) => new(frame.Position,
            Vector3.one * ScaleRadius(WorldSpellEffects.GroundScale(frame.Size)), frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(frame, frame.Progress * ReleaseAt);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(frame, ReleaseAt - .004f);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || (result.Kind & Stops) == 0 ||
                result.Kind == SpellEventKind.Interrupted) return;
            ElbowArt art = Art(world, frame.Seed);
            SpellFrame stopped = frame;
            float keep = frame.Size.z > frame.ContactSize.z ? GrandFall : Fade;
            world.KeepArt(frame.Seed, keep, age => art.Draw(stopped, ReleaseAt, age));
        }

        private static ElbowArt Art(WorldSpellBrush world, int index) => world.UseArt(index,
            root => new ElbowArt(root, world.Cast, unchecked((int)world.Cast.Id - index)));
    }

    private sealed class ElbowArt(Transform root, WorldSpellCast cast, int seed) : IDisposable
    {
        internal Vector2 Inbound;
        private Vector2 outbound;
        private Vector2 Direction => clock < TurnAt ? Inbound : outbound;
        private Vector3 mouth, elbow, end;
        private readonly AbilityCapsule[] keyPoses = new AbilityCapsule[beats.Length];
        private AbilityCapsule flame;
        private FlameContact stop;
        private float clock = ReleaseAt, stoppedAt = float.PositiveInfinity;
        private int section;
        private bool placed;
        private readonly ConstructionWorldScope scope = cast.Order.WorldScope is { } original
            ? new ConstructionWorldScope(original.IsValid, (_, tile) => original.Allows(cast.WorldAbility, tile)) : null;
        private readonly List<CombatTargeting.TargetBody> bodies = new();
        private readonly Dictionary<long, AbilityCapsule> before = new();
        private FlameElbowDrawing drawing;

        private void Place(Vector3 position, float scale)
        {
            placed = true;
            mouth = position + Vector3.forward * (position.z <= .035f ? Lift : 0f);
            outbound = TurnDirection(Inbound, cast.FacingRight);
            float distance = ScaleRoute(scale), radius = ScaleRadius(scale);
            elbow = mouth + (Vector3)(Inbound * InboundReach * distance);
            end = elbow + (Vector3)(outbound * OutboundReach * distance);
            Vector3 pinch = Vector3.Lerp(mouth, elbow, Mathf.InverseLerp(ReleaseAt, TurnAt, PinchAt));
            keyPoses[0] = flame = new AbilityCapsule(0, mouth, mouth, radius, null);
            keyPoses[1] = new AbilityCapsule(0, pinch, pinch - (Vector3)(Inbound * (.35f * scale)), radius, null);
            keyPoses[2] = keyPoses[3] = new AbilityCapsule(0, elbow, elbow, radius, null);
            keyPoses[4] = new AbilityCapsule(0, end, end - (Vector3)(outbound * (.39f * scale)), radius, null);
        }

        internal void Advance(in SpellFrame frame, List<SpellContact> contacts)
        {
            float scale = WorldSpellEffects.GroundScale(frame.Size);
            if (!placed) Place(frame.Position, scale);
            float until = Mathf.Min(ReachAt, ReleaseAt + frame.LandedAge);
            cast.CaptureBodies(mouth, FlameElbowCast.Range * Mathf.Max(1f, ScaleRoute(scale)), noExclusions, bodies);
            float from = clock;
            while (from < until && float.IsPositiveInfinity(stoppedAt))
            {
                float at = Mathf.Min(until, beats[section + 1]);
                Sweep(from, at, until, contacts);
                from = at;
                if (!float.IsPositiveInfinity(stoppedAt) || at < beats[section + 1]) break;
                if (++section == beats.Length - 1)
                {
                    stoppedAt = at;
                    stop = new FlameContact(1f, end, default, FlameEnd.Range);
                    bool dry = cast.Local is { } scene ? !scene.Wet(Vector2Int.FloorToInt(end)) :
                        World.world.GetTile(Mathf.FloorToInt(end.x), Mathf.FloorToInt(end.y))?.Type is { liquid: false, lava: false };
                    if (end.z <= .76f && cast.Allows(end) && dry)
                        contacts.Add(new SpellContact(1f,
                            new SpellEvent(SpellEventKind.Ground, (Vector2)end, direction: outbound)));
                    contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Expired, end, direction: outbound)));
                }
            }
            clock = float.IsPositiveInfinity(stoppedAt) ? until : stoppedAt;
            before.Clear();
            foreach (var body in bodies) before[body.Id] = body.Boundary;
        }

        private AbilityCapsule Sample(float at) => keyPoses[section].At(keyPoses[section + 1],
            Mathf.InverseLerp(beats[section], beats[section + 1], at));

        private void Sweep(float start, float finish, float until, List<SpellContact> contacts)
        {
            AbilityCapsule from = Sample(start), to = Sample(finish);
            Bounds bounds = AbilityContactIndex.Swept(from, to);
            Kingdom kingdom = cast.AttackKingdom ?? cast.Caster?.kingdom;
            FlameContact hit = cast.Local == null ? FirstObstruction(World.world, scope, kingdom, cast.Caster.id, from, to, bounds)
                : new FlameContact(float.PositiveInfinity, default, default, FlameEnd.Open);
            if (cast.Local == null && WorldSpellCast.FindBarrier(cast.Caster, cast.Caster.id, kingdom, from.A, to.A, to.Radius, out var barrier) &&
                barrier.Fraction < hit.Fraction)
                hit = new FlameContact(barrier.Fraction, barrier.Point, to.A - from.A, FlameEnd.Barrier);
            float begin = Mathf.InverseLerp(clock, until, start), end = Mathf.InverseLerp(clock, until, finish);
            foreach (var body in bodies)
            {
                if (!before.TryGetValue(body.Id, out AbilityCapsule previous)) previous = body.Boundary;
                AbilityCapsule early = previous.At(body.Boundary, begin), late = previous.At(body.Boundary, end);
                if (!bounds.Intersects(AbilityContactIndex.Swept(early, late)) ||
                    !AbilityPairSweep.Find(from, to, early, late, out float at, out Vector3 point, out Vector3 normal) ||
                    at > hit.Fraction || at == hit.Fraction && (hit.Kind != FlameEnd.Enemy || body.Id >= hit.Target) ||
                    !cast.Allows(point) || !cast.Allows(Vector3.Lerp(early.A, late.A, at))) continue;
                hit = new FlameContact(at, point, normal, FlameEnd.Enemy, body.Id);
            }
            flame = hit.Kind == FlameEnd.Open ? to : from.At(to, hit.Fraction);
            if (hit.Kind == FlameEnd.Open) return;
            stop = hit;
            stoppedAt = Mathf.Lerp(start, finish, hit.Fraction);
            contacts.Add(new SpellContact(Mathf.Lerp(begin, end, hit.Fraction),
                new SpellEvent(hit.Kind == FlameEnd.Enemy ? SpellEventKind.Actor : SpellEventKind.Obstacle,
                    hit.Point, hit.Target, direction: section >= 2 ? outbound : Inbound)));
        }

        internal void Draw(in SpellFrame frame, float gather, float after = 0f)
        {
            Vector2 anchor = placed ? mouth : (Vector2)frame.Position + Vector2.up * frame.Position.z;
            drawing ??= new FlameElbowDrawing(root, anchor, seed, new SpellAppearance(frame.Size.z / frame.ContactSize.z, 0f),
                WorldSpellEffects.GroundScale(frame.ContactSize));
            drawing.Place(anchor);
            if (!placed) drawing.Draw(frame.Position, default, Inbound, Inbound, default, false, default,
                float.PositiveInfinity, Mathf.Min(ReleaseAt - .001f, gather));
            else drawing.Draw(mouth, elbow, Inbound, Direction, flame, clock >= TurnAt, stop, stoppedAt, clock + after);
        }

        public void Dispose() => drawing?.Dispose();
    }
}
