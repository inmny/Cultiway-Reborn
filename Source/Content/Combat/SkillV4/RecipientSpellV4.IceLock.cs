using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.IceLockCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    internal static SpellRecipe IceLock { get; } = WithEffect(new LockShape(), Windup, .01f, SpellTrajectories.Still,
        RecipientChange.Apply("freeze", FreezeTime, false).Rule(BindIce),
        SpellOrigins.AtSlot);

    private static void BindIce(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        Actor actor = World.world.units.get(hit.Target);
        if (actor?.data == null || !actor.isAlive() || !world.Allows(hit.Point)) return;
        Actor caster = world.Caster;
        var status = CombatStatusEffects.ApplyConfirmedResult(actor, StatusEffects.Freeze, FreezeTime, caster,
            world.PowerFor(context.Part));
        context.EmitStatus(status, SpatialActorPose.Foot(actor));
    }

    private sealed class LockShape() : PressedShape(Brushwork.FrostFurls,Pigment.Glass,SpellEventKind.StatusApplied,
            ShatterTime,.64f,FadeTime,0f, SpellTrajectories.Still, true, SpellOrigins.AtSlot,
        chooseAtSlot: true,lasting:Brushwork.FrostLattice)
    {
        protected override float Radius => .095f;
        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) =>
            CanTarget(caster, target);
        protected override AbilityCapsule Boundary(Actor actor) => Chest(actor);
        protected override Vector3 ReadOrigin(Actor caster, Actor receiver, Vector2 direction, float reach) =>
            SpatialActorPose.Foot(receiver);
    }
}
