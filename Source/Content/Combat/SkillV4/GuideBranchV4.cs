using Cultiway.Core.Visuals.ActorActions;
using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.GuideBranchCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class GuideBranchV4
{
    internal static SpellRecipe Recipe { get; } = new(new GuideShape())
    {
        Origin = AtHand,
        Trajectory = Reach,
        Windup = PrepareTime,
        Duration = ReachTime,
        AfterTravel = PullTime + RecoverTime + .10f,
        Contact = new ContactRule(SpellEventKind.Actor | SpellEventKind.Pulled | SpellEventKind.Blocked, SpellEventKind.None),
        Effects = [new(SpellEventKind.Actor, Pull, SpellRepeat.OncePerPart) { Meaning = new("Pull") }],
    };

    private static Vector3 AtHand(in CastAim aim, Vector3 slot) =>
        aim.Source + (Vector3)(aim.Forward * .37f) + Vector3.forward * .45f;

    private static Vector3 Reach(in CastStep step, float age)
    {
        float reach = Mathf.SmoothStep(0f, 1f, age / ReachTime);
        return Vector3.Lerp(step.Origin, step.Aim, reach) + Vector3.forward * (.18f * Mathf.Sin(reach * Mathf.PI));
    }

    private static bool Local(SpellInstance part) => !part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtHand;

    private static void Pull(SpellEffectContext context)
    {
        if (context.World is WorldSpellCast { Local: not null })
        {
            var sourceCast = (WorldSpellCast)context.World;
            var receiver = new SpellOperations.Recipient(sourceCast, context.Result.Target);
            if (!receiver.Alive) return;
            Vector2 origin = Local(context.Part) ? sourceCast.Foot : context.Part.Step.Origin;
            Vector2 offset = origin - (Vector2)receiver.Foot;
            float requested = Mathf.Min(offset.magnitude - BodyGap, MaxPull * sourceCast.EffectScale * receiver.Response);
            if (requested >= MinPull) SpellOperations.Slide(context, receiver, offset.normalized, requested, PullTime, MinPull,
                PullTime + .08f, pull: true);
            return;
        }
        var cast = (WorldSpellCast)context.World;
        var art = cast.Visuals.FindArt<GuideArt>(context.Part.Step.Index);
        if (art?.Ready != true || art.Target.id != context.Result.Target) return;
        Vector2 source = Local(context.Part) ? cast.Caster.current_position : (Vector2)context.Part.Step.Origin;
        art.StartPull(source);
    }

    private sealed class GuideShape : SpellShape, ISpellShadowArt, IWorldSpellLaunch, IWorldSpellContacts, IWorldSpellMotion, ISpellPartArt
    {
        public void Bind(WorldSpellCast cast, SpellInstance part)
        {
            Art(cast.Visuals, part);
        }

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            GuideArt art = Art(cast.Visuals, part);
            art.Track();
            Vector3 point = art.Ready ? art.ContactPoint : part.Step.Aim;
            Vector2 offset = (Vector2)point - cast.Caster.current_position;
            Vector2 axis = offset.sqrMagnitude > .0001f ? offset.normalized : part.Step.Forward;
            Vector3 start = Local(part) ? CasterHand(cast.Caster, axis) + (Vector3)(axis * .14f) + Vector3.forward * .11f
                : part.Step.Origin;
            part.MoveOrigin(start, axis, point);
        }

        public Vector3 PositionAt(WorldSpellCast cast, SpellInstance part, float age, Vector3 planned)
        {
            GuideArt art = Art(cast.Visuals, part);
            if (!art.Ready || art.Acted || part.Recipe.Trajectory != (TrajectoryRule)Reach) return planned;
            CastStep step = part.Step;
            return Reach(new CastStep(step.Origin, art.ContactPoint, step.Forward, step.Start, step.Index),
                Mathf.Min(age, part.Duration));
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, frame.Size * .21f, frame.Forward, true);

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            GuideArt art = Art(cast.Visuals, part);
            if (next.LandedAge < 0f) return SpellEventKind.None;
            if (art.Acted) art.TrackPull(next.Age, contacts);
            else
            {
                art.Acted = true;
                float radius = WorldSpellEffects.GroundScale(next.ContactSize) * .21f;
                bool reached = art.Ready && cast.Allows(art.ContactPoint) &&
                    (art.ContactPoint - next.Position).sqrMagnitude <= radius * radius;
                art.Touch(next.Position, reached ? next.Age : -1f);
                if (reached)
                    contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Actor, art.ContactPoint,
                        art.Target.id, direction: next.Forward)));
            }
            return SpellEventKind.None;
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) => Paint(frame, brush, true);
        public override void Draw(in SpellFrame frame, ISpellBrush brush) => Paint(frame, brush, false);

        private static void Paint(in SpellFrame frame, ISpellBrush brush, bool prep)
        {
            if (brush is WorldSpellBrush world && world.ContinueArt<GuideArt>(frame.Seed) is { } art)
                art.Draw(frame, prep);
        }

        private static GuideArt Art(WorldSpellBrush world, SpellInstance part) =>
            world.UseArt(part.Step.Index, root => new GuideArt(root, world.Cast, part));
    }

    private sealed class GuideArt(Transform root, WorldSpellCast cast, SpellInstance part) : IDisposable
    {
        private readonly MapBox map = World.world;
        private readonly GuideBranchDrawing drawing = new(root);
        private readonly GuideBranchGrandDrawing crown = part.Recipe.ArtScale > 1f ? new GuideBranchGrandDrawing(root,
            new SpellAppearance(part.Recipe.ArtScale, part.Recipe.GrowthSeconds), part.Step.Index) : null;
        private readonly ConstructionWorldScope scope = cast.Order.WorldScope is { } original
            ? new ConstructionWorldScope(original.IsValid, (_, tile) => original.Allows(cast.WorldAbility, tile)) : null;
        private ActorData identity;
        private ActorActionControl stance;
        private Vector3 tip, velocity;
        private Vector2 start, end, inward;
        private float contact = -1f, recoil = -1f, requested;
        private bool settled, blocked;
        internal bool Acted;
        internal Actor Target { get; private set; }
        private bool Alive => Target?.data != null && Target.data == identity && Target.isAlive();
        private bool Owning => Alive && stance?.IsHeld == true && ConstructedActorImpulse.Owns(Target) &&
            ConstructedActorImpulse.Velocity(Target).Equals(velocity);
        internal Vector3 ContactPoint => SpatialActorPose.Foot(Target) + SidePoint(Target, part.Step.Forward);
        internal bool Ready => Alive && Accepts(Target);

        private bool Accepts(Actor actor) => CanTarget(cast.Caster,
            new ActiveAbilityTarget(actor, actor.current_position, worldScope: scope));

        internal void Track()
        {
            if (Target != null) return;
            Target = WorldSpellEffects.ActorAtSlot(part.Step, Accepts);
            identity = Target?.data;
        }

        internal void Touch(Vector3 position, float age)
        {
            contact = age;
            tip = position;
        }

        internal void StartPull(Vector2 source)
        {
            start = end = Target.current_position;
            Vector2 offset = source - start;
            inward = offset.normalized;
            requested = Mathf.Min(offset.magnitude - BodyGap,
                MaxPull * cast.EffectScale * Mathf.Clamp01(Target.GetExtend().ForceResponseScale(cast.Caster)));
            if (requested < MinPull) return;
            float distance = ClearDistance(Target, map, start, inward, requested, scope);
            blocked = distance < requested;
            if (distance < MinPull) return;
            stance = ActorActionControl.TryStart(Target.id);
            if (stance == null) return;
            end = start + inward * distance;
            velocity = (end - start) / PullTime;
            PathFinder.Instance.Cancel(Target);
            ConstructedActorImpulse.BeginDirected(Target, velocity, PullTime, CombatTerrain.BodyTerrain);
        }

        internal void TrackPull(float age, List<SpellContact> contacts)
        {
            if (recoil >= 0f) return;
            if (stance == null)
            {
                recoil = age;
                return;
            }
            bool valid = Alive && SameSide(cast.Caster, Target) && scope?.IsValid() != false &&
                Target.position_height == 0f && !Target.isInAir() && !Target.isInsideSomething() &&
                !Target.is_unconscious && !Target.isAiFrozen();
            if (Owning)
            {
                if (valid && PathOpen(Target, map, Target.current_position, end, scope))
                {
                    tip = ContactPoint;
                    return;
                }
                ConstructedActorImpulse.HoldHorizontal(Target);
                blocked |= valid;
            }
            if (valid)
            {
                end = Target.current_position;
                Vector2 change = end - start;
                float moved = Vector2.Dot(change, inward);
                settled = !Target.under_forces && stance.IsHeld && moved >= -MinPull && moved <= requested + MinPull &&
                    (change - inward * moved).sqrMagnitude <= MinPull * MinPull;
                if (settled)
                {
                    tip = ContactPoint;
                    if (moved >= MinPull)
                        contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Pulled, end, Target.id, moved, inward)));
                    blocked |= moved < requested - MinPull;
                }
            }
            stance.Dispose();
            stance = null;
            recoil = age;
            if (blocked)
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Blocked, end, direction: inward)));
        }

        internal void Draw(in SpellFrame frame, bool prep)
        {
            Vector2 axis = part.Step.Forward;
            Vector3 hand = cast.Local == null && Local(part) ? CasterHand(cast.Caster, axis) : part.Step.Origin;
            Vector3 head = Acted ? tip : frame.Position;
            if (prep && Local(part))
                head = hand + (Vector3)(axis * .14f) + Vector3.forward * (.03f + .08f * frame.Progress);
            float after = recoil < 0f ? -1f : (frame.Age - recoil) / RecoverTime;
            float held = contact < 0f ? -1f : frame.Age - contact;
            drawing.Draw(hand, head, axis, prep ? frame.Progress * PrepareTime : PrepareTime + frame.Age,
                held, after, end, settled, blocked);
            crown?.Draw(hand, head, axis, prep ? 0f : frame.Age, held, after, start, end, settled);
        }

        public void Dispose()
        {
            if (map == World.world && Owning) ConstructedActorImpulse.HoldHorizontal(Target);
            stance?.Dispose();
            drawing.Dispose();
            crown?.Dispose();
        }
    }
}
