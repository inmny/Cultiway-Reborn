using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.HeavyNailCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    internal static SpellRecipe HeavyNail { get; } = WithEffect(new NailShape(), ReleaseAt, ContactAt - ReleaseAt,
        FollowFoot, RecipientChange.Drain("stamina", MaxStaminaLoss).Rule(DrainFoot), SpellOrigins.AtSlot, extraStops: SpellEventKind.Obstacle);

    internal static bool CanAimBareNail(Actor caster, ActiveAbilityTarget target) => CanReach(caster, target);

    private static Vector3 FollowFoot(in CastStep step, float age)
    {
        Actor actor = NativeTarget(step);
        if (IsLocal(step)) return Vector3.Lerp(step.Origin, step.Aim, Mathf.Clamp01(age / (ContactAt - ReleaseAt)));
        if (actor?.data == null) return step.Origin;
        Vector3 tip = StrikeFoot(SpatialActorPose.Foot(actor), Mirrors(actor, step.Forward));
        return Vector3.Lerp(step.Origin, tip, Mathf.Clamp01(age / (ContactAt - ReleaseAt)));
    }

    private static void DrainFoot(SpellEffectContext context)
    {
        SpellEvent hit = context.Result;
        Actor actor = World.world.units.get(hit.Target);
        if (actor?.data == null || !actor.isAlive() || !((WorldSpellCast)context.World).Allows(hit.Point)) return;
        int spent = DrainStamina(actor);
        if (spent > 0)
            context.Emit(new SpellEvent(SpellEventKind.ResourceDrained, hit.Point, actor.id, spent, hit.Direction));
    }

    private sealed class NailShape() : PressedShape(Brushwork.DriveSpike,Pigment.Steel,SpellEventKind.ResourceDrained,
            FinishAfter,GrandFinishAfter,EmptyAfter,0f, FollowFoot, true, SpellOrigins.AtSlot, chooseAtSlot: true)
    {
        protected override float Radius => .10f;
        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) =>
            CanReach(caster, target);
        protected override Vector3 ReadOrigin(Actor caster, Actor receiver, Vector2 direction, float reach) =>
            StrikeFoot(SpatialActorPose.Foot(receiver), Mirrors(receiver, direction));

        protected override AbilityCapsule Boundary(Actor actor)
        {
            Vector3 foot = SpatialActorPose.Foot(actor);
            return new AbilityCapsule(0, foot, StrikeFoot(foot, !actor.flip), .32f, null);
        }

        protected override SpellContact? FindObstacle(WorldSpellCast world, SpellInstance part, in AbilityCapsule from,
            in AbilityCapsule to, Vector2 forward)
        {
            var map = World.world;
            var scope = world.Order.WorldScope;
            Actor caster = world.Caster;
            Kingdom kingdom = world.AttackKingdom ?? caster.kingdom;
            if (part.Recipe.Origin == (OriginRule)SpellOrigins.AtSlot && part.Recipe.Trajectory == (TrajectoryRule)FollowFoot &&
                map.units.get(part.Step.TargetId) is { } actor)
            {
                Vector3 start = SpatialActorPose.Foot(caster);
                if (TryBlock(map, scope, kingdom, caster.id, start, SpatialActorPose.Foot(actor), out Vector3 blocked) ||
                    TryBlock(map, scope, kingdom, caster.id, start, to.A, out blocked))
                    return new SpellContact(0f, new SpellEvent(SpellEventKind.Obstacle, blocked, direction: forward));
            }
            if (!TryBlock(map, scope, kingdom, caster.id, from.A, to.A, out Vector3 touch)) return null;
            float length = Vector3.Distance(from.A, to.A);
            float fraction = length > .00001f ? Vector3.Distance(from.A, touch) / length : 0f;
            return new SpellContact(Mathf.Clamp01(fraction), new SpellEvent(SpellEventKind.Obstacle, touch, direction: forward));
        }
    }
}
