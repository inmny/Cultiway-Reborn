using System;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    internal static SpellRecipe SpiritPearl { get; } = Build(new PearlShape(), 0f, .55f, FlyPearl, RestoreSpirit, RecipientChange.Restore("spirit", SpiritPearlCast.Recovery),
        duration: PearlTravel, extraStops: SpellEventKind.Intercepted);

    internal static bool CanSendSpirit(Actor caster, ActiveAbilityTarget target) =>
        target.Object is Actor actor && SpiritPearlCast.CanReach(caster, actor, caster.current_position, target);

    private static float RestoreSpirit(WorldSpellCast world, Actor actor) =>
        CombatResourceEffects.RestoreWakan(actor, SpiritPearlCast.Recovery * world.EffectScale);

    private static float PearlTravel(CastStep step) =>
        Mathf.Clamp(Vector2.Distance(step.Origin, step.Aim) / SpiritPearlCast.Speed, .20f, .55f);

    private static Vector3 FlyPearl(in CastStep step, float age)
    {
        float progress = Mathf.Clamp01(age / PearlTravel(step));
        Actor actor = NativeTarget(step);
        Vector3 target = actor?.data == null ? step.Aim :
            Vector3.MoveTowards(step.Aim, ChestCentre(actor), SpiritPearlCast.SteeringSpeed * age);
        return Vector3.Lerp(step.Origin, target, progress) +
            Vector3.forward * (4f * SpiritPearlCast.ArcHeight * progress * (1f - progress));
    }

    private static Vector3 ChestCentre(Actor actor)
    {
        AbilityCapsule body = Chest(actor);
        return (body.A + body.B) * .5f;
    }

    private sealed class PearlShape() : RecipientShape<PearlArt>(.25f, FlyPearl, false), ISpellShadowArt
    {
        protected override float Tail => SpiritPearlCast.BrightAfter;
        protected override float Fade => SpiritPearlCast.FadeAfter;
        protected override float Radius => SpiritPearlCast.PearlRadius;
        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) => CanSendSpirit(caster, target);
        protected override AbilityCapsule Boundary(Actor actor) => Chest(actor);
        protected override Vector3? ReadAim(Actor receiver) => ChestCentre(receiver);
        protected override PearlArt Create(Transform root, int seed) => new(new SpiritPearlDrawing(root, seed));

        protected override SpellContact? FindObstacle(WorldSpellCast world, SpellInstance part, in AbilityCapsule from,
            in AbilityCapsule to, Vector2 forward)
        {
            return ConstructedAbilityService.TryClipSnowball(from, to, world.AttackKingdom ?? world.Caster.kingdom,
                world.Caster.id, out float at, out Vector3 point, out _) && world.Allows(point)
                ? new SpellContact(at, new SpellEvent(SpellEventKind.Intercepted, point, direction: forward))
                : null;
        }

        protected override void Flight(PearlArt art, in SpellFrame frame, Vector2 offset,
            float gather, float travel, float fade)
        {
            art.Record(frame);
            float after = fade > 0f ? fade * Fade : -1f;
            art.Drawing.Draw(frame.Position, frame.Position, frame.Forward, frame.Age + Mathf.Max(0f, after),
                after, false, frame.Size);
        }

        protected override void Settle(PearlArt art, in SpellFrame frame, Vector2 offset, float age, float progress)
        {
            art.Record(frame);
            art.Drawing.Draw(frame.Position, frame.Position, frame.Forward, frame.Age + age, age, true, frame.Size);
        }
    }

    private sealed class PearlArt(SpiritPearlDrawing drawing) : IDisposable
    {
        private Vector3 previous;
        private float at = -1f;
        internal SpiritPearlDrawing Drawing { get; } = drawing;

        internal void Record(in SpellFrame frame)
        {
            if (frame.Age <= at) return;
            if (at >= 0f) Drawing.LeaveTrail(previous, frame.Position, at, frame.Age);
            previous = frame.Position;
            at = frame.Age;
        }

        public void Dispose() => Drawing.Dispose();
    }
}
