using System;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.DawnChimeCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    internal static SpellRecipe DawnChime { get; } = WithEffect(new ChimeShape(), GatherTime, TravelTime, FlyChime,
        new EffectRule(SpellEventKind.Actor, WakeFriend, SpellRepeat.OncePerPart, emits: SpellEventKind.StatusCleared),
        AtHand);

    internal static bool CanChimeFriend(Actor caster, ActiveAbilityTarget target) =>
        target.Object is Actor actor && CanReach(caster, actor, target);

    private static Vector3 ChimeAim(Actor actor) => SpatialActorPose.Foot(actor) +
        Vector3.forward * (.24f * ChimeScale(actor));

    private static float ChimeScale(Actor actor) => Mathf.Clamp(SpatialActorPose.Height(actor) / .94f, .72f, 1.45f);

    private static Vector3 FlyChime(in CastStep step, float age)
    {
        Actor actor = World.world.units.get(step.TargetId);
        Vector3 aim = actor?.data == null ? step.Aim : ChimeAim(actor);
        float progress = Mathf.Clamp01(age / TravelTime);
        return Vector3.Lerp(step.Origin, aim, PixelMotion.EaseOut(progress)) +
               Vector3.forward * (.72f * progress * (1f - progress));
    }

    private static void WakeFriend(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        Actor actor = World.world.units.get(hit.Target);
        if (actor?.data == null || !actor.isAlive() || !world.Allows(hit.Point) ||
            ReadSleep(actor) is not { } sleep || !Wake(actor, sleep)) return;
        context.Emit(new SpellEvent(SpellEventKind.StatusCleared, hit.Point, actor.id, 1f, hit.Direction));
    }

    private sealed class ChimeShape() : RecipientShape<ChimeArt>(0f, FlyChime, true, chooseAtSlot: true)
    {
        protected override float Tail => WakeTime;
        protected override float TailLength(in SpellFrame frame) => ChimeArt.Size(frame) > 1f ? GrandWakeTime : Tail;
        protected override float Fade => EmptyTime;
        protected override float Radius => .12f;
        protected override SpellEventKind Success => SpellEventKind.StatusCleared;
        protected override AbilityCapsule Boundary(Actor actor) => Chest(actor);
        protected override Vector3? ReadAim(Actor actor) => ChimeAim(actor);
        protected override Vector3 ReadOrigin(Actor caster, Actor receiver, Vector2 direction, float reach) =>
            SpatialActorPose.Foot(caster) + Vector3.forward * (SpatialActorPose.Height(caster) * .54f);
        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) =>
            CanReach(caster, actor, target);
        protected override ChimeArt Create(Transform root, int seed) => new(root);
        protected override void FitArt(ChimeArt art, Actor receiver, SpellInstance part)
        {
            art.BodyScale = ChimeScale(receiver);
            art.Origin = part?.Step.Origin ?? art.Origin;
        }

        protected override void Flight(ChimeArt art, in SpellFrame frame, Vector2 offset, float gather, float travel,
            float fade)
        {
            float at = gather < 1f ? gather * GatherTime : GatherTime + frame.Age;
            art.Draw(frame, at, travel, fade > 0f ? fade * EmptyTime : -1f, false);
        }

        protected override void Settle(ChimeArt art, in SpellFrame frame, Vector2 offset, float age, float progress) =>
            art.Draw(frame, GatherTime + frame.Age, 1f, age, true);
    }

    private sealed class ChimeArt(Transform root) : IDisposable
    {
        private DawnChimeDrawing drawing;
        private bool large;
        internal Vector3 Origin;
        internal float BodyScale = 1f;

        internal static float Size(in SpellFrame frame) => Mathf.Max(WorldSpellEffects.GroundScale(frame.Size), frame.Size.z);

        internal void Draw(in SpellFrame frame, float at, float travel, float age, bool awakened)
        {
            float size = Size(frame);
            if (drawing == null || large != (size > 1f))
            {
                drawing?.Dispose();
                large = size > 1f;
                drawing = new DawnChimeDrawing(root, large);
            }
            float settled = age >= 0f ? at : -1f;
            drawing.Draw(Origin, frame.Position, frame.Forward, BodyScale, at + Mathf.Max(0f, age), travel, settled,
                awakened, false, 0, new SpellAppearance(size, 0f));
        }

        public void Dispose() => drawing?.Dispose();
    }
}
