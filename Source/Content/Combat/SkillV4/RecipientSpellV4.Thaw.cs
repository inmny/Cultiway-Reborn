using System;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    internal static SpellRecipe ThawAid { get; } = WithEffect(new ThawShape(), ThawAidCast.GatherTime,
        ThawAidCast.TravelTime, FlyWarmBreath, new EffectRule(SpellEventKind.Actor, ThawActor,
            SpellRepeat.OncePerPart, emits: SpellEventKind.StatusCleared), AtHand);

    internal static bool CanSendWarmth(Actor caster, ActiveAbilityTarget target) =>
        target.Object is Actor actor && ThawAidCast.CanReach(caster, actor, target);

    private static Vector3 FlyWarmBreath(in CastStep step, float age)
    {
        Actor actor = World.world.units.get(step.TargetId);
        Vector3 foot = actor?.data == null ? step.Aim : SpatialActorPose.Foot(actor);
        return ThawAidCast.BreathPoint(step.Origin, foot, Mathf.Clamp01(age / ThawAidCast.TravelTime));
    }

    private static void ThawActor(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        Actor actor = World.world.units.get(hit.Target);
        if (!world.Allows(hit.Point) || !ThawAidCast.HasActiveFreeze(actor)) return;
        if (CombatStatusEffects.RemoveStatus(actor, StatusEffects.Freeze) > 0 && !ThawAidCast.HasActiveFreeze(actor))
            context.Emit(new SpellEvent(SpellEventKind.StatusCleared, hit.Point, actor.id, 1f, hit.Direction));
    }

    private sealed class ThawShape() : RecipientShape<ThawArt>(.42f, FlyWarmBreath, true, chooseAtSlot: true)
    {
        protected override float Tail => ThawAidCast.MeltTime;
        protected override float Fade => ThawAidCast.EmptyTime;
        protected override float Radius => .12f;
        protected override SpellEventKind Success => SpellEventKind.StatusCleared;
        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) =>
            ThawAidCast.CanReach(caster, actor, target);
        protected override AbilityCapsule Boundary(Actor actor) => Feet(actor);
        protected override Vector3 ReadOrigin(Actor caster, Actor receiver, Vector2 direction, float reach) =>
            ThawAidCast.ReadHand(caster, direction, Vector2.Distance(receiver.current_position, caster.current_position));
        protected override ThawArt Create(Transform root, int seed) => new(new ThawAidDrawing(root, seed));

        protected override void FitArt(ThawArt art, Actor receiver, SpellInstance part)
        {
            art.Part = part;
            art.Height = Mathf.Clamp(SpatialActorPose.Height(receiver) * .70f, .68f, 1.12f);
        }

        protected override void Flight(ThawArt art, in SpellFrame frame, Vector2 offset, float gather, float travel, float fade)
        {
            if (fade > 0f)
            {
                art.Drawing.Finish(frame.Position, frame.Position, frame.Forward, art.Height, frame.Age,
                    fade * Fade, false, false, frame.Size);
                return;
            }
            SpellInstance part = art.Part;
            Vector3 origin = part?.Step.Origin ?? frame.Position;
            if (gather < 1f)
            {
                art.Drawing.Gather(origin, frame.Aim, frame.Forward, gather * ThawAidCast.GatherTime, gather, frame.Size);
                return;
            }
            float delay = ThawAidDrawing.TailLag(Vector2.Distance(origin, frame.Aim));
            Vector3 tail = part?.Recipe.Trajectory(part.Step, Mathf.Max(0f, frame.Age - delay * part.Duration)) ?? origin;
            art.Drawing.Travel(tail, frame.Position, frame.Position, tail, frame.Forward,
                ThawAidCast.GatherTime + frame.Age, travel, frame.Size);
        }

        protected override void Settle(ThawArt art, in SpellFrame frame, Vector2 offset, float age, float progress) =>
            art.Drawing.Finish(frame.Position, frame.Position, frame.Forward, art.Height, frame.Age + age,
                age, true, false, frame.Size);
    }

    private sealed class ThawArt(ThawAidDrawing drawing) : IDisposable
    {
        internal SpellInstance Part;
        internal float Height = 1f;
        internal ThawAidDrawing Drawing { get; } = drawing;
        public void Dispose() => Drawing.Dispose();
    }
}
