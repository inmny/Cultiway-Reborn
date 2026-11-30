using System;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using Friflo.Engine.ECS;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.LooseBoughCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    internal static SpellRecipe LooseBough { get; } = WithEffect(new LooseBoughShape(), GatherTime, TravelTime,
        FlyBough, new EffectRule(SpellEventKind.Actor, UnbindFoot, SpellRepeat.OncePerPart,
            emits: SpellEventKind.StatusCleared), SpellOrigins.AtSource);

    private static Vector3 FlyBough(in CastStep step, float age) =>
        LeafAt(step.Origin, step.Aim, step.Forward, Mathf.Clamp01(age / TravelTime));

    private static void UnbindFoot(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        Actor actor = World.world.units.get(hit.Target);
        LooseBoughArt art = world.Visuals.FindArt<LooseBoughArt>(context.Part.Step.Index);
        if (actor?.data == null || art == null || !world.Allows(hit.Point) || RemoveBinding(actor, art.Binding) == 0) return;
        context.Emit(new SpellEvent(SpellEventKind.StatusCleared, SpatialActorPose.Foot(actor), actor.id, 1f, hit.Direction));
    }

    private sealed class LooseBoughShape()
        : RecipientShape<LooseBoughArt>(0f, FlyBough, false, SpellOrigins.AtSource, chooseAtSlot: true)
    {
        protected override float Tail => OpenTime;
        protected override float Fade => EmptyTime;
        protected override float Radius => 0f;
        protected override SpellEventKind Success => SpellEventKind.StatusCleared;

        public override void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            base.UpdateLaunch(world, part);
            LooseBoughArt art = world.Visuals.UseArt(part.Step.Index, static root => new LooseBoughArt(root));
            Actor actor = World.world.units.get(part.Step.TargetId);
            if (!art.Binding.IsNull || actor?.data == null) return;
            var original = world.Order.WorldScope;
            var scope = original == null ? null :
                new ConstructionWorldScope(original.IsValid, (_, tile) => original.Allows(world.WorldAbility, tile));
            if (TrySelect(world.Caster, new ActiveAbilityTarget(actor, actor.current_position,
                    attackKingdom: world.AttackKingdom, worldScope: scope), out Entity binding))
                art.Binding = binding;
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
        protected override LooseBoughArt Create(Transform root, int seed) => new(root);

        protected override void Flight(LooseBoughArt art, in SpellFrame frame, Vector2 offset, float gather,
            float travel, float fade)
        {
            bool flying = gather >= 1f;
            float clock = flying ? GatherTime + TravelTime * travel : GatherTime * gather;
            art.Use(frame.Size.z).Draw(At(frame, offset), frame.Forward, clock + fade * EmptyTime,
                flying ? GatherTime : -1f, fade > 0f ? clock : -1f, 0);
        }

        protected override void Settle(LooseBoughArt art, in SpellFrame frame, Vector2 offset, float age, float progress)
        {
            float clock = GatherTime + TravelTime * frame.Progress;
            art.Use(frame.Size.z).Draw(At(frame, offset), frame.Forward, clock + age, GatherTime, clock, 1);
        }

        private static Vector3 At(in SpellFrame frame, Vector2 offset) =>
            frame.Position + new Vector3(offset.x, 0f, offset.y);
    }

    private sealed class LooseBoughArt(Transform root) : IDisposable
    {
        internal Entity Binding;
        private LooseBoughDrawing drawing;

        internal LooseBoughDrawing Use(float scale) =>
            drawing ??= new LooseBoughDrawing(root, new SpellAppearance(scale, 0f));

        public void Dispose() => drawing?.Dispose();
    }
}
