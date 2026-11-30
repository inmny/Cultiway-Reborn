using System;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.SpiritErodeCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    internal static SpellRecipe SpiritErode { get; } = WithEffect(new ErodeShape(), Windup, .24f, FlyErode,
        new EffectRule(SpellEventKind.Actor, ConsumeSpirit, SpellRepeat.OncePerPart,
            emits: SpellEventKind.ResourceDrained), AtHand, ErodeTime, SpellEventKind.Obstacle);

    internal static bool CanSendPlainErode(Actor caster, ActiveAbilityTarget request) =>
        caster?.data != null && request.Object is Actor { data: not null } actor &&
        CanReach(caster, actor, caster.current_position, World.world, request);

    private static float ErodeTime(CastStep step) => Mathf.Max(.04f, Vector2.Distance(step.Origin, step.Aim) / Speed);

    private static Vector3 FlyErode(in CastStep step, float age) =>
        Vector3.Lerp(step.Origin, step.Aim, Mathf.Clamp01(age / ErodeTime(step)));

    private static void ConsumeSpirit(SpellEffectContext effect)
    {
        var cast = (WorldSpellCast)effect.World;
        SpellEvent touch = effect.Result;
        Actor actor = World.world.units.get(touch.Target);
        if (actor?.data == null || !actor.isAlive() || !cast.Allows(touch.Point)) return;
        float drained = DrainSpirit(actor);
        if (drained > 0f)
            effect.Emit(new SpellEvent(SpellEventKind.ResourceDrained, touch.Point, actor.id, drained, touch.Direction));
    }

    private sealed class ErodeShape() : RecipientShape<ErodeArt>(.3f, FlyErode, false, chooseAtSlot: true), IWorldSpellPose
    {
        protected override float Tail => Fracture;
        protected override float TailLength(in SpellFrame frame) => ErodeArt.Scale(frame) > 1f ? .48f : Tail;
        protected override float Fade => Dissolve;
        protected override float Radius => SpiritErodeCast.Radius;
        protected override SpellEventKind Success => SpellEventKind.ResourceDrained;
        protected override AbilityCapsule Boundary(Actor actor) => Chest(actor);
        protected override Vector3? ReadAim(Actor actor) => SpatialActorPose.Foot(actor) +
            Vector3.forward * (SpatialActorPose.Height(actor) * .48f);
        protected override Vector3 ReadOrigin(Actor caster, Actor receiver, Vector2 direction, float reach) =>
            SpatialActorPose.Foot(caster) + Vector3.forward * (SpatialActorPose.Height(caster) * .48f) +
            (Vector3)direction * Mathf.Min(.24f, reach);
        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) =>
            CanReach(caster, actor, caster.current_position, World.world, target);
        protected override ErodeArt Create(Transform root, int seed) => new(root, seed);

        public bool PaintCaster(Actor caster, SpriteRenderer renderer, Vector2 forward, float elapsed)
        {
            if (renderer.sprite == null || elapsed < 0f || elapsed >= Windup + Recovery) return false;
            float back = elapsed < Windup ? Mathf.Sin(elapsed / Windup * Mathf.PI * .85f) : 0f;
            float send = elapsed >= Windup ? 1f - PixelMotion.EaseOut((elapsed - Windup) / Recovery) : 0f;
            SpiritErodeCast.PaintCaster(caster, renderer, forward, back, send);
            return true;
        }

        protected override SpellContact? FindObstacle(WorldSpellCast world, SpellInstance part, in AbilityCapsule from,
            in AbilityCapsule to, Vector2 forward)
        {
            float at = FirstWall(World.world, world.Order, from, to, out Vector3 point);
            if (ConstructedAbilityService.TryClipSpiritErode(from, to, world.AttackKingdom ?? world.Caster.kingdom,
                world.Caster.id, out float barrierAt, out Vector3 barrier) && barrierAt < at)
            {
                at = barrierAt;
                point = barrier;
            }
            return at <= 1f ? new SpellContact(at, new SpellEvent(SpellEventKind.Obstacle, point, direction: forward)) : null;
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind == Success && brush is WorldSpellBrush world &&
                world.FindArt<ErodeArt>(frame.Seed) is { } art)
                art.Drained = result.Amount;
            base.DrawFeedback(frame, result, brush);
        }

        protected override void Flight(ErodeArt art, in SpellFrame frame, Vector2 offset, float gather, float travel,
            float fade) =>
            art.Draw(frame, gather, travel, fade, false);

        protected override void Settle(ErodeArt art, in SpellFrame frame, Vector2 offset, float age, float progress) =>
            art.Draw(frame, 1f, 1f, progress, true);
    }

    private sealed class ErodeArt(Transform root, int seed) : IDisposable
    {
        private readonly SpiritErodeDrawing original = new(root, seed);
        private SpiritErodeGrandDrawing grand;
        internal float Drained;

        internal static float Scale(in SpellFrame frame) => Mathf.Max(WorldSpellEffects.GroundScale(frame.Size), frame.Size.z);

        internal void Draw(in SpellFrame frame, float gather, float travel, float fade, bool hit)
        {
            float size = Scale(frame);
            float amount = hit ? Drained : 0f;
            if (size > 1f)
                (grand ??= new SpiritErodeGrandDrawing(root)).Draw(frame.Position, frame.Forward, size,
                    gather, travel, hit || fade > 0f, fade, amount);
            else
            {
                grand?.Dispose();
                grand = null;
            }
            if (hit || fade > 0f) original.Settle(frame.Position, frame.Forward, fade, amount);
            else if (gather < 1f) original.Gather(frame.Position, frame.Forward, gather);
            else original.Fly(frame.Position, frame.Forward, travel);
        }

        public void Dispose()
        {
            original.Dispose();
            grand?.Dispose();
        }
    }
}
