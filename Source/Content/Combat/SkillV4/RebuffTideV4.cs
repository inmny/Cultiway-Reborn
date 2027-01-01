using Cultiway.Core.Visuals.ActorActions;
using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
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
        Effects = [new(SpellEventKind.Actor, Push, emits: SpellEventKind.Arrived | SpellEventKind.Blocked) { Meaning = new("Push") }],
    };

    private static void Push(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellEvent touch = context.Result;
        var body = cast.Local?.Find(touch.Target);
        Actor actor = cast.ContactPerson(touch.Target);
        if (body == null && actor?.data == null || actor != null && (!actor.isAlive() || !CanPush(actor))) return;
        float response = actor == null ? 1f : Mathf.Clamp01(actor.GetExtend().ForceResponseScale(cast.PresentAuthor));
        float requested = Mathf.Lerp(.83f, .66f, touch.Amount) * cast.EffectScale * response;
        if (requested < StopGap) return;
        Vector2 start = body != null ? (Vector2)body.Foot : actor.current_position, direction = touch.Direction;
        float distance = OpenDistance(cast, actor, start, direction, requested, true);
        if (distance < StopGap)
        {
            context.Emit(new SpellEvent(SpellEventKind.Blocked, start, touch.Target, direction: direction));
            return;
        }
        SpellOperations.Slide(context, new SpellOperations.Recipient(cast, touch.Target), direction, distance,
            SlideTime, StopGap, FinishAfter);
    }

    private sealed class TideShape : SpellShape, IInkRim, ISceneBody, IWorldSpellLaunch
    {
        public bool CanSchedule(SpellRecipe recipe) => true;

        public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
        {
            ActorActionControl stance = null;
            Actor actor = cast.Caster;
            if (cast.Local == null && !part.IsFollowUp && part.Recipe.Count == 1 && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource)
            {
                if (!CanStart(actor)) return null;
                stance = ActorActionControl.TryStart(actor.id);
                if (stance == null) return null;
                actor.stopMovement();
            }
            var art = Art(cast.Visuals, part.Step.Index);
            art.Axis = part.Step.Forward;
            return new TideControl(cast, part, art, stance, cast.Foot);
        }

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            Art(cast.Visuals, part.Step.Index).Axis = part.Step.Forward;
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource)
                part.MoveOrigin(cast.Foot, part.Step.Forward);
        }

        public void Trace(WorldSpellCast cast,in SpellFrame frame,bool preparing,InkPath path)
        {
            if(!preparing && frame.LandedAge>=0 && frame.LandedAge<RecoverAfter)
                cast.Visuals.FindArt<TideArt>(frame.Seed)?.Read(frame,path);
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
            if (next.Position.z > .035f || !PathOpen(cast, cast.Caster, next.Position, next.Position))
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
            LaneFront(cast, point, axis, lane, size);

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
            foreach (var (id, foot) in cast.GroundTargets(point, RebuffTideCast.Range * size, false))
            {
                Vector2 offset = (Vector2)foot - point;
                float depth = Vector2.Dot(offset, axis), lane = Vector2.Dot(offset, side) / (HalfWidth * size);
                if ((cast.Local == null ? !Grounded(cast.ContactPerson(id)) : foot.z > .03f) ||
                    !WorldSpellEffects.IncludesGround(ground, foot) ||
                    depth < Near || Mathf.Abs(lane) > 1f || depth > Front(point, axis, size, lane))
                    continue;
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Actor, foot, id,
                    Mathf.Abs(lane), axis, ground: ground)));
            }
        }

        /// <summary>退潮以前只读已经裁掉墙格的各列。无需重新检查路径。</summary>
        internal void Read(in SpellFrame frame,InkPath path)
        {
            if(!Released)return;
            var wing=Vector2.Perpendicular(Axis)*(HalfWidth*WorldSpellEffects.GroundScale(frame.ContactSize));
            for(int i=0;i<fronts.Length;i++)
            {
                var offset=Axis*fronts[i]+wing*Mathf.Lerp(-1,1,(float)i/(Lanes-1));
                path.Push(frame.Position+(Vector3)offset);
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
