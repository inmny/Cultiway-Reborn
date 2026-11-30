using System;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    internal static SpellRecipe MendArmor { get; } = WithEffect(new MendShape(), MendArmorCast.GatherTime,
        MendArmorCast.TravelTime, FlyPlates, new EffectRule(SpellEventKind.Actor, RepairArmor, SpellRepeat.OncePerPart,
            emits: SpellEventKind.StatusCleared), AtCasterFoot);

    internal static bool CanSendPlates(Actor caster, ActiveAbilityTarget target) =>
        target.Object is Actor actor && MendArmorCast.CanReach(caster, actor, target);

    private static Vector3 AtCasterFoot(in CastAim aim, Vector3 slot) => aim.Source;

    private static Vector3 FlyPlates(in CastStep step, float age)
    {
        Actor actor = World.world.units.get(step.TargetId);
        Vector3 foot = actor?.data == null ? step.Aim : SpatialActorPose.Foot(actor);
        float progress = Mathf.Clamp01(age / MendArmorCast.TravelTime);
        return Vector3.Lerp(step.Origin, foot, progress) + Vector3.forward * (.56f * progress * (1f - progress));
    }

    private static void RepairArmor(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        var hit = context.Result;
        Actor target = World.world.units.get(hit.Target);
        if (target?.data == null || !target.isAlive() || !world.Allows(hit.Point)) return;
        int count = MendArmorCast.ClearArmorBreak(target);
        if (count > 0)
            context.Emit(new SpellEvent(SpellEventKind.StatusCleared, hit.Point, target.id, count, hit.Direction));
    }

    private sealed class MendShape() : RecipientShape<MendArt>(0f, FlyPlates, true, AtCasterFoot, chooseAtSlot: true)
    {
        protected override float Tail => MendArmorCast.FinishTime;
        protected override float Fade => MendArmorCast.EmptyTime;
        protected override float Radius => .14f;
        protected override SpellEventKind Success => SpellEventKind.StatusCleared;
        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) =>
            MendArmorCast.CanReach(caster, actor, target);
        protected override AbilityCapsule Boundary(Actor actor) => Feet(actor);
        protected override Vector3 ReadOrigin(Actor caster, Actor receiver, Vector2 direction, float reach) =>
            SpatialActorPose.Foot(caster);
        protected override MendArt Create(Transform root, int seed) => new(new MendArmorDrawing(root));
        protected override void FitArt(MendArt art, Actor receiver, SpellInstance part)
        {
            art.Actor = receiver;
            art.Data = receiver.data;
        }

        protected override void Flight(MendArt art, in SpellFrame frame, Vector2 offset,
            float gather, float travel, float fade) =>
            art.Drawing.Draw(frame.Position, art.BodyScale, gather, travel, fade > 0f ? fade * Fade : -1f,
                false, false, false, frame.Size);

        protected override void Settle(MendArt art, in SpellFrame frame, Vector2 offset, float age, float progress) =>
            art.Drawing.Draw(art.HasActor ? SpatialActorPose.Foot(art.Actor) : frame.Position,
                art.BodyScale, 1f, 1f, age, true, true, false, frame.Size);
    }

    private sealed class MendArt(MendArmorDrawing drawing) : IDisposable
    {
        internal Actor Actor;
        internal ActorData Data;
        internal bool HasActor => Actor?.data != null && Actor.data == Data && Actor.isAlive();
        internal float BodyScale => HasActor ? Mathf.Clamp(SpatialActorPose.Height(Actor) * .67f, .75f, 1.25f) : 1f;
        internal MendArmorDrawing Drawing { get; } = drawing;
        public void Dispose() => Drawing.Dispose();
    }
}
