using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.BentVoltCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class BentVoltV4
{
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Arrived;
    private static readonly HashSet<long> noExclusions = new();

    internal static SpellRecipe Recipe { get; } = new(new BentShape())
    {
        Origin = FromShoulder,
        Windup = Windup,
        Duration = .01f,
        AfterTravel = BentVoltCast.Range * 1.4f / Speed,
        Contact = new ContactRule(Stops | SpellEventKind.Ground, Stops),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Lightning)],
    };

    private static Vector3 FromShoulder(in CastAim aim, Vector3 slot) => aim.Source + Vector3.forward * .50f;

    private sealed class BentShape : SpellShape, IWorldSpellLaunch, ISceneContacts, ISpellPartArt
    {
        public void Bind(WorldSpellCast cast, SpellInstance part) =>
            UpdateLaunch(cast, part);

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            BentArt art = Art(cast.Visuals, part.Step.Index);
            art.Part = part;
            if (!art.NativePath) return;
            Vector3 foot = cast.Foot;
            Vector2 toward = (Vector2)(part.Step.Aim - foot);
            Vector2 axis = toward.sqrMagnitude > .000001f ? toward.normalized : part.Step.Forward;
            float height = Mathf.Clamp(cast.BodyHeight * .55f, .36f, .82f);
            art.Place(foot + Vector3.forward * height, axis, toward.magnitude);
            part.MoveOrigin(art.Path.Knots[0], axis);
        }

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (next.LandedAge < 0f) return SpellEventKind.None;
            BentArt art = Art(cast.Visuals, part.Step.Index);
            if (!art.Placed)
            {
                art.Place(next.Position + Vector3.forward * .52f, part.Step.Forward, art.Reach(cast));
                if (next.Position.z <= .025f && cast.Allows(next.Position))
                    contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Ground, (Vector2)next.Position,
                        direction: part.Step.Forward)));
            }
            art.Advance(cast, part, next, contacts);
            return SpellEventKind.None;
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.one * (Radius * frame.Size.x), frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Preview(world.Cast, frame);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(frame);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || (result.Kind & Stops) == 0) return;
            BentArt art = Art(world, frame.Seed);
            BentVoltDrawing drawing = art.Use(frame);
            Ending ending = result.Kind == SpellEventKind.Actor ? Ending.Enemy :
                result.Kind == SpellEventKind.Obstacle ? Ending.Blocked : Ending.Empty;
            Vector3 point = result.Point;
            Vector2 direction = result.DirectionOr(frame.Forward);
            float fade = frame.Size.z > frame.ContactSize.z ? BentVoltDrawing.GrandFade : Fade;
            world.KeepArt(frame.Seed, fade, age =>
                drawing.Finish(art.Path, art.Distance, point, direction, art.Distance / Speed, age, ending));
        }

        private static BentArt Art(WorldSpellBrush world, int index) =>
            world.UseArt(index, root => new BentArt(root, world.Cast));
    }

    private sealed class BentArt(Transform root, WorldSpellCast owner) : IDisposable
    {
        internal SpellInstance Part;
        internal readonly BentVoltPath Path = new();
        internal bool Placed;
        internal float Distance;
        private readonly BentVoltPath preview = new();
        private readonly List<CombatTargeting.TargetBody> bodies = new();
        private readonly Dictionary<long, AbilityCapsule> before = new();
        private readonly ConstructionWorldScope scope = owner.Order.WorldScope is { } original
            ? new ConstructionWorldScope(original.IsValid, (_, tile) => original.Allows(owner.WorldAbility, tile)) : null;
        private BentVoltDrawing drawing;
        private float visual;

        internal bool NativePath => !Part.IsFollowUp && Part.Recipe.Origin == (OriginRule)FromShoulder &&
            Part.Recipe.Trajectory == (TrajectoryRule)SpellTrajectories.Still;

        internal float Reach(WorldSpellCast cast) =>
            Mathf.Clamp(Vector2.Distance(cast.Foot, cast.OrderedPoint), .30f, BentVoltCast.Range);

        internal void Place(Vector3 origin, Vector2 axis, float reach)
        {
            Path.Set(origin, axis, Mathf.Min(reach, BentVoltCast.Range));
            Placed = true;
        }

        private WallSparkContact.Stop Block(WorldSpellCast cast, Vector3 from, Vector3 to, float radius)
        {
            if (cast.Local == null)
                return WallSparkContact.First(World.world, from, to, radius, null, scope,
                    cast.AttackKingdom ?? cast.Caster.kingdom, cast.Caster.id);
            float at = WorldSpellCast.FindFlightWall(new SpellFlightSegment(from, to), radius, cast);
            return new WallSparkContact.Stop(at, Vector3.Lerp(from, to, at), default, null);
        }

        internal void Advance(WorldSpellCast cast, SpellInstance part, in SpellFrame frame, List<SpellContact> contacts)
        {
            if (cast.Local != null)
            {
                bodies.Clear();
                foreach (var target in cast.LocalTargets(Path.Knots[0], BentVoltCast.Range + 1f))
                    bodies.Add(new CombatTargeting.TargetBody(target.Id, 1f, ActorHitBoundary.Create(target.Foot, 1f, default)));
            }
            else
            {
                var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom);
                CombatTargeting.CaptureBodies(Path.Knots[0], BentVoltCast.Range + 1f, enemies, noExclusions, bodies);
            }
            float previous = Mathf.Max(0f, part.Frame.LandedAge), elapsed = frame.LandedAge;
            float limit = Mathf.Min(Path.Length, elapsed * Speed);
            for (int leg = 0; leg < BentVoltPath.LegCount; leg++)
            {
                float start = Path.Marks[leg], finish = Path.Marks[leg + 1];
                if (Distance >= finish || limit < start) continue;
                float from = Mathf.Max(Distance, start), to = Mathf.Min(limit, finish);
                Vector3 head = Path.At(from), next = Path.At(to);
                Vector2 direction = ((Vector2)(Path.Knots[leg + 1] - Path.Knots[leg])).normalized;
                float radius = Radius * frame.Size.x;
                var first = new AbilityCapsule(0, head, head, radius, null);
                var last = new AbilityCapsule(0, next, next, radius, null);
                var block = Block(cast, head, next, radius);
                float begin = Mathf.InverseLerp(previous, elapsed, from / Speed);
                float end = Mathf.InverseLerp(previous, elapsed, to / Speed);
                long victim = FirstBody(first, last, bodies, before, begin, end, block.Fraction,
                    out float at, out Vector3 point);
                if (victim != 0 && cast.Allows(point))
                {
                    Distance = Mathf.Lerp(from, to, at);
                    contacts.Add(new SpellContact(Mathf.Lerp(begin, end, at),
                        new SpellEvent(SpellEventKind.Actor, point, victim, direction: direction)));
                    return;
                }
                if (block.Fraction > 1f) continue;
                Distance = Mathf.Lerp(from, to, block.Fraction);
                contacts.Add(new SpellContact(Mathf.Lerp(begin, end, block.Fraction),
                    new SpellEvent(SpellEventKind.Obstacle, block.Point, block.Tile?.tile_id ?? 0L, direction: direction)));
                return;
            }
            before.Clear();
            foreach (var body in bodies) before[body.Id] = body.Boundary;
            Distance = limit;
            if (limit >= Path.Length)
                contacts.Add(new SpellContact(Mathf.InverseLerp(previous, elapsed, limit / Speed),
                    new SpellEvent(SpellEventKind.Arrived, Path.At(limit), direction: Path.DirectionAt(limit))));
        }

        internal void Preview(WorldSpellCast cast, in SpellFrame frame)
        {
            BentVoltPath line = Path;
            if (!Placed)
            {
                preview.Set(Part.Step.Aim + Vector3.forward * .52f, Part.Step.Forward, Reach(cast));
                line = preview;
            }
            float limit = line.Length;
            for (int leg = 0; leg < BentVoltPath.LegCount; leg++)
            {
                var block = Block(cast, line.Knots[leg], line.Knots[leg + 1], Radius * frame.ContactSize.x);
                if (block.Fraction > 1f) continue;
                limit = Mathf.Lerp(line.Marks[leg], line.Marks[leg + 1], block.Fraction);
                break;
            }
            Use(frame).Preview(line, limit, frame.Progress);
        }

        internal void Draw(in SpellFrame frame)
        {
            if (Placed) Use(frame).Travel(Path, Distance, Mathf.Max(0f, frame.LandedAge));
            else
            {
                preview.Set(frame.Position - (Vector3)(frame.Forward * .63f), frame.Forward, .63f);
                Use(frame).Travel(preview, preview.Length, frame.Age);
            }
        }

        internal BentVoltDrawing Use(in SpellFrame frame)
        {
            float scale = frame.Size.z / frame.ContactSize.z;
            if (drawing == null || Mathf.Abs(scale - visual) > .025f)
            {
                drawing?.Dispose();
                visual = scale;
                drawing = new BentVoltDrawing(root, new SpellAppearance(scale, 0f));
            }
            return drawing;
        }

        public void Dispose() => drawing?.Dispose();
    }
}
