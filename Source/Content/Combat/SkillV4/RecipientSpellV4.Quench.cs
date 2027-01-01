using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.QuenchAllyCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    internal static SpellRecipe QuenchAlly { get; } = WithEffect(new QuenchShape(), GatherTime,
        TravelTime, FlyQuench, RecipientChange.Clear("burn", SpellEventKind.Extinguished).Rule(QuenchPerson), AtHand);

    internal static bool CanQuenchAnyFriend(Actor caster, BaseSimObject target) =>
        target is Actor { data: not null } actor && SkillTargetRelationResolver.IsFriendly(caster, actor);

    private static Vector3 FlyQuench(in CastStep step, float age)
    {
        Actor actor = NativeTarget(step);
        Vector3 foot = actor?.data == null ? step.Aim : SpatialActorPose.Foot(actor);
        return WaterPoint(step.Origin, foot, Mathf.Clamp01(age / TravelTime));
    }

    private static void QuenchPerson(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        Actor actor = World.world.units.get(hit.Target);
        if (actor?.data == null || !actor.isAlive() || !cast.Allows(hit.Point)) return;
        var (mod, native) = PutOut(actor);
        int amount = mod + (native ? 1 : 0);
        if (amount > 0)
            context.Emit(new SpellEvent(SpellEventKind.Extinguished, SpatialActorPose.Foot(actor), actor.id, amount,
                hit.Direction, SpellSubject.Actor));
    }

    private sealed class QuenchShape() : PressedShape(Brushwork.RainLadle,Pigment.Jade,SpellEventKind.Extinguished,
            SteamTime,GrandSettleTime,SplashTime,.24f, FlyQuench, true, chooseAtSlot: true)
    {
        protected override float Radius => .12f;
        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) =>
            CanReach(caster, actor, target);
        protected override AbilityCapsule Boundary(Actor actor) => Feet(actor);
        protected override Vector3 ReadOrigin(Actor caster, Actor receiver, Vector2 direction, float reach) =>
            ReadHand(caster, direction);
    }
}
