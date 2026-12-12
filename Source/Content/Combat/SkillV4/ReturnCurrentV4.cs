using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.ReturnCurrentCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class ReturnCurrentV4
{
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Arrived;
    private static readonly ConditionalWeakTable<SpellInstance, Current> currents = new();
    private static readonly HashSet<long> noExclusions = new();

    internal static SpellRecipe Recipe { get; } = new(new CurrentShape())
    {
        Origin = SpellOrigins.AtSource,
        Duration = .01f,
        AfterTravel = ReturnCurrentCast.Range / OutSpeed + ReturnCurrentCast.Range / BackSpeed,
        Contact = new ContactRule(Stops | SpellEventKind.Ground | SpellEventKind.Blocked, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Lightning)],
    };

    private sealed class Current
    {
        internal Vector3 Origin;
        internal Vector2 Axis;
        internal float Length, Distance, TurnAt = -1f, TurnDistance, Time;
        internal bool GroundedTurn;
        internal readonly List<CombatTargeting.TargetBody> Bodies = new();
        internal Dictionary<long, AbilityCapsule> Before = new(), After = new();

        internal Vector3 Point(float distance) => Origin + (Vector3)(Axis * distance);

        private AbilityCapsule Front(float distance, float radius)
        {
            Vector3 point = Point(distance);
            return new AbilityCapsule(0, point, point, radius, null);
        }

        internal void Send(ConstructionWorldScope scope, float elapsed, float radius, List<SpellContact> contacts)
        {
            float until = Mathf.Min(elapsed, Length / OutSpeed);
            float next = Mathf.Min(Length, OutSpeed * until);
            float wall = FirstWall(World.world, scope, Front(Distance, radius), Front(next, radius),
                out Vector3 surface, out long tile);
            if (wall <= 1f)
            {
                TurnAt = Mathf.Lerp(Time, until, wall);
                Distance = Mathf.Max(0f, Mathf.Lerp(Distance, next, wall) - WallGap);
                contacts.Add(new SpellContact(Mathf.InverseLerp(Time, elapsed, TurnAt),
                    new SpellEvent(SpellEventKind.Blocked, surface, tile, direction: -Axis)));
            }
            else
            {
                Distance = next;
                if (elapsed < Length / OutSpeed) return;
                TurnAt = until;
                GroundedTurn = GroundCoverageV4.OpenGround(TileAt(World.world, Point(Distance)));
                if (GroundedTurn)
                    contacts.Add(new SpellContact(Mathf.InverseLerp(Time, elapsed, TurnAt),
                        new SpellEvent(SpellEventKind.Ground, (Vector2)Point(Distance), direction: -Axis)));
            }
            TurnDistance = Distance;
        }

        internal void Return(ConstructionWorldScope scope, float elapsed, float radius, List<SpellContact> contacts)
        {
            float start = Mathf.Max(Time, TurnAt);
            float home = TurnAt + TurnDistance / BackSpeed;
            float until = Mathf.Min(elapsed, home);
            float next = Mathf.Max(0f, TurnDistance - (until - TurnAt) * BackSpeed);
            float begin = Mathf.InverseLerp(Time, elapsed, start), finish = Mathf.InverseLerp(Time, elapsed, until);
            AbilityCapsule first = Front(Distance, radius), last = Front(next, radius);
            float wall = FirstWall(World.world, scope, first, last, out Vector3 surface, out long tile);
            if (TurnDistance > 0f && FirstEnemy(World.world, scope, first, last, Before, After, begin, finish,
                    until >= elapsed, wall, out long target, out float at, out Vector3 point))
                contacts.Add(new SpellContact(Mathf.Lerp(begin, finish, at),
                    new SpellEvent(SpellEventKind.Actor, point, target, direction: -Axis)));
            else if (TurnDistance > 0f && wall <= 1f)
                contacts.Add(new SpellContact(Mathf.Lerp(begin, finish, wall),
                    new SpellEvent(SpellEventKind.Obstacle, surface, tile, direction: -Axis)));
            else if (elapsed >= home)
                contacts.Add(new SpellContact(finish, new SpellEvent(SpellEventKind.Arrived, Origin, direction: -Axis)));
            else
                Distance = next;
        }
    }

    private sealed class CurrentShape : SpellShape, IWorldSpellLaunch, IWorldSpellContacts, IWaterRoute
    {
        public void PrepareWater(Core.SubWorlds.Runtime.SubWorldCombat scene, Vector2 start, Vector2 aim) =>
            scene.Channel(start, aim, false);

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource &&
                part.Recipe.Trajectory == (TrajectoryRule)SpellTrajectories.Still)
            {
                Vector2 foot = cast.Caster.current_position;
                Vector2 axis = ((Vector2)part.Step.Aim - foot).normalized;
                part.MoveOrigin(new Vector3(foot.x, foot.y, Height), axis);
            }
        }

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (next.LandedAge < 0f) return SpellEventKind.None;
            var scope = cast.Order.WorldScope;
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom);
            if (!currents.TryGetValue(part, out Current current))
            {
                Vector2 origin = next.Position;
                bool native = !part.IsFollowUp && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource &&
                    part.Recipe.Trajectory == (TrajectoryRule)SpellTrajectories.Still;
                float reach = native ? Vector2.Distance(origin, part.Step.Aim)
                    : Vector2.Distance(cast.Caster.current_position, cast.Order.Position);
                current = new Current
                {
                    Origin = new Vector3(origin.x, origin.y, Height + (native ? 0f : Mathf.Max(0f, next.Position.z))),
                    Axis = next.Forward,
                    Length = Mathf.Clamp(reach, .25f, ReturnCurrentCast.Range),
                };
                currents.Add(part, current);
                Art(cast.Visuals, part.Step.Index).Current = current;
                CaptureGrounded(World.world, scope, current.Origin, current.Length, enemies, noExclusions,
                    current.Bodies, current.Before);
            }
            CaptureGrounded(World.world, scope, current.Origin, current.Length, enemies, noExclusions,
                current.Bodies, current.After);
            float radius = Radius * next.Size.x;
            if (current.TurnAt < 0f) current.Send(scope, next.LandedAge, radius, contacts);
            if (current.TurnAt >= 0f) current.Return(scope, next.LandedAge, radius, contacts);
            current.Time = next.LandedAge;
            (current.Before, current.After) = (current.After, current.Before);
            return SpellEventKind.None;
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.one * (Radius * frame.Size.x), frame.Forward, false);

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(world.Cast, frame);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || (result.Kind & (Stops | SpellEventKind.Expired)) == 0) return;
            CurrentArt art = Art(world, frame.Seed);
            if (art.Drawing == null) return;
            Vector3 point = result.Kind == SpellEventKind.Expired && art.Current != null
                ? art.Current.Point(art.Current.Distance) : result.Point;
            bool hit = result.Kind == SpellEventKind.Actor;
            float fade = frame.Size.z > 1f ? .28f : Fade;
            world.KeepArt(frame.Seed, fade, age => art.Drawing.Finish(point, age / fade, hit));
        }

        private static CurrentArt Art(WorldSpellBrush world, int index) =>
            world.UseArt(index, root => new CurrentArt(root, unchecked((int)world.Cast.Id - index)));
    }

    private sealed class CurrentArt(Transform root, int seed) : IDisposable
    {
        internal Current Current;
        internal ReturnCurrentDrawing Drawing;
        private bool grounded;
        private float lift, visual;

        internal void Draw(WorldSpellCast cast, in SpellFrame frame)
        {
            const float approach = .36f;
            Vector2 axis = Current?.Axis ?? frame.Forward;
            Vector3 origin = Current?.Origin ?? frame.Position - (Vector3)(axis * approach);
            float length = Current?.Length ?? (cast.Local == null ? approach : Vector2.Distance(frame.Position, cast.OrderedPoint));
            lift = origin.z;
            if (Drawing == null || Mathf.Abs(frame.Size.z - visual) > .025f)
            {
                Drawing?.Dispose();
                visual = frame.Size.z;
                Drawing = new ReturnCurrentDrawing(root, origin, axis, length, seed, point =>
                    cast.Local != null ? cast.Local.Wet(Vector2Int.FloorToInt(point)) : !grounded && lift > Height || IsOpen(TileAt(World.world, point), cast.Order.WorldScope),
                    new SpellAppearance(visual, 0f));
            }
            if (!grounded || Current == null)
                Drawing.Place(origin, axis, length);
            grounded = Current != null;
            if (!grounded)
                Drawing.Show(cast.Local == null ? approach : Mathf.PingPong(frame.Age * OutSpeed, Mathf.Max(.1f, length)), 0f, false, frame.Age);
            else
                Drawing.Show(Current.Distance, Current.TurnDistance, Current.TurnAt >= 0f, Current.Time,
                    Current.GroundedTurn ? Current.Time - Current.TurnAt : -1f);
        }

        public void Dispose() => Drawing?.Dispose();
    }
}
