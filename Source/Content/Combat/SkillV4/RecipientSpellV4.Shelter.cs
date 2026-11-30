using System;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using Friflo.Engine.ECS;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.BarkShelterCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    internal static SpellRecipe BarkShelter { get; } = WithEffect(new ShelterShape(), GatherTime, TravelTime,
        FlyShelter, new EffectRule(SpellEventKind.Actor, AttachShelter, SpellRepeat.OncePerPart,
            emits: SpellEventKind.StatusApplied), AtHand);

    internal static bool CanShelterFriend(Actor caster, ActiveAbilityTarget target) =>
        target.Object is Actor actor && CanReach(caster, actor, target);

    private static Vector3 ShelterLanding(Actor actor) =>
        Landing(SpatialActorPose.Foot(actor), RecipientSide(actor), RecipientHeight(actor));

    private static Vector3 FlyShelter(in CastStep step, float age)
    {
        Actor actor = World.world.units.get(step.TargetId);
        Vector3 landing = actor?.data == null ? step.Aim : ShelterLanding(actor);
        float progress = Mathf.Clamp01(age / TravelTime);
        return Vector3.Lerp(step.Origin, landing, progress) + Vector3.forward * (.84f * progress * (1f - progress));
    }

    private static void AttachShelter(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        var hit = context.Result;
        Actor actor = World.world.units.get(hit.Target);
        if (actor?.data == null || !actor.isAlive() || !world.Allows(hit.Point) ||
            !ApplyGuard(world.Caster, actor, ArmorBonus * world.EffectScale)) return;
        float remaining = CombatStatusEffects.GetStatusRemaining(actor, StatusEffects.GuardBlessing);
        if (remaining > 0f)
            context.Emit(new SpellEvent(SpellEventKind.StatusApplied, SpatialActorPose.Foot(actor), actor.id, remaining,
                hit.Direction));
    }

    private sealed class ShelterShape() : RecipientShape<ShelterArt>(.35f, FlyShelter, true, chooseAtSlot: true)
    {
        protected override float Tail => Duration + .46f;
        protected override float Fade => MissTime;
        protected override float Radius => .065f;
        protected override SpellEventKind Success => SpellEventKind.StatusApplied;
        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) =>
            CanReach(caster, actor, target);
        protected override AbilityCapsule Boundary(Actor actor)
        {
            Vector3 foot = SpatialActorPose.Foot(actor);
            return new AbilityCapsule(0, ShelterLanding(actor), foot + Vector3.forward * .37f * RecipientHeight(actor),
                .16f * RecipientHeight(actor), null);
        }

        protected override Vector3 ReadOrigin(Actor caster, Actor receiver, Vector2 direction, float reach) =>
            SpatialActorPose.Hand(caster, direction, Mathf.Min(.30f, ((Vector2)(ShelterLanding(receiver) -
                SpatialActorPose.Foot(caster))).magnitude * .35f));

        protected override ShelterArt Create(Transform root, int seed) => new(new BarkShelterDrawing(root, false));
        protected override void FitArt(ShelterArt art, Actor receiver, SpellInstance part)
        {
            art.Actor = receiver;
            art.Identity = receiver.data;
        }

        protected override void Flight(ShelterArt art, in SpellFrame frame, Vector2 offset, float gather, float travel,
            float fade)
        {
            Vector2 projected = (Vector2)frame.Velocity + Vector2.up * frame.Velocity.z;
            Vector2 bearing = projected.sqrMagnitude > .00001f ? projected.normalized : frame.Forward;
            art.Drawing.DrawShuttle(frame.Position, offset, bearing, gather, travel, fade, DrawSize(frame));
        }

        protected override void Settle(ShelterArt art, in SpellFrame frame, Vector2 offset, float age, float progress)
        {
            Vector2 size = DrawSize(frame);
            float split = art.ReadSplit(age, Mathf.Max(size.x, size.y) > 1f ? .46f : SplitTime);
            if (art.HasActor)
            {
                art.Foot = SpatialActorPose.Foot(art.Actor);
                art.Height = RecipientHeight(art.Actor);
                art.Side = RecipientSide(art.Actor);
            }
            art.Drawing.DrawShelter(art.Foot, Landing(art.Foot, art.Side, art.Height),
                art.HasActor ? Offset(art.Actor) : offset, art.Height, art.Side, age, split, frame.Forward, 1f, size);
        }

        private static Vector2 DrawSize(in SpellFrame frame) => new(WorldSpellEffects.GroundScale(frame.Size), frame.Size.z);
    }

    private sealed class ShelterArt(BarkShelterDrawing drawing) : IDisposable
    {
        private Entity blessing;
        private bool booked;
        private float lastAge, limit, splitAt = -1f;
        internal Actor Actor;
        internal ActorData Identity;
        internal Vector3 Foot;
        internal float Height = 1f, Side = 1f;
        internal BarkShelterDrawing Drawing { get; } = drawing;
        internal bool HasActor => Actor?.data != null && Actor.data == Identity && Actor.isAlive();

        internal float ReadSplit(float age, float duration)
        {
            if (splitAt < 0f && !ReadGuard()) splitAt = age;
            return splitAt < 0f ? 0f : Mathf.Clamp01((age - splitAt) / duration);
        }

        private bool ReadGuard()
        {
            if (!HasActor || !CombatStatusEffects.TryGetActiveStatus(Actor, StatusEffects.GuardBlessing, out Entity current))
                return false;
            float time = current.GetComponent<AliveTimer>().value, cooldown = current.GetComponent<AliveTimeLimit>().value;
            if (booked && (current != blessing || time < lastAge || cooldown != limit)) return false;
            booked = true;
            blessing = current;
            lastAge = time;
            limit = cooldown;
            return true;
        }

        public void Dispose() => Drawing.Dispose();
    }
}
