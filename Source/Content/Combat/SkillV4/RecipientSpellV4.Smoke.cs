using System;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.SmokePearlCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    internal static SpellRecipe SmokePearl { get; } = WithEffect(new SmokeShape(), 0f, .47f, FlySmoke,
        new EffectRule(SpellEventKind.Actor, ApplySmoke, SpellRepeat.OncePerPart, emits: SpellEventKind.StatusApplied),
        AtHand, SmokeTravel);

    internal static bool CanSendPlainSmoke(Actor caster, ActiveAbilityTarget target) =>
        target.Object is Actor actor && CanDeliverTo(caster, actor, target);

    private static float SmokeTravel(CastStep step) =>
        Mathf.Clamp(Vector2.Distance(step.Origin, step.Aim) / Speed, .16f, .47f);

    private static Vector3 SmokeAim(Actor actor) => SpatialActorPose.Foot(actor) + Vector3.forward * .13f;

    private static Vector3 FlySmoke(in CastStep step, float age)
    {
        Actor actor = World.world.units.get(step.TargetId);
        Vector3 target = Vector3.MoveTowards(step.Aim, actor?.data == null ? step.Aim : SmokeAim(actor), AimSpeed * age);
        float progress = Mathf.Clamp01(age / SmokeTravel(step));
        return Vector3.Lerp(step.Origin, target, progress) + Vector3.forward * (4f * Arc * progress * (1f - progress));
    }

    private static void ApplySmoke(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        Actor actor = World.world.units.get(hit.Target);
        if (actor?.data == null || !actor.isAlive() || !cast.Allows(hit.Point)) return;
        var foot = SpatialActorPose.Foot(actor);
        if (!cast.Allows(foot)) return;
        float duration = Conceal(cast.Caster, actor, cast.EffectScale);
        if (duration > 0f)
            context.Emit(new SpellEvent(SpellEventKind.StatusApplied, foot, actor.id, duration, hit.Direction));
    }

    private sealed class SmokeShape() : RecipientShape<SmokeArt>(.28f, FlySmoke, false, chooseAtSlot: true)
    {
        protected override float Tail => SplitTime;
        protected override float TailLength(in SpellFrame frame) => Size(frame) > 1f ? CurtainTime : Tail;
        protected override float Fade => FoldTime;
        protected override float Radius => SmokePearlCast.Radius;
        protected override SpellEventKind Success => SpellEventKind.StatusApplied;
        protected override AbilityCapsule Boundary(Actor actor) => Chest(actor);
        protected override Vector3? ReadAim(Actor actor) => SmokeAim(actor);
        protected override Vector3 ReadOrigin(Actor caster, Actor receiver, Vector2 direction, float reach) =>
            SpatialActorPose.Foot(caster) + (Vector3)(direction * Mathf.Min(.24f, reach)) + Vector3.forward * .32f;
        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) =>
            CanDeliverTo(caster, actor, target);
        protected override SmokeArt Create(Transform root, int seed) => new(new SmokePearlDrawing(root, false, Vector2.right));

        protected override void FitArt(SmokeArt art, Actor receiver, SpellInstance part)
        {
            art.Foot = SpatialActorPose.Foot(receiver);
            art.Part = part;
        }

        protected override void Flight(SmokeArt art, in SpellFrame frame, Vector2 offset, float gather, float travel,
            float fade) =>
            art.Drawing.Draw(frame.Position, frame.Position, art.Foot, frame.Forward, frame.Age,
                fade > 0f ? fade * Fade : -1f, false, Size(frame), runtimeSize: true);

        protected override void Settle(SmokeArt art, in SpellFrame frame, Vector2 offset, float age, float progress) =>
            art.Drawing.Draw(frame.Position, art.Part?.Frame.Position ?? frame.Position, art.Foot, frame.Forward,
                frame.Age + age, age, true, Size(frame), runtimeSize: true);

        private static float Size(in SpellFrame frame) => Mathf.Max(WorldSpellEffects.GroundScale(frame.Size), frame.Size.z);
    }

    private sealed class SmokeArt(SmokePearlDrawing drawing) : IDisposable
    {
        internal SpellInstance Part;
        internal Vector3 Foot;
        internal SmokePearlDrawing Drawing { get; } = drawing;
        public void Dispose() => Drawing.Dispose();
    }
}
