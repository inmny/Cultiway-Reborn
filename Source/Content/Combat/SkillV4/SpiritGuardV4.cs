using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.SpiritGuardCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class SpiritGuardV4
{
    internal static SpellRecipe Recipe { get; } = WearableGuardV4.Build(SpiritGuardCast.Duration + SettleTime + .05f,
        (root, cast, seed) => new SpiritGuard(root, cast, seed));

    private sealed class SpiritGuard(Transform root, WorldSpellCast cast, int seed)
        : WearableGuardV4.Guard(cast, SpiritGuardDamageHook.SpiritGuards, Capacity, Duration)
    {
        private readonly List<GuardHit> hits = new();
        private SpiritGuardDrawing drawing;
        private Vector3 foot, shardStart;
        private Vector2 breakNormal, shardEnd;
        private float height, brokenAt = -1f;
        private bool shardLanded;

        public override void Absorb(ActorExtend target, BaseSimObject attacker, ref float damage)
        {
            float age = Age;
            if (brokenAt >= 0f || age >= SpiritGuardCast.Duration || !InScope) return;
            float absorbed = CombatDamageEffects.AbsorbDamage(ref damage, ref Remaining, target);
            if (absorbed <= 0f) return;

            Fit();
            Vector3? contact = ShieldAbsorptionScope.ContactFor(target);
            Vector2 towardAttacker = attacker != null && !attacker.isRekt()
                ? (attacker.current_position - (Vector2)foot).normalized : Vector2.zero;
            Vector2 outward = contact.HasValue ? ((Vector2)(contact.Value - foot)).normalized : towardAttacker;
            if (outward == Vector2.zero) outward = towardAttacker;
            Vector3 point = contact ?? EstimateContact(foot, height, outward);
            if (contact.HasValue || outward != Vector2.zero)
                hits.Add(new GuardHit(point, outward, age, absorbed));
            if (outward != Vector2.zero)
                Activation.Emit(new SpellEvent(SpellEventKind.Blocked, point, WearerId, absorbed, outward));
            if (Remaining > 0f) return;

            brokenAt = age;
            breakNormal = outward;
            shardStart = EstimateContact(foot, height, outward);
            shardEnd = (Vector2)foot + outward * Mathf.Clamp(height, .55f, 1.15f);
            Detach();
        }

        internal override void Advance(List<SpellContact> contacts)
        {
            if (Wearer == null) return;
            float age = Age;
            if (brokenAt < 0f)
            {
                if (!InScope)
                {
                    contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Interrupted, foot)));
                    return;
                }
                Fit();
                if (age >= SpiritGuardCast.Duration) Detach();
            }
            else if (!shardLanded && age >= brokenAt + ShardFlightTime)
            {
                shardLanded = true;
                if (foot.z <= .05f && breakNormal != Vector2.zero && OpenLanding(shardEnd))
                    contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Ground, shardEnd,
                        direction: breakNormal)));
            }
            hits.RemoveAll(hit => age - hit.Time >= HitTime);
            if (age >= (brokenAt < 0f ? SpiritGuardCast.Duration + SettleTime : brokenAt + ShatterTime))
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Expired, foot)));
        }

        private void Fit()
        {
            foot = SpatialActorPose.Foot(Wearer);
            height = SpatialActorPose.Height(Wearer);
        }

        protected override void LocalHit(Vector3 point, float absorbed) => hits.Add(new GuardHit(point, Vector2.right, Age, absorbed));

        internal override void Draw(in SpellFrame frame)
        {
            drawing ??= new SpiritGuardDrawing(root, seed, new SpellAppearance(frame.Size.z, 0f));
            if (LocalWearer != null)
            {
                if (brokenAt < 0 && (LocalRemaining <= 0 || Age >= Duration)) brokenAt = Age;
                drawing.Draw(Age, new SpiritGuardPicture(LocalWearer.Foot, 1f, Strength, LocalRemaining,
                    brokenAt, false, frame.Forward, Vector2.right, LocalWearer.Foot, LocalWearer.Foot), hits);
                return;
            }
            if (Wearer == null)
            {
                if (!Delivered)
                    drawing.Draw(.055f * frame.Progress, new SpiritGuardPicture(frame.Position, 1f, Capacity, Capacity,
                        -1f, false, frame.Forward, default, default, default), hits);
                return;
            }
            if (brokenAt < 0f && Live) Fit();
            float formed = Incoming ? .055f : 0f;
            drawing.Draw(Age + formed, new SpiritGuardPicture(foot, height, Strength, Remaining,
                brokenAt < 0f ? -1f : brokenAt + formed, false, frame.Forward, breakNormal, shardStart, shardEnd), hits);
        }

        protected override void DisposeDrawing() => drawing?.Dispose();
    }
}
