using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.FeatherBrakeCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class FeatherBrakeV4
{
    internal static SpellRecipe Recipe { get; } = new(new BrakeShape())
    {
        Windup = GatherTime,
        NeedsMotion = true,
        Duration = .01f,
        AfterTravel = GrandFeatherTime + .07f,
        Contact = new ContactRule(SpellEventKind.Actor | SpellEventKind.Ground | SpellEventKind.Expired,
            SpellEventKind.Expired),
        Effects = [new(SpellEventKind.Actor, BrakeFeet, SpellRepeat.OncePerPart)],
    };

    private static void BrakeFeet(SpellEffectContext context)
    {
        if (context.World is WorldSpellCast { Local: not null })
        {
            SpellOperations.Brake(context, Retained(((WorldSpellCast)context.World).EffectScale));
            return;
        }
        var cast = (WorldSpellCast)context.World;
        BrakeArt art = cast.Visuals.FindArt<BrakeArt>(context.Part.Step.Index);
        Actor actor = art?.Recipient;
        if (actor?.data == null || actor.id != context.Result.Target || !art.Eligible(actor) ||
            !TryFallingVelocity(actor, out Vector3 before)) return;
        Vector3 after = Brake(actor, before, cast.EffectScale);
        if (after.z < 0f && after.z > before.z) art.Confirm(after.z - before.z);
    }

    private sealed class BrakeShape : SpellShape, ISpellShadowArt, IWorldSpellLaunch, IWorldSpellContacts, IWorldSpellMotion
    {
        private static bool AtRecipient(SpellInstance part) => part.Recipe.Origin == (OriginRule)SpellOrigins.AtSlot &&
            part.Recipe.Trajectory == (TrajectoryRule)SpellTrajectories.Still;

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            BrakeArt art = Art(cast.Visuals, part.Step.Index);
            Actor actor = art.Recipient ?? WorldSpellEffects.ActorAtSlot(part.Step, art.Eligible);
            if (actor == null || !art.Eligible(actor)) return;
            art.Track(actor);
            Vector3 foot = SpatialActorPose.Foot(actor);
            Vector3 from = AtRecipient(part) ? foot : part.Step.Origin;
            part.MoveOrigin(from, part.Step.Forward, foot, actor.id);
        }

        public Vector3 PositionAt(WorldSpellCast cast, SpellInstance part, float age, Vector3 planned)
        {
            BrakeArt art = Art(cast.Visuals, part.Step.Index);
            if (art.Resolved || !art.StillHere) return planned;
            Vector3 foot = SpatialActorPose.Foot(art.Recipient);
            if (AtRecipient(part)) return foot;
            CastStep original = part.Step;
            var moving = new CastStep(original.Origin, foot, original.Forward, original.Start, original.Index,
                original.TargetId, original.Shape, original.IsFollowUp);
            return part.Recipe.Trajectory(moving, Mathf.Min(age, part.Duration));
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(Vector3.one * .17f, frame.Size), frame.Forward, true);

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (next.LandedAge < 0f) return SpellEventKind.None;
            BrakeArt art = Art(cast.Visuals, part.Step.Index);
            if (art.Resolved) art.Follow(next, cast.Visuals.Clock, contacts);
            else
            {
                art.Resolve(next.Position, cast.Visuals.Clock, part.Step.Forward);
                Actor actor = art.Recipient;
                if (art.StillHere && art.Eligible(actor))
                {
                    Vector3 foot = SpatialActorPose.Foot(actor);
                    float radius = WorldSpellEffects.GroundScale(next.ContactSize) * .17f;
                    if ((foot - next.Position).sqrMagnitude <= radius * radius)
                        contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Actor, foot, actor.id,
                            direction: part.Step.Forward)));
                }
            }
            return SpellEventKind.None;
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(frame, frame.Progress, world.Clock);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(frame, 1f, world.Clock);
        }

        private static BrakeArt Art(WorldSpellBrush world, int part) =>
            world.UseArt(part, root => new BrakeArt(root, world.Cast));
    }

    private sealed class BrakeArt(Transform root, WorldSpellCast cast) : IWorldSpellSurface
    {
        private readonly FeatherBrakeDrawing drawing = new(root);
        private FeatherBrakeGrandDrawing grand;
        private readonly ConstructionWorldScope scope = cast.Order.WorldScope is { } original
            ? new ConstructionWorldScope(original.IsValid, (_, tile) => original.Allows(cast.WorldAbility, tile))
            : null;
        private ActorData identity;
        private Vector3 point;
        private Vector2 forward;
        private bool mirror;
        private float width = 1f, started = -1f, braked, landed = -1f;
        internal Actor Recipient { get; private set; }
        internal bool StillHere => Recipient?.data != null && Recipient.data == identity && Recipient.isAlive() &&
            !Recipient.isRekt();
        internal bool Resolved => started >= 0f;
        public bool IsPresent => Resolved;

        internal bool Eligible(Actor actor) => CanTarget(cast.Caster,
            new ActiveAbilityTarget(actor, actor.current_position, attackKingdom: cast.AttackKingdom, worldScope: scope));

        internal void Track(Actor actor)
        {
            Recipient = actor;
            identity = actor.data;
            Vector3 foot = SpatialActorPose.Foot(actor);
            width = Mathf.Clamp(SpatialActorPose.Height(actor) * .86f, .66f, 1.12f);
            mirror = TryFallingVelocity(actor, out Vector3 speed) && Mathf.Abs(speed.x) > .05f
                ? speed.x > 0f : foot.x < cast.Caster.current_position.x;
        }

        internal void Resolve(Vector3 foot, float now, Vector2 direction)
        {
            point = foot;
            started = now;
            forward = direction;
        }

        internal void Confirm(float change) => braked = change;

        internal void Follow(in SpellFrame frame, float now, List<SpellContact> contacts)
        {
            float age = now - started;
            bool hit = braked > 0f;
            float fade = hit ? frame.DetailScale > 1f ? GrandFeatherTime : FeatherTime : EmptyTime;
            if (hit && landed < 0f && StillHere && age <= LandingWatch)
            {
                point = SpatialActorPose.Foot(Recipient);
                if (OnGround(Recipient))
                {
                    landed = now;
                    if (point.z <= .04f && cast.Allows(point))
                        contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Ground, point, Recipient.id,
                            braked, forward)));
                }
            }
            if (age >= fade && (!hit || landed >= 0f || !StillHere || age >= LandingWatch))
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Expired, point)));
        }

        internal void Draw(in SpellFrame frame, float load, float now)
        {
            float scale = frame.DetailScale;
            if (scale > 1f) grand ??= new FeatherBrakeGrandDrawing(root, new SpellAppearance(scale, 0f));
            if (!Resolved)
            {
                drawing.Gather(frame.Position, width, mirror, load);
                grand?.Draw(frame.Position, mirror, GatherTime * load + frame.Age, 0f, false, -1f);
                return;
            }
            float age = now - started;
            bool hit = braked > 0f;
            float nativeAge = age / (hit ? FeatherTime : EmptyTime);
            drawing.Fold(point, width, mirror, hit, landed < 0f ? nativeAge : Mathf.Max(.65f, nativeAge));
            grand?.Draw(point, mirror, GatherTime + age, age / (hit ? GrandFeatherTime : EmptyTime), hit,
                landed < 0f ? -1f : now - landed);
        }

        public void Dispose()
        {
            drawing.Dispose();
            grand?.Dispose();
        }
    }
}
