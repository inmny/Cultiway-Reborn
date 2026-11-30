using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.BrushStepCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    private const float BrushTravel = ContactTime - ReleaseTime;

    internal static SpellRecipe BrushStep { get; } = WithEffect(new BrushStepShape(), ReleaseTime, BrushTravel,
        FlyBrush, new EffectRule(SpellEventKind.Actor, ClearFootSlow, SpellRepeat.OncePerPart,
            emits: SpellEventKind.StatusCleared), SpellOrigins.AtSource);

    private static Vector3 FlyBrush(in CastStep step, float age)
    {
        Actor actor = World.world.units.get(step.TargetId);
        Vector3 foot = actor?.data == null ? step.Aim : SpatialActorPose.Foot(actor);
        float progress = Mathf.Clamp01(age / BrushTravel);
        return Vector3.Lerp(step.Origin, foot, progress * (1.65f - .65f * progress));
    }

    private static void ClearFootSlow(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        Actor actor = World.world.units.get(hit.Target);
        BrushStepArt art = world.Visuals.FindArt<BrushStepArt>(context.Part.Step.Index);
        if (actor?.data == null || !world.Allows(hit.Point) || art == null ||
            !ClearSlowness(actor, art.Slow, art.SlowId)) return;
        context.Emit(new SpellEvent(SpellEventKind.StatusCleared, SpatialActorPose.Foot(actor), actor.id, 1f, hit.Direction));
    }

    private sealed class BrushStepShape()
        : RecipientShape<BrushStepArt>(0f, FlyBrush, true, SpellOrigins.AtSource, chooseAtSlot: true)
    {
        protected override float Tail => FinishTime;
        protected override float TailLength(in SpellFrame frame) => frame.Size.z > 1f ? .86f : Tail;
        protected override float Fade => EmptyTime;
        protected override SpellEventKind Success => SpellEventKind.StatusCleared;

        public override void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            base.UpdateLaunch(world, part);
            Actor receiver = World.world.units.get(part.Step.TargetId);
            int seed = unchecked((int)world.Id - part.Step.Index);
            BrushStepArt art = world.Visuals.UseArt(part.Step.Index, root => Create(root, seed));
            art.Origin = part.Step.Origin;
            if (art.Slow == null && receiver?.data != null && ReadSlowness(receiver) is { } slow)
            {
                art.Slow = slow;
                art.SlowId = slow.id;
            }
        }

        public override SpellEventKind CollectContacts(WorldSpellCast world, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            BrushStepArt art = world.Visuals.FindArt<BrushStepArt>(part.Step.Index);
            Actor actor = World.world.units.get(part.Step.TargetId);
            if (actor?.data != null && (art?.Slow == null || art.Slow.id != art.SlowId || ReadSlowness(actor) != art.Slow))
            {
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, part.Frame.Position)));
                return SpellEventKind.None;
            }
            return base.CollectContacts(world, part, next, contacts);
        }

        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) =>
            BrushStepCast.CanReach(caster, actor, target) && ReadSlowness(actor) != null;
        protected override AbilityCapsule Boundary(Actor actor) => Feet(actor);
        protected override Vector3 ReadOrigin(Actor caster, Actor receiver, Vector2 direction, float reach) =>
            (Vector3)caster.current_position + Vector3.forward * .025f;
        protected override Vector3? ReadAim(Actor receiver) => SpatialActorPose.Foot(receiver);
        protected override BrushStepArt Create(Transform root, int seed) => new(root, seed);
        protected override void FitArt(BrushStepArt art, Actor receiver, SpellInstance part) =>
            art.FootSize = Mathf.Clamp(SpatialActorPose.Height(receiver), .72f, 1.3f);

        protected override void Flight(BrushStepArt art, in SpellFrame frame, Vector2 offset, float gather, float travel,
            float fade) => art.Draw(frame, offset, gather, travel, fade, false);

        protected override void Settle(BrushStepArt art, in SpellFrame frame, Vector2 offset, float age, float progress) =>
            art.Draw(frame, offset, 1f, 1f, progress, true);
    }

    private sealed class BrushStepArt(Transform root, int seed) : IDisposable
    {
        internal Status Slow;
        internal long SlowId;
        internal Vector2 Origin;
        internal float FootSize = 1f;
        private BrushStepDrawing drawing;

        internal void Draw(in SpellFrame frame, Vector2 offset, float gather, float travel, float fade, bool cleared)
        {
            drawing ??= new BrushStepDrawing(root, seed, new SpellAppearance(frame.Size.z, 0f));
            Vector3 point = frame.Position + new Vector3(offset.x, 0f, offset.y) -
                (Vector3)(frame.Forward * (.14f * FootSize * travel));
            drawing.Draw(Origin, point, frame.Forward, FootSize, travel, cleared,
                ReleaseTime * gather + BrushTravel * travel, gather, fade);
        }

        public void Dispose() => drawing?.Dispose();
    }
}
