using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    internal static SpellRecipe Stamina { get; } = Build(new SpringShape(), StaminaSpringCast.GatherTime,
        StaminaSpringCast.ContactTime - StaminaSpringCast.GatherTime, FollowFeet, RestoreStamina, RecipientChange.Restore("stamina", StaminaSpringCast.MaxStaminaGain), AtFeet);

    private static float RestoreStamina(WorldSpellCast world, Actor actor)
    {
        int before = actor.getStamina();
        int amount = Mathf.Max(1, Mathf.RoundToInt(StaminaSpringCast.MaxStaminaGain * world.EffectScale));
        int asked = Mathf.Min(amount, actor.getMaxStamina() - before);
        if (asked > 0) actor.restoreStamina(asked);
        return actor.getStamina() - before;
    }

    private static Vector3 AtFeet(in CastAim aim, Vector3 slot) => slot;

    private static Vector3 FollowFeet(in CastStep step, float age)
    {
        Actor actor = NativeTarget(step);
        return actor?.data != null ? SpatialActorPose.Foot(actor) : step.Origin;
    }

    private sealed class SpringShape() : RecipientShape<StaminaSpringDrawing>(0f, FollowFeet, true, AtFeet)
    {
        protected override float Tail => StaminaSpringCast.DrainTime;
        protected override float Fade => StaminaSpringCast.EmptyTime;

        protected override Vector3 ReadOrigin(Actor caster, Actor receiver, Vector2 direction, float reach) =>
            SpatialActorPose.Foot(receiver);

        protected override bool CanTouch(Actor actor) => SpatialActorPose.Foot(actor).z <= StaminaSpringCast.ReachHeight;
        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) =>
            StaminaSpringCast.CanReach(caster, actor, target);
        protected override AbilityCapsule Boundary(Actor actor) => Feet(actor);
        protected override StaminaSpringDrawing Create(Transform root, int seed) =>
            new(root, seed, StaminaSpringCast.ReachHeight);

        protected override void Flight(StaminaSpringDrawing art, in SpellFrame frame, Vector2 offset, float gather, float travel,
            float fade)
        {
            art.PlaceSize(frame.Size);
            float aboveGround = frame.Position.z > StaminaSpringCast.ReachHeight ? frame.Position.z : 0f;
            art.Draw(frame.Position, frame.Forward.x < 0f, gather, travel, fade, false, aboveGround);
        }

        protected override void Settle(StaminaSpringDrawing art, in SpellFrame frame, Vector2 offset, float age, float progress) =>
            art.Draw(frame.Position, frame.Forward.x < 0f, 1f, 1f, progress, true);
    }
}
