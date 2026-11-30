using System;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.IceLockCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    internal static SpellRecipe IceLock { get; } = WithEffect(new LockShape(), Windup, .01f, SpellTrajectories.Still,
        new EffectRule(SpellEventKind.Actor, BindIce, SpellRepeat.OncePerPart, emits: SpellEventKind.StatusApplied),
        SpellOrigins.AtSlot);

    private static void BindIce(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        Actor actor = World.world.units.get(hit.Target);
        if (actor?.data == null || !actor.isAlive() || !world.Allows(hit.Point)) return;
        Actor caster = world.Caster;
        Entity status = CombatStatusEffects.ApplyConfirmedStatus(actor, StatusEffects.Freeze, FreezeTime, caster,
            caster.GetExtend().GetPowerLevel());
        if (!status.IsNull)
            context.Emit(new SpellEvent(SpellEventKind.StatusApplied, SpatialActorPose.Foot(actor), hit.Target,
                status.GetComponent<AliveTimeLimit>().value, hit.Direction));
    }

    private sealed class LockShape() : RecipientShape<LockArt>(0f, SpellTrajectories.Still, true, SpellOrigins.AtSlot,
        chooseAtSlot: true)
    {
        protected override float Tail => FreezeTime + ShatterTime;
        protected override float TailLength(in SpellFrame frame) =>
            FreezeTime + (LockArt.Size(frame) > 1f ? IceLockGrandDrawing.ShatterTime : ShatterTime);
        protected override float Fade => FadeTime;
        protected override float Radius => .095f;
        protected override SpellEventKind Success => SpellEventKind.StatusApplied;
        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) =>
            CanTarget(caster, target);
        protected override AbilityCapsule Boundary(Actor actor) => Chest(actor);
        protected override Vector3 ReadOrigin(Actor caster, Actor receiver, Vector2 direction, float reach) =>
            SpatialActorPose.Foot(receiver);
        protected override LockArt Create(Transform root, int seed) => new(root, seed);
        protected override void FitArt(LockArt art, Actor receiver, SpellInstance part)
        {
            art.Actor = receiver;
            art.Identity = receiver.data;
            art.Origin = part?.Step.Origin ?? SpatialActorPose.Foot(receiver);
        }

        protected override void Flight(LockArt art, in SpellFrame frame, Vector2 offset, float gather, float travel, float fade) =>
            art.Show(frame.Position, offset, frame, gather, -1f, fade > 0f ? fade : -1f);

        protected override void Settle(LockArt art, in SpellFrame frame, Vector2 offset, float age, float progress) =>
            art.Settle(frame, offset, age);
    }

    private sealed class LockArt(Transform root, int seed) : IDisposable
    {
        private IceLockDrawing normal;
        private IceLockGrandDrawing grand;
        private Entity entity;
        private bool captured;
        private float lastAge, duration, endAt = -1f;
        private Vector3 foot;
        internal Actor Actor;
        internal ActorData Identity;
        internal Vector2 Origin;
        private bool HasActor => Actor?.data != null && Actor.data == Identity && Actor.isAlive();

        internal static float Size(in SpellFrame frame) => Mathf.Max(WorldSpellEffects.GroundScale(frame.Size), frame.Size.z);

        internal void Settle(in SpellFrame frame, Vector2 offset, float age)
        {
            if (endAt < 0f)
            {
                foot = HasActor ? SpatialActorPose.Foot(Actor) : frame.Position;
                if (!ReadFreeze()) endAt = age;
            }
            float shatter = Size(frame) > 1f ? IceLockGrandDrawing.ShatterTime : ShatterTime;
            Show(foot, HasActor ? Offset(Actor) : offset, frame, 1f, lastAge,
                endAt < 0f ? -1f : Mathf.Clamp01((age - endAt) / shatter));
        }

        private bool ReadFreeze()
        {
            if (!HasActor || !CombatStatusEffects.TryGetActiveStatus(Actor, StatusEffects.Freeze, out Entity current))
                return false;
            float age = current.GetComponent<AliveTimer>().value;
            float limit = current.GetComponent<AliveTimeLimit>().value;
            if (captured && (entity != current || age < lastAge || duration != limit)) return false;
            captured = true;
            entity = current;
            lastAge = age;
            duration = limit;
            return true;
        }

        internal void Show(Vector3 point, Vector2 offset, in SpellFrame frame, float charge, float age, float end)
        {
            float side = HasActor && Actor.flip ? 1f : -1f;
            float scale = Size(frame);
            if (scale > 1f)
            {
                normal?.Dispose();
                normal = null;
                (grand ??= new IceLockGrandDrawing(root, seed, default)).Draw(point, Origin, offset, side, charge, age, end,
                    scale);
            }
            else
            {
                grand?.Dispose();
                grand = null;
                float height = HasActor ? Mathf.Clamp(SpatialActorPose.Height(Actor), .65f, 2.25f) : 1f;
                (normal ??= new IceLockDrawing(root, seed)).Draw(point, offset, height * scale, side, charge, age, end);
            }
        }

        public void Dispose()
        {
            normal?.Dispose();
            grand?.Dispose();
        }
    }
}
