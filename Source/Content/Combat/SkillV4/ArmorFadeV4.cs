using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>蚀甲的薄影只认所选人物，破甲跟随真正附上的状态而收去。</summary>
internal static class ArmorFadeV4
{
    private const float Flight = ArmorFadeCast.ContactAt - ArmorFadeCast.LiftAt;
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Interrupted;
    private static readonly ConditionalWeakTable<WorldSpellCast, Dictionary<int, Person>> targets = new();

    internal static SpellRecipe Recipe { get; } = new(new FadeShape())
    {
        Origin = AtTarget,
        Windup = ArmorFadeCast.LiftAt,
        Trajectory = FollowFoot,
        Duration = Flight,
        Contact = new ContactRule(Stops, Stops),
        Effects = [new(SpellEventKind.Actor, BreakArmor, SpellRepeat.OncePerPart, emits: SpellEventKind.StatusApplied)],
    };

    private static Vector3 AtTarget(in CastAim aim, Vector3 slot) => slot;

    private static Vector3 FollowFoot(in CastStep step, float age) =>
        World.world.units.get(step.TargetId) is { data: not null } actor ? SpatialActorPose.Foot(actor) : step.Origin;

    private static Person Find(WorldSpellCast world, int seed) =>
        targets.TryGetValue(world, out var slots) && slots.TryGetValue(seed, out Person person) ? person : null;

    private static void BreakArmor(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        Person person = Find(world, context.Part.Frame.Seed);
        if (person?.StillHere != true || !person.CanTarget(world) || !world.Allows(context.Result.Point)) return;
        var caster = world.Caster.GetExtend();
        float duration = ArmorFadeCast.Duration * SkillCasterContextService.Resolve(caster).EffectScale;
        Entity applied = CombatStatusEffects.ApplyConfirmedStatus(person.Actor, StatusEffects.ArmorBreak,
            duration, world.Caster, caster.GetPowerLevel());
        if (applied.IsNull || applied.Tags.Has<TagRecycle>() ||
            !CombatStatusEffects.TryGetStatus(person.Actor, StatusEffects.ArmorBreak, world.Caster, out Entity current) ||
            current != applied) return;
        person.Applied = applied;
        context.Emit(new SpellEvent(SpellEventKind.StatusApplied, SpatialActorPose.Foot(person.Actor),
            person.Actor.id, applied.GetComponent<AliveTimeLimit>().value, context.Result.Direction));
    }

    private sealed class Person(Actor actor, Actor caster)
    {
        private readonly ActorData data = actor.data;
        internal Actor Actor { get; } = actor;
        internal bool StillHere => Actor.data == data && Actor.isAlive() && !Actor.isRekt();
        internal readonly float Side = Mathf.Sign(Mathf.Abs(caster.current_position.x - actor.current_position.x) > .01f
            ? caster.current_position.x - actor.current_position.x : actor.flip ? 1f : -1f);
        internal AbilityCapsule Body = ReadBody(actor);
        internal Entity Applied;

        internal bool CanTarget(WorldSpellCast world) => StillHere &&
            ArmorFadeCast.CanTarget(world.Caster, new ActiveAbilityTarget(Actor, Actor.current_position,
                attackKingdom: world.AttackKingdom, worldScope: world.Order.WorldScope));
    }

    private static AbilityCapsule ReadBody(Actor actor) =>
        ActorHitBoundary.Create(SpatialActorPose.Foot(actor), SpatialActorPose.Height(actor), Vector3.zero);

    private sealed class FadeShape : SpellShape, IWorldSpellPlacement, IWorldSpellLaunch, IWorldSpellContacts
    {
        public bool CanPlace(WorldSpellCast world, in CastStep step, in SpellVolume volume)
        {
            var slots = targets.GetValue(world, static _ => new());
            if (slots.TryGetValue(step.Index, out Person found)) return found.CanTarget(world);
            Actor actor = World.world.units.get(step.TargetId);
            if (actor?.data == null) return false;
            var person = new Person(actor, world.Caster);
            if (!person.CanTarget(world)) return false;
            slots.Add(step.Index, person);
            return true;
        }

        public void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            Person person = Find(world, part.Step.Index);
            if (person?.StillHere != true) return;
            person.Body = ReadBody(person.Actor);
            if (part.Recipe.Origin == (OriginRule)AtTarget && !part.IsFollowUp)
                part.MoveOrigin(SpatialActorPose.Foot(person.Actor), part.Step.Forward);
        }

