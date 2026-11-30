using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using Friflo.Engine.ECS;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.VenomDartCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class VenomDartV4
{
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Blocked |
        SpellEventKind.Arrived;
    private static readonly ConditionalWeakTable<SpellInstance, Flight> flights = new();
    private static readonly HashSet<long> noExclusions = new();

    internal static SpellRecipe Recipe { get; } = new(new DartShape())
    {
        Origin = FromHand,
        Trajectory = Fly,
        Windup = ReleaseAt,
        Duration = ReachAt - ReleaseAt,
        Contact = new ContactRule(Stops, Stops),
        Effects =
        [
            WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Poison),
            new(SpellEventKind.Damage, PoisonAfterDamage, SpellRepeat.OncePerPart, emits: SpellEventKind.StatusApplied),
        ],
    };

    private static Vector3 FromHand(in CastAim aim, Vector3 slot) =>
        aim.Source + (Vector3)(aim.Forward * LaunchLead) + Vector3.forward * .45f;

    private static Vector3 Fly(in CastStep step, float age) => step.Origin + (Vector3)(step.Forward * (age * Speed));

    private static void PoisonAfterDamage(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        Actor victim = World.world.units.get(hit.Target);
        if (victim?.data == null || !cast.Allows(victim.current_position) ||
            !flights.TryGetValue(context.Part, out Flight flight)) return;
        GetHitEvent attack = flight.Attack;
        Actor owner = attack.AttackerIsActor ? World.world.units.get(attack.AttackerID) : null;
        Entity poison = ApplyPoison(victim, owner, attack.AttackerPowerLevel ?? 0f);
        if (poison.IsNull) return;
        var art = cast.Visuals.FindArt<DartArt>(context.Part.Step.Index);
        if (art != null)
        {
            art.PoisonTarget = hit.Target;
            art.Poison = poison;
            art.PoisonAt = World.world.getCurWorldTime();
        }
        context.Emit(new SpellEvent(SpellEventKind.StatusApplied, hit.Point, hit.Target,
            poison.GetComponent<AliveTimeLimit>().value, hit.Direction));
    }

    private sealed class Flight
    {
        internal GetHitEvent Attack;
        internal readonly List<CombatTargeting.TargetBody> Bodies = new();
        internal readonly Dictionary<long, AbilityCapsule> Before = new();
    }

    private sealed class DartShape : SpellShape, IWorldSpellLaunch, IWorldSpellContacts, IWorldSpellPose
    {
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            Art(cast.Visuals, part.Step.Index).Part = part;
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)FromHand)
                part.MoveOrigin(LaunchCentre(cast.Caster, part.Step.Forward), part.Step.Forward);
        }

        public bool PaintCaster(Actor caster, SpriteRenderer renderer, Vector2 forward, float elapsed) =>
            VenomDartDrawing.PaintCaster(caster, renderer, forward, elapsed);

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            Flight flight = flights.GetValue(part, _ => new Flight
            {
                Attack = CombatDamageEffects.PrepareDamage(cast.Caster, BaseDamage * cast.EffectScale,
                    ElementComposition.Static.Poison, damageOrigin: cast.OriginFor(part)),
            });
            SpellFrame previous = part.Frame;
            Vector3 from = previous.Position, to = next.Position;
            float radius = HeadRadius * next.Size.x;
            var first = new AbilityCapsule(0, from, from, HeadRadius * previous.Size.x, null);
            var last = new AbilityCapsule(0, to, to, radius, null);
            float nearest = FirstWall(World.world, cast.Order.WorldScope, cast.WorldAbility, next.Forward, first, last,
                out Vector3 point, out Vector3 normal);
            Kingdom kingdom = cast.AttackKingdom ?? cast.Caster.kingdom;
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, kingdom, part.Step.TargetId);
            Vector2 centre = (from + to) * .5f;
            CombatTargeting.CaptureBodies(centre, Vector2.Distance(from, to) * .5f + radius + 2f, enemies,
                noExclusions, flight.Bodies);
            long actor = 0;
            foreach (var body in flight.Bodies)
            {
                AbilityCapsule after = body.Boundary;
                if (!flight.Before.TryGetValue(body.Id, out AbilityCapsule before)) before = after;
                if (!AbilityPairSweep.Find(first, last, before, after, out float at, out Vector3 touch, out _) ||
                    at > nearest || at == nearest && (actor == 0 || body.Id >= actor) ||
                    !cast.Allows(touch) || !cast.Allows(Vector3.Lerp(before.A, after.A, at))) continue;
                nearest = at;
                point = touch;
                actor = body.Id;
            }
            Vector3 limit = Vector3.Lerp(from, to, Mathf.Min(1f, nearest));
            if (ConstructedAbilityService.InterceptFireOrb(from, limit, radius, kingdom, cast.Caster.id,
                    flight.Attack.Damage, false, out var barrier, out Vector3 orbit))
            {
                Vector3 intercepted = barrier?.Centre ?? orbit;
                Vector3 travel = to - from;
                float at = travel.sqrMagnitude > 1e-8f
                    ? Mathf.Clamp01(Vector3.Dot(intercepted - from, travel) / travel.sqrMagnitude) : 0f;
                Vector2 direction = barrier == null ? next.Forward : -(Vector2)barrier.Normal;
                contacts.Add(new SpellContact(at, new SpellEvent(SpellEventKind.Blocked, barrier?.Point ?? orbit,
                    direction: direction)));
            }
            else if (actor != 0)
                contacts.Add(new SpellContact(nearest, new SpellEvent(SpellEventKind.Actor, point, actor,
                    direction: next.Forward)));
            else if (nearest <= 1f)
                contacts.Add(new SpellContact(nearest, new SpellEvent(SpellEventKind.Obstacle, point,
                    direction: normal)));
            else if (next.Age >= part.Duration)
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Arrived,
                    to + (Vector3)(next.Forward * radius), direction: next.Forward)));
            flight.Before.Clear();
            foreach (var body in flight.Bodies) flight.Before[body.Id] = body.Boundary;
            return SpellEventKind.None;
        }

        public override SpellVolume Measure(in SpellFrame frame)
        {
            Vector3 half = new(HeadRadius * frame.Size.x, DartLength * .5f * frame.Size.y, HeadRadius * frame.Size.z);
            return new SpellVolume(frame.Position - (Vector3)(frame.Forward * half.y), half, frame.Forward, false);
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) =>
            DrawFlight(frame, brush, ReleaseAt * frame.Progress, false);

        public override void Draw(in SpellFrame frame, ISpellBrush brush) =>
            DrawFlight(frame, brush, ReleaseAt + frame.Age, true);

        private static void DrawFlight(in SpellFrame frame, ISpellBrush brush, float clock, bool released)
        {
            if (brush is not WorldSpellBrush world) return;
            DartArt art = Art(world, frame.Seed);
            art.Use(frame).Draw(clock, frame.Position, art.Part.Step.Origin, frame.Forward, FlightEnd.Flying,
                0f, default, released, frame.ContactSize.x);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || (result.Kind & (Stops | SpellEventKind.Expired)) == 0 ||
                result.Kind == SpellEventKind.Blocked && result.Target != 0) return;
            DartArt art = Art(world, frame.Seed);
            VenomDartDrawing drawing = art.Use(frame);
            FlightEnd end = result.Kind switch
            {
                SpellEventKind.Actor => FlightEnd.Enemy,
                SpellEventKind.Blocked or SpellEventKind.Obstacle => FlightEnd.Blocked,
                _ => FlightEnd.Missed,
            };
            Vector3 point = result.Point, origin = art.Part.Step.Origin, normal = (Vector3)result.Direction;
            Vector2 forward = frame.Forward;
            float scale = frame.ContactSize.x, clock = ReleaseAt + frame.Age;
            float fade = frame.Size.z > frame.ContactSize.z ? VenomDartDrawing.GrandFade :
                end == FlightEnd.Enemy ? CueTime + .06f : end == FlightEnd.Blocked ? ImpactTime : MissTime;
            world.KeepArt(frame.Seed, fade, age =>
            {
                drawing.Draw(clock + age, point, origin, forward, end, clock, normal, true, scale);
                if (art.PoisonTarget != 0)
                    drawing.DrawPoisonCue((float)(World.world.getCurWorldTime() - art.PoisonAt),
                        World.world.units.get(art.PoisonTarget), art.Poison, forward);
            });
        }

        private static DartArt Art(WorldSpellBrush world, int index) =>
            world.UseArt(index, root => new DartArt(root));
    }

    private sealed class DartArt(Transform root) : IDisposable
    {
        internal SpellInstance Part;
        internal long PoisonTarget;
        internal Entity Poison;
        internal double PoisonAt;
        private float visual;
        private VenomDartDrawing drawing;

        internal VenomDartDrawing Use(in SpellFrame frame)
        {
            float scale = frame.Size.z / frame.ContactSize.z;
            if (drawing == null || Mathf.Abs(scale - visual) > .025f)
            {
                drawing?.Dispose();
                visual = scale;
                drawing = new VenomDartDrawing(root, new SpellAppearance(scale, 0f));
            }
            return drawing;
        }

        public void Dispose() => drawing?.Dispose();
    }
}
