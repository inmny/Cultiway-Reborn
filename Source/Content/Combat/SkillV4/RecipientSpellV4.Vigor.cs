using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.UnbindVigorCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    private static readonly ConditionalWeakTable<SpellInstance, StartingWeakness> vigorWeaknesses = new();

    internal static SpellRecipe UnbindVigor { get; } = WithEffect(new VigorShape(), GatherTime,
        TravelTime + PressTime, FlyVigor, RecipientChange.Clear("weaken").Rule(RemoveWeakness), AtHand);

    internal static bool CanSendVigor(Actor caster, ActiveAbilityTarget target) =>
        target.Object is Actor actor && CanReach(caster, actor, target);

    private static Vector3 FlyVigor(in CastStep step, float age)
    {
        Actor actor = NativeTarget(step);
        Vector3 point = actor?.data == null ? step.Aim : ReadPose(actor, step.Forward).Chest;
        return StripPoint(step.Origin, point, Mathf.Clamp01(age / TravelTime));
    }

    private static void RemoveWeakness(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        Actor actor = World.world.units.get(hit.Target);
        if (actor?.data == null || !actor.isAlive() || !world.Allows(hit.Point) ||
            !vigorWeaknesses.TryGetValue(context.Part, out StartingWeakness starting) || starting.Entry == null) return;
        context.EmitStatus(starting.Entry.Clear(actor));
    }

    private sealed class StartingWeakness(Actor actor)
    {
        internal HeldWeakness Entry = CombatStatusEffects.TryGetActiveStatus(actor, StatusEffects.Weaken, out var active)
            ? new HeldWeakness(active) : null;
    }

    private sealed class VigorShape() : PressedShape(Brushwork.ShoulderSeal,Pigment.Bronze,SpellEventKind.StatusCleared,
            PeelTime,.96f,EmptyTime,0f, FlyVigor, true, chooseAtSlot: true)
    {
        public override void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            base.UpdateLaunch(world, part);
            if (NativeTarget(part.Step) is { data: not null } actor)
                Watch(vigorWeaknesses.GetValue(part, _ => new StartingWeakness(actor)), actor);
        }

        public override SpellEventKind CollectContacts(WorldSpellCast world, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (vigorWeaknesses.TryGetValue(part, out StartingWeakness starting) &&
                NativeTarget(part.Step) is { data: not null } actor)
                Watch(starting, actor);
            return base.CollectContacts(world, part, next, contacts);
        }

        private static void Watch(StartingWeakness starting, Actor actor)
        {
            if (starting.Entry?.StillActive(actor) == false) starting.Entry = null;
        }

        protected override float Radius => .12f;
        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) =>
            CanReach(caster, actor, target);
        protected override AbilityCapsule Boundary(Actor actor) => Chest(actor);
        protected override Vector3 ReadOrigin(Actor caster, Actor receiver, Vector2 direction, float reach) =>
            ReadHand(caster, direction, Vector2.Distance(caster.current_position, receiver.current_position));
    }
}