        public SpellEventKind CollectContacts(WorldSpellCast world, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            Person person = Find(world, part.Step.Index);
            if (person?.CanTarget(world) != true)
            {
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, part.Frame.Position)));
                return SpellEventKind.None;
            }

            AbilityCapsule current = ReadBody(person.Actor);
            if (part.Recipe.Trajectory == (TrajectoryRule)FollowFoot)
            {
                if (next.Progress >= 1f)
                {
                    Vector3 point = next.Position + ArmorFadeDrawing.ContactOffset(person.Side, Height(person.Actor));
                    contacts.Add(new SpellContact(1f,
                        new SpellEvent(SpellEventKind.Actor, point, person.Actor.id, direction: next.Forward)));
                }
            }
            else if (AbilityPairSweep.Find(Tip(part.Frame), Tip(next), person.Body, current, out float at,
                         out Vector3 touch, out _) && world.Allows(touch))
                contacts.Add(new SpellContact(at, new SpellEvent(SpellEventKind.Actor, touch, person.Actor.id,
                    direction: next.Forward)));

            person.Body = current;
            return SpellEventKind.None;
        }

        private static AbilityCapsule Tip(in SpellFrame frame) => new(0, frame.Position, frame.Position,
            .15f * WorldSpellEffects.GroundScale(frame.Size), null);
        private static float Height(Actor actor) => Mathf.Clamp(SpatialActorPose.Height(actor), .55f, 2.25f);

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, frame.Size * .25f, frame.Forward, true);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) => DrawTravel(frame, brush, 0f);
        public override void Draw(in SpellFrame frame, ISpellBrush brush) => DrawTravel(frame, brush, frame.Progress);

        private static void DrawTravel(in SpellFrame frame, ISpellBrush brush, float rise)
        {
            if (brush is not WorldSpellBrush world) return;
            Person person = Find(world.Cast, frame.Seed);
            ArmorFadeDrawing art = Art(world, frame.Seed);
            Paint(art, frame.Position, frame.Size, person, rise, -1f, 0f, false);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if ((result.Kind & (Stops | SpellEventKind.StatusApplied | SpellEventKind.Expired)) == 0 ||
                brush is not WorldSpellBrush world) return;
            Person person = Find(world.Cast, frame.Seed);
            ArmorFadeDrawing art = Art(world, frame.Seed);
            Vector3 point = frame.Position, size = frame.Size;
            if (result.Kind != SpellEventKind.StatusApplied || person?.StillHere != true)
            {
                float rise = frame.Progress;
                world.KeepArt(frame.Seed, ArmorFadeCast.RetractTime,
                    age => Paint(art, point, size, person, rise, -1f, age / ArmorFadeCast.RetractTime, false));
                return;
            }
            float duration = result.Amount;
            Entity status = person.Applied;
            float closeAt = -1f, previous = 0f;
            world.KeepArt(frame.Seed, duration + ArmorFadeCast.RetractTime, age =>
            {
                bool alive = closeAt < 0f && person.StillHere && !status.IsNull &&
                    CombatStatusEffects.TryGetStatus(person.Actor, StatusEffects.ArmorBreak, world.Cast.Caster, out Entity current) &&
                    current == status && current.GetComponent<AliveTimer>().value >= previous;
                if (alive)
                {
                    point = SpatialActorPose.Foot(person.Actor);
                    previous = status.GetComponent<AliveTimer>().value;
                }
                else if (closeAt < 0f) closeAt = age;
                float retract = closeAt < 0f ? 0f : Mathf.Clamp01((age - closeAt) / ArmorFadeCast.RetractTime);
                Paint(art, point, size, person, 1f, previous, retract, alive);
            });
        }

        private static void Paint(ArmorFadeDrawing art, Vector3 point, Vector3 size, Person person, float rise,
            float age, float retract, bool active)
        {
            float side = person?.Side ?? -1f;
            Actor actor = person?.StillHere == true ? person.Actor : null;
            Vector2 offset = actor == null ? Vector2.zero : actor.move_jump_offset + actor.shake_offset;
            float height = (actor == null ? 1f : Height(actor)) * size.z;
            art.SetSize(size);
            art.Draw(point, offset, height, side, rise, age, retract, active);
        }

        private static ArmorFadeDrawing Art(WorldSpellBrush world, int seed) =>
            world.UseArt(seed, static root => new ArmorFadeDrawing(root));
    }
}
