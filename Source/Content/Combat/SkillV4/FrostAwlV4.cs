using Cultiway.Content.Visuals.PixelFx;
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
        return Pitch(part.Step.Origin, part.PlannedAt(part.Duration));
    }

    private static AbilityCapsule Solid(in SpellFrame frame, float lean) =>
        new(0, frame.Position, frame.Position, 0f, null,
            prism: Crystal(frame.Position, frame.Forward, lean, frame.Size.x));

    private sealed class Flight
    {
        internal Dictionary<long, AbilityCapsule> Before = new(), After = new();
    }

    private sealed class AwlShape : SpellShape, ISpellShadowArt, ITipLanding, IWorldSpellLaunch, ISceneContacts, IInkBody
    {
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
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
                if (cast.Local != null) enemy = !cast.Local.Find(target).Allied(cast.LocalCaster);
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

        public override void DrawPreparation(in SpellFrame frame,ISpellBrush brush)=>DrawEdge(frame,brush,true);
        public override void Draw(in SpellFrame frame,ISpellBrush brush)=>DrawEdge(frame,brush,false);

        private static void DrawEdge(in SpellFrame frame,ISpellBrush brush,bool prep)
        {
            if(brush is not WorldSpellBrush world)return;
            var pose=Profile(world,frame,prep);
            world.Paint(Brushwork.RimeChisel,pose,Pigment.Glass,pose.Section.x*3.12f+1);
        }

        private static InkPose Profile(WorldSpellBrush world,in SpellFrame frame,bool prep,int state=0)
        {
            var part=world.Cast.PartAt(frame.Seed);
            float tilt=part==null?Pitch(frame.Position,frame.Aim):Lean(frame,part);
            float growth=prep?Mathf.SmoothStep(.11f,.83f,frame.Progress):Mathf.Lerp(.83f,1,Mathf.Clamp01(frame.Age*14));
            float size=Mathf.Max(.1f,frame.ContactSize.x);
            var edge=world.Spine(frame.Seed);
            edge.Surface(Envelope(frame.Position,frame.Forward,tilt,size,growth));
            return new(InkPose.Project(frame.Position),frame.Forward,frame.Side,frame.Age,frame.Progress,Mathf.Sqrt(size),
                world.Seed+frame.Seed,new(tilt,frame.DetailScale),ground:frame.Position.y,working:prep?growth:1,
                section:new(size,frame.Position.z),path:edge,contents:state,tension:frame.Tension);
        }

        public override void DrawFeedback(in SpellFrame frame,in SpellEvent result,ISpellBrush brush)
        {
            if(brush is not WorldSpellBrush world||(result.Kind&(Stops|SpellEventKind.Expired))==0)return;
            var edge=Profile(world,frame,false,result.Kind==SpellEventKind.Obstacle?-1:1);
            world.After(Brushwork.RimeChisel,edge,Pigment.Glass,frame.DetailScale>1?.84f:ShatterTime,
                edge.Section.x*3.34f+1,world.FeedbackAge);
        }
    }
}
