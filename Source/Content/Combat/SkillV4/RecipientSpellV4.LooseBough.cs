using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using Friflo.Engine.ECS;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.LooseBoughCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    internal static SpellRecipe LooseBough { get; } = WithEffect(new LooseBoughShape(), GatherTime, TravelTime,
        FlyBough, RecipientChange.Clear("bind").Rule(UnbindFoot), SpellOrigins.AtSource);

    private static Vector3 FlyBough(in CastStep step, float age) =>
        LeafAt(step.Origin, step.Aim, step.Forward, Mathf.Clamp01(age / TravelTime));

    private static void UnbindFoot(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        Actor actor = World.world.units.get(hit.Target);
        marks.TryGetValue(context.Part, out var held);
        if (actor?.data == null || held == null || !world.Allows(hit.Point)) return;
        context.EmitStatus(RemoveBinding(actor, held.Binding), SpatialActorPose.Foot(actor));
    }

    private sealed class LooseBoughShape()
        : PressedShape(Brushwork.SplitReed,Pigment.WildBough,SpellEventKind.StatusCleared,
            OpenTime,.72f,LooseBoughCast.EmptyTime,0f, FlyBough, false, SpellOrigins.AtSource, chooseAtSlot: true)
    {
        protected override float Radius => 0f;

        public override void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            base.UpdateLaunch(world, part);
            var held = marks.GetValue(part, static _ => new());
            Actor actor = NativeTarget(part.Step);
            if (!held.Binding.IsNull || actor?.data == null) return;
            var original = world.Order.WorldScope;
            var scope = original == null ? null :
                new ConstructionWorldScope(original.IsValid, (_, tile) => original.Allows(world.WorldAbility, tile));
            if (TrySelect(world.Caster, new ActiveAbilityTarget(actor, actor.current_position,
                    attackKingdom: world.AttackKingdom, worldScope: scope), out Entity binding))
                held.Binding = binding;
        }

        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) =>
            LooseBoughCast.CanReach(caster, actor, target);

        protected override AbilityCapsule Boundary(Actor actor)
        {
            Vector3 foot = SpatialActorPose.Foot(actor);
            return new AbilityCapsule(0, foot, foot, FootReach, null);
        }

        protected override Vector3 ReadOrigin(Actor caster, Actor receiver, Vector2 direction, float reach) =>
            SpatialActorPose.Foot(caster);
        protected override Vector3? ReadAim(Actor receiver) => SpatialActorPose.Foot(receiver);
    }
}
