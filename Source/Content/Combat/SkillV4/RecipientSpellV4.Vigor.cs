using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.UnbindVigorCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    private static readonly ConditionalWeakTable<SpellInstance, StartingWeakness> vigorWeaknesses = new();

    internal static SpellRecipe UnbindVigor { get; } = WithEffect(new VigorShape(), GatherTime,
        TravelTime + PressTime, FlyVigor, new EffectRule(SpellEventKind.Actor, RemoveWeakness,
            SpellRepeat.OncePerPart, emits: SpellEventKind.StatusCleared), AtHand);

    internal static bool CanSendVigor(Actor caster, ActiveAbilityTarget target) =>
        target.Object is Actor actor && CanReach(caster, actor, target);

    private static Vector3 FlyVigor(in CastStep step, float age)
    {
        Actor actor = World.world.units.get(step.TargetId);
        Vector3 point = actor?.data == null ? step.Aim : ReadPose(actor, step.Forward).Chest;
        return StripPoint(step.Origin, point, Mathf.Clamp01(age / TravelTime));
    }

    private static void RemoveWeakness(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        Actor actor = World.world.units.get(hit.Target);
        if (actor?.data == null || !actor.isAlive() || !world.Allows(hit.Point) ||
            !vigorWeaknesses.TryGetValue(context.Part, out StartingWeakness starting) || starting.Entry == null ||
            !starting.Entry.Clear(actor)) return;
        context.Emit(new SpellEvent(SpellEventKind.StatusCleared, hit.Point, actor.id, 1f, hit.Direction));
    }

    private sealed class StartingWeakness(Actor actor)
    {
        internal HeldWeakness Entry = CombatStatusEffects.TryGetActiveStatus(actor, StatusEffects.Weaken, out var active)
            ? new HeldWeakness(active) : null;
    }

    private sealed class VigorShape() : RecipientShape<VigorArt>(0f, FlyVigor, true, chooseAtSlot: true)
    {
        public override void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            base.UpdateLaunch(world, part);
            if (World.world.units.get(part.Step.TargetId) is { data: not null } actor)
                Watch(vigorWeaknesses.GetValue(part, _ => new StartingWeakness(actor)), actor);
        }

        public override SpellEventKind CollectContacts(WorldSpellCast world, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (vigorWeaknesses.TryGetValue(part, out StartingWeakness starting) &&
                World.world.units.get(part.Step.TargetId) is { data: not null } actor)
                Watch(starting, actor);
            return base.CollectContacts(world, part, next, contacts);
        }

        private static void Watch(StartingWeakness starting, Actor actor)
        {
            if (starting.Entry?.StillActive(actor) == false) starting.Entry = null;
        }

        protected override float Tail => PeelTime;
        protected override float TailLength(in SpellFrame frame) =>
            VigorArt.Size(frame) > 1f ? UnbindVigorDrawing.GrandPeelTime : Tail;
        protected override float Fade => EmptyTime;
        protected override float Radius => .12f;
        protected override SpellEventKind Success => SpellEventKind.StatusCleared;
        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) =>
            CanReach(caster, actor, target);
        protected override AbilityCapsule Boundary(Actor actor) => Chest(actor);
        protected override Vector3 ReadOrigin(Actor caster, Actor receiver, Vector2 direction, float reach) =>
            ReadHand(caster, direction, Vector2.Distance(caster.current_position, receiver.current_position));
        protected override VigorArt Create(Transform root, int seed) => new(new UnbindVigorDrawing(root));

        protected override void FitArt(VigorArt art, Actor receiver, SpellInstance part)
        {
            art.Actor = receiver;
            art.Identity = receiver.data;
            art.DefaultRoute = part?.Recipe.Trajectory == (TrajectoryRule)FlyVigor;
        }

        protected override void Flight(VigorArt art, in SpellFrame frame, Vector2 offset, float gather, float travel,
            float fade)
        {
            float press = art.DefaultRoute && frame.Age >= TravelTime
                ? (frame.Age - TravelTime) / PressTime : -1f;
            float route = art.DefaultRoute ? Mathf.Clamp01(frame.Age / TravelTime) : travel;
            art.Draw(frame, gather, route, press, fade > 0f ? fade * Fade : -1f, false);
        }

        protected override void Settle(VigorArt art, in SpellFrame frame, Vector2 offset, float age, float progress) =>
            art.Draw(frame, 1f, 1f, 1f, age, true);
    }

    private sealed class VigorArt(UnbindVigorDrawing drawing) : IDisposable
    {
        internal Actor Actor;
        internal ActorData Identity;
        internal bool DefaultRoute;
        private float heldSide;

        internal static float Size(in SpellFrame frame) => Mathf.Max(WorldSpellEffects.GroundScale(frame.Size), frame.Size.z);

        internal void Draw(in SpellFrame frame, float gather, float travel, float press, float settle, bool cleared)
        {
            StripPose pose = Actor?.data == Identity && Identity != null && Actor.isAlive()
                ? ReadPose(Actor, frame.Forward, heldSide)
                : new StripPose(frame.Position, frame.Position, frame.Position,
                    frame.Forward.x > 0f ? Vector2.left : Vector2.right, 1f, frame.Forward.x > 0f ? -1f : 1f);
            if (press >= 0f) heldSide = pose.Side;
            drawing.Draw(frame.Position, pose, frame.Forward, gather, travel, press, settle, cleared, false, Size(frame));
        }

        public void Dispose() => drawing.Dispose();
    }
}
