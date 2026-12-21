using Cultiway.Core.Visuals.ActorActions;
using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.OrbitPlateCast;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed class OrbitPlateV4 : SpellShape, ISpellShadowArt, IWorldSpellBody, ISceneMotion, ISpellPartArt
{
    public void Bind(WorldSpellCast cast, SpellInstance part)
    {
        cast.Visuals.UseArt(part.Step.Index, root => new PlateArt(root, cast, part, part.Step.Origin,
            part.Step.Origin + Vector3.forward * .55f, 1f));
    }

    private const SpellEventKind Stop = SpellEventKind.Obstacle | SpellEventKind.Interrupted | SpellEventKind.Arrived;
    internal static SpellRecipe Recipe { get; } = new(new OrbitPlateV4())
    {
        Origin = SpellOrigins.AtSource,
        Trajectory = OrbitPath,
        Windup = ReleaseAt,
        Duration = CatchAt - ReleaseAt,
        Contact = new ContactRule(SpellEventKind.Actor | Stop, Stop),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Iron)],
    };

    private static Vector3 OrbitPath(in CastStep step, float age) => step.Origin;

    public bool CanSchedule(SpellRecipe recipe) => true;

    public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
    {
        Actor actor = cast.Caster;
        Vector3 foot = SpatialActorPose.Foot(actor);
        bool local = !part.IsFollowUp && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource && part.Recipe.Count == 1;
        float facing = actor.flip ? 1f : -1f;
        ActorActionControl stance = null;
        if (local)
        {
            stance = ActorActionControl.TryStart(actor.id);
            if (stance == null) return null;
            actor.stopMovement();
            part.MoveOrigin(foot, Vector2.right * facing);
        }
        Vector3 anchor = part.Step.Origin;
        actor.updatePos();
        Vector3 socket = actor.getThrowStartPosition();
        Vector3 hand = anchor + new Vector3(socket.x - foot.x, 0f, socket.y - foot.y - foot.z);
        part.MoveOrigin(hand, part.Step.Forward);
        var drawing = cast.Visuals.UseArt(part.Step.Index, root => new PlateArt(root, cast, part, anchor, hand, facing));
        return new Control(cast, part, drawing, stance, foot);
    }

    public Vector3 PositionAt(WorldSpellCast cast, SpellInstance part, float age, Vector3 planned) =>
        cast.Visuals.FindArt<PlateArt>(part.Step.Index)?.At(part.Recipe.Windup + age).A ?? planned;

    public override SpellVolume Measure(in SpellFrame frame) =>
        new(frame.Position, Vector3.Scale(new Vector3(.31f, .17f, .07f), frame.Size), frame.Forward, true);

    public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
    {
        if (brush is WorldSpellBrush world && world.ContinueArt<PlateArt>(frame.Seed) is { } art)
            art.Draw(frame.Progress * art.Windup);
    }

    public override void Draw(in SpellFrame frame, ISpellBrush brush)
    {
        if (brush is WorldSpellBrush world && world.ContinueArt<PlateArt>(frame.Seed) is { } art)
            art.Draw(art.Windup + frame.Age);
    }

    public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
    {
        if ((result.Kind & (Stop | SpellEventKind.Expired)) == 0 || brush is not WorldSpellBrush world ||
            world.FindArt<PlateArt>(frame.Seed) is not { } art) return;
        float at = art.End(result, art.Windup + frame.Age);
        world.KeepArt(frame.Seed, art.Settle, elapsed => art.Draw(at + elapsed));
    }

    private sealed class Control(WorldSpellCast cast, SpellInstance part, PlateArt art, ActorActionControl stance,
        Vector3 foot) : IWorldSpellControl
    {
        public bool CanRelease() => (stance == null || stance.IsHeld &&
            (cast.Foot - foot).sqrMagnitude <= .0144f) && cast.Allows(part.Step.Origin);

        public void CollectContacts(in SpellFrame next, List<SpellContact> contacts, WorldSpellBrush brush)
        {
            if (!CanRelease())
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, next.Position)));
            else art.Sweep(next, contacts);
        }

        public void Dispose() => stance?.Dispose();
    }

    private sealed class PlateArt(Transform root, WorldSpellCast cast, SpellInstance part, Vector3 anchor, Vector3 hand,
        float facing) : IDisposable
    {
        internal float Windup => part.Recipe.Windup;
        private float Orbit => Windup + part.Duration * ((OrbitAt - ReleaseAt) / (CatchAt - ReleaseAt));
        private float Return => Windup + part.Duration * ((ReturnAt - ReleaseAt) / (CatchAt - ReleaseAt));
        private float Catch => Windup + part.Duration;
        private readonly float scale = WorldSpellEffects.GroundScale(part.Frame.ContactSize);
        private readonly Vector3 pivot = anchor + Vector3.forward * Mathf.Clamp(hand.z - anchor.z, .39f, .66f);
        private readonly bool native = part.Recipe.Trajectory == (TrajectoryRule)OrbitPath &&
            part.Recipe.Swarm is not { Path.Length: > 0 } && part.Recipe.FlightRoute == SpellFlightRoute.Native;
        private readonly HashSet<long> touched = new();
        private readonly List<CombatTargeting.TargetBody> bodies = new();
        private readonly Dictionary<long, AbilityCapsule> previous = new();
        private readonly List<Contact> sparks = new();
        private OrbitPlateDrawing drawing;
        private Contact? ending;
        private bool caught;
        internal float Settle => part.Recipe.ArtScale > 1f ? .39f : OrbitPlateDrawing.Fade;

        internal AbilityCapsule At(float time)
        {
            float turn = Mathf.InverseLerp(Orbit, Return, time);
            float send = Mathf.InverseLerp(Windup, Orbit, time), fold = Mathf.InverseLerp(Return, Catch, time);
            Vector3 rim = RimAt(pivot, turn, facing, scale);
            Vector3 centre = native ? Vector3.Lerp(Vector3.Lerp(hand, rim, send), hand, fold) :
                part.PlannedAt(time - Windup);
            return PlateAt(turn, send, fold, time, Windup, facing, centre, pivot);
        }

        private bool Open(WorldTile tile) => tile?.Type is { block: false, wall: false } && tile.top_type?.wall != true &&
            tile.building?.isAlive() != true && cast.Allows(new Vector2(tile.x + .5f, tile.y + .5f));

        internal void Sweep(in SpellFrame next, List<SpellContact> results)
        {
            float fromAge = Windup + part.Frame.Age, toAge = Windup + next.Age;
            if (toAge <= fromAge) return;
            Kingdom kingdom = cast.AttackKingdom ?? cast.Caster.kingdom;
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, kingdom, cast.Order.Object?.getID() ?? 0L);
            CombatTargeting.CaptureBodies(pivot, OrbitPlateCast.Radius * scale + Vector2.Distance(pivot, next.Position),
                enemies, touched, bodies);
            int slices = Mathf.Max(1, Mathf.CeilToInt((toAge - fromAge) / ((Return - Orbit) / 12f)));
            for (int slice = 0; slice < slices; slice++)
            {
                float from = slice / (float)slices, to = (slice + 1f) / slices;
                var first = At(Mathf.Lerp(fromAge, toAge, from));
                var last = At(Mathf.Lerp(fromAge, toAge, to));
                Bounds area = AbilityContactIndex.MeasureSweep(first, last, out float speed);
                var turn = new AbilitySweepTurn(first.SweepPose, last.SweepPose);
                float stop = FirstBlock(first, last, area, World.world, Open, kingdom, cast.Caster.id, out Vector3 block, out _);
                foreach (var body in bodies)
                {
                    if (touched.Contains(body.Id)) continue;
                    AbilityCapsule older = previous.TryGetValue(body.Id, out var before) ? before : body.Boundary;
                    var old = older.At(body.Boundary, from);
                    var now = older.At(body.Boundary, to);
                    if (!area.Intersects(AbilityContactIndex.Swept(old, now)) ||
                        !AbilityPairSweep.FindMeasured(first, last, old, now, 0f, 1f, stop, speed, float.NaN,
                            out float at, out Vector3 hit, out _) || !cast.Allows(hit) ||
                        !cast.Allows(Vector3.Lerp(old.A, now.A, at))) continue;
                    float fraction = Mathf.Lerp(from, to, at);
                    Vector2 heading = first.Prism.VelocityTo(last.Prism, turn, hit, at);
                    touched.Add(body.Id);
                    sparks.Add(new Contact(body.Id, Mathf.Lerp(fromAge, toAge, fraction), hit, heading.normalized));
                    results.Add(new SpellContact(fraction, new SpellEvent(SpellEventKind.Actor, hit, body.Id, direction: heading.normalized)));
                }
                if (stop <= 1f)
                {
                    Vector2 heading = first.Prism.VelocityTo(last.Prism, turn, block, stop);
                    results.Add(new SpellContact(Mathf.Lerp(from, to, stop),
                        new SpellEvent(SpellEventKind.Obstacle, block, direction: heading.normalized)));
                    return;
                }
            }
            previous.Clear();
            foreach (var body in bodies)
                if (!touched.Contains(body.Id)) previous[body.Id] = body.Boundary;
            if (native && next.Progress >= 1f)
                results.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Arrived, hand, direction: Vector2.right * -facing)));
        }

        internal float End(in SpellEvent result, float time)
        {
            caught = result.Kind == SpellEventKind.Arrived;
            ending = new Contact(0, time, result.Point, result.DirectionOr(Vector2.right * facing));
            return time;
        }

        internal void Draw(float time)
        {
            drawing ??= new OrbitPlateDrawing(root, anchor, unchecked((int)cast.Id + part.Step.Index),
                OrbitRadius * scale, Windup, Orbit, Return, Catch, facing, scale,
                new SpellAppearance(part.Recipe.ArtScale, part.Recipe.GrowthSeconds));
            drawing.Draw(ending.HasValue ? default : At(time), time, ending, caught, sparks);
        }

        public void Dispose() => drawing?.Dispose();
    }
}
