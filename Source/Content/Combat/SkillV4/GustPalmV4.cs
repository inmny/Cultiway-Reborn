using System;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Visuals.ActorActions;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.GustPalmCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class GustPalmV4
{
    internal static SpellRecipe Recipe { get; } = new(new PalmShape())
    {
        Origin = SpellOrigins.AtSource,
        Windup = Windup,
        Duration = .01f,
        ContactEvents =
        [
            new(SpellEventKind.Expired, TouchFan, SpellRepeat.OncePerPart, emits: SpellEventKind.Actor),
        ],
        Effects =
        [
            new(SpellEventKind.Actor, Push, SpellRepeat.OncePerTarget,
                emits: SpellEventKind.Arrived | SpellEventKind.Blocked),
        ],
    };

    private static void TouchFan(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellFrame frame = context.Part.Frame;
        Vector2 origin = frame.Position;
        if (frame.Position.z > .03f || !cast.Allows(origin)) return;
        float scale = WorldSpellEffects.GroundScale(frame.Size);
        foreach (var actor in cast.Opponents(origin, GustPalmCast.Range * scale, context.Part.Step.TargetId))
        {
            Vector2 foot = actor.Foot;
            Vector2 offset = foot - origin;
            if (!InFan(Vector2.Dot(offset, frame.Forward), Vector2.Dot(offset, frame.Side), scale) ||
                !cast.Allows(foot)) continue;
            if (cast.Local != null)
            {
                if (actor.Foot.z > .03f || !cast.Local.ClearPath(origin, foot)) continue;
            }
            else if (!CanPush(actor.Person) || TileLimit(World.world, cast.Order.WorldScope, origin, foot, false) < 1f ||
                     !CanTranslate(cast.Caster, origin, foot)) continue;
            float height = Mathf.Clamp(actor.Height * .40f, .23f, .60f);
            context.Emit(new SpellEvent(SpellEventKind.Actor, new Vector3(foot.x, foot.y, height), actor.Id,
                direction: frame.Forward, recipientFoot: foot));
        }
    }

    private static void Push(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        if (cast.Local != null)
        {
            SpellOperations.Slide(context, PushDistance, SlideTime, StopGap);
            return;
        }
        MapBox map = World.world;
        Actor target = map.units.get(hit.Target);
        if (target?.data == null || !target.isAlive() || !CanPush(target)) return;
        Vector2 start = target.current_position;
        Vector2 direction = hit.DirectionOr(context.Part.Frame.Forward);
        float distance = SlideLength(map, cast.Order.WorldScope, cast.Caster, target, direction, out float requested);
        if (requested < StopGap)
        {
            ActorActions.Pulse(target, ActorReactionKind.Resisted, direction, map.getCurWorldTime());
            return;
        }
        if (distance < StopGap)
        {
            context.Emit(new SpellEvent(SpellEventKind.Blocked, start, target.id));
            return;
        }
        ConstructedActorImpulse.BeginDirected(target, direction * (distance / SlideTime), SlideTime,
            ConstructedAbilityService.BodyTerrain);
        ConstructedActorImpulse.ShowReaction(target);
        context.AwaitResult(confirm =>
        {
            map.StartCoroutine(WorldSpellEffects.ConfirmSlide(map, cast, target, start, direction, SlideTime,
                FinishAfter, StopGap, true, confirm));
            return true;
        });
    }

    private sealed class PalmShape : SpellShape, IWorldSpellLaunch
    {
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource)
                part.MoveOrigin(cast.Foot, part.Step.Forward);
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            WorldSpellEffects.GroundVolume(frame, GustPalmCast.Range);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) =>
            DrawAt(frame, brush, frame.Progress);

        public override void Draw(in SpellFrame frame, ISpellBrush brush) =>
            DrawAt(frame, brush, 1f);

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            if (result.Kind == SpellEventKind.Actor)
                world.FindArt<PalmArt>(frame.Seed)?.Picture?.RecordContact(result.Point, result.Point.z);
            if (result.Kind != SpellEventKind.Expired) return;
            GustPalmDrawing drawing = Art(world, frame.Seed).Use(frame);
            world.KeepArt(frame.Seed, drawing.Duration, age => drawing.Draw(1f, age));
        }

        private static void DrawAt(in SpellFrame frame, ISpellBrush brush, float prepare)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Use(frame).Draw(prepare, -1f);
        }

        private static PalmArt Art(WorldSpellBrush world, int number) =>
            world.UseArt(number, root => new PalmArt(root, unchecked((int)world.Cast.Id - number)));
    }

    private sealed class PalmArt(Transform root, int seed) : IDisposable
    {
        private float scale, lift;
        internal GustPalmDrawing Picture { get; private set; }

        internal GustPalmDrawing Use(in SpellFrame frame)
        {
            float nextScale = WorldSpellEffects.GroundScale(frame.ContactSize);
            if (Picture == null || Mathf.Abs(scale - nextScale) > .02f || Mathf.Abs(lift - frame.Size.z) > .02f)
            {
                Picture?.Dispose();
                scale = nextScale;
                lift = frame.Size.z;
                Picture = new GustPalmDrawing(root, frame.Position, frame.Forward, seed, scale,
                    new SpellAppearance(lift, 0f));
            }
            Picture.Place(frame.Position, frame.Forward);
            return Picture;
        }

        public void Dispose() => Picture?.Dispose();
    }
}
