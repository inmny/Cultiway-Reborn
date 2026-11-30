using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.RouseStanceCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    private static readonly ConditionalWeakTable<SpellInstance, HeldStun> rouseStuns = new();

    internal static SpellRecipe RouseStance { get; } = WithEffect(new RouseShape(), RouseStanceCast.GatherTime,
        RouseStanceCast.TravelTime, FlyRouse, new EffectRule(SpellEventKind.Actor, Rouse,
            SpellRepeat.OncePerPart, emits: SpellEventKind.StatusCleared), AtHand);

    private static float EarSide(Vector2 heading) => heading.x < 0f ? 1f : -1f;

    private static Vector3 FlyRouse(in CastStep step, float age)
    {
        Actor actor = World.world.units.get(step.TargetId);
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
        stun.Receiver.finishStatusEffect(stun.Status.asset.id);
        if (!stun.Status.is_finished) return;
        CombatVisualAudio.PlayBell(hit.Point, .16f);
        context.Emit(new SpellEvent(SpellEventKind.StatusCleared, hit.Point, hit.Target, 1f, hit.Direction));
    }

    private sealed class RouseShape() : RecipientShape<RouseArt>(0f, FlyRouse, true, chooseAtSlot: true)
    {
        protected override float Tail => FoldTime;
        protected override float Fade => RouseStanceCast.EmptyTime;
        protected override float Radius => .13f;
        protected override SpellEventKind Success => SpellEventKind.StatusCleared;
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
            Actor actor = World.world.units.get(part.Step.TargetId);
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

        protected override RouseArt Create(Transform root, int seed) => new(root);
        protected override void FitArt(RouseArt art, Actor receiver, SpellInstance part)
        {
            art.Receiver = receiver;
            art.Identity = receiver.data;
        }
        protected override void Flight(RouseArt art, in SpellFrame frame, Vector2 offset, float gather, float travel,
            float fade) => art.Draw(frame, gather * RouseStanceCast.GatherTime + (gather < 1f ? 0f : frame.Age), travel,
                fade > 0f ? fade * Fade : -1f, false);
        protected override void Settle(RouseArt art, in SpellFrame frame, Vector2 offset, float age, float progress) =>
            art.Draw(frame, RouseStanceCast.GatherTime + RouseStanceCast.TravelTime + age, 1f, age, true);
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

    private sealed class RouseArt(Transform root) : IDisposable
    {
        internal Actor Receiver;
        internal ActorData Identity;
        private float size;
        private RouseStanceDrawing drawing;

        internal void Draw(in SpellFrame frame, float time, float travel, float age, bool roused)
        {
            if (drawing == null || Mathf.Abs(size - frame.Size.z) > .025f)
            {
                drawing?.Dispose();
                size = frame.Size.z;
                drawing = new RouseStanceDrawing(root, new SpellAppearance(size, 0f));
            }
            bool present = Identity != null && Receiver?.data == Identity && Receiver.isAlive();
            float side = EarSide(frame.Forward);
            float body = present ? SpatialActorPose.Height(Receiver) : 1f;
            Vector3 shoulder = present ? BodyPoint(Receiver, .67f, side, body) : frame.Position;
            drawing.Draw(frame.Position, shoulder, frame.Forward, side, body, time, travel, age, roused);
        }

        public void Dispose() => drawing?.Dispose();
    }
}
