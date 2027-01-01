using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.ClayGuardCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class ClayGuardV4
{
    internal static SpellRecipe Recipe { get; } = WearableGuardV4.Build(ClayGuardCast.Duration + .55f,
        (root, cast, seed) => new ClayGuard(root, cast, seed));

    private sealed class ClayGuard(Transform root, WorldSpellCast cast, int seed)
        : WearableGuardV4.Guard(cast, SpiritGuardDamageHook.ClayGuards, Capacity, Duration)
    {
        private readonly List<ClayHit> hits = new();
        private ClayGuardDrawing drawing;
        private float releasedAt = -1f;
        private ShellPose shell;
        private Vector3 foot=>shell.Foot;
        private bool awaitsGround;

        public override void Absorb(ActorExtend target, BaseSimObject attacker, ref float damage)
        {
            float age = Age;
            if (releasedAt >= 0f || age >= Duration || !InScope || CombatDamageEffects.IsResolvingReaction) return;
            float absorbed = CombatDamageEffects.AbsorbDamage(ref damage, ref Remaining, target);
            if (absorbed <= 0f) return;
            shell = ShellPose.Follow(Wearer);
            if (ShieldAbsorptionScope.ContactFor(target) is { } point)
            {
                Vector2 outward = ((Vector2)(point - foot)).normalized;
                hits.Add(new ClayHit(point, outward, age, absorbed, seed + hits.Count));
                Activation.Emit(new SpellEvent(SpellEventKind.Blocked, point, WearerId, absorbed, outward));
            }
            if (Remaining <= 0f) Release(age, false);
        }

        internal override void Advance(List<SpellContact> contacts)
        {
            if (Wearer == null) return;
            float age = Age;
            if (releasedAt < 0f)
            {
                if (!InScope)
                {
                    contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Interrupted, foot)));
                    return;
                }
                shell = ShellPose.Follow(Wearer);
                if (age >= Duration) Release(Duration, true);
            }
            hits.RemoveAll(hit => age - hit.Time >= ChipTime);
            if (releasedAt < 0f) return;
            if (awaitsGround && age >= releasedAt + shell.MiddleTime)
            {
                awaitsGround = false;
                Vector2 point = shell.Landing();
                if (foot.z <= .05f && OpenLanding(point))
                    contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Ground, point, direction: Vector2.down)));
            }
            if (age >= releasedAt + shell.DetachTime)
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Expired, foot)));
        }

        private void Release(float age, bool natural)
        {
            releasedAt = age;
            awaitsGround = natural;
            Detach();
        }

        protected override void LocalHit(Vector3 point, float absorbed) => hits.Add(new ClayHit(point, Vector2.right, Age, absorbed, seed + hits.Count));

        internal override void Draw(in SpellFrame frame)
        {
            drawing ??= new ClayGuardDrawing(root, new SpellAppearance(frame.Size.z, 0f));
            if (LocalWearer != null)
            {
                drawing.Place(LocalWearer.Foot, frame.Forward);
                if (releasedAt < 0 && (LocalRemaining <= 0 || Age >= Duration)) releasedAt = Age;
                drawing.Draw(Age, releasedAt, Strength, hits);
                return;
            }
            if (Wearer == null)
            {
                if (Delivered) return;
                drawing.Place(frame.Position, frame.Forward);
                drawing.Draw(.055f * frame.Progress, -1f, Capacity, hits);
                return;
            }
            if (releasedAt < 0f && Live)
                drawing.Fit(ShellPose.Follow(Wearer),Wearer);
            else drawing.Fit(shell,null);
            float formed = Incoming ? .055f : 0f;
            drawing.Draw(Age + formed, releasedAt < 0f ? -1f : releasedAt + formed, Strength, hits);
        }

        protected override void DisposeDrawing() => drawing?.Dispose();
    }
}
