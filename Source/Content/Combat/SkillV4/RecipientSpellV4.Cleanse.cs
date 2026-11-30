using System;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    internal static SpellRecipe CleansePoison { get; } = WithEffect(new CleanseShape(), CleansePoisonCast.GatherTime,
        CleansePoisonCast.TravelTime, FlyCleanse, new EffectRule(SpellEventKind.Actor, RemovePoison,
            SpellRepeat.OncePerPart, emits: SpellEventKind.StatusCleared), AtHand);

    internal static bool CanChooseCleanseFriend(Actor caster, BaseSimObject target) =>
        target is Actor actor && SkillTargetRelationResolver.IsFriendly(caster, actor);

    internal static bool CanSendCleanse(Actor caster, ActiveAbilityTarget target) =>
        target.Object is Actor actor && CleansePoisonCast.CanReach(caster, actor, target);

    private static Vector3 FlyCleanse(in CastStep step, float age)
    {
        Actor actor = World.world.units.get(step.TargetId);
        Vector3 aim = actor?.data == null ? step.Aim : CleansePoisonCast.TouchPoint(SpatialActorPose.Foot(actor),
            SpatialActorPose.Height(actor), step.Forward);
        return Vector3.Lerp(step.Origin, aim, Mathf.Clamp01(age / CleansePoisonCast.TravelTime));
    }

    private static void RemovePoison(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        Actor actor = World.world.units.get(hit.Target);
        if (!world.Allows(hit.Point) || !CleansePoisonCast.HasActivePoison(actor)) return;
        int removed = CombatStatusEffects.RemoveStatus(actor, StatusEffects.Poison);
        if (removed > 0 && !CleansePoisonCast.HasActivePoison(actor))
            context.Emit(new SpellEvent(SpellEventKind.StatusCleared, SpatialActorPose.Foot(actor),
                actor.id, removed, hit.Direction));
    }

    private sealed class CleanseShape()
        : RecipientShape<CleanseArt>(.29f, FlyCleanse, true, chooseAtSlot: true), IWorldSpellPose
    {
        protected override float Tail => CleansePoisonCast.CleanAfter;
        protected override float Fade => CleansePoisonCast.EmptyAfter;
        protected override float Radius => .09f;
        protected override SpellEventKind Success => SpellEventKind.StatusCleared;

        public bool PaintCaster(Actor caster, SpriteRenderer renderer, Vector2 forward, float elapsed) =>
            CleansePoisonCast.PaintSend(caster, renderer, forward, elapsed, elapsed < CleansePoisonCast.GatherTime
                ? -1f : CleansePoisonCast.GatherTime, elapsed >= CleansePoisonCast.GatherTime);

        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) =>
            CleansePoisonCast.CanReach(caster, actor, target);
        protected override AbilityCapsule Boundary(Actor actor) => Chest(actor);
        protected override Vector3 ReadOrigin(Actor caster, Actor receiver, Vector2 direction, float reach) =>
            SpatialActorPose.Hand(caster, direction, SpatialActorPose.Height(caster) * .42f);
        protected override CleanseArt Create(Transform root, int seed) => new(new CleansePoisonDrawing(root, seed));

        protected override void FitArt(CleanseArt art, Actor receiver, SpellInstance part)
        {
            art.Actor = receiver;
            art.Identity = receiver.data;
            art.Part = part;
        }

        protected override void Flight(CleanseArt art, in SpellFrame frame, Vector2 offset, float gather, float travel,
            float fade)
        {
            if (fade > 0f)
            {
                art.Drawing.Finish(frame.Position, frame.Forward, art.Height, fade * Fade, false, false, frame.Size);
                return;
            }
            Vector2 projected = (Vector2)frame.Velocity + Vector2.up * frame.Velocity.z;
            Vector2 direction = projected.sqrMagnitude > .0001f ? projected.normalized : frame.Forward;
            art.Drawing.Travel(frame.Position, direction, art.Heel, art.Height, gather, travel, gather >= 1f, frame.Size);
        }

        protected override void Settle(CleanseArt art, in SpellFrame frame, Vector2 offset, float age, float progress) =>
            art.Drawing.Finish(art.Part?.Frame.Position ?? frame.Position, frame.Forward, art.Height, age,
                true, false, frame.Size);
    }

    private sealed class CleanseArt(CleansePoisonDrawing drawing) : IDisposable
    {
        internal Actor Actor;
        internal ActorData Identity;
        internal SpellInstance Part;
        internal readonly CleansePoisonDrawing Drawing = drawing;
        private bool Present => Actor?.data != null && Actor.data == Identity && Actor.isAlive();
        internal float Height => Present ? SpatialActorPose.Height(Actor) : 1f;
        internal Vector2? Heel => Present ? Actor.current_position : null;
        public void Dispose() => Drawing.Dispose();
    }
}
