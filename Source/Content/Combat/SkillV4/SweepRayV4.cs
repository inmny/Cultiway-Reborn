using Cultiway.Core.Visuals.ActorActions;
using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.SweepRayCast;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed class SweepRayV4 : SpellShape, IWorldSpellBody, ISceneSweep, ISpellPartArt, ISpellSweepWarning
{
    /// <summary>从已经显形的光束询问目标方向是否会被扫到。</summary>
    public bool TryRead(WorldSpellCast cast, SpellInstance part, Vector2 foot, out Vector3 from,
        out Vector3 to, out float lead, out float width)
    {
        from = to = default;
        lead = width = 0f;
        return part.Released && cast.Visuals.FindArt<Ray>(part.Step.Index) is { } ray &&
            ray.Warn(foot, out from, out to, out lead, out width);
    }

    public void SweepLocal(WorldSpellCast cast, SpellInstance part, in SpellFrame frame, List<SpellContact> contacts) =>
        cast.Visuals.FindArt<Ray>(part.Step.Index)?.CollectContacts(frame, contacts, cast.Visuals);

    public void Bind(WorldSpellCast cast, SpellInstance part)
    {
        cast.Visuals.UseArt(part.Step.Index, root => new Ray(root, cast, part, null, part.Step.Origin, 1f, false));
    }

    internal static SpellRecipe Recipe { get; } = new(new SweepRayV4())
    {
        Origin = SpellOrigins.AtSource,
        Trajectory = SpellTrajectories.Still,
        Windup = ReleaseAt,
        Duration = RecoverAt - ReleaseAt,
        AfterTravel = GrandFinish - GrandRecover,
        Contact = new ContactRule(SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Interrupted |
            SpellEventKind.Expired, SpellEventKind.Interrupted | SpellEventKind.Expired),
        Effects = [WorldSpellEffects.Damage(BaseDamage, new ElementComposition(pos: 1f))],
    };

    public bool CanSchedule(SpellRecipe recipe) => true;

    public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
    {
        Actor actor = cast.Caster;
        Vector3 foot = SpatialActorPose.Foot(actor);
        Vector2 aim = part.Step.Forward;
        float side = (Mathf.Abs(aim.x) > .01f ? aim.x > 0f : actor.flip) ? 1f : -1f;
        bool local = !part.IsFollowUp && part.Recipe.Origin == (OriginRule)SpellOrigins.AtSource && part.Recipe.Count == 1;
        ActorActionControl stance = null;
        if (local)
        {
            stance = ActorActionControl.TryStart(actor.id);
            if (stance == null) return null;
            actor.stopMovement();
            part.MoveOrigin(foot, aim);
        }
        return cast.Visuals.UseArt(part.Step.Index, root => new Ray(root, cast, part, stance, foot, side, local));
    }

    public override SpellVolume Measure(in SpellFrame frame) =>
        new(frame.Position + Vector3.forward * .22f, Vector3.Scale(new Vector3(.22f, .12f, .11f), frame.Size),
            frame.Forward, true);

    public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
    {
        if (brush is WorldSpellBrush world && world.ContinueArt<Ray>(frame.Seed) is { } ray)
            ray.Draw(frame.Progress * ReleaseAt);
    }

    public override void Draw(in SpellFrame frame, ISpellBrush brush)
    {
        if (brush is WorldSpellBrush world && world.ContinueArt<Ray>(frame.Seed) is { } ray)
            ray.Draw(ReleaseAt + frame.Age);
    }

    private sealed class Ray(Transform root, WorldSpellCast cast, SpellInstance part, ActorActionControl stance,
        Vector3 foot, float side, bool local) : IWorldSpellControl
    {
        private readonly MapBox map = World.world;
        private readonly Kingdom kingdom = cast.AttackKingdom ?? cast.Caster?.kingdom;
        private readonly float spread = WorldSpellEffects.GroundScale(part.Frame.ContactSize);
        private readonly List<CombatTargeting.TargetBody> bodies = new();
        private readonly Dictionary<long, AbilityCapsule> previous = new();
        private readonly HashSet<long> touched = new();
        private readonly List<Contact> flashes = new();
        private SweepRayDrawing drawing;
        private Edge finalEdge;
        private bool reportedBlock, disposed;
        private float time = ReleaseAt;
        private float Half => Mathf.Min(85f, HalfAngle * spread * spread);
        private float Reach => SweepRayCast.Range / Mathf.Sqrt(Mathf.Max(1f, spread));
        private float Recover => ReleaseAt + part.Duration;
        private bool Grand => part.Recipe.ArtScale > 1f;
        private float Finish => Recover + (Grand ? GrandFinish - GrandRecover : FinishAt - RecoverAt);
        private Vector2 Aim => part.Step.Forward;
        private bool SameFoot => stance == null || stance.IsHeld &&
            (cast.Foot - foot).sqrMagnitude <= .0144f;

        public bool CanRelease() => SameFoot && cast.Allows(part.Step.Origin);

        private Vector3 Path(float at) =>
            part.PlannedAt(at - ReleaseAt);

        private Vector3 Pivot(Vector3 point) =>
            new(point.x, point.y, point.z + .22f - (local ? foot.z : 0f));

        private bool Allows(WorldTile tile) => tile?.Type is { block: false, wall: false } &&
            tile.top_type?.wall != true && tile.building?.isAlive() != true &&
            cast.Allows(new Vector2(tile.x + .5f, tile.y + .5f));

        private float Clip(Vector3 pivot, Vector2 axis, float range) =>
            cast.Local == null ? ObstructedReach(pivot, axis, range, map, Allows, kingdom, cast.Caster.id) :
                range * Mathf.Min(1f, WorldSpellCast.FindFlightWall(new SpellFlightSegment(pivot,
                    pivot + (Vector3)axis * range), 0, cast));

        private Edge EdgeAt(Vector3 pivot, float at)
        {
            Vector2 axis = Axis(Aim, side, Mathf.Lerp(-Half, Half, Mathf.InverseLerp(ReleaseAt, Recover, at)));
            return new Edge(axis, Clip(pivot, axis, Reach), EdgeRadius * spread);
        }

        /// <summary>复用本段裁边和接触半径，遮挡之后没有来袭。</summary>
        internal bool Warn(Vector2 target, out Vector3 from, out Vector3 to, out float lead, out float width)
        {
            from = to = Pivot(Path(time));
            lead = width = 0f;
            Vector2 gap = target - (Vector2)from;
            float angle = Vector2.SignedAngle(Aim, gap) * side;
            if (Mathf.Abs(angle) > Half || gap.magnitude > Reach) return false;
            float crossing = Mathf.Lerp(ReleaseAt, Recover, Mathf.InverseLerp(-Half, Half, angle));
            lead = crossing - time;
            if (lead <= 0f) return false;
            AbilityCapsule beam = Boundary(from, EdgeAt(from, crossing));
            from = beam.A;
            to = beam.B;
            width = beam.Radius;
            return true;
        }

        private SweepRayDrawing Drawing() => drawing ??= new SweepRayDrawing(root, part.Step.Origin, Pivot(part.Step.Origin),
            Aim, side, Half, Recover, new SpellAppearance(part.Recipe.ArtScale, part.Recipe.GrowthSeconds),
            cast.Local == null ? map : null, Allows, Clip, Reach);

        internal void Draw(float age)
        {
            Vector3 anchor = Path(age);
            Drawing().Draw(anchor, Pivot(anchor), age, finalEdge, flashes);
        }

        public void CollectContacts(in SpellFrame next, List<SpellContact> results, WorldSpellBrush brush)
        {
            float at = ReleaseAt + next.Age;
            if (at >= Finish)
            {
                results.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Expired, next.Position)));
                return;
            }
            if (!SameFoot || !cast.Allows(next.Position))
            {
                results.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, next.Position)));
                return;
            }
            float end = Mathf.Min(at, Recover);
            if (end <= time) return;
            if (cast.Local != null)
            {
                var anchorPoint = Pivot(Path(end));
                finalEdge = EdgeAt(anchorPoint, end);
                var startEdge = EdgeAt(Pivot(Path(time)), time);
                foreach (var actor in cast.LocalTargets(anchorPoint, Reach))
                {
                    if (touched.Contains(actor.Id)) continue;
                    var gap = (Vector2)(actor.Foot - anchorPoint);
                    float sweep = Vector2.SignedAngle(startEdge.Direction, finalEdge.Direction);
                    float crossed = Vector2.SignedAngle(startEdge.Direction, gap);
                    if (Mathf.Abs(sweep) < .0001f || crossed / sweep < 0 || crossed / sweep > 1 ||
                        gap.magnitude > finalEdge.Reach || gap.magnitude < StartAt) continue;
                    touched.Add(actor.Id);
                    results.Add(new SpellContact(crossed / sweep,
                        new SpellEvent(SpellEventKind.Actor, actor.Foot, actor.Id, direction: gap.normalized)));
                }
                time = end;
                return;
            }
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, kingdom, cast.Order.Object?.getID() ?? 0L);
            CombatTargeting.CaptureBodies(next.Position, Reach, enemies, touched, bodies);
            float start = time;
            Vector3 anchor = Pivot(Path(start));
            Edge edge = EdgeAt(anchor, start);
            ReportBlock(anchor, edge, start, at, results);
            while (start < end)
            {
                float stamp = Drawing().NextWakeTime;
                float until = Mathf.Min(end, Mathf.Min(start + OcclusionStep, stamp));
                Vector3 point = Pivot(Path(until));
                Edge nextEdge = EdgeAt(point, until);
                Sweep(anchor, point, edge, nextEdge, start, until, at, results);
                ReportBlock(point, nextEdge, until, at, results);
                if (until == stamp) Drawing().RememberWake(point, nextEdge, stamp);
                start = until;
                anchor = point;
                edge = nextEdge;
            }
            finalEdge = edge;
            previous.Clear();
            foreach (var body in bodies)
                if (!touched.Contains(body.Id)) previous[body.Id] = body.Boundary;
            time = end;
        }

        private void ReportBlock(Vector3 pivot, Edge edge, float age, float now, List<SpellContact> results)
        {
            if (reportedBlock || edge.Reach >= Reach) return;
            reportedBlock = true;
            Vector3 contact = pivot + (Vector3)edge.Direction * edge.Reach;
            if (edge.Reach > StartAt) flashes.Add(new Contact(0, contact, edge.Direction, age));
            results.Add(new SpellContact(Mathf.InverseLerp(time, now, age),
                new SpellEvent(SpellEventKind.Obstacle, contact, direction: edge.Direction)));
        }

        private void Sweep(Vector3 from, Vector3 to, Edge before, Edge after, float start, float end,
            float now, List<SpellContact> results)
        {
            if (Mathf.Max(before.Reach, after.Reach) <= StartAt) return;
            AbilityCapsule first = Boundary(from, before), last = Boundary(to, after);
            Bounds area = AbilityContactIndex.MeasureSweep(first, last, out float speed);
            float begin = Mathf.InverseLerp(time, now, start), finish = Mathf.InverseLerp(time, now, end);
            foreach (var body in bodies)
            {
                if (touched.Contains(body.Id)) continue;
                AbilityCapsule prior = previous.TryGetValue(body.Id, out var old) ? old : body.Boundary;
                var older = prior.At(body.Boundary, begin);
                var newer = prior.At(body.Boundary, finish);
                if (!area.Intersects(AbilityContactIndex.Swept(older, newer)) ||
                    !AbilityPairSweep.FindMeasured(first, last, older, newer, 0f, 1f, float.PositiveInfinity,
                        speed, float.NaN, out float fraction, out _, out _)) continue;
                float age = Mathf.Lerp(start, end, fraction);
                if (!Verify(body.Id, age, older.At(newer, fraction), out Contact touch, out SpellGroundFootprint? ground) &&
                    !(fraction < 1f && Verify(body.Id, end, newer, out touch, out ground))) continue;
                touched.Add(body.Id);
                flashes.Add(touch);
                results.Add(new SpellContact(Mathf.InverseLerp(time, now, touch.Time),
                    new SpellEvent(SpellEventKind.Actor, touch.Point, touch.Target, direction: touch.Direction, ground: ground)));
            }
        }

        private bool Verify(long actor, float age, in AbilityCapsule body, out Contact contact,
            out SpellGroundFootprint? ground)
        {
            Vector3 pivot = Pivot(Path(age));
            Edge edge = EdgeAt(pivot, age);
            ground = null;
            if (!TryContact(actor, body, age, pivot, edge, Reach, map, Allows, Clip, out contact)) return false;
            AbilityCapsule blade = Boundary(pivot, edge);
            // 交接的是已确认的这一拍光刃投到地上的窄带，沿用碰墙后实际留下的长度。
            ground = SpellGroundFootprint.Strip((Vector2)blade.A - edge.Direction * blade.Radius,
                (Vector2)blade.B + edge.Direction * blade.Radius, blade.Radius);
            return true;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            stance?.Dispose();
            drawing?.Dispose();
        }
    }
}
