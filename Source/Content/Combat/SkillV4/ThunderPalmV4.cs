using Cultiway.Core.Visuals.ActorActions;
using Cultiway.Content.Visuals.PixelFx;
using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.ThunderPalmCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class ThunderPalmV4
{
    internal static SpellRecipe Recipe { get; } = new(new PalmShape())
    {
        Origin = AtPalm,
        Windup = Windup,
        Duration = .01f,
        AfterTravel = Recovery,
        Contact = new ContactRule(SpellEventKind.Actor, SpellEventKind.None),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Lightning)],
    };

    private static Vector3 AtPalm(in CastAim aim, Vector3 slot) => aim.Source + Vector3.forward * .55f;

    private sealed class PalmShape : SpellShape, ISceneBody, IWorldSpellLaunch
    {
        public bool CanSchedule(SpellRecipe recipe) => true;

        public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
        {
            Actor caster = cast.Caster;
            PalmArt art = Art(cast.Visuals, part.Step.Index);
            art.Direct = !part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtPalm &&
                part.Recipe.Trajectory == (TrajectoryRule)SpellTrajectories.Still && part.Recipe.Count == 1;
            ActorActionControl stance = null;
            if (art.Direct && cast.Local == null)
            {
                stance = ActorActionControl.TryStart(caster.id);
                if (stance == null) return null;
                caster.stopMovement();
            }
            return new PalmControl(cast, part, art, stance, cast.Foot);
        }

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            PalmArt art = Art(cast.Visuals, part.Step.Index);
            art.Direction = part.Step.Forward;
            if (part.IsFollowUp || part.Recipe.Origin != (OriginRule)AtPalm) return;
            Vector3 foot = cast.Foot;
            Actor target = art.Direct && cast.Local == null ? World.world.units.get(part.Step.TargetId) : null;
            Vector3 aim = target?.data != null ? SpatialActorPose.Foot(target) :
                cast.Local?.Find(part.Step.TargetId)?.Foot ?? part.Step.Aim;
            Vector2 delta = aim - foot;
            if (delta.sqrMagnitude > .0001f) art.Direction = delta.normalized;
            part.MoveOrigin(foot + Vector3.forward * (cast.BodyHeight * .55f), art.Direction, aim);
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(new Vector3(.22f, .26f, .16f), frame.Size), frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Charge(frame, frame.Progress);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            PalmArt art = Art(world, frame.Seed);
            if (art.Fired) art.Draw(world.Clock - art.ResultAt);
            else art.Charge(frame, 1f);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || world.FindArt<PalmArt>(frame.Seed) is not { Fired: true } art) return;
            if (result.Kind is SpellEventKind.Damage or SpellEventKind.StatusApplied or SpellEventKind.Blocked)
                art.Settle(result, world.Clock);
            else if (result.Kind != SpellEventKind.Expired) return;
            float spent = Mathf.Max(0f, world.Clock - art.ResultAt);
            world.KeepArt(frame.Seed, art.Tail - spent, age => art.Draw(spent + age));
        }

        private static PalmArt Art(WorldSpellBrush world, int index) => world.UseArt(index,
            root => new PalmArt(root, world, unchecked((int)world.Cast.Id - index)));
    }

    private sealed class PalmControl(WorldSpellCast cast, SpellInstance part, PalmArt art, ActorActionControl stance,
        Vector3 foot) : IWorldSpellControl
    {
        private readonly ConstructionWorldScope scope = cast.Order.WorldScope is { } original
            ? new ConstructionWorldScope(original.IsValid, (_, tile) => original.Allows(cast.WorldAbility, tile)) : null;

        public bool CanRelease() => (stance == null || stance.IsHeld && IsSteady(cast.Caster) &&
                (cast.Foot - foot).sqrMagnitude <= .08f * .08f) &&
            cast.Allows(part.Step.Origin) && cast.Allows(part.Step.Aim);

        public void CollectContacts(in SpellFrame next, List<SpellContact> contacts, WorldSpellBrush brush)
        {
            if (next.LandedAge < 0f || art.Fired) return;
            if (cast.Local is { } scene)
            {
                var target = scene.Find(part.Step.TargetId);
                Vector3 point = default;
                art.Touch = target is { Alive: true } && !target.Allied(cast.LocalCaster) &&
                    Vector2.Distance(next.Position, target.Foot) <= ThunderPalmCast.Range &&
                    ContactBody(next.Position, target.Foot, 1f, out point);
                art.Fire(next.Position, point, brush.Clock, next.Size.z);
                if (art.Touch) contacts.Add(new SpellContact(1f,
                    new SpellEvent(SpellEventKind.Actor, point, target.Id, direction: art.Direction)));
                return;
            }
            MapBox map = World.world;
            Kingdom kingdom = cast.AttackKingdom ?? cast.Caster.kingdom;
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, kingdom, cast.Order.Object?.getID() ?? 0L);
            Actor actor = art.Direct ? map.units.get(part.Step.TargetId) :
                WorldSpellEffects.ActorAtSlot(part.Step, target => enemies.Matches(target));
            Vector3 root = next.Position;
            if (!art.Direct && root.z <= .035f && part.Recipe.Trajectory != (TrajectoryRule)SpellTrajectories.Still)
            {
                root.z += cast.BodyHeight * .55f;
                root -= (Vector3)art.Direction * .43f;
            }
            Vector3 touch = default;
            if (enemies.Matches(actor))
            {
                Vector2 delta = (Vector2)(SpatialActorPose.Foot(actor) - root);
                if (delta.sqrMagnitude > .0001f) art.Direction = delta.normalized;
                art.Touch = TryPalmContact(map, root, actor, kingdom, cast.Caster.id, scope, out touch);
            }
            art.Fire(root, touch, brush.Clock, next.Size.z);
            if (art.Touch)
                contacts.Add(new SpellContact(1f,
                    new SpellEvent(SpellEventKind.Actor, touch, actor.id, direction: art.Direction)));
        }

        public void Dispose() => stance?.Dispose();
    }

    private sealed class PalmArt(Transform root, WorldSpellBrush world, int seed) : IDisposable
    {
        internal Vector2 Direction;
        internal bool Direct, Fired, Touch;
        internal float ResultAt;
        internal float Tail => scale > 1 && result == ThunderPalmDrawing.Result.Hit ? .84f : Fade;
        private ThunderPalmDrawing drawing;
        private float scale;
        private Vector3 hand, contact;
        private ThunderPalmDrawing.Result result = ThunderPalmDrawing.Result.Miss;

        internal void Charge(in SpellFrame frame, float progress)
        {
            Use(frame.Size.z);
            hand = frame.Position + (Vector3)Direction * Mathf.SmoothStep(.31f, .20f, progress);
            drawing.Charge(hand, Direction, progress);
            if (scale > 1)
                world.Paint(HandInk.Gather, new InkPose(InkPose.Project(hand), Direction, Vector2.Perpendicular(Direction),
                    frame.Age, progress, scale, seed, ground:hand.y), Pigment.Arc, 3);
        }

        internal void Fire(Vector3 where, Vector3 point, float now, float visual)
        {
            Use(visual);
            Fired = true;
            ResultAt = now;
            contact = point;
            float depth = Touch ? Mathf.Clamp(Vector2.Dot(point - where, Direction) - .34f, 0f, .60f) : .43f;
            hand = where + (Vector3)Direction * depth;
        }

        internal void Settle(in SpellEvent hit, float now)
        {
            ResultAt = now;
            contact = hit.Point;
            result = hit.Kind == SpellEventKind.Blocked ? ThunderPalmDrawing.Result.Shield : ThunderPalmDrawing.Result.Hit;
            if (hit.Kind == SpellEventKind.Damage && hit.Amount > 0 && scale > 1)
                world.After(HandInk.Strike, new InkPose(InkPose.Project(contact), Direction, Vector2.Perpendicular(Direction),
                    0, 0, scale, seed, ground:contact.y), Pigment.Arc, .84f, 2 * scale + 2, world.FeedbackAge);
        }

        internal void Draw(float age)
        {
            drawing.Released(hand, contact, Direction, Mathf.Max(0f, age), result);
        }

        private void Use(float size)
        {
            drawing ??= new ThunderPalmDrawing(root, seed);
            scale = size;
        }

        public void Dispose()
        {
            drawing?.Dispose();
        }
    }
}
