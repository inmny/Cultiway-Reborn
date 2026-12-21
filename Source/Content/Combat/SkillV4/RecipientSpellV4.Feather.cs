using System;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.NudgeFeatherCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    internal static SpellRecipe NudgeFeather { get; } = WithEffect(new FeatherShape(), 0f, Travel, FlyFeather,
        new EffectRule(SpellEventKind.Actor, NudgeInAir, SpellRepeat.OncePerPart, emits: SpellEventKind.Arrived), AtHand,
        extraStops: SpellEventKind.Obstacle);

    private static Vector3 FeatherTouch(Actor actor) =>
        SpatialActorPose.Foot(actor) + Vector3.forward * (SpatialActorPose.Height(actor) * .36f);

    private static Vector3 FlyFeather(in CastStep step, float age)
    {
        Actor actor = NativeTarget(step);
        return FlightPoint(step.Origin, actor?.data == null ? step.Aim : FeatherTouch(actor), Mathf.Clamp01(age / Travel));
    }

    private static void NudgeInAir(SpellEffectContext context)
    {
        if (context.World is WorldSpellCast { Local: not null })
        {
            var person = new SpellOperations.Recipient((WorldSpellCast)context.World, context.Result.Target);
            var axis = context.Result.DirectionOr(context.Part.Frame.Forward);
            SpellOperations.Slide(context, person, axis, NudgeSpeed * Travel * person.Response, Travel, .01f, Travel + Fade);
            return;
        }
        var cast = (WorldSpellCast)context.World;
        SpellEvent touch = context.Result;
        Actor actor = World.world.units.get(touch.Target);
        if (actor?.data == null || !actor.isAlive() || !CanNudge(actor) || !cast.Allows(touch.Point)) return;
        Vector2 direction = touch.DirectionOr(context.Part.Step.Forward);
        float amount = Nudge(World.world, actor, direction, brake: false, out Vector2 onward, out _);
        if (amount > 0f)
            context.Emit(new SpellEvent(SpellEventKind.Arrived, touch.Point, actor.id, amount, onward));
    }

    private sealed class FeatherShape()
        : RecipientShape<FeatherArt>(.3f, FlyFeather, true, chooseAtSlot: true), ISpellShadowArt
    {
        protected override float Tail => NudgeFeatherCast.Fade;
        protected override float TailLength(in SpellFrame frame) => FeatherArt.Size(frame.Size) > 1f ? GrandFade : Tail;
        protected override float Fade => NudgeFeatherCast.Fade;
        protected override float Radius => .12f;
        protected override SpellEventKind Success => SpellEventKind.Arrived;

        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) =>
            CanTarget(caster, target);

        protected override AbilityCapsule Boundary(Actor actor)
        {
            Vector3 touch = FeatherTouch(actor);
            AbilityCapsule body = Chest(actor);
            return new AbilityCapsule(0, touch, body.B, body.Radius, null);
        }

        protected override Vector3 ReadOrigin(Actor caster, Actor receiver, Vector2 direction, float reach) =>
            NudgeFeatherCast.ReadOrigin(caster, direction, Vector2.Distance(caster.current_position, receiver.current_position));

        protected override SpellContact? FindObstacle(WorldSpellCast world, SpellInstance part, in AbilityCapsule from,
            in AbilityCapsule to, Vector2 forward)
        {
            if (!FirstWall(World.world, from.B, to.B, out Vector3 wall)) return null;
            float distance = Vector3.Distance(from.B, to.B);
            float fraction = distance > .0001f ? Vector3.Distance(from.B, wall) / distance : 0f;
            return new SpellContact(Mathf.Clamp01(fraction),
                new SpellEvent(SpellEventKind.Obstacle, wall, direction: forward));
        }

        protected override FeatherArt Create(Transform root, int seed) => new(root);

        protected override void FitArt(FeatherArt art, Actor receiver, SpellInstance part) =>
            art.Width = Mathf.Clamp(SpatialActorPose.Height(receiver) * 1.04f, .98f, 1.42f);

        protected override void Flight(FeatherArt art, in SpellFrame frame, Vector2 offset, float gather, float travel,
            float fade) => art.Draw(frame, travel, fade, false);

        protected override void Settle(FeatherArt art, in SpellFrame frame, Vector2 offset, float age, float progress) =>
            art.Draw(frame, frame.Progress, progress, true);
    }

    private sealed class FeatherArt(Transform root) : IDisposable
    {
        internal float Width = 1f;
        private NudgeFeatherDrawing drawing;
        private bool grand;

        internal static float Size(Vector3 size) => Mathf.Max(WorldSpellEffects.GroundScale(size), size.z);

        internal void Draw(in SpellFrame frame, float travel, float fold, bool nudged)
        {
            float size = Size(frame.Size);
            bool larger = size > 1f;
            if (drawing == null || larger != grand)
            {
                drawing?.Dispose();
                drawing = new NudgeFeatherDrawing(root, grand = larger);
            }
            if (grand) drawing.Grand(frame.Position, frame.Forward, size, travel, fold, nudged);
            else if (fold > 0f) drawing.Fold(frame.Position, frame.Forward, Width, nudged, fold);
            else drawing.Flight(frame.Position, frame.Forward, Width, travel, nudged);
        }

        public void Dispose() => drawing?.Dispose();
    }
}
