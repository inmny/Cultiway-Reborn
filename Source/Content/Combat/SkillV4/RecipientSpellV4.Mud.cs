using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.MudSnareCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    internal static SpellRecipe MudSnare { get; } = WithEffect(new MudShape(), Windup, Travel, FlyMud,
        RecipientChange.Apply("slow", SlowDuration, false).Rule(StickMud),
        AtHand, extraStops: SpellEventKind.Obstacle | SpellEventKind.Blocked);

    private static Vector3 FlyMud(in CastStep step, float age)
    {
        Actor actor = NativeTarget(step);
        Vector3 foot = actor?.data == null ? step.Aim : SpatialActorPose.Foot(actor);
        float progress = Mathf.Clamp01(age / Travel);
        Vector3 point = Vector3.Lerp(step.Origin, foot, progress * (1.45f - .45f * progress));
        point.z = Mathf.Lerp(step.Origin.z, foot.z, progress) + .80f * progress * (1f - progress);
        return point;
    }

    private static void StickMud(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        Actor actor = World.world.units.get(hit.Target);
        if (!IsGrounded(World.world, actor) || !cast.Allows(hit.Point) ||
            CombatStatusEffects.TryGetActiveStatus(actor, StatusEffects.Slow, out _)) return;
        context.EmitStatus(ApplySlow(actor, cast.Caster, cast.PowerFor(context.Part)));
    }

    private sealed class MudShape() : PressedShape(Brushwork.Sod,Pigment.Rock,SpellEventKind.StatusApplied,
            .38f,.55f,.17f,.45f, FlyMud, true, chooseAtSlot: true,lasting:Brushwork.WetClasp)
    {
        protected override float Radius => .12f;
        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) =>
            CanTarget(caster, target);
        protected override AbilityCapsule Boundary(Actor actor) => Feet(actor);
        protected override Vector3 ReadOrigin(Actor caster, Actor receiver, Vector2 direction, float reach) =>
            ReadClodStart(SpatialActorPose.Foot(caster), direction,
                Vector2.Distance(caster.current_position, receiver.current_position), 1f);

        protected override SpellContact? FindObstacle(WorldSpellCast world, SpellInstance part, in AbilityCapsule from,
            in AbilityCapsule to, Vector2 forward)
        {
            float radius = MudRadius * WorldSpellEffects.GroundScale(part.Frame.Size);
            Kingdom kingdom = world.AttackKingdom ?? world.Caster.kingdom;
            float at = FirstBlock(World.world, world.Caster, world.Order, kingdom, from.B, to.B, radius,
                planar: part.Recipe.Trajectory == (TrajectoryRule)FlyMud);
            if (WorldSpellCast.FindBarrier(world.Caster, world.Caster.id, kingdom, from.B, to.B, radius, out var ward) &&
                ward.Fraction < at)
                return new SpellContact(ward.Fraction, new SpellEvent(SpellEventKind.Blocked, ward.Point, direction: forward));
            return at <= 1f ? new SpellContact(at, new SpellEvent(SpellEventKind.Obstacle,
                Vector3.Lerp(from.B, to.B, at), direction: forward)) : null;
        }
    }
}
