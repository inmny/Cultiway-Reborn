using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    internal static SpellRecipe DazeShade { get; } = WithEffect(new DazeShape(), DazeShadeCast.PrepareTime,
        DazeShadeCast.FlightLimit, FlyDaze, new EffectRule(SpellEventKind.Actor, DazeEnemy,
            SpellRepeat.OncePerPart, emits: SpellEventKind.StatusApplied), AtShadow, extraStops: SpellEventKind.Obstacle);

    internal static bool CanSendDaze(Actor caster, ActiveAbilityTarget target) =>
        target.Object is Actor actor && DazeShadeCast.CanReach(caster, actor, target);

    private static Vector3 AtShadow(in CastAim aim, Vector3 slot) => aim.Source + Vector3.forward * .22f;

    private static Vector2 DazeSide(Vector2 direction) => new Vector2(-direction.y, direction.x) *
        (direction.x < 0f ? -1f : 1f);

    private static Vector3 FlyDaze(in CastStep step, float age)
    {
        Actor actor = World.world.units.get(step.TargetId);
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
        if (!DazeShadeCast.CanTarget(world.Caster, request) || !DazeShadeCast.Confuse(actor) ||
            !actor.getStatusesDict().TryGetValue(DazeShadeCast.ConfusedId, out Status status) ||
            status.sim_object != actor || status.is_finished || status.getRemainingTime() <= 0d) return;
        context.Emit(new SpellEvent(SpellEventKind.StatusApplied, hit.Point, actor.id,
            (float)status.getRemainingTime(), hit.Direction));
    }

    private sealed class DazeShape() : RecipientShape<DazeShadeDrawing>(.22f, FlyDaze, false, AtShadow, chooseAtSlot: true)
    {
        protected override float Tail => DazeShadeCast.FoldTime;
        protected override float Fade => DazeShadeCast.FoldTime;
        protected override float Radius => DazeShadeCast.TipRadius;
        protected override SpellEventKind Success => SpellEventKind.StatusApplied;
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

        protected override DazeShadeDrawing Create(Transform root, int seed) => new(root);

        protected override void Flight(DazeShadeDrawing art, in SpellFrame frame, Vector2 offset,
            float gather, float travel, float fade) => Paint(art, frame, Mathf.SmoothStep(0f, 1f, gather), fade, false);

        protected override void Settle(DazeShadeDrawing art, in SpellFrame frame, Vector2 offset, float age, float progress) =>
            Paint(art, frame, 1f, progress, true);

        private static void Paint(DazeShadeDrawing art, in SpellFrame frame, float gather, float tuck, bool applied) =>
            art.Draw(frame.Position, frame.Forward, frame.Forward.x < 0f ? -1f : 1f, gather,
                Mathf.Clamp01(frame.Age / .19f), tuck, applied, frame.Size);
    }
}
