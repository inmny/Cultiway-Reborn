using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.FrayWardCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    internal static SpellRecipe FrayWard { get; } = WithEffect(new WardShape(), Gather, Travel, FlyWard,
        new EffectRule(SpellEventKind.Actor, RemoveWard, SpellRepeat.OncePerPart, emits: SpellEventKind.StatusCleared),
        AtHand, extraStops: SpellEventKind.Obstacle);

    private static Vector3 FlyWard(in CastStep step, float age) =>
        Vector3.Lerp(step.Origin, step.Aim, Mathf.Clamp01(age / Travel));

    private static void RemoveWard(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        Actor actor = World.world.units.get(hit.Target);
        if (actor?.data == null || !world.Allows(hit.Point) ||
            world.Visuals.FindArt<WardArt>(context.Part.Step.Index)?.Guard is not { } guard || !guard.Remove(actor)) return;
        context.Emit(new SpellEvent(SpellEventKind.StatusCleared, hit.Point, actor.id, guard.Armor, hit.Direction));
    }

    private sealed class WardShape() : RecipientShape<WardArt>(.25f, FlyWard, false, chooseAtSlot: true)
    {
        protected override float Tail => Recoil;
        protected override float TailLength(in SpellFrame frame) => frame.Size.z > 1f ? GrandRecoil : Recoil;
        protected override float Fade => Recoil;
        protected override float Radius => EdgeRadius;
        protected override SpellEventKind Success => SpellEventKind.StatusCleared;

        public override void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            base.UpdateLaunch(world, part);
            WardArt art = world.Visuals.UseArt(part.Step.Index, static root => new WardArt(root));
            art.Origin = part.Step.Origin;
            Actor actor = World.world.units.get(part.Step.TargetId);
            if (art.Guard != null || actor?.data == null) return;
            var scope = world.Order.WorldScope;
            art.Scope = scope == null ? null :
                new ConstructionWorldScope(scope.IsValid, (_, tile) => scope.Allows(world.WorldAbility, tile));
            var guard = SelectGuard(world.Caster, new ActiveAbilityTarget(actor, actor.current_position,
                attackKingdom: world.AttackKingdom, worldScope: art.Scope));
            if (!guard.IsNull) art.Guard = new GuardSnapshot(guard);
        }

        public override SpellEventKind CollectContacts(WorldSpellCast world, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            WardArt art = world.Visuals.FindArt<WardArt>(part.Step.Index);
            Actor actor = World.world.units.get(part.Step.TargetId);
            if (actor?.data != null && (art?.Guard == null || art.Guard.InvalidReason(actor) != null))
            {
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, part.Frame.Position)));
                return SpellEventKind.None;
            }
            return base.CollectContacts(world, part, next, contacts);
        }

        protected override SpellContact? FindObstacle(WorldSpellCast world, SpellInstance part, in AbilityCapsule from,
            in AbilityCapsule to, Vector2 forward)
        {
            ConstructionWorldScope scope = world.Visuals.FindArt<WardArt>(part.Step.Index)?.Scope;
            float at = FirstBlock(World.world, scope, world.AttackKingdom ?? world.Caster.kingdom, world.Caster.id,
                from, to, out Vector3 obstruction, out _);
            if (WorldSpellCast.FindBarrier(world.Caster, world.Caster.id, world.AttackKingdom ?? world.Caster.kingdom,
                    from.B, to.B, to.Radius, out var barrier) && barrier.Fraction < at)
            {
                at = barrier.Fraction;
                obstruction = barrier.Point;
            }
            return at > 1f ? null : new SpellContact(at,
                new SpellEvent(SpellEventKind.Obstacle, obstruction, direction: forward));
        }

        protected override AbilityCapsule Tip(in SpellFrame frame, Vector3 origin) =>
            EdgeAt(origin, frame.Position, WorldSpellEffects.GroundScale(frame.Size));

        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) =>
            FrayWardCast.CanReach(caster, actor, target);
        protected override AbilityCapsule Boundary(Actor actor) => Chest(actor);
        protected override Vector3 ReadOrigin(Actor caster, Actor receiver, Vector2 direction, float reach) =>
            SpatialActorPose.Hand(caster, direction, Mathf.Min(.32f, Vector2.Distance(caster.current_position,
                receiver.current_position) * .25f));
        protected override Vector3? ReadAim(Actor receiver) => SpatialActorPose.Foot(receiver) +
            Vector3.forward * (SpatialActorPose.Height(receiver) * .43f);
        protected override WardArt Create(Transform root, int seed) => new(root);

        protected override void Flight(WardArt art, in SpellFrame frame, Vector2 offset, float gather, float travel,
            float fade) => art.Draw(frame, offset, gather, travel, fade, false);

        protected override void Settle(WardArt art, in SpellFrame frame, Vector2 offset, float age, float progress) =>
            art.Draw(frame, offset, 1f, frame.Progress, progress, true);
    }

    private sealed class WardArt(Transform root) : IDisposable
    {
        internal GuardSnapshot Guard;
        internal Vector3 Origin;
        internal ConstructionWorldScope Scope;
        private readonly FrayWardDrawing drawing = new(root);
        private FrayWardGrandDrawing grand;

        internal void Draw(in SpellFrame frame, Vector2 offset, float gather, float travel, float fade, bool hit)
        {
            Vector3 movement = frame.Velocity;
            Vector2 shown = (Vector2)movement + Vector2.up * movement.z;
            drawing.Draw(frame.Position, offset, shown.sqrMagnitude > .0001f ? shown.normalized : frame.Forward,
                gather, travel * Travel, fade, hit);
            if (frame.Size.z <= 1f) return;
            grand ??= new FrayWardGrandDrawing(root);
            grand.Draw(Origin, frame.Position, frame.Forward, frame.Size.z, fade, hit, hit || fade > 0f);
        }

        public void Dispose()
        {
            drawing.Dispose();
            grand?.Dispose();
        }
    }
}
