using System;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.UnsealVoiceCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    private const float FaceContact = .01f;

    internal static SpellRecipe UnsealVoice { get; } = WithEffect(new UnsealShape(), CloseTime - FaceContact,
        FaceContact, SpellTrajectories.Still, new EffectRule(SpellEventKind.Actor, Unseal,
            SpellRepeat.OncePerPart, emits: SpellEventKind.StatusCleared), SpellOrigins.AtSlot);

    internal static bool CanSendUnseal(Actor caster, ActiveAbilityTarget target) =>
        target.Object is Actor actor && CanReach(caster, actor, target);

    private static void Unseal(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        Actor actor = World.world.units.get(hit.Target);
        if (actor?.data == null || !actor.isAlive() || !cast.Allows(hit.Point) || !RemoveSilence(actor)) return;
        context.Emit(new SpellEvent(SpellEventKind.StatusCleared, hit.Point, hit.Target, 1f, hit.Direction));
    }

    private sealed class UnsealShape()
        : RecipientShape<UnsealArt>(0f, SpellTrajectories.Still, true, SpellOrigins.AtSlot, chooseAtSlot: true)
    {
        public override void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            base.UpdateLaunch(world, part);
            UnsealArt art = world.Visuals.UseArt(part.Step.Index, root => new UnsealArt(root));
            art.CasterFoot ??= world.Caster.current_position;
        }

        protected override float Tail => OpenTime;
        protected override float TailLength(in SpellFrame frame) => UnsealArt.Size(frame) > 1f ? GreatOpenTime : Tail;
        protected override float Fade => EmptyTime;
        protected override float Radius => .12f;
        protected override SpellEventKind Success => SpellEventKind.StatusCleared;
        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) =>
            CanReach(caster, actor, target);

        protected override AbilityCapsule Boundary(Actor actor)
        {
            Vector3 face = ReadTouch(actor, out float height);
            return new AbilityCapsule(0, face, face, Mathf.Clamp(height * .25f, .21f, .40f), null);
        }

        protected override Vector3 ReadOrigin(Actor caster, Actor receiver, Vector2 direction, float reach) =>
            ReadTouch(receiver, out _);
        protected override UnsealArt Create(Transform root, int seed) => new(root);

        protected override void FitArt(UnsealArt art, Actor receiver, SpellInstance part)
        {
            art.Foot = receiver.current_position;
            art.Start = part != null && part.Recipe.Trajectory != (TrajectoryRule)SpellTrajectories.Still
                ? (Vector2)part.Step.Origin : art.CasterFoot ?? art.Foot;
            art.Height = SpatialActorPose.Height(receiver);
        }

        protected override void Flight(UnsealArt art, in SpellFrame frame, Vector2 offset, float gather, float travel,
            float fade) => art.Draw(frame, gather < 1f ? gather : travel, fade > 0f ? fade * Fade : -1f, false);

        protected override void Settle(UnsealArt art, in SpellFrame frame, Vector2 offset, float age, float progress) =>
            art.Draw(frame, 1f, age, true);
    }

    private sealed class UnsealArt(Transform root) : IDisposable
    {
        internal Vector2 Start, Foot;
        internal Vector2? CasterFoot;
        internal float Height = 1f;
        private UnsealVoiceDrawing drawing;
        private float lastSize;

        internal static float Size(in SpellFrame frame) => Mathf.Max(WorldSpellEffects.GroundScale(frame.Size), frame.Size.z);

        internal void Draw(in SpellFrame frame, float closed, float age, bool opened)
        {
            float size = Size(frame);
            if (drawing == null || Mathf.Abs(lastSize - size) > .025f)
            {
                drawing?.Dispose();
                lastSize = size;
                drawing = new UnsealVoiceDrawing(root, new SpellAppearance(size, 0f), primary: true);
            }
            float recovery = opened ? size > 1f ? GreatOpenTime : OpenTime : EmptyTime;
            drawing.Draw(Start, opened ? Foot : (Vector2)frame.Position, frame.Position, Height,
                closed * CloseTime + Mathf.Max(0f, age), closed, age, recovery, opened, false);
        }

        public void Dispose() => drawing?.Dispose();
    }
}
