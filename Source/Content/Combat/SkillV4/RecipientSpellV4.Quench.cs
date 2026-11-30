using System;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.QuenchAllyCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    internal static SpellRecipe QuenchAlly { get; } = WithEffect(new QuenchShape(), GatherTime,
        TravelTime, FlyQuench, new EffectRule(SpellEventKind.Actor, QuenchPerson,
            SpellRepeat.OncePerPart, emits: SpellEventKind.Extinguished), AtHand);

    internal static bool CanQuenchAnyFriend(Actor caster, BaseSimObject target) =>
        target is Actor { data: not null } actor && SkillTargetRelationResolver.IsFriendly(caster, actor);

    private static Vector3 FlyQuench(in CastStep step, float age)
    {
        Actor actor = World.world.units.get(step.TargetId);
        Vector3 foot = actor?.data == null ? step.Aim : SpatialActorPose.Foot(actor);
        return WaterPoint(step.Origin, foot, Mathf.Clamp01(age / TravelTime));
    }

    private static void QuenchPerson(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        Actor actor = World.world.units.get(hit.Target);
        if (actor?.data == null || !actor.isAlive() || !cast.Allows(hit.Point)) return;
        var (mod, native) = PutOut(actor);
        int amount = mod + (native ? 1 : 0);
        if (amount > 0)
            context.Emit(new SpellEvent(SpellEventKind.Extinguished, SpatialActorPose.Foot(actor), actor.id, amount,
                hit.Direction));
    }

    private sealed class QuenchShape() : RecipientShape<QuenchArt>(.24f, FlyQuench, true, chooseAtSlot: true)
    {
        protected override float Tail => SteamTime;
        protected override float TailLength(in SpellFrame frame) => QuenchArt.Size(frame) > 1f ? GrandSettleTime : Tail;
        protected override float Fade => SplashTime;
        protected override float Radius => .12f;
        protected override SpellEventKind Success => SpellEventKind.Extinguished;
        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) =>
            CanReach(caster, actor, target);
        protected override AbilityCapsule Boundary(Actor actor) => Feet(actor);
        protected override Vector3 ReadOrigin(Actor caster, Actor receiver, Vector2 direction, float reach) =>
            ReadHand(caster, direction);
        protected override QuenchArt Create(Transform root, int seed) => new(root, seed);

        protected override void FitArt(QuenchArt art, Actor receiver, SpellInstance part)
        {
            art.Part = part;
            art.Foot = SpatialActorPose.Foot(receiver);
            art.Height = SpatialActorPose.Height(receiver);
        }

        protected override void Flight(QuenchArt art, in SpellFrame frame, Vector2 offset, float gather, float travel,
            float fade) => art.Draw(frame, gather, gather < 1f ? -1f : travel, fade > 0f ? fade * Fade : -1f, false);

        protected override void Settle(QuenchArt art, in SpellFrame frame, Vector2 offset, float age, float progress) =>
            art.Draw(frame, 1f, 1f, age, true);
    }

    private sealed class QuenchArt(Transform root, int seed) : IDisposable
    {
        internal SpellInstance Part;
        internal Vector3 Foot;
        internal float Height = 1f;
        private QuenchAllyDrawing drawing;
        private float lastSize;

        internal static float Size(in SpellFrame frame) => Mathf.Max(WorldSpellEffects.GroundScale(frame.Size), frame.Size.z);

        internal void Draw(in SpellFrame frame, float gather, float travel, float after, bool extinguished)
        {
            float size = Size(frame);
            if (drawing == null || Mathf.Abs(lastSize - size) > .025f)
            {
                drawing?.Dispose();
                lastSize = size;
                drawing = new QuenchAllyDrawing(root, seed, new SpellAppearance(size, 0f));
            }
            Vector3 hand = Part?.Step.Origin ?? frame.Position;
            Vector3 foot = after >= 0f ? frame.Position : Part == null ? frame.Aim : Foot;
            float time = gather * GatherTime + (travel > 0f ? frame.Age : 0f) + Mathf.Max(0f, after);
            drawing.Draw(hand, hand, foot, frame.Forward, Height, time, gather, travel, after,
                extinguished, false, Part != null ? AtProgress : null);
        }

        private Vector3 AtProgress(float progress) => Part.Recipe.Trajectory(Part.Step, progress * Part.Duration);

        public void Dispose() => drawing?.Dispose();
    }
}
