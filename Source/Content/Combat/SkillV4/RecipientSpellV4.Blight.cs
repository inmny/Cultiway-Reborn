using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.ClearBlightCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    internal static SpellRecipe ClearBlight { get; } = WithEffect(new BlightShape(), ReleaseAt,
        ContactAt - ReleaseAt, FlyBlight, RecipientChange.Clear("blight").Rule(CleanBlight), AtHand);

    internal static bool CanClearAnyFriend(Actor caster, ActiveAbilityTarget target) =>
        target.Object is Actor actor && CanReach(caster, actor, target);

    private static Vector3 FlyBlight(in CastStep step, float age)
    {
        Actor actor = NativeTarget(step);
        return actor?.data == null ? step.Aim : LeafAt(step.Origin, actor, age + ReleaseAt, out _);
    }

    private static void CleanBlight(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        Actor actor = World.world.units.get(hit.Target);
        if (actor?.data == null || !actor.isAlive() || !cast.Allows(hit.Point) || !ClearPlague(actor)) return;
        context.Emit(new SpellEvent(SpellEventKind.StatusCleared, hit.Point, actor.id, 1f, hit.Direction));
    }

    private sealed class BlightShape() : PressedShape(Brushwork.Moxa,Pigment.WildBough,SpellEventKind.StatusCleared,
            ClearFor,GrandClear,EmptyFor,.32f, FlyBlight, true, chooseAtSlot: true)
    {
        protected override float Radius => .10f;
        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) => CanReach(caster, actor, target);

        protected override AbilityCapsule Boundary(Actor actor)
        {
            Vector3 shoulder = LeafAt(default, actor, ContactAt, out _);
            Vector3 chest = SpatialActorPose.Foot(actor) + Vector3.forward * (SpatialActorPose.Height(actor) * .47f);
            return new AbilityCapsule(0, chest, shoulder, .17f, null);
        }

        protected override Vector3 ReadOrigin(Actor caster, Actor receiver, Vector2 direction, float reach) =>
            SpatialActorPose.Hand(caster, direction, SpatialActorPose.Height(caster) * .32f);
    }
}
