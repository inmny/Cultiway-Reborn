using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.WakeSparkCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    internal static SpellRecipe WakeSpark { get; } = WithEffect(new WakeShape(), GatherTime, TravelTime, FlyWake,
        new EffectRule(SpellEventKind.Actor, ClearWakeStun, SpellRepeat.OncePerPart, emits: SpellEventKind.StatusCleared), AtHand);

    private static Vector3 FlyWake(in CastStep step, float age)
    {
        Actor target = World.world.units.get(step.TargetId);
        Vector3 foot = target?.data != null ? SpatialActorPose.Foot(target) : step.Aim;
        return BoltPoint(step.Origin, foot, step.Forward, WakeScale(target), 1.2f, Mathf.Clamp01(age / TravelTime));
    }

    private static float WakeScale(Actor target) => target?.data == null ? 1f :
        Mathf.Clamp(SpatialActorPose.Height(target) * .85f, .72f, 1.25f);

    private static void ClearWakeStun(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        SpellEvent touch = context.Result;
        Actor ally = World.world.units.get(touch.Target);
        WakeArt art = world.Visuals.FindArt<WakeArt>(context.Part.Step.Index);
        if (art == null || !art.HasStun(ally) || !world.Allows(touch.Point)) return;
        Status stun = art.Stun;
        ally.finishStatusEffect(stun.asset.id);
        if (stun.is_finished && FindStun(ally) == null)
            context.Emit(new SpellEvent(SpellEventKind.StatusCleared, SpatialActorPose.Foot(ally), ally.id, 1f,
                touch.Direction));
    }

    private sealed class WakeShape() : RecipientShape<WakeArt>(0f, FlyWake, true, chooseAtSlot: true)
    {
        protected override float Tail => RecoilTime;
        protected override float TailLength(in SpellFrame frame) => frame.Size.z > 1f ? BridgeRecoilTime : Tail;
        protected override float Fade => EmptyTime;
        protected override float Radius => .045f;
        protected override SpellEventKind Success => SpellEventKind.StatusCleared;
        protected override AbilityCapsule Boundary(Actor actor) => Feet(actor);
        protected override Vector3? ReadAim(Actor receiver) => SpatialActorPose.Foot(receiver);
        protected override Vector3 ReadOrigin(Actor caster, Actor receiver, Vector2 direction, float reach) =>
            SpatialActorPose.Hand(caster, direction, Mathf.Min(SpatialActorPose.Height(caster) * .24f, .38f));
        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) =>
            CanReach(caster, actor, target) && FindStun(actor) != null;
        protected override bool CanTouch(Actor actor) => FindStun(actor) != null;

        public override void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            base.UpdateLaunch(world, part);
            Art(world.Visuals, part.Step.Index).Track(part);
        }

        public override SpellEventKind CollectContacts(WorldSpellCast world, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            Actor target = World.world.units.get(part.Step.TargetId);
            if (target?.data != null && !Art(world.Visuals, part.Step.Index).HasStun(target))
            {
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, part.Frame.Position)));
                return SpellEventKind.None;
            }
            return base.CollectContacts(world, part, next, contacts);
        }

        private static WakeArt Art(WorldSpellBrush world, int index) =>
            world.UseArt(index, root => new WakeArt(root, unchecked((int)world.Cast.Id - index)));

        protected override WakeArt Create(Transform root, int seed) => new(root, seed);
        protected override void Flight(WakeArt art, in SpellFrame frame, Vector2 offset, float gather, float travel,
            float fade) => art.Draw(frame, offset, gather, travel, fade > 0f ? fade * Fade : -1f, false);
        protected override void Settle(WakeArt art, in SpellFrame frame, Vector2 offset, float age, float progress) =>
            art.Draw(frame, offset, 1f, frame.Progress, age, true);
    }

    private sealed class WakeArt(Transform root, int seed) : IDisposable
    {
        private WakeSparkDrawing drawing;
        private SpellInstance part;
        private ActorData identity;
        private long stunId;
        internal Status Stun { get; private set; }

        internal void Track(SpellInstance current)
        {
            part = current;
            Actor actor = World.world.units.get(current.Step.TargetId);
            if (Stun != null || actor?.data == null || FindStun(actor) is not { } stun) return;
            identity = actor.data;
            Stun = stun;
            stunId = stun.id;
        }

        internal bool HasStun(Actor target) => target?.data != null && target.data == identity && Stun != null &&
            Stun.id == stunId && FindStun(target) == Stun;

        internal void Draw(in SpellFrame frame, Vector2 offset, float gather, float travel, float fade, bool woke)
        {
            drawing ??= new WakeSparkDrawing(root, seed, new SpellAppearance(frame.Size.z, 0f));
            Vector3 shift = new(offset.x, 0f, offset.y);
            Vector3 point = frame.Position + shift;
            Vector3 origin = (part?.Step.Origin ?? frame.Position) + shift;
            Vector2 axis = part?.Step.Forward ?? frame.Forward;
            float duration = part?.Duration ?? TravelTime;
            float clock = gather < 1f ? GatherTime * gather : GatherTime + travel * duration;
            float resolved = fade >= 0f ? clock : -1f;
            float heard = woke ? 1f : travel;
            drawing.Draw(origin, point, point, axis, WakeScale(World.world.units.get(part?.Step.TargetId ?? 0)),
                clock + Mathf.Max(0f, fade), gather < 1f ? -1f : GatherTime, resolved,
                heard, woke, 0, axis.x >= 0f, Sample);

            Vector3 Sample(float progress)
            {
                if (part == null) return Vector3.Lerp(origin, point, progress);
                if (woke && progress >= 1f) return point;
                return part.Recipe.Trajectory(part.Step, duration * progress * (woke ? travel : 1f)) + shift;
            }
        }

        public void Dispose() => drawing?.Dispose();
    }
}
