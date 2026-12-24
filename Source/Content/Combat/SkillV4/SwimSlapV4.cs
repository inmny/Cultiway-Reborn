using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.SwimSlapCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class SwimSlapV4
{
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Interrupted;
    private static readonly ConditionalWeakTable<WorldSpellCast, Dictionary<int, Swimmer>> targets = new();

    internal static SpellRecipe Recipe { get; } = new(new SlapShape())
    {
        SurfaceBound = true,
        Origin = AtApproach,
        Trajectory = Slide,
        Windup = Gather,
        Duration = .34f,
        DurationByStep = static step => (Vector2.Distance(step.Origin, step.Aim) + .32f) / Speed,
        Contact = new ContactRule(Stops, Stops),
        Effects = [new(SpellEventKind.Actor, PushSwimmer, SpellRepeat.OncePerPart, emits: SpellEventKind.WaterReached) { Meaning = new("Push") }],
    };

    private static Vector3 AtApproach(in CastAim aim, Vector3 slot) => aim.World is WorldSpellCast { Local: not null }
        ? slot - (Vector3)aim.Forward * Mathf.Min(Approach, Vector2.Distance(aim.Source, slot)) : slot;

    private static Vector3 Slide(in CastStep step, float age) => step.Origin + (Vector3)(step.Forward * (age * Speed));

    private static bool Hostile(WorldSpellCast cast, Actor actor) =>
        SkillTargetRelationResolver.IsHostile(cast.Caster, actor, cast.AttackKingdom);

    private static void PushSwimmer(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        var selected = targets.GetValue(cast, static _ => new())[context.Part.Step.Index];
        if (cast.Local != null)
        {
            var person = cast.Local.Find(hit.Target);
            if (person is not { Alive: true } || !selected.Path.AllowsWater(person.Foot)) return;
            Vector2 foot = person.Foot;
            Vector2 axis = hit.DirectionOr(context.Part.Frame.Forward);
            Vector2 end = selected.Path.Limit(foot, foot + axis * PushDistance);
            float shift = Vector2.Dot(end - foot, axis);
            if (shift < MinStep) return;
            person.Move(end);
            context.Emit(new SpellEvent(SpellEventKind.WaterReached, end, person.Id, shift, axis, from: foot));
            return;
        }
        Actor actor = selected.Actor;
        if (!selected.StillSwimming(cast) || actor.id != hit.Target || !CanPush(actor)) return;
        Vector2 direction = hit.DirectionOr(context.Part.Frame.Forward);
        Vector2 start = actor.current_position;
        Vector2 goal = selected.Path.Limit(start, start + direction * RequestedPush(cast.Caster, actor));
        float distance = Vector2.Dot(goal - start, direction);
        if (distance < MinStep) return;
        MapBox map = World.world;
        Vector2 velocity = direction * (distance / SlideTime);
        ConstructedActorImpulse.BeginDirected(actor, velocity, SlideTime, CombatTerrain.BodyTerrain);
        context.AwaitResult(confirm =>
        {
            map.StartCoroutine(WaitForSwim(map, cast, selected, start, goal, velocity, direction, confirm));
            return true;
        });
    }

    private static IEnumerator WaitForSwim(MapBox map, WorldSpellCast cast, Swimmer selected, Vector2 start, Vector2 goal,
        Vector2 velocity, Vector2 direction, Action<SpellEvent> confirm)
    {
        Actor actor = selected.Actor;
        double began = map.getCurWorldTime();
        bool Owns() => selected.SameActor && actor.under_forces && ConstructedActorImpulse.Owns(actor) &&
            (ConstructedActorImpulse.Velocity(actor) - (Vector3)velocity).sqrMagnitude < .0001f;
        while (map == World.world && !cast.Ended && selected.StillSwimming(cast) && Owns() &&
            map.getCurWorldTime() - began < Fade && selected.Path.Limit(actor.current_position, goal).Equals(goal))
            yield return null;
        if (map != World.world)
        {
            confirm(default);
            yield break;
        }
        if (Owns()) ConstructedActorImpulse.HoldHorizontal(actor);
        Vector2 stop = actor.current_position;
        float moved = Vector2.Dot(stop - start, direction);
        confirm(!cast.Ended && selected.StillSwimming(cast) && cast.Allows(stop) && moved >= MinStep
            ? new SpellEvent(SpellEventKind.WaterReached, stop, actor.id, moved, direction) : default);
    }

    private sealed class Swimmer(Actor actor, SwimSlapPath path)
    {
        private readonly ActorData data = actor?.data;
        internal Actor Actor { get; } = actor;
        internal SwimSlapPath Path { get; } = path;
        internal Vector2 Previous;
        internal bool SameActor => data != null && data == Actor.data;
        internal bool StillSwimming(WorldSpellCast cast) => SameActor && IsSwimming(Actor) &&
            Hostile(cast, Actor) && Path.AllowsWater(Actor.current_position);
    }

    private sealed class SlapShape : SpellShape, IWorldSpellPlacement, IWorldSpellLaunch, ISceneContacts, ISpellPartArt, IWaterRoute
    {
        public void PrepareWater(Core.SubWorlds.Runtime.SubWorldCombat scene, Vector2 start, Vector2 aim) =>
            scene.Channel(start, aim, false);

        public void Bind(WorldSpellCast cast, SpellInstance part) =>
            targets.GetValue(cast, static _ => new())[part.Step.Index] = new Swimmer(null, new SwimSlapPath(null, null, cast.Local))
            {
                Previous = cast.Local.Find(part.Step.TargetId)?.Foot ?? part.Step.Aim
            };

        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume)
        {
            var swimmers = targets.GetValue(cast, static _ => new());
            if (swimmers.TryGetValue(step.Index, out Swimmer chosen)) return chosen.StillSwimming(cast);
            Actor actor = WorldSpellEffects.ActorAtSlot(step, candidate => IsSwimming(candidate) && Hostile(cast, candidate));
            if (actor == null || !Approach(cast, actor, out SwimSlapPath path, out _, out _)) return false;
            swimmers.Add(step.Index, new Swimmer(actor, path));
            return true;
        }

        private static bool Approach(WorldSpellCast cast, Actor actor, out SwimSlapPath path, out Vector2 start,
            out Vector2 direction) => TryApproach(cast.Caster,
                new ActiveAbilityTarget(actor, actor.current_position, attackKingdom: cast.AttackKingdom,
                    worldScope: cast.Order.WorldScope), cast.AttackKingdom, out path, out start, out direction, out _);

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            Swimmer chosen = targets.GetValue(cast, static _ => new())[part.Step.Index];
            if (!chosen.StillSwimming(cast) || !Approach(cast, chosen.Actor, out _, out Vector2 start,
                    out Vector2 direction)) return;
            Vector3 origin = part.Recipe.Origin == (OriginRule)AtApproach ? (Vector3)start : part.Step.Origin;
            part.MoveOrigin(origin, direction, chosen.Actor.current_position, chosen.Actor.id);
            chosen.Previous = chosen.Actor.current_position;
        }

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            Swimmer chosen = targets.GetValue(cast, static _ => new())[part.Step.Index];
            var person = cast.Local?.Find(part.Step.TargetId);
            bool wet = cast.Local == null ? chosen.StillSwimming(cast) :
                person is { Alive: true } && chosen.Path.AllowsWater(person.Foot);
            if (!wet)
            {
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, part.Frame.Position)));
                return SpellEventKind.None;
            }
            Vector2 swimmer = person == null ? chosen.Actor.current_position : person.Foot;
            Vector2 beforeSwimmer = chosen.Previous;
            chosen.Previous = swimmer;
            if (next.Position.z > .04f) return SpellEventKind.None;
            Vector2 start = part.Frame.Position.z > .04f ? next.Position : part.Frame.Position;
            Vector2 finish = chosen.Path.Limit(start, next.Position);
            float height = person == null ? SwimHeight(chosen.Actor) : .18f;
            float radius = person != null ? .22f : Mathf.Clamp(chosen.Actor.actor_scale * 2.3f, .12f, .28f);
            Vector2 forward = next.Forward;
            if (AbilityPairSweep.Find(Lip(start, part.Frame.Forward, height, part.Frame.Size.x),
                    Lip(finish, forward, height, next.Size.x), Body(beforeSwimmer, height, radius),
                    Body(swimmer, height, radius), out float at, out Vector3 point, out _) &&
                chosen.Path.AllowsWater(point) && chosen.Path.Limit(Vector2.Lerp(start, finish, at), point).Equals((Vector2)point) &&
                chosen.Path.Limit(point, Vector2.Lerp(beforeSwimmer, swimmer, at)).Equals(Vector2.Lerp(beforeSwimmer, swimmer, at)))
                contacts.Add(new SpellContact(at, new SpellEvent(SpellEventKind.Actor, point, person?.Id ?? chosen.Actor.id,
                    direction: forward)));
            else if (!finish.Equals((Vector2)next.Position))
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Obstacle, finish, direction: forward)));
            return SpellEventKind.None;
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, new Vector3(CrestWidth * frame.Size.x, .12f, .13f), frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) =>
            DrawAt(frame, brush, frame.Progress * Gather);

        public override void Draw(in SpellFrame frame, ISpellBrush brush) =>
            DrawAt(frame, brush, Gather + frame.Age);

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || (result.Kind & (Stops | SpellEventKind.Expired)) == 0) return;
            Swimmer selected = targets.GetValue(world.Cast, static _ => new())[frame.Seed];
            SwimSlapDrawing drawing = Art(world, frame, selected);
            Vector3 contact = result.Point, front = frame.Position;
            float clock = Gather + frame.Age;
            bool hit = result.Kind == SpellEventKind.Actor;
            float duration = frame.Size.z > 1f ? SwimSlapDrawing.CurtainFade : Fade;
            world.KeepArt(frame.Seed, duration, age => drawing.Draw(front, clock + age, age, hit, contact,
                selected.SameActor ? selected.Actor.current_position : (Vector2)contact, contact.z, null));
        }

        private static void DrawAt(in SpellFrame frame, ISpellBrush brush, float clock)
        {
            if (brush is not WorldSpellBrush world) return;
            Swimmer selected = targets.GetValue(world.Cast, static _ => new())[frame.Seed];
            Art(world, frame, selected).Draw(frame.Position, clock, -1f, false, default, default, 0f, null,
                frame.Position.z);
        }

        private static SwimSlapDrawing Art(WorldSpellBrush world, in SpellFrame frame, Swimmer selected)
        {
            Vector2 facing = frame.Forward;
            float size = frame.Size.z;
            int seed = unchecked((int)world.Cast.Id - frame.Seed);
            SwimSlapDrawing drawing = world.UseArt(frame.Seed, root =>
                new SwimSlapDrawing(root, selected.Path, facing, seed, new SpellAppearance(size, 0f)));
            drawing.SetFacing(facing);
            return drawing;
        }
    }
}
