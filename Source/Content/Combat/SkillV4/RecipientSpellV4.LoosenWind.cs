using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.LoosenWindCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    internal static SpellRecipe LoosenWind { get; } = WithEffect(new LoosenShape(), GatherTime, TravelTime,
        FlyLoosen, RecipientChange.Clear("slow").Rule(ClearSlow), SpellOrigins.AtSource);

    internal static bool CanSendLoosening(Actor caster, ActiveAbilityTarget target) =>
        target.Object is Actor actor && CanReach(caster, actor, target);

    private static Vector3 FlyLoosen(in CastStep step, float age)
    {
        Actor actor = NativeTarget(step);
        if (actor?.data == null && !IsLocal(step)) return step.Origin;
        float progress = Mathf.Clamp01(age / TravelTime);
        return Vector3.Lerp(step.Origin, IsLocal(step) ? step.Aim : SpatialActorPose.Foot(actor), progress) +
            Vector3.forward * (.72f * progress * (1f - progress));
    }

    private static void ClearSlow(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        Actor actor = World.world.units.get(hit.Target);
        if (actor?.data == null || !world.Allows(hit.Point)) return;
        context.EmitStatus(RemoveSlow(actor), SpatialActorPose.Foot(actor));
    }

    private sealed class LoosenShape()
        : PressedShape(Brushwork.SilkLoop,Pigment.Spirit,SpellEventKind.StatusCleared,
            LoosenTime,GrandRecovery,EmptyTime,0f, FlyLoosen, true, SpellOrigins.AtSource, chooseAtSlot: true)
    {
        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) =>
            CanReach(caster, actor, target);
        protected override AbilityCapsule Boundary(Actor actor) => Feet(actor);
        protected override Vector3 ReadOrigin(Actor caster, Actor receiver, Vector2 direction, float reach) =>
            SpatialActorPose.Foot(caster);
        protected override Vector3? ReadAim(Actor receiver) => SpatialActorPose.Foot(receiver);
    }
}
