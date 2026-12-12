using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.FrostAwlCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class FrostAwlV4
{
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Blocked | SpellEventKind.Obstacle |
        SpellEventKind.Ground | SpellEventKind.WaterReached;
    private static readonly ConditionalWeakTable<SpellInstance, Flight> flights = new();

    internal static SpellRecipe Recipe { get; } = new(new AwlShape())
    {
        Origin = AtLaunch,
        Trajectory = Descend,
        Windup = ReleaseAt,
        Duration = .55f,
        DurationByStep = FlightTime,
        Contact = new ContactRule(Stops, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Ice)],
    };

    private static Vector3 AtLaunch(in CastAim aim, Vector3 slot) =>
        LaunchAt(aim.Source, slot, ((Vector2)(slot - aim.Source)).normalized);

    private static float FlightTime(CastStep step) => Mathf.Max(.08f, Vector3.Distance(step.Origin, step.Aim) / Speed);

    private static Vector3 Descend(in CastStep step, float age) => Vector3.Lerp(step.Origin, step.Aim, age / FlightTime(step));

    private static float Lean(in SpellFrame frame, SpellInstance part)
    {
        if (frame.Velocity.z < -.001f) return Pitch(Vector3.zero, frame.Velocity);
        CastStep step = part.Step;
        return Pitch(step.Origin, part.Recipe.Trajectory(step, part.Duration));
    }

    private static AbilityCapsule Solid(in SpellFrame frame, float lean) =>
        new(0, frame.Position, frame.Position, 0f, null,
            prism: Crystal(frame.Position, frame.Forward, lean, frame.Size.x));

    private sealed class Flight
    {
        internal Dictionary<long, AbilityCapsule> Before = new(), After = new();
    }

    private sealed class AwlShape : SpellShape, ITipLanding, IWorldSpellLaunch, ISceneContacts, ISpellPartArt
    {
        public void Bind(WorldSpellCast cast, SpellInstance part) =>
            Art(cast.Visuals, part.Step.Index).Part = part;

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            Art(cast.Visuals, part.Step.Index).Part = part;
            if (part.IsFollowUp || part.Recipe.Origin != (OriginRule)AtLaunch) return;
            Vector3 foot = cast.Foot;
            Vector2 delta = part.Step.Aim - foot;
            Vector2 direction = delta.sqrMagnitude > .000001f ? delta.normalized : part.Step.Forward;
            part.MoveOrigin(LaunchAt(foot, part.Step.Aim, direction), direction);
        }

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            SpellFrame previous = part.Frame;
            float lean = Lean(next, part);
            AbilityCapsule first = Solid(previous, lean), last = Solid(next, lean);
            Bounds bounds = AbilityContactIndex.Swept(first, last);
            MapBox map = World.world;
            Flight flight = flights.GetValue(part, static _ => new());
            if (cast.Local == null) CaptureBodies(map, bounds.center, cast.Caster.id, flight.After);
            else
            {
                flight.After.Clear();
                foreach (var actor in cast.Local.Fighters)
                    if (actor != cast.LocalCaster && actor.Alive && actor != cast.Local.Structure)
                        flight.After[actor.Id] = ActorHitBoundary.Create(actor.Foot, 1f, default);
            }
            float limit = next.Position.z > .00001f ? float.PositiveInfinity :
                Mathf.InverseLerp(previous.Position.z, next.Position.z, 0f);
            Vector3 point = next.Position;
            if (limit <= 1f)
            {
                point = Vector3.Lerp(previous.Position, next.Position, limit);
                point.z = 0f;
            }
            WorldTile tile = null;
            bool blocked;
            if (cast.Local == null)
            {
                tile = WallSparkContact.TileAt(map, point);
                blocked = FirstWall(map, cast.Order.WorldScope, first, last, bounds, ref limit, ref point, ref tile, out _);
            }
            else
            {
                float wall = WorldSpellCast.FindFlightWall(new SpellFlightSegment(previous.Position, next.Position), 0f, cast);
                blocked = wall <= 1f && wall <= limit;
                if (blocked)
                {
                    limit = wall;
                    point = Vector3.Lerp(previous.Position, next.Position, limit);
                }
            }
            long target = FirstBody(first, last, bounds, flight.After, flight.Before, 0f, 1f, limit,
                out float nearest, ref point);
            if (target != 0)
            {
                bool enemy;
                if (cast.Local != null) enemy = cast.Local.Find(target).Friendly != cast.LocalCaster.Friendly;
                else
                {
                    Actor victim = map.units.get(target);
                    var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom,
                        part.Step.TargetId);
                    enemy = enemies.Matches(victim) && cast.Allows(victim.current_position);
                }
                contacts.Add(new SpellContact(nearest,
                    new SpellEvent(enemy ? SpellEventKind.Actor : SpellEventKind.Blocked, point, target,
                        direction: next.Forward)));
            }
            else if (limit <= 1f)
            {
                SpellEventKind kind = blocked ? SpellEventKind.Obstacle :
                    (cast.Local?.Wet(Vector2Int.FloorToInt(point)) ?? tile?.is_liquid == true) ? SpellEventKind.WaterReached : SpellEventKind.Ground;
                contacts.Add(new SpellContact(limit, new SpellEvent(kind, point, tile?.tile_id ?? 0L,
                    direction: next.Forward)));
            }
            (flight.Before, flight.After) = (flight.After, flight.Before);
            return SpellEventKind.None;
        }

        public override SpellVolume Measure(in SpellFrame frame)
        {
            float size = frame.Size.x;
            return new SpellVolume(frame.Position - (Vector3)(frame.Forward * (.62f * size)) +
                Vector3.forward * (.40f * size), new Vector3(.15f, .62f, .62f) * size, frame.Forward, false);
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            AwlArt art = Art(world, frame.Seed);
            art.Use(frame).Show(frame.Position, frame.Forward, Lean(frame, art.Part),
                frame.ContactSize.x, frame.Progress * ReleaseAt, frame.Progress, 0f);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            AwlArt art = Art(world, frame.Seed);
            art.Use(frame).Show(frame.Position, frame.Forward, Lean(frame, art.Part), frame.ContactSize.x,
                frame.Age + ReleaseAt, 1f, Mathf.Clamp01(frame.Age * 14f));
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || (result.Kind & (Stops | SpellEventKind.Expired)) == 0) return;
            AwlArt art = Art(world, frame.Seed);
            FrostAwlDrawing drawing = art.Use(frame);
            Vector3 tip = frame.Position, point = result.Point;
            float lean = Lean(frame, art.Part);
            Vector2 forward = frame.Forward;
            bool wall = result.Kind == SpellEventKind.Obstacle;
            float fade = frame.Size.z > frame.ContactSize.z ? 1.06f : ShatterTime;
            world.KeepArt(frame.Seed, fade, age => drawing.Break(tip, point, forward, lean, wall, age));
        }

        private static AwlArt Art(WorldSpellBrush world, int index) =>
            world.UseArt(index, root => new AwlArt(root, unchecked((int)world.Cast.Id - index)));
    }

    private sealed class AwlArt(Transform root, int seed) : IDisposable
    {
        internal SpellInstance Part;
        private FrostAwlDrawing drawing;
        private float visual;

        internal FrostAwlDrawing Use(in SpellFrame frame)
        {
            float scale = frame.Size.z / frame.ContactSize.z;
            if (drawing == null || Mathf.Abs(scale - visual) > .025f)
            {
                drawing?.Dispose();
                visual = scale;
                drawing = new FrostAwlDrawing(root, seed, Part.Step.Origin, Part.Step.Aim,
                    new SpellAppearance(scale, 0f));
            }
            return drawing;
        }

        public void Dispose() => drawing?.Dispose();
    }
}
