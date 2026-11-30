using System;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.WoodWispCast;
using Ending = Cultiway.Content.Combat.BasicSpells.WoodWispDrawing.Ending;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    internal static SpellRecipe WoodWisp { get; } = WithEffect(new WispShape(), ReleaseAt, .72f, FlyWisp,
        WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Wood), AtHand, NominalFlight, SpellEventKind.Obstacle);

    private static float NominalFlight(CastStep step) => Mathf.Clamp(Vector2.Distance(step.Origin, step.Aim) / 8.5f,
        .19f, .72f);

    private static Vector3 FlyWisp(in CastStep step, float age)
    {
        Vector3 initial = step.Aim;
        Actor actor = World.world.units.get(step.TargetId);
        Vector3 sought = actor?.data == null ? initial : WispTarget(actor);
        Vector3 corrected = initial + Vector3.ClampMagnitude(sought - initial,
            Mathf.Min(CorrectionRange, CorrectionSpeed * age));
        Vector2 origin = (Vector2)step.Origin - step.Forward * .22f;
        Vector2 offset = Vector2.ClampMagnitude((Vector2)corrected - origin, WoodWispCast.Range);
        Vector3 target = new(origin.x + offset.x, origin.y + offset.y, corrected.z);
        float progress = Mathf.Clamp01(age / NominalFlight(step));
        float arc = Mathf.Sin(Mathf.PI * progress);
        Vector2 bend = new Vector2(step.Forward.y, -step.Forward.x) * Mathf.Min(.70f, ((Vector2)initial - origin).magnitude * .16f);
        return Vector3.Lerp(step.Origin, target, progress) + (Vector3)(bend * arc) + Vector3.forward * (.14f * arc);
    }

    private static Vector3 WispTarget(Actor actor)
    {
        AbilityCapsule body = Chest(actor);
        return (body.A + body.B) * .5f;
    }

    private sealed class WispShape() : RecipientShape<WispArt>(0f, FlyWisp, false, chooseAtSlot: true)
    {
        protected override float Tail => FinishAfter;
        protected override float Fade => FinishAfter;
        protected override float Radius => BodyRadius;
        protected override SpellEventKind Success => SpellEventKind.Actor;
        protected override AbilityCapsule Boundary(Actor actor) => Chest(actor);
        protected override Vector3? ReadAim(Actor actor) => WispTarget(actor);
        protected override Vector3 ReadOrigin(Actor caster, Actor receiver, Vector2 direction, float reach) =>
            HandAt(caster, direction);
        protected override WispArt Create(Transform root, int seed) => new(new WoodWispDrawing(root, seed, default));

        protected override bool Eligible(Actor caster, Actor actor, in ActiveAbilityTarget target) =>
            new CombatTargeting.CastEnemies(caster.id, target.AttackKingdom ?? caster.kingdom, actor.id).Matches(actor) &&
            (actor.current_position - caster.current_position).sqrMagnitude <= WoodWispCast.Range * WoodWispCast.Range &&
            actor.current_tile is { } tile && target.WorldScope?.Allows(AbilityId, tile) != false;

        protected override SpellContact? FindObstacle(WorldSpellCast world, SpellInstance part, in AbilityCapsule from,
            in AbilityCapsule to, Vector2 forward)
        {
            float at = FirstBlock(World.world, from.A, to.A, Mathf.Max(from.Radius, to.Radius), world.Order.WorldScope,
                world.WorldAbility, out Vector3 point);
            return at <= 1f ? new SpellContact(at, new SpellEvent(SpellEventKind.Obstacle, point, direction: forward)) : null;
        }

        protected override void Flight(WispArt art, in SpellFrame frame, Vector2 offset, float gather, float travel,
            float fade)
        {
            if (fade > 0f) art.End(frame, Ending.Faded, fade * Fade);
            else art.Fly(frame, gather);
        }

        protected override void Settle(WispArt art, in SpellFrame frame, Vector2 offset, float age, float progress) =>
            art.End(frame, Ending.Contact, age);

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world && world.FindArt<WispArt>(frame.Seed) is { } art)
            {
                if (result.Kind is SpellEventKind.Damage or SpellEventKind.Blocked)
                    art.Confirm(result.Kind == SpellEventKind.Blocked);
                if (result.Kind == SpellEventKind.Obstacle)
                {
                    SpellFrame stop = new(result.Point, frame.Forward, frame.Size, frame.Age, frame.Progress, frame.Seed,
                        frame.Velocity);
                    world.KeepArt(frame.Seed, FinishAfter, age => art.End(stop, Ending.Blocked, age));
                    return;
                }
            }
            base.DrawFeedback(frame, result, brush);
        }
    }

    private sealed class WispArt(WoodWispDrawing drawing) : IDisposable
    {
        private Vector3 previous;
        private float time;

        private void Trail(in SpellFrame frame)
        {
            float next = ReleaseAt + frame.Age;
            if (time >= ReleaseAt && next > time)
                drawing.LeaveTrail(previous, frame.Position, frame.Forward, time, next);
            previous = frame.Position;
            time = next;
        }

        internal void Confirm(bool shield) => drawing.Confirm(time, shield);

        internal void Fly(in SpellFrame frame, float gather)
        {
            if (gather >= 1f) Trail(frame);
            drawing.Draw(frame.Position, frame.Forward, gather < 1f ? gather * ReleaseAt : time, gather, -1f,
                frame.Position, Ending.Faded, frame.Size.x);
        }

        internal void End(in SpellFrame frame, Ending ending, float age)
        {
            Trail(frame);
            drawing.Draw(frame.Position, frame.Forward, time + age, 1f, time, frame.Position, ending, frame.Size.x);
        }

        public void Dispose() => drawing.Dispose();
    }
}
