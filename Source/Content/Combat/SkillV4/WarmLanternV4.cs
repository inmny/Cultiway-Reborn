using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.WarmLanternCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class WarmLanternV4
{
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Interrupted;
    private static readonly ConditionalWeakTable<WorldSpellCast, Dictionary<int, Recipient>> targets = new();

    internal static SpellRecipe Recipe { get; } = new(new LanternShape())
    {
        Origin = AtHand,
        Windup = GatherTime,
        Trajectory = FlyToSeat,
        Duration = TravelTime,
        Contact = new ContactRule(Stops, Stops),
        Effects = [new(SpellEventKind.Actor, SpellOperations.Bind(HoldAndClear, SpellOperations.Clear("weakness")), SpellRepeat.OncePerPart, emits: SpellEventKind.StatusCleared)],
    };

    internal static bool CanSend(Actor caster, ActiveAbilityTarget target) =>
        target.Object is Actor actor && CanReach(caster, actor, target);

    private static bool CanSend(WorldSpellCast world, Actor actor) =>
        CanReach(world.Caster, actor, new ActiveAbilityTarget(actor, actor.current_position,
            attackKingdom: world.AttackKingdom, worldScope: world.Order.WorldScope));

    private static Vector3 AtHand(in CastAim aim, Vector3 slot) => aim.Source + Vector3.forward * .48f;

    private static Vector3 FlyToSeat(in CastStep step, float age)
    {
        Actor actor = WorldSpellEffects.NativeTarget(step);
        float travel = Mathf.Clamp01(age / TravelTime);
        if (actor?.data == null) return Vector3.Lerp(step.Origin, step.Aim, travel);
        LanternPose pose = ReadLanternPose(actor);
        float bow = 4f * travel * (1f - travel);
        return Vector3.Lerp(step.Origin, pose.Seat, PixelMotion.EaseOut(travel)) +
            new Vector3(pose.Side * .19f, -.21f, .28f) * (pose.Height * bow);
    }

    private static Recipient Find(WorldSpellCast world, int index) =>
        targets.TryGetValue(world, out var cast) && cast.TryGetValue(index, out Recipient target) ? target : null;

    private static void HoldAndClear(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        Recipient target = Find(world, context.Part.Step.Index);
        if (target?.Valid(world) != true) return;
        MapBox map = World.world;
        Vector2 direction = context.Result.Direction;
        context.AwaitResult(complete =>
        {
            map.StartCoroutine(ClearAfterHold(world, map, target, direction, complete));
            return true;
        });
    }

    private static IEnumerator ClearAfterHold(WorldSpellCast world, MapBox map, Recipient target,
        Vector2 direction, Action<SpellEvent> complete)
    {
        double ready = map.getCurWorldTime() + HoldTime;
        while (map == World.world && !world.Ended && target.Valid(world) && map.getCurWorldTime() < ready)
            yield return null;
        if (map != World.world || world.Ended || !target.Valid(world))
        {
            complete(default);
            yield break;
        }
        LanternPose pose = ReadLanternPose(target.Actor);
        if (world.Allows(pose.Shoulder) && CombatStatusEffects.TryGetActiveStatus(target.Actor, StatusEffects.Weaken,
                out var weakness) && CombatStatusEffects.DetachSharedStatus(target.Actor, weakness))
            complete(new SpellEvent(SpellEventKind.StatusCleared, pose.Shoulder, target.Actor.id, 1f, direction));
        else complete(default);
    }

    private static AbilityCapsule ReadBody(Actor actor) =>
        ActorHitBoundary.Create(SpatialActorPose.Foot(actor), SpatialActorPose.Height(actor), Vector3.zero);

    private sealed class Recipient(Actor actor)
    {
        private readonly ActorData data = actor.data;
        internal Actor Actor { get; } = actor;
        internal AbilityCapsule Previous = ReadBody(actor);
        internal bool Valid(WorldSpellCast world) => Actor.data == data && World.world.units.get(data.id) == Actor &&
            CanSend(world, Actor);
    }

    private sealed class LanternShape : SpellShape, IWorldSpellPlacement, IWorldSpellLaunch, IWorldSpellContacts
    {
        private static Recipient Track(WorldSpellCast world, in CastStep step)
        {
            var cast = targets.GetValue(world, static _ => new());
            if (cast.TryGetValue(step.Index, out Recipient existing)) return existing;
            Actor actor = WorldSpellEffects.ActorAtSlot(step, candidate => CanSend(world, candidate));
            if (actor == null) return null;
            var target = new Recipient(actor);
            cast.Add(step.Index, target);
            return target;
        }

        public bool CanPlace(WorldSpellCast world, in CastStep step, in SpellVolume volume) =>
            Track(world, step)?.Valid(world) != false;

        public void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            Recipient target = Track(world, part.Step);
            if (target?.Valid(world) == false) return;
            if (target != null) target.Previous = ReadBody(target.Actor);
            Vector3 start = part.Step.Origin;
            Vector2 delta = (target?.Actor.current_position ?? (Vector2)part.Step.Aim) - world.Caster.current_position;
            Vector2 direction = delta.sqrMagnitude > .0001f ? delta.normalized : part.Step.Forward;
            if (part.Recipe.Origin == (OriginRule)AtHand && !part.IsFollowUp)
                start = SpatialActorPose.Hand(world.Caster, direction, SpatialActorPose.Height(world.Caster) * .42f);
            part.MoveOrigin(start, direction, targetId: target?.Actor.id ?? 0L);
        }

        public SpellEventKind CollectContacts(WorldSpellCast world, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            Recipient target = Find(world, part.Step.Index);
            if (target == null) return SpellEventKind.None;
            if (!target.Valid(world))
            {
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, part.Frame.Position)));
                return SpellEventKind.None;
            }
            AbilityCapsule body = ReadBody(target.Actor);
            if (part.Recipe.Trajectory == (TrajectoryRule)FlyToSeat)
            {
                Vector3 seat = ReadLanternPose(target.Actor).Seat;
                if (next.Progress >= 1f && (next.Position - seat).sqrMagnitude <= .01f && world.Allows(seat))
                    contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Actor, seat, target.Actor.id,
                        direction: next.Forward)));
            }
            else if (AbilityPairSweep.Find(Tip(part.Frame), Tip(next), target.Previous, body, out float at,
                         out Vector3 point, out _) && world.Allows(point))
                contacts.Add(new SpellContact(at, new SpellEvent(SpellEventKind.Actor, point, target.Actor.id,
                    direction: next.Forward)));
            target.Previous = body;
            return SpellEventKind.None;
        }

        private static AbilityCapsule Tip(in SpellFrame frame) => new(0, frame.Position, frame.Position,
            .12f * WorldSpellEffects.GroundScale(frame.Size), null);

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, frame.Size * .12f, frame.Forward, true);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame.Seed).Draw(frame.Position, Pose(world.Cast, frame), frame.Progress,
                    0f, -1f, false, false, frame.Size);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame.Seed).Draw(frame.Position, Pose(world.Cast, frame), 1f,
                    frame.Progress, -1f, false, false, frame.Size);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if ((result.Kind & (Stops | SpellEventKind.Expired | SpellEventKind.StatusCleared)) == 0 ||
                brush is not WorldSpellBrush world) return;
            bool cleared = result.Kind == SpellEventKind.StatusCleared;
            float hold = result.Kind == SpellEventKind.Actor ? HoldTime : 0f;
            Vector3 start = result.Point, size = frame.Size;
            LanternPose pose = Pose(world.Cast, frame);
            int seed = frame.Seed;
            WarmLanternDrawing drawing = Art(world, seed);
            world.KeepArt(seed, cleared ? FadeTime : hold + EmptyTime, age =>
            {
                Recipient target = Find(world.Cast, seed);
                if ((hold > 0f || cleared) && target?.Valid(world.Cast) == true) pose = ReadLanternPose(target.Actor);
                Vector3 point = cleared ? pose.Seat : Vector3.Lerp(start, pose.Seat, Mathf.Clamp01(age / HoldTime));
                float release = hold > 0f || cleared ? age - hold : age;
                drawing.Draw(hold > 0f || cleared ? point : start, pose, 1f, 1f, release, cleared, false, size);
            });
        }

        private static LanternPose Pose(WorldSpellCast world, in SpellFrame frame)
        {
            Recipient target = Find(world, frame.Seed);
            return target?.Valid(world) == true ? ReadLanternPose(target.Actor) :
                new LanternPose(frame.Position, frame.Position, frame.Position, frame.Forward.x < 0f ? -1f : 1f, 1f);
        }

        private static WarmLanternDrawing Art(WorldSpellBrush world, int seed) =>
            world.UseArt(seed, static root => new WarmLanternDrawing(root));
    }
}
