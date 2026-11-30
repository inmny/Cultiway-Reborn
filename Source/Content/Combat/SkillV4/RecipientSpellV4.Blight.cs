using System;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.ClearBlightCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    internal static SpellRecipe ClearBlight { get; } = WithEffect(new BlightShape(), ReleaseAt,
        ContactAt - ReleaseAt, FlyBlight, new EffectRule(SpellEventKind.Actor, CleanBlight,
            SpellRepeat.OncePerPart, emits: SpellEventKind.StatusCleared), AtHand);

    internal static bool CanClearAnyFriend(Actor caster, ActiveAbilityTarget target) =>
        target.Object is Actor actor && CanReach(caster, actor, target);

    private static Vector3 FlyBlight(in CastStep step, float age)
    {
        Actor actor = World.world.units.get(step.TargetId);
        return actor?.data == null ? step.Aim : LeafAt(step.Origin, actor, age + ReleaseAt, out _);
    }

    private static void CleanBlight(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        Actor actor = World.world.units.get(hit.Target);
        if (actor?.data == null || !actor.isAlive() || !cast.Allows(hit.Point) || !ClearPlague(actor)) return;
        context.Emit(new SpellEvent(SpellEventKind.StatusCleared, hit.Point, actor.id, 1f, hit.Direction));
    }

    private sealed class BlightShape() : RecipientShape<BlightArt>(.32f, FlyBlight, true, chooseAtSlot: true)
    {
        protected override float Tail => ClearFor;
        protected override float TailLength(in SpellFrame frame) => BlightArt.Size(frame) > 1f ? GrandClear : Tail;
        protected override float Fade => EmptyFor;
        protected override float Radius => .10f;
        protected override SpellEventKind Success => SpellEventKind.StatusCleared;
        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) => CanReach(caster, actor, target);

        protected override AbilityCapsule Boundary(Actor actor)
        {
            Vector3 shoulder = LeafAt(default, actor, ContactAt, out _);
            Vector3 chest = SpatialActorPose.Foot(actor) + Vector3.forward * (SpatialActorPose.Height(actor) * .47f);
            return new AbilityCapsule(0, chest, shoulder, .17f, null);
        }

        protected override Vector3 ReadOrigin(Actor caster, Actor receiver, Vector2 direction, float reach) =>
            SpatialActorPose.Hand(caster, direction, SpatialActorPose.Height(caster) * .32f);
        protected override BlightArt Create(Transform root, int seed) => new(root);

        protected override void FitArt(BlightArt art, Actor receiver, SpellInstance part)
        {
            art.Facing = receiver.flip ? Vector2.right : Vector2.left;
            art.Start = part?.Step.Origin ?? SpatialActorPose.Foot(receiver);
        }

        protected override void Flight(BlightArt art, in SpellFrame frame, Vector2 offset, float gather, float travel,
            float fade)
        {
            float pose = gather < 1f ? gather * ReleaseAt : Mathf.Lerp(ReleaseAt, ContactAt, travel);
            art.Draw(frame, pose, fade > 0f ? fade * Fade : -1f, false);
        }

        protected override void Settle(BlightArt art, in SpellFrame frame, Vector2 offset, float age, float progress) =>
            art.Draw(frame, ContactAt, age, true);
    }

    private sealed class BlightArt(Transform root) : IDisposable
    {
        internal Vector3 Start;
        internal Vector2 Facing = Vector2.right;
        private ClearBlightDrawing drawing;
        private float lastSize;

        internal static float Size(in SpellFrame frame) => Mathf.Max(WorldSpellEffects.GroundScale(frame.Size), frame.Size.z);

        internal void Draw(in SpellFrame frame, float pose, float age, bool cleared)
        {
            float size = Size(frame);
            if (drawing == null || Mathf.Abs(lastSize - size) > .025f)
            {
                drawing?.Dispose();
                lastSize = size;
                drawing = new ClearBlightDrawing(root, new SpellAppearance(size, 0f));
            }
            float settle = cleared ? size > 1f ? GrandClear : ClearFor : EmptyFor;
            drawing.Draw(Start, frame.Position, frame.Forward, Facing, pose, age, settle, pose >= ReleaseAt, cleared);
        }

        public void Dispose() => drawing?.Dispose();
    }
}
