using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal static class DuskLullV4
{
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Interrupted;
    private static readonly ConditionalWeakTable<WorldSpellCast, Dictionary<int, Target>> targets = new();

    internal static SpellRecipe Recipe { get; } = new(new ShadowShape())
    {
        Origin = AtFeet,
        Windup = DuskLullCast.GatherTime,
        Trajectory = Pursue,
        PursuitSpeed = DuskLullCast.Speed,
        Duration = DuskLullCast.FlightLimit,
        Contact = new ContactRule(Stops, Stops),
        Effects = [new(SpellEventKind.Actor, SpellOperations.Bind(ApplySleep, SpellOperations.Status("sleeping", DuskLullCast.SleepTime)), SpellRepeat.OncePerPart, emits: SpellEventKind.StatusApplied)],
    };

    private static Vector3 AtFeet(in CastAim aim, Vector3 slot) => aim.Source + Vector3.forward * .18f;

    private static Vector3 Pursue(in CastStep step, float age)
    {
        Actor actor = WorldSpellEffects.NativeTarget(step);
        Vector3 aim = actor?.data == null ? step.Aim + Vector3.forward * .18f :
            SpatialActorPose.Foot(actor) + Vector3.forward * (SpatialActorPose.Height(actor) * .32f);
        return Vector3.MoveTowards(step.Origin, aim, age * DuskLullCast.Speed);
    }

    private static void ApplySleep(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        Target target = Find(world, context.Part.Step.Index);
        using var sourceScope = new Core.Combat.CombatControl.SourceScope(world.Caster, target?.Actor, world.CasterPower);
        if (target?.CanTarget(world) != true || !world.Allows(context.Result.Point) ||
            !DuskLullCast.TrySleep(target.Actor)) return;
        context.EmitStatus(CombatStatusEffects.NativeApplication(target.Actor, "sleeping"), SpatialActorPose.Foot(target.Actor));
    }

    private static Target Find(WorldSpellCast world, int index) =>
        targets.TryGetValue(world, out var cast) && cast.TryGetValue(index, out Target target) ? target : null;

    private static bool CanTarget(WorldSpellCast world, Actor actor) =>
        actor?.data != null && DuskLullCast.CanTarget(world.Caster, new ActiveAbilityTarget(actor, actor.current_position,
            attackKingdom: world.AttackKingdom, worldScope: world.Order.WorldScope));

    private static AbilityCapsule ReadBody(Actor actor) =>
        ActorHitBoundary.Create(SpatialActorPose.Foot(actor), SpatialActorPose.Height(actor), Vector3.zero);

    private sealed class Target(Actor actor)
    {
        private readonly ActorData data = actor.data;
        internal Actor Actor { get; } = actor;
        internal AbilityCapsule Previous = ReadBody(actor);
        internal bool CanTarget(WorldSpellCast world) => Actor.data == data && Actor.isAlive() &&
            World.world.units.get(data.id) == Actor && DuskLullV4.CanTarget(world, Actor);
    }

    private sealed class ShadowShape : SpellShape, IWorldSpellPlacement, IWorldSpellLaunch, IWorldSpellContacts
    {
        private static Target Track(WorldSpellCast world, in CastStep step)
        {
            var cast = targets.GetValue(world, static _ => new());
            if (cast.TryGetValue(step.Index, out Target existing)) return existing;
            Actor actor = WorldSpellEffects.ActorAtSlot(step, candidate => DuskLullV4.CanTarget(world, candidate));
            if (actor == null) return null;
            var target = new Target(actor);
            cast.Add(step.Index, target);
            return target;
        }

        public bool CanPlace(WorldSpellCast world, in CastStep step, in SpellVolume volume) =>
            Track(world, step)?.CanTarget(world) != false;

        public void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            Target target = Track(world, part.Step);
            if (target?.CanTarget(world) == false) return;
            if (target != null) target.Previous = ReadBody(target.Actor);
            Vector3 start = part.Step.Origin;
            Vector2 direction = part.Step.Forward;
            if (part.Recipe.Origin == (OriginRule)AtFeet && !part.IsFollowUp)
            {
                Vector3 foot = SpatialActorPose.Foot(world.Caster);
                Vector2 delta = (target?.Actor.current_position ?? (Vector2)part.Step.Aim) - (Vector2)foot;
                if (delta.sqrMagnitude > .0001f) direction = delta.normalized;
                start = foot + (Vector3)(direction * Mathf.Min(.29f, delta.magnitude * .25f)) + Vector3.forward * .18f;
            }
            part.MoveOrigin(start, direction, targetId: target?.Actor.id ?? 0L);
        }

        public SpellEventKind CollectContacts(WorldSpellCast world, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            Target target = Find(world, part.Step.Index);
            if (target?.CanTarget(world) == false)
            {
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, part.Frame.Position)));
                return SpellEventKind.None;
            }
            AbilityCapsule before = Tip(part.Frame), after = Tip(next);
            float stop = DuskLullCast.FirstStop(World.world, world.Caster, world.Order, world.WorldAbility,
                before, after, out bool wall);
            if (stop <= 1f)
                contacts.Add(new SpellContact(stop, new SpellEvent(
                    wall ? SpellEventKind.Obstacle : SpellEventKind.Interrupted, Vector3.Lerp(before.A, after.A, stop))));
            if (target == null) return SpellEventKind.None;
            AbilityCapsule current = ReadBody(target.Actor);
            if (AbilityPairSweep.FindWithin(before, after, target.Previous, current, 0f, 1f, stop,
                    out float at, out Vector3 point, out _) && world.Allows(point))
                contacts.Add(new SpellContact(at, new SpellEvent(SpellEventKind.Actor, point, target.Actor.id,
                    direction: next.Forward)));
            target.Previous = current;
            return SpellEventKind.None;
        }

        private static AbilityCapsule Tip(in SpellFrame frame) => new(0, frame.Position, frame.Position,
            DuskLullCast.EdgeRadius * WorldSpellEffects.GroundScale(frame.Size), null);

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, frame.Size * DuskLullCast.EdgeRadius, frame.Forward, true);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame.Seed).Draw(frame.Position, frame.Forward, frame.Size,
                    Mathf.SmoothStep(0f, 1f, frame.Progress), 0f, 0f, false);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame.Seed).Draw(frame.Position, frame.Forward, frame.Size, 1f, Opening(frame), 0f, false);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if ((result.Kind & (Stops | SpellEventKind.Expired | SpellEventKind.StatusApplied)) == 0 ||
                brush is not WorldSpellBrush world) return;
            bool slept = result.Kind == SpellEventKind.StatusApplied;
            float duration = slept ? DuskLullCast.SettleTime : DuskLullCast.FoldTime;
            float opening = Opening(frame);
            Vector3 edge = slept ? frame.Position : result.Point;
            Vector3 size = frame.Size;
            Vector2 direction = frame.Forward;
            DuskLullDrawing drawing = Art(world, frame.Seed);
            world.KeepArt(frame.Seed, duration,
                age => drawing.Draw(edge, direction, size, 1f, opening, age / duration, slept));
        }

        private static DuskLullDrawing Art(WorldSpellBrush world, int seed) =>
            world.UseArt(seed, static root => new DuskLullDrawing(root));

        private static float Opening(in SpellFrame frame) => Mathf.Clamp01(frame.Age / .24f);
    }
}
