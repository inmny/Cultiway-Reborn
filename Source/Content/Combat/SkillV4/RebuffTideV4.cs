using Cultiway.Core.Visuals.ActorActions;
using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.RebuffTideCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class RebuffTideV4
{
    internal static SpellRecipe Recipe { get; } = new(new TideShape())
    {
        Origin = SpellOrigins.AtSource,
        Windup = Windup,
        Duration = .01f,
        AfterTravel = FinishAfter,
        Contact = new ContactRule(SpellEventKind.Actor | SpellEventKind.Ground | SpellEventKind.Interrupted,
            SpellEventKind.Interrupted),
        Effects = [new(SpellEventKind.Actor, SpellOperations.Bind(Push, SpellOperations.Move(2f)), emits: SpellEventKind.Arrived | SpellEventKind.Blocked)],
    };

    private static void Push(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellEvent touch = context.Result;
        MapBox map = World.world;
        Actor actor = map.units.get(touch.Target);
        if (actor?.data == null || !actor.isAlive() || !CanPush(actor)) return;
        float requested = Mathf.Lerp(.83f, .66f, touch.Amount) * cast.EffectScale *
            Mathf.Clamp01(actor.GetExtend().ForceResponseScale(cast.Caster));
        if (requested < StopGap) return;
        Vector2 start = actor.current_position, direction = touch.Direction;
        float distance = OpenDistance(actor, start, direction, requested, cast.Order.WorldScope, cast.WorldAbility, true);
        if (distance < StopGap)
        {
            context.Emit(new SpellEvent(SpellEventKind.Blocked, start, actor.id, direction: direction));
            return;
        }
        ConstructedActorImpulse.BeginDirected(actor, direction * (distance / SlideTime), SlideTime,
            ConstructedAbilityService.BodyTerrain);
        context.AwaitResult(confirm =>
        {
            map.StartCoroutine(WorldSpellEffects.ConfirmSlide(map, cast, actor, start, direction, SlideTime,
                FinishAfter, StopGap, true, confirm));
            return true;
        });
    }

    private sealed class TideShape : SpellShape, IWorldSpellBody, IWorldSpellLaunch, ISpellPartArt
    {
        public void Bind(WorldSpellCast cast, SpellInstance part)
        {
            Art(cast.Visuals, part.Step.Index).Axis = part.Step.Forward;
        }

        public bool CanSchedule(SpellRecipe recipe) => true;

        public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
        {
            ActorActionControl stance = null;
            Actor actor = cast.Caster;
            if (!part.IsFollowUp && part.Recipe.Count == 1 && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource)
            {
                if (!CanStart(actor)) return null;
                stance = ActorActionControl.TryStart(actor.id);
                if (stance == null) return null;
                actor.stopMovement();
            }
            return new TideControl(cast, part, Art(cast.Visuals, part.Step.Index), stance, actor.current_position);
        }

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            Art(cast.Visuals, part.Step.Index).Axis = part.Step.Forward;
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource)
                part.MoveOrigin(cast.Caster.current_position, part.Step.Forward);
        }

        public override SpellVolume Measure(in SpellFrame frame) => WorldSpellEffects.GroundVolume(frame, .30f);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(frame, frame.Progress);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(frame, 1f);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || result.Kind is not (SpellEventKind.Actor or SpellEventKind.Arrived))
                return;
            TideArt art = Art(world, frame.Seed);
            if (result.Kind == SpellEventKind.Actor) art.Marks[result.Target] = art.Picture.Touch(result.Point, result.Target);
            else if (art.Marks.TryGetValue(result.Target, out int mark)) art.Picture.Stop(mark, result.Point);
        }

        private static TideArt Art(WorldSpellBrush world, int seed) =>
            world.UseArt(seed, root => new TideArt(root, world.Cast, unchecked((int)world.Cast.Id - seed)));
    }

    private sealed class TideControl(WorldSpellCast cast, SpellInstance part, TideArt art, ActorActionControl stance,
        Vector2 foot) : IWorldSpellControl
    {
        public bool CanRelease() => (stance == null || stance.IsHeld && WindStepCast.CanStartGroundStep(cast.Caster) &&
            (cast.Caster.current_position - foot).sqrMagnitude <= StopGap * StopGap) &&
            cast.Allows(part.Step.Origin) && cast.Allows(part.Step.Aim);

        public void CollectContacts(in SpellFrame next, List<SpellContact> contacts, WorldSpellBrush brush)
        {
            if (next.LandedAge < 0f) return;
            if (next.Position.z > .035f || !WindStepCast.GroundStepPathIsOpen(cast.Caster, World.world,
                next.Position, next.Position, cast.Order.WorldScope, cast.WorldAbility))
            {
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Interrupted, next.Position)));
                return;
            }
            if (!art.Released) art.Release(next, contacts);
            if (next.LandedAge >= RecoverAfter) stance?.Dispose();
        }

        public void Dispose() => stance?.Dispose();
    }

    private sealed class TideArt(Transform root, WorldSpellCast cast, int seed) : IDisposable
    {
        private readonly float[] fronts = new float[Lanes];
        internal readonly Dictionary<long, int> Marks = new();
        internal Vector2 Axis;
        internal RebuffTideDrawing Picture { get; private set; }
        internal bool Released { get; private set; }

        private float Front(Vector2 point, Vector2 axis, float size, float lane) =>
            LaneFront(cast.Caster, point, axis, lane, size, cast.Order.WorldScope, cast.WorldAbility);

        private void Prepare(in SpellFrame frame)
        {
            float size = WorldSpellEffects.GroundScale(frame.ContactSize);
            Vector2 axis = Axis, side = new(-axis.y, axis.x), point = frame.Position;
            for (int index = 0; index < fronts.Length; index++)
                fronts[index] = !Released && frame.Position.z > .035f ? Far * size :
                    Front(point, axis, size, Mathf.Lerp(-1f, 1f, index / (Lanes - 1f)));
            float look = frame.DetailScale;
            Vector2 shown = point + Vector2.up * frame.Position.z;
            Picture ??= new RebuffTideDrawing(root, shown, axis, side, fronts, seed, size, new SpellAppearance(look, 0f));
            Picture.Place(shown, axis, side);
        }

        internal void Release(in SpellFrame frame, List<SpellContact> contacts)
        {
            Released = true;
            Prepare(frame);
            float size = WorldSpellEffects.GroundScale(frame.Size);
            Vector2 point = frame.Position, axis = Axis, side = new(-axis.y, axis.x);
            float centre = fronts[Lanes / 2];
            var strip = SpellGroundFootprint.Strip(point + axis * Near, point + axis * (Far * size), HalfWidth * size);
            var ground = GroundCoverageV4.Resolve(cast, strip, accepts: sample =>
            {
                var offset = sample - point;
                float lane = Vector2.Dot(offset, side) / (HalfWidth * size);
                return Vector2.Dot(offset, axis) <= Front(point, axis, size, lane);
            });
            if (ground.Cells.Count > 0)
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Ground, point + axis * centre, direction: axis, ground: ground)));
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom);
            foreach (Actor actor in CombatTargeting.EnemiesAround(point, RebuffTideCast.Range * size, enemies))
            {
                Vector2 offset = actor.current_position - point;
                float depth = Vector2.Dot(offset, axis), lane = Vector2.Dot(offset, side) / (HalfWidth * size);
                if (!Grounded(actor) || !WorldSpellEffects.IncludesGround(ground, actor.current_position) ||
                    depth < Near || Mathf.Abs(lane) > 1f || depth > Front(point, axis, size, lane))
                    continue;
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Actor, actor.current_position, actor.id,
                    Mathf.Abs(lane), axis, ground: ground)));
            }
        }

        internal void Draw(in SpellFrame frame, float load)
        {
            if (!Released) Prepare(frame);
            Picture.Draw(load, frame.LandedAge, load * Windup + Mathf.Max(0f, frame.LandedAge));
        }

        public void Dispose() => Picture?.Dispose();
    }
}
