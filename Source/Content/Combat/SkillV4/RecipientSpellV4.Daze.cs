using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    internal static SpellRecipe DazeShade { get; } = WithEffect(new DazeShape(), DazeShadeCast.PrepareTime,
        DazeShadeCast.FlightLimit, FlyDaze, RecipientChange.Apply("confusion", DazeShadeCast.ConfusedTime, false).Rule(DazeEnemy), AtShadow, extraStops: SpellEventKind.Obstacle,
            pursuitSpeed: DazeShadeCast.Speed);

    internal static bool CanSendDaze(Actor caster, ActiveAbilityTarget target) =>
        target.Object is Actor actor && DazeShadeCast.CanReach(caster, actor, target);

    private static Vector3 AtShadow(in CastAim aim, Vector3 slot) => aim.Source + Vector3.forward * .22f;

    private static Vector2 DazeSide(Vector2 direction) => new Vector2(-direction.y, direction.x) *
        (direction.x < 0f ? -1f : 1f);

    private static Vector3 FlyDaze(in CastStep step, float age)
    {
        Actor actor = NativeTarget(step);
        Vector3 aim = actor?.data == null ? step.Aim + Vector3.forward * .22f :
            SpatialActorPose.Foot(actor) + Vector3.forward * (SpatialActorPose.Height(actor) * .35f);
        float turn = Mathf.Sin(Mathf.PI * Mathf.Clamp01(age / .23f));
        aim += (Vector3)(DazeSide(step.Forward) * (.37f * turn));
        return Vector3.MoveTowards(step.Origin, aim, DazeShadeCast.Speed * age);
    }

    private static void DazeEnemy(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        Actor actor = World.world.units.get(hit.Target);
        if (actor?.data == null || !world.Allows(hit.Point)) return;
        var request = new ActiveAbilityTarget(actor, actor.current_position, attackKingdom: world.AttackKingdom,
            worldScope: world.Order.WorldScope);
        using var sourceScope = new Core.Combat.CombatControl.SourceScope(world.Caster, actor, world.CasterPower);
        if (!DazeShadeCast.CanTarget(world.Caster, request) || !DazeShadeCast.Confuse(actor)) return;
        context.EmitStatus(CombatStatusEffects.NativeApplication(actor, DazeShadeCast.ConfusedId));
    }

    private sealed class DazeShape() : PressedShape(Brushwork.ButterflyShade,Pigment.Moon,SpellEventKind.StatusApplied,
            DazeShadeCast.FoldTime,.62f,DazeShadeCast.FoldTime,.22f, FlyDaze, false, AtShadow, chooseAtSlot: true)
    {
        protected override float Radius => DazeShadeCast.TipRadius;
        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) =>
            DazeShadeCast.CanReach(caster, actor, target);
        protected override AbilityCapsule Boundary(Actor actor) => Chest(actor);
        protected override Vector3 ReadOrigin(Actor caster, Actor receiver, Vector2 direction, float reach)
        {
            float lead = Mathf.Min(.27f, Vector2.Distance(receiver.current_position, caster.current_position) * .22f);
            return SpatialActorPose.Foot(caster) + (Vector3)((direction + DazeSide(direction) * .32f) * lead) +
                Vector3.forward * .22f;
        }

        protected override SpellContact? FindObstacle(WorldSpellCast world, SpellInstance part, in AbilityCapsule from,
            in AbilityCapsule to, Vector2 forward)
        {
            float at = DazeShadeCast.FirstStop(World.world, world.Caster, world.Order, world.WorldAbility, from, to,
                out Vector3 point, out _);
            return at <= 1f
                ? new SpellContact(at, new SpellEvent(SpellEventKind.Obstacle, point, direction: forward)) : null;
        }
    }
}
