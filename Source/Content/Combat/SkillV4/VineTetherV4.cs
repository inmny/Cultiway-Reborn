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
        Effects = [new(SpellEventKind.Actor, Pull, SpellRepeat.OncePerPart,
            emits: SpellEventKind.Pulled | SpellEventKind.Blocked) { Meaning = new("Pull") }],
    };

    private static Vector3 AtHand(in CastAim aim, Vector3 slot) =>
        aim.Source + (Vector3)(aim.Forward * .44f) + Vector3.forward * .50f;

    private static bool UsesHand(SpellInstance part) => !part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtHand;

    private static void Pull(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        var target = new SpellOperations.Recipient(cast, context.Result.Target);
        var art = cast.Visuals.FindArt<VineArt>(context.Part.Step.Index);
        if (!target.Alive || target.Body == null && (art?.Target != target.Person || !CanPull(target.Person))) return;
        Vector2 source = UsesHand(context.Part) ? cast.Foot : context.Part.Step.Origin;
        Vector2 offset = source - (Vector2)target.Foot;
        Vector2 axis = offset.normalized;
        float wanted = Mathf.Min(offset.magnitude - BodyGap, MaxPull * cast.EffectScale * target.Response);
        if (wanted < StopGap) return;
        float distance = target.Body != null ? wanted : PullDistance(target.Person, World.world, target.Foot, axis, wanted, art.Scope);
        if (art != null) art.Pulling = true;
        SpellOperations.Slide(context, target, axis, distance, SlideTime, StopGap, SlideTime + .08f,
            pull: true, stopped: _ => { if (art != null) art.Pulling = false; });
    }

    private sealed class VineShape : SpellShape, ISpellShadowArt, IWorldSpellLaunch, IWorldSpellContacts, ISpellPartArt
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
        private readonly VineTetherDrawing drawing = new(root, part.Recipe.ArtScale > 1f);
        private readonly SpellAppearance appearance = new(part.Recipe.ArtScale, part.Recipe.GrowthSeconds);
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
