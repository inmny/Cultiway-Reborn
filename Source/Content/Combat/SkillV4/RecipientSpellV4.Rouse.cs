using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.RouseStanceCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    private static readonly ConditionalWeakTable<SpellInstance, HeldStun> rouseStuns = new();

    internal static SpellRecipe RouseStance { get; } = WithEffect(new RouseShape(), RouseStanceCast.GatherTime,
        RouseStanceCast.TravelTime, FlyRouse, RecipientChange.Clear("stun").Rule(Rouse), AtHand);

    private static float EarSide(Vector2 heading) => heading.x < 0f ? 1f : -1f;

    private static Vector3 FlyRouse(in CastStep step, float age)
    {
        Actor actor = NativeTarget(step);
        Vector3 ear = actor?.data != null && actor.isAlive() ? Ear(actor, step.Forward) : step.Aim;
        float progress = Mathf.Clamp01(age / RouseStanceCast.TravelTime);
        return Vector3.Lerp(step.Origin, ear, PixelMotion.EaseOut(progress)) +
            Vector3.forward * (.44f * progress * (1f - progress));
    }

    private static Vector3 Ear(Actor actor, Vector2 direction) =>
        BodyPoint(actor, .93f, EarSide(direction), SpatialActorPose.Height(actor));

    private static void Rouse(SpellEffectContext context)
    {
        SpellEvent hit = context.Result;
        var cast = (WorldSpellCast)context.World;
        if (!rouseStuns.TryGetValue(context.Part, out HeldStun stun) || stun.Receiver.id != hit.Target ||
            !cast.Allows(hit.Point) || !stun.StillHere) return;
        var removed = CombatStatusEffects.RemoveVanillaResult(stun.Receiver, stun.Status.asset.id);
        if (!removed.Changed) return;
        CombatVisualAudio.PlayBell(hit.Point, .16f);
        context.EmitStatus(removed);
    }

    private sealed class RouseShape() : PressedShape(Brushwork.StraightenSpine,Pigment.Bronze,SpellEventKind.StatusCleared,
            FoldTime,.64f,RouseStanceCast.EmptyTime,0f, FlyRouse, true, chooseAtSlot: true)
    {
        protected override float Radius => .13f;
        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) =>
            CanReach(caster, actor, target) && FindStun(actor) != null;
        protected override AbilityCapsule Boundary(Actor actor)
        {
            float height = SpatialActorPose.Height(actor);
            return new AbilityCapsule(0, BodyPoint(actor, .93f, -1f, height), BodyPoint(actor, .93f, 1f, height),
                .08f, null);
        }
        protected override Vector3 ReadOrigin(Actor caster, Actor receiver, Vector2 direction, float reach) =>
            BodyPoint(caster, .64f, -EarSide(direction), SpatialActorPose.Height(caster));

        public override void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            base.UpdateLaunch(world, part);
            Actor actor = NativeTarget(part.Step);
            if (actor?.data == null) return;
            if (!rouseStuns.TryGetValue(part, out _) && FindStun(actor) is { } stun)
                rouseStuns.Add(part, new HeldStun(actor, stun));
            part.MoveOrigin(part.Step.Origin, part.Step.Forward, Ear(actor, part.Step.Forward), actor.id);
        }

        public override SpellEventKind CollectContacts(WorldSpellCast world, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (rouseStuns.TryGetValue(part, out HeldStun stun) && !stun.StillHere)
            {
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, part.Frame.Position)));
                return SpellEventKind.None;
            }
            return base.CollectContacts(world, part, next, contacts);
        }
    }

    private sealed class HeldStun(Actor receiver, Status status)
    {
        private readonly ActorData identity = receiver.data;
        private readonly long id = status.id;
        internal Actor Receiver { get; } = receiver;
        internal Status Status { get; } = status;
        internal bool StillHere => Receiver.data == identity && Receiver.isAlive() &&
            FindStun(Receiver) == Status && Status.id == id;
    }
}
