using System;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Components;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.MudSnareCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    internal static SpellRecipe MudSnare { get; } = WithEffect(new MudShape(), Windup, Travel, FlyMud,
        new EffectRule(SpellEventKind.Actor, StickMud, SpellRepeat.OncePerPart, emits: SpellEventKind.StatusApplied),
        AtHand, extraStops: SpellEventKind.Obstacle | SpellEventKind.Blocked);

    private static Vector3 FlyMud(in CastStep step, float age)
    {
        Actor actor = World.world.units.get(step.TargetId);
        Vector3 foot = actor?.data == null ? step.Aim : SpatialActorPose.Foot(actor);
        float progress = Mathf.Clamp01(age / Travel);
        Vector3 point = Vector3.Lerp(step.Origin, foot, progress * (1.45f - .45f * progress));
        point.z = Mathf.Lerp(step.Origin.z, foot.z, progress) + .80f * progress * (1f - progress);
        return point;
    }

    private static void StickMud(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        Actor actor = World.world.units.get(hit.Target);
        if (!IsGrounded(World.world, actor) || !cast.Allows(hit.Point) ||
            CombatStatusEffects.TryGetActiveStatus(actor, StatusEffects.Slow, out _)) return;
        Entity slow = ApplySlow(actor, cast.Caster, cast.Caster.GetExtend().GetPowerLevel());
        if (!slow.IsNull)
            context.Emit(new SpellEvent(SpellEventKind.StatusApplied, hit.Point, actor.id,
                slow.GetComponent<AliveTimeLimit>().value, hit.Direction));
    }

    private sealed class MudShape() : RecipientShape<MudArt>(.45f, FlyMud, true, chooseAtSlot: true)
    {
        protected override float Tail => MudSnareDrawing.ImpactTime;
        protected override float TailLength(in SpellFrame frame) => MudArt.Size(frame) > 1f ? 1.20f : Tail;
        protected override float Fade => MudSnareDrawing.MissTime;
        protected override float Radius => .12f;
        protected override SpellEventKind Success => SpellEventKind.StatusApplied;
        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) =>
            CanTarget(caster, target);
        protected override AbilityCapsule Boundary(Actor actor) => Feet(actor);
        protected override Vector3 ReadOrigin(Actor caster, Actor receiver, Vector2 direction, float reach) =>
            ReadClodStart(SpatialActorPose.Foot(caster), direction,
                Vector2.Distance(caster.current_position, receiver.current_position), 1f);

        protected override SpellContact? FindObstacle(WorldSpellCast world, SpellInstance part, in AbilityCapsule from,
            in AbilityCapsule to, Vector2 forward)
        {
            float radius = MudRadius * WorldSpellEffects.GroundScale(part.Frame.Size);
            Kingdom kingdom = world.AttackKingdom ?? world.Caster.kingdom;
            float at = FirstBlock(World.world, world.Caster, world.Order, kingdom, from.B, to.B, radius,
                planar: part.Recipe.Trajectory == (TrajectoryRule)FlyMud);
            if (WorldSpellCast.FindBarrier(world.Caster, world.Caster.id, kingdom, from.B, to.B, radius, out var ward) &&
                ward.Fraction < at)
                return new SpellContact(ward.Fraction, new SpellEvent(SpellEventKind.Blocked, ward.Point, direction: forward));
            return at <= 1f ? new SpellContact(at, new SpellEvent(SpellEventKind.Obstacle,
                Vector3.Lerp(from.B, to.B, at), direction: forward)) : null;
        }

        protected override MudArt Create(Transform root, int seed) => new(root, seed);

        protected override void FitArt(MudArt art, Actor receiver, SpellInstance part)
        {
            art.Target = receiver;
            art.Identity = receiver.data;
        }

        protected override void Flight(MudArt art, in SpellFrame frame, Vector2 offset, float gather, float travel, float fade)
        {
            art.Fit(frame);
            if (art.Grand is { } grand)
                grand.DrawClump(frame.Position, frame.Forward, gather * Windup + frame.Age, travel, fade);
            else art.Drawing.DrawClump(frame.Position, frame.Forward, gather, gather < 1f ? -1f : travel,
                fade > 0f ? fade : -1f);
        }

        protected override void Settle(MudArt art, in SpellFrame frame, Vector2 offset, float age, float progress)
        {
            art.Fit(frame);
            art.ReadThread(frame.Position, age);
            float broken = art.BrokenAt < 0f ? -1f : age - art.BrokenAt;
            if (art.Grand is { } grand)
                grand.DrawImpact(frame.Position, frame.Forward, age, art.Thread, broken);
            else art.Drawing.DrawImpact(frame.Position, frame.Forward, age, art.Thread, broken);
        }
    }

    private sealed class MudArt(Transform root, int seed) : IDisposable
    {
        internal readonly MudSnareDrawing Drawing = new(root, seed);
        internal MudSnareGrandDrawing Grand;
        internal Actor Target;
        internal ActorData Identity;
        internal Vector2 Thread;
        internal float BrokenAt = -1f;
        private Entity initialSlow;
        private float lastSize;

        internal static float Size(in SpellFrame frame) => Mathf.Max(WorldSpellEffects.GroundScale(frame.Size), frame.Size.z);

        internal void Fit(in SpellFrame frame)
        {
            float size = Size(frame);
            if (Mathf.Abs(size - lastSize) <= .025f) return;
            lastSize = size;
            Grand?.Dispose();
            Grand = size > 1f ? new MudSnareGrandDrawing(root, seed, new SpellAppearance(size, 0f)) : null;
        }

        internal void ReadThread(Vector2 contact, float age)
        {
            if (BrokenAt >= 0f) return;
            if (initialSlow.IsNull) Thread = contact;
            if (age >= ThreadHold || Target?.data != Identity || !IsGrounded(World.world, Target) ||
                !CombatStatusEffects.TryGetActiveStatus(Target, StatusEffects.Slow, out Entity current) ||
                !initialSlow.IsNull && current != initialSlow)
            {
                BrokenAt = age;
                return;
            }
            initialSlow = current;
            Vector2 step = Target.current_position - contact;
            Thread = contact + Vector2.ClampMagnitude(step, ThreadReach);
            if (step.sqrMagnitude > ThreadReach * ThreadReach) BrokenAt = age;
        }

        public void Dispose()
        {
            Drawing.Dispose();
            Grand?.Dispose();
        }
    }
}
