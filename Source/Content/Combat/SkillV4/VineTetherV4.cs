using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.VineTetherCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class VineTetherV4
{
    internal static SpellRecipe Recipe { get; } = new(new VineShape())
    {
        Origin = AtHand,
        Trajectory = SpellTrajectories.ToAim(FlightTime),
        Windup = Windup,
        Duration = FlightTime,
        AfterTravel = SlideTime + RecoilTime + .08f,
        Contact = new ContactRule(SpellEventKind.Actor, SpellEventKind.None),
        Effects = [new(SpellEventKind.Actor, SpellOperations.Bind(Pull, SpellOperations.Move(-2f)), SpellRepeat.OncePerPart,
            emits: SpellEventKind.Pulled | SpellEventKind.Blocked)],
    };

    private static Vector3 AtHand(in CastAim aim, Vector3 slot) =>
        aim.Source + (Vector3)(aim.Forward * .44f) + Vector3.forward * .50f;

    private static bool UsesHand(SpellInstance part) => !part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtHand;

    private static void Pull(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        var art = cast.Visuals.FindArt<VineArt>(context.Part.Step.Index);
        Actor target = art?.Target;
        if (target?.data == null || target.id != context.Result.Target || !CanPull(target)) return;
        Vector2 begin = target.current_position;
        Vector2 offset = (UsesHand(context.Part) ? cast.Caster.current_position : (Vector2)context.Part.Step.Origin) - begin;
        Vector2 axis = offset.normalized;
        float wanted = Mathf.Min(offset.magnitude - BodyGap,
            MaxPull * cast.EffectScale * Mathf.Clamp01(target.GetExtend().ForceResponseScale(cast.Caster)));
        if (wanted < StopGap) return;
        MapBox map = World.world;
        float distance = PullDistance(target, map, begin, axis, wanted, art.Scope);
        if (distance < StopGap)
        {
            context.Emit(new SpellEvent(SpellEventKind.Blocked, begin, target.id, direction: axis));
            return;
        }
        ConstructedActorImpulse.BeginDirected(target, axis * (distance / SlideTime), SlideTime,
            ConstructedAbilityService.BodyTerrain);
        art.Pulling = true;
        context.AwaitResult(confirm =>
        {
            map.StartCoroutine(WorldSpellEffects.ConfirmSlide(map, cast, target, begin, axis, SlideTime,
                SlideTime + .08f, StopGap, true, result =>
                {
                    art.Pulling = false;
                    confirm(result.Kind == SpellEventKind.Arrived
                        ? new SpellEvent(SpellEventKind.Pulled, result.Point, result.Target, result.Amount, result.Direction)
                        : result);
                }));
            return true;
        });
    }

    private sealed class VineShape : SpellShape, IWorldSpellLaunch, IWorldSpellContacts, ISpellPartArt
    {
        public void Bind(WorldSpellCast cast, SpellInstance part)
        {
            Art(cast.Visuals, part);
        }

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            VineArt art = Art(cast.Visuals, part);
            art.Track();
            Vector3 aim = art.Ready ? SpatialActorPose.Foot(art.Target) + Vector3.forward *
                (SpatialActorPose.Height(art.Target) * .40f) : part.Step.Aim;
            Vector2 delta = (Vector2)aim - (UsesHand(part) ? cast.Caster.current_position : (Vector2)part.Step.Origin);
            Vector2 axis = delta.sqrMagnitude > .0001f ? delta.normalized : part.Step.Forward;
            part.MoveOrigin(UsesHand(part) ? WindingTip(Hand(cast.Caster, axis), axis, 1f) : part.Step.Origin, axis, aim);
        }

        public override SpellVolume Measure(in SpellFrame frame) => new(frame.Position, frame.Size * TipRadius,
            frame.Forward, true);

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            Art(cast.Visuals, part).Check(part.Frame, next, contacts);
            return SpellEventKind.None;
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) =>
            Paint(frame, brush, frame.Progress, true);

        public override void Draw(in SpellFrame frame, ISpellBrush brush) => Paint(frame, brush, 1f, false);

        private static void Paint(in SpellFrame frame, ISpellBrush brush, float charge, bool preparing)
        {
            if (brush is WorldSpellBrush world && world.ContinueArt<VineArt>(frame.Seed) is { } art)
                art.Draw(frame, charge, preparing);
        }

        private static VineArt Art(WorldSpellBrush world, SpellInstance part) =>
            world.UseArt(part.Step.Index, root => new VineArt(root, world.Cast, part));
    }

    private sealed class VineArt(Transform root, WorldSpellCast cast, SpellInstance part) : IDisposable
    {
        internal readonly ConstructionWorldScope Scope = cast.Order.WorldScope is { } original
            ? new ConstructionWorldScope(original.IsValid, (_, tile) => original.Allows(cast.WorldAbility, tile)) : null;
        private readonly VineTetherDrawing drawing = new(root, part.Recipe.VisualScale > 1f);
        private readonly SpellAppearance appearance = new(part.Recipe.VisualScale, part.Recipe.GrowthSeconds);
        private ActorData identity;
        private AbilityCapsule? previous;
        private Vector3 stop, contact, offset;
        private float touched = -1f, recoil = -1f, flight;
        internal Actor Target { get; private set; }
        internal bool Pulling;
        internal bool Ready => Target?.data != null && Target.data == identity && CanTarget(cast.Caster,
            new ActiveAbilityTarget(Target, Target.current_position, attackKingdom: cast.AttackKingdom, worldScope: Scope));

        private AbilityCapsule Body => ActorHitBoundary.Create(SpatialActorPose.Foot(Target),
            SpatialActorPose.Height(Target), Vector3.zero);

        internal void Track()
        {
            if (Target != null) return;
            Target = WorldSpellEffects.ActorAtSlot(part.Step, actor => CanTarget(cast.Caster,
                new ActiveAbilityTarget(actor, actor.current_position, attackKingdom: cast.AttackKingdom, worldScope: Scope)));
            identity = Target?.data;
            if (Target != null) previous = Body;
        }

        internal void Check(in SpellFrame first, in SpellFrame next, List<SpellContact> contacts)
        {
            if (recoil >= 0f) return;
            if (touched >= 0f)
            {
                if (Target?.data != null && Target.data == identity && Target.isAlive())
                    stop = SpatialActorPose.Foot(Target) + offset;
                if (!Pulling) recoil = next.Age;
                return;
            }
            if (Ready)
            {
                AbilityCapsule body = Body;
                float radius = TipRadius * WorldSpellEffects.GroundScale(next.ContactSize);
                var from = new AbilityCapsule(0, first.Position, first.Position, radius, null);
                var to = new AbilityCapsule(0, next.Position, next.Position, radius, null);
                AbilityCapsule old = previous ?? body;
                if (AbilityPairSweep.Find(from, to, old, body, out float at, out Vector3 point, out _) && cast.Allows(point))
                {
                    contact = point;
                    offset = Vector3.Lerp(first.Position, next.Position, at) - (Vector3)(Vector2)Vector3.Lerp(old.A, body.A, at);
                    stop = SpatialActorPose.Foot(Target) + offset;
                    touched = Mathf.Lerp(first.Age, next.Age, at);
                    flight = Mathf.Lerp(first.Progress, next.Progress, at);
                    contacts.Add(new SpellContact(at, new SpellEvent(SpellEventKind.Actor, point, Target.id,
                        direction: next.Forward)));
                    return;
                }
                previous = body;
            }
            if (!Ready || next.Progress >= 1f)
            {
                stop = next.Position;
                flight = next.Progress;
                recoil = next.Age;
            }
        }

        internal void Draw(in SpellFrame frame, float charge, bool preparing)
        {
            Vector2 axis = part.Step.Forward;
            bool byHand = UsesHand(part);
            Vector3 hand = cast.Local == null && byHand ? Hand(cast.Caster, axis) : part.Step.Origin;
            Vector3 tip = preparing && byHand ? WindingTip(hand, axis, charge) :
                touched >= 0f || recoil >= 0f ? stop : frame.Position;
            float time = preparing ? charge * Windup : Windup + frame.Age;
            drawing.Draw(hand, tip, axis, charge, preparing ? 0f : touched >= 0f || recoil >= 0f ? flight : frame.Progress,
                touched < 0f ? -1f : frame.Age - touched, contact, recoil < 0f ? -1f : (frame.Age - recoil) / RecoilTime,
                appearance.Target > 1f ? appearance.At(time, appearance.Seconds) : 1f);
        }

        public void Dispose() => drawing.Dispose();
    }
}
