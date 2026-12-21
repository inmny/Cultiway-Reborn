using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.SteadyStepCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    private const float SlideContact = .01f;
    private static readonly ConditionalWeakTable<SpellInstance, HeldSlide> slides = new();

    internal static SpellRecipe SteadyStep { get; } = WithEffect(new SteadyShape(),
        ContactTime - SlideContact, SlideContact, FollowSlide,
        new EffectRule(SpellEventKind.Actor, Steady, SpellRepeat.OncePerPart, emits: SpellEventKind.Arrived),
        AtSlide);

    private static Vector3 AtSlide(in CastAim aim, Vector3 slot) => slot;

    private static Vector3 FollowSlide(in CastStep step, float age) =>
        NativeTarget(step) is { data: not null } actor ? SpatialActorPose.Foot(actor) : step.Origin;

    private static void Steady(SpellEffectContext context)
    {
        if (context.World is WorldSpellCast { Local: not null })
        {
            SpellOperations.Brake(context, result: SpellEventKind.Arrived);
            return;
        }
        var cast = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        if (!slides.TryGetValue(context.Part, out HeldSlide slide) || slide.Receiver.id != hit.Target ||
            !cast.Allows(hit.Point) || !slide.Read(out Vector2 actual) ||
            !cast.ConfirmEffect(context.Part,
                () => ConstructedActorImpulse.TryEndGroundPush(slide.Receiver, slide.Motion))) return;
        context.Emit(new SpellEvent(SpellEventKind.Arrived, hit.Point, hit.Target, actual.magnitude, actual.normalized));
    }

    private sealed class SteadyShape() : RecipientShape<SteadyArt>(0f, FollowSlide, true, AtSlide, chooseAtSlot: true)
    {
        protected override float Tail => ReleaseTime;
        protected override float Fade => EmptyTime;
        protected override float Radius => .14f;
        protected override SpellEventKind Success => SpellEventKind.Arrived;
        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) =>
            CanReach(caster, actor, target) && ConstructedActorImpulse.TryGetGroundPush(actor, out _, out _);
        protected override AbilityCapsule Boundary(Actor actor) => Feet(actor);
        protected override Vector3 ReadOrigin(Actor caster, Actor receiver, Vector2 direction, float reach) =>
            SpatialActorPose.Foot(receiver);

        public override void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            base.UpdateLaunch(world, part);
            Actor actor = NativeTarget(part.Step);
            if (actor?.data != null && !slides.TryGetValue(part, out _) &&
                ConstructedActorImpulse.TryGetGroundPush(actor, out var motion, out _))
                slides.Add(part, new HeldSlide(actor, motion));
        }

        public override SpellEventKind CollectContacts(WorldSpellCast world, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (slides.TryGetValue(part, out HeldSlide slide) && !slide.Read(out _))
            {
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted,
                    part.Frame.Position, slide.Receiver.id)));
                return SpellEventKind.None;
            }
            return base.CollectContacts(world, part, next, contacts);
        }

        protected override SteadyArt Create(Transform root, int seed) => new(root);

        protected override void FitArt(SteadyArt art, Actor receiver, SpellInstance part)
        {
            art.BodyHeight = Mathf.Clamp(SpatialActorPose.Height(receiver), .65f, 1.4f);
            if (part != null && slides.TryGetValue(part, out HeldSlide slide) && slide.Read(out Vector2 velocity))
                art.Velocity = velocity;
        }

        protected override void Flight(SteadyArt art, in SpellFrame frame, Vector2 offset, float gather, float travel,
            float fade) =>
            art.Draw(frame, gather * Mathf.Lerp(.9f, 1f, travel), fade, false, gather * ContactTime);

        protected override void Settle(SteadyArt art, in SpellFrame frame, Vector2 offset, float age, float progress) =>
            art.Draw(frame, 1f, progress, true, ContactTime);
    }

    private sealed class HeldSlide(Actor receiver, ConstructedActorImpulse.Motion motion)
    {
        internal Actor Receiver { get; } = receiver;
        internal ConstructedActorImpulse.Motion Motion { get; } = motion;

        internal bool Read(out Vector2 velocity) =>
            ConstructedActorImpulse.TryGetGroundPush(Receiver, out var current, out velocity) && current == Motion;
    }

    private sealed class SteadyArt(Transform root) : IDisposable
    {
        internal Vector2 Velocity;
        internal float BodyHeight = 1f;
        private SteadyStepDrawing drawing;
        private float scale;

        internal void Draw(in SpellFrame frame, float closing, float fade, bool stopped, float growth)
        {
            if (drawing == null || Mathf.Abs(scale - frame.Size.z) > .025f)
            {
                drawing?.Dispose();
                scale = frame.Size.z;
                drawing = new SteadyStepDrawing(root, new SpellAppearance(scale, 0f));
            }
            Vector2 slide = Velocity.sqrMagnitude > .000001f ? Velocity : frame.Forward;
            drawing.Draw((Vector2)frame.Position + Vector2.up * frame.Position.z, slide, BodyHeight, closing,
                fade, stopped, growth);
        }

        public void Dispose() => drawing?.Dispose();
    }
}
