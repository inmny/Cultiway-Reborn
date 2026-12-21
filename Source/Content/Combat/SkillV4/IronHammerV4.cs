using Cultiway.Core.Visuals.ActorActions;
using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.IronHammerCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class IronHammerV4
{
    private const float Drop = LandAt - ReleaseAt;
    private const SpellEventKind Stops = SpellEventKind.Interrupted | SpellEventKind.Expired;

    internal static SpellRecipe Recipe { get; } = new(new HammerShape())
    {
        Origin = AtImpact,
        Windup = ReleaseAt,
        Duration = .01f,
        AfterTravel = Drop + RecoverAfter + .015f,
        Contact = new ContactRule(Stops | SpellEventKind.Blocked | SpellEventKind.Ground | SpellEventKind.Actor, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Iron)],
    };

    private static Vector3 AtImpact(in CastAim aim, Vector3 slot) => (Vector2)aim.Source + aim.Forward * Reach;

    private sealed class HammerShape : SpellShape, ISpellShadowArt, ISceneBody, IWorldSpellLaunch, IStrikeReach
    {
        public (float Min, float Max) StraightReach(Vector3 size) =>
            (Mathf.Max(0f, Reach - HalfDepth * size.y), Reach + HalfDepth * size.y);

        public bool CanSchedule(SpellRecipe recipe) => true;

        public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
        {
            Actor actor = cast.Caster;
            Vector3 foot = cast.Foot;
            HammerArt art = Art(cast.Visuals, part.Step.Index);
            art.Forward = part.Step.Forward;
            ActorActionControl stance = null;
            if (cast.Local == null && !part.IsFollowUp && part.Recipe.Count == 1 && part.Recipe.Origin == (OriginRule)AtImpact)
            {
                stance = ActorActionControl.TryStart(actor.id);
                if (stance == null) return null;
                actor.stopMovement();
            }
            return new HammerControl(cast, part, art, stance, foot);
        }

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (part.IsFollowUp || part.Recipe.Origin != (OriginRule)AtImpact) return;
            Vector2 forward = cast.Local == null ? AimDirection(cast.Caster, part.Step.Aim) : part.Step.Forward;
            part.MoveOrigin((Vector2)cast.Foot + forward * Reach, forward);
            Art(cast.Visuals, part.Step.Index).Forward = forward;
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(new Vector3(HalfWidth, HalfDepth, HeadHeight), frame.Size),
                frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            HammerArt art = Art(world, frame.Seed);
            art.Fit(frame.Position, frame.ContactSize, frame.DetailScale);
            art.Drawing.Draw(frame.Progress * art.Drawing.ReleaseTime, -1f);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            HammerArt art = Art(world, frame.Seed);
            if (frame.LandedAge < 0f) art.Fit(frame.Position, frame.ContactSize, frame.DetailScale);
            art.Drawing.Draw(art.Pose, art.After);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            if (result.Kind == SpellEventKind.Ground)
                GroundImpactDrawing.Play(result, new Vector2(HalfDepth * frame.ContactSize.y, HalfWidth * frame.ContactSize.x),
                    GroundImpactMarks.Wave | GroundImpactMarks.Fractures | GroundImpactMarks.Dust |
                    GroundImpactMarks.Debris | GroundImpactMarks.Sparks, unchecked((int)world.Cast.Id - frame.Seed), world.Cast.Allows);
            if (result.Kind != SpellEventKind.Expired ||
                world.FindArt<HammerArt>(frame.Seed) is not { After: >= 0f } art) return;
            float pose = art.Pose, spent = art.After;
            world.KeepArt(frame.Seed, art.Drawing.TailTime - spent, elapsed => art.Drawing.Draw(pose, spent + elapsed));
        }

        private static HammerArt Art(WorldSpellBrush world, int index) => world.UseArt(index,
            root => new HammerArt(root, world.Cast, unchecked((int)world.Cast.Id - index)));
    }

    private sealed class HammerControl(WorldSpellCast cast, SpellInstance part, HammerArt art, ActorActionControl stance,
        Vector3 foot) : IWorldSpellControl
    {
        private float previousDrop;
        private float stoppedAt = -1f;
        private Vector3 stopPoint;
        private bool BodyReady => stance == null || stance.IsHeld &&
            (cast.Foot - foot).sqrMagnitude <= .12f * .12f;

        public bool CanRelease() => BodyReady && cast.Allows(part.Step.Origin) && cast.Allows(part.Step.Aim);

        public void CollectContacts(in SpellFrame next, List<SpellContact> contacts, WorldSpellBrush brush)
        {
            if (next.LandedAge < 0f) return;
            if (stoppedAt < 0f && (!BodyReady || next.Position.z > .035f || !cast.Allows(next.Position)))
            {
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Interrupted, next.Position)));
                return;
            }
            art.Fit(next.Position, next.Size, part.Recipe.ArtScale);
            IronHammerDrawing drawing = art.Drawing;
            if (stoppedAt < 0f)
            {
                float through = Mathf.Min(next.LandedAge, Drop);
                float start = Mathf.Lerp(drawing.ReleaseTime, drawing.LandTime, previousDrop / Drop);
                art.Pose = Mathf.Lerp(drawing.ReleaseTime, drawing.LandTime, through / Drop);
                if (cast.Local == null && TryBlock(start, art.Pose, next.Size.z, out Vector3 touch))
                {
                    stoppedAt = next.LandedAge;
                    stopPoint = touch;
                    contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Blocked, touch, direction: art.Forward)));
                }
                else if (through >= Drop)
                {
                    stoppedAt = Drop;
                    stopPoint = next.Position;
                    Strike(next, contacts);
                }
                previousDrop = through;
            }
            if (stoppedAt < 0f) return;
            art.After = next.LandedAge - stoppedAt;
            if (art.After >= RecoverAfter)
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Expired, stopPoint)));
        }

        private void Strike(in SpellFrame frame, List<SpellContact> contacts)
        {
            Vector2 point = frame.Position, axis = art.Forward;
            float depth = HalfDepth * frame.Size.y, width = HalfWidth * frame.Size.x;
            var shape = new SpellGroundFootprint(new SpellVolume(point, new Vector3(width, depth, .04f), axis, true), point);
            var ground = GroundCoverageV4.Resolve(cast, shape, part.Step.FollowPermission);
            contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Ground, point, direction: axis, ground: ground)));
            foreach (var (id, target) in cast.GroundTargets(point, Mathf.Max(width, depth), false, cast.Order.Object?.getID() ?? 0L))
                if (target.z <= GroundReach && WorldSpellEffects.IncludesGround(ground, target) && GroundCoverageV4.Contains(ground.Volume, target, 0f))
                    contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Actor, target,
                        id, direction: axis, ground: ground)));
        }

        private bool TryBlock(float from, float to, float heightScale, out Vector3 point)
        {
            point = default;
            IronHammerDrawing drawing = art.Drawing;
            Vector3 head = drawing.HammerAt(from, -1f).Head;
            float force = CombatDamageEffects.PrepareDamage(cast.Caster, BaseDamage * cast.EffectScale,
                ElementComposition.Static.Iron, damageOrigin: cast.OriginFor(part)).Damage;
            while (from < to)
            {
                float at = Mathf.Min(from + .025f, to);
                Vector3 next = drawing.HammerAt(at, -1f).Head;
                if (ConstructedAbilityService.InterceptSpellProjectile(head, next, HeadHeight * heightScale,
                        cast.AttackKingdom ?? cast.Caster.kingdom, cast.Caster.id, force, false, out var barrier))
                {
                    Vector3 centre = barrier.Centre;
                    point = barrier.Point;
                    Vector3 step = next - head;
                    float fraction = Mathf.InverseLerp(0f, step.sqrMagnitude, Vector3.Dot(centre - head, step));
                    drawing.Stop(Mathf.Lerp(from, at, fraction), centre, point);
                    return true;
                }
                from = at;
                head = next;
            }
            return false;
        }

        public void Dispose() => stance?.Dispose();
    }

    private sealed class HammerArt(Transform root, WorldSpellCast cast, int seed) : IDisposable
    {
        internal IronHammerDrawing Drawing;
        internal Vector2 Forward;
        internal float Pose, After = -1f;

        internal void Fit(Vector3 point, Vector3 size, float visual)
        {
            if (Drawing == null)
            {
                Drawing = new IronHammerDrawing(root, cast.BodyHeight, seed, new SpellAppearance(visual, 0f));
                Pose = Drawing.ReleaseTime;
            }
            Drawing.Place(point - (Vector3)(Forward * Reach), point, Forward,
                HalfDepth * size.y, HalfWidth * size.x, HeadHeight * size.z);
        }

        public void Dispose() => Drawing?.Dispose();
    }
}
