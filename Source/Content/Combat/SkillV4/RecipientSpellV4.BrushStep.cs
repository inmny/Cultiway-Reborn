using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.BrushStepCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    private const float BrushTravel = ContactTime - ReleaseTime;

    internal static SpellRecipe BrushStep { get; } = WithEffect(new BrushStepShape(), ReleaseTime, BrushTravel,
        FlyBrush, RecipientChange.Clear("slow").Rule(ClearFootSlow), SpellOrigins.AtSource);

    private static Vector3 FlyBrush(in CastStep step, float age)
    {
        Actor actor = NativeTarget(step);
        Vector3 foot = actor?.data == null ? step.Aim : SpatialActorPose.Foot(actor);
        float progress = Mathf.Clamp01(age / BrushTravel);
        return Vector3.Lerp(step.Origin, foot, progress * (1.65f - .65f * progress));
    }

    private static void ClearFootSlow(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        Actor actor = World.world.units.get(hit.Target);
        var held = marks.GetValue(context.Part, static _ => new());
        if (actor?.data == null || !world.Allows(hit.Point) || held.Slow == null) return;
        context.EmitStatus(ClearSlowness(actor, held.Slow, held.SlowId), SpatialActorPose.Foot(actor));
    }

    private sealed class BrushStepShape()
        : PressedShape(Brushwork.BroomSweep,Pigment.Glass,SpellEventKind.StatusCleared,
            FinishTime,.78f,BrushStepCast.EmptyTime,0f, FlyBrush, true, SpellOrigins.AtSource, chooseAtSlot: true)
    {

        public override void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            base.UpdateLaunch(world, part);
            Actor receiver = NativeTarget(part.Step);
            var held = marks.GetValue(part, static _ => new());
            if (held.Slow == null && receiver?.data != null && ReadSlowness(receiver) is { } slow)
            {
                held.Slow = slow;
                held.SlowId = slow.id;
            }
        }

        public override SpellEventKind CollectContacts(WorldSpellCast world, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            marks.TryGetValue(part, out var held);
            Actor actor = NativeTarget(part.Step);
            if (actor?.data != null && (held?.Slow == null || held.Slow.id != held.SlowId || ReadSlowness(actor) != held.Slow))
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
    }
}
