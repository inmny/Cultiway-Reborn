using System;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.LoosenWindCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    internal static SpellRecipe LoosenWind { get; } = WithEffect(new LoosenShape(), GatherTime, TravelTime,
        FlyLoosen, new EffectRule(SpellEventKind.Actor, ClearSlow, SpellRepeat.OncePerPart,
            emits: SpellEventKind.StatusCleared), SpellOrigins.AtSource);

    internal static bool CanSendLoosening(Actor caster, ActiveAbilityTarget target) =>
        target.Object is Actor actor && CanReach(caster, actor, target);

    private static Vector3 FlyLoosen(in CastStep step, float age)
    {
        Actor actor = World.world.units.get(step.TargetId);
        if (actor?.data == null) return step.Origin;
        float progress = Mathf.Clamp01(age / TravelTime);
        return Vector3.Lerp(step.Origin, SpatialActorPose.Foot(actor), progress) +
            Vector3.forward * (.72f * progress * (1f - progress));
    }

    private static void ClearSlow(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        Actor actor = World.world.units.get(hit.Target);
        if (actor?.data == null || !world.Allows(hit.Point)) return;
        int count = RemoveSlow(actor);
        if (count > 0)
            context.Emit(new SpellEvent(SpellEventKind.StatusCleared, SpatialActorPose.Foot(actor),
                actor.id, count, hit.Direction));
    }

    private sealed class LoosenShape()
        : RecipientShape<LoosenArt>(0f, FlyLoosen, true, SpellOrigins.AtSource, chooseAtSlot: true)
    {
        protected override float Tail => LoosenTime;
        protected override float TailLength(in SpellFrame frame) => frame.Size.z > 1f ? GrandRecovery : Tail;
        protected override float Fade => EmptyTime;
        protected override SpellEventKind Success => SpellEventKind.StatusCleared;
        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) =>
            CanReach(caster, actor, target);
        protected override AbilityCapsule Boundary(Actor actor) => Feet(actor);
        protected override Vector3 ReadOrigin(Actor caster, Actor receiver, Vector2 direction, float reach) =>
            SpatialActorPose.Foot(caster);
        protected override Vector3? ReadAim(Actor receiver) => SpatialActorPose.Foot(receiver);
        protected override LoosenArt Create(Transform root, int seed) => new(root);
        protected override void FitArt(LoosenArt art, Actor receiver, SpellInstance part) => art.FootScale = FootScale(receiver);

        protected override void Flight(LoosenArt art, in SpellFrame frame, Vector2 offset, float gather, float travel,
            float fade)
        {
            float clock = GatherTime * gather + TravelTime * travel;
            art.Use(frame.Size.z).Draw(frame.Position, frame.Forward, art.FootScale, clock,
                gather >= 1f, travel, fade > 0f ? fade * EmptyTime : -1f, false);
        }

        protected override void Settle(LoosenArt art, in SpellFrame frame, Vector2 offset, float age, float progress) =>
            art.Use(frame.Size.z).Draw(frame.Position, frame.Forward, art.FootScale, GatherTime + TravelTime + age,
                true, 1f, age, true);
    }

    private sealed class LoosenArt(Transform root) : IDisposable
    {
        internal float FootScale = .85f;
        private LoosenWindDrawing drawing;
        private float visual;

        internal LoosenWindDrawing Use(float scale)
        {
            if (drawing == null || Mathf.Abs(scale - visual) > .025f)
            {
                drawing?.Dispose();
                visual = scale;
                drawing = new LoosenWindDrawing(root, new SpellAppearance(scale, 0f));
            }
            return drawing;
        }

        public void Dispose() => drawing?.Dispose();
    }
}
