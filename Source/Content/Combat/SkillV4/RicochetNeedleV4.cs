using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.RicochetNeedleCast;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed class RicochetNeedleV4 : SpellShape, IInkRim, ISpellShadowArt, IWorldSpellLaunch, IWorldSpellContacts, IWorldSpellMotion, IWorldSpellOpeningProjectile
{
    private const SpellEventKind Stop = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.WaterReached;

    internal static SpellRecipe Recipe { get; } = new(new RicochetNeedleV4())
    {
        Origin = AtHand,
        Trajectory = SpellTrajectories.Advance(Speed),
        ElevatedTrajectory = ProjectFromElevation,
        Duration = (RicochetNeedleCast.Range - LaunchLead - Length * .5f) / Speed,
        Windup = ReleaseAt,
        Contact = new ContactRule(SpellEventKind.Reflected | Stop, Stop),
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Iron, scaleWithShape: true)],
    };

    /// <summary>高处器物发出的回针沿原速度压至瞄点高度，擦墙仍沿用回针原来的转向。</summary>
    private static Vector3 ProjectFromElevation(in CastStep step, float age)
    {
        float distance = age * Speed;
        Vector3 point = step.Origin + (Vector3)step.Forward * distance;
        float level = (CombatTerrain.BodyTerrain?.Sample(step.Aim.x, step.Aim.y) ?? 0f) + .52f;
        float reach = Mathf.Max(.45f, Vector2.Distance(step.Origin, step.Aim) - Length * .5f);
        point.z = Mathf.Lerp(step.Origin.z, level, distance / reach);
        return point;
    }

    private static Vector3 AtHand(in CastAim aim, Vector3 slot) =>
        aim.Source + (Vector3)aim.Forward * LaunchLead + Vector3.forward * .52f;

    public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
    {
        if (part.IsFollowUp || part.Recipe.Origin != (OriginRule)AtHand) return;
        ActionSimulation.StartingPose(cast.Caster, out Vector3 foot, out float height);
        Vector2 axis = part.NominalForward;
        part.MoveOrigin(foot + (Vector3)axis * LaunchLead + Vector3.forward * Mathf.Clamp(height * .53f, .25f, 1.05f), axis);
    }

    public Vector3 PositionAt(WorldSpellCast cast, SpellInstance part, float age, Vector3 planned) =>
        Art(cast.Visuals, part.Step.Index, part.Frame.ContactSize).At(part, age);

    public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next, List<SpellContact> results)
    {
        Art(cast.Visuals, part.Step.Index, next.ContactSize).Sweep(cast, part, next, results);
        return SpellEventKind.None;
    }

    /// <summary>反弹或导向以后，只在已经扫掠确认的针身上取样。</summary>
    public void Trace(WorldSpellCast cast,in SpellFrame frame,bool preparing,InkPath path)
    {
        if (preparing) return;
        var (point, heading) = Art(cast.Visuals, frame.Seed, frame.ContactSize).Pose(frame);
        var arm = (Vector3)heading * (Length * .5f * WorldSpellEffects.GroundScale(frame.ContactSize));
        path.Push(point - arm);
        path.Push(point + arm);
    }

    public override SpellVolume Measure(in SpellFrame frame) =>
        new(frame.Position, Vector3.Scale(new Vector3(Radius, Length * .5f, Radius), frame.Size), frame.Forward, true);

    public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
    {
        if (brush is WorldSpellBrush world)
            Art(world, frame.Seed, frame.ContactSize).Draw(frame.Position, frame.Forward, frame.Progress * ReleaseAt, false, true);
    }

    public override void Draw(in SpellFrame frame, ISpellBrush brush)
    {
        if (brush is WorldSpellBrush world)
        {
            NeedleArt art = Art(world, frame.Seed, frame.ContactSize);
            var (point, heading) = art.Pose(frame);
            art.Draw(point, heading, ReleaseAt + frame.Age, true, true);
        }
    }

    public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
    {
        if ((result.Kind & (Stop | SpellEventKind.Expired | SpellEventKind.Interrupted)) == 0 ||
            brush is not WorldSpellBrush world || world.FindArt<NeedleArt>(frame.Seed) is not { } art) return;
        float at = art.End(result, frame.Age);
        Vector2 axis = result.DirectionOr(frame.Forward);
        Vector3 point = result.Point;
        world.KeepArt(frame.Seed, art.Settle, age => art.Draw(point, axis, at + age, true, false));
    }

    private static NeedleArt Art(WorldSpellBrush world, int seed, Vector3 size) =>
        world.UseArt(seed, root => new NeedleArt(root, world.Cast, WorldSpellEffects.GroundScale(size)));

    private sealed class NeedleArt(Transform root, WorldSpellCast cast, float scale) : IDisposable
    {
        private readonly RicochetNeedleDrawing drawing = new(root, scale, Length * scale);
        private RicochetNeedleGrandDrawing grand;
        private float actualAge, turnedAt, endAt;
        private float windup = ReleaseAt;
        private int reflections;
        private Vector2 basisX = Vector2.right, basisY = Vector2.up;
        private Vector3 knee, nominalKnee;
        private Vector3 foot = cast.Foot;
        private readonly List<int> faces = new();
        private readonly List<CombatTargeting.TargetBody> bodies = new();
        private readonly Dictionary<long, AbilityCapsule> prior = new();
        private readonly HashSet<long> excluded = new();
        private Vector3 Confirmed;
        private Vector2 Direction;

        /// <summary>离手那一拍若还没走过第一段，取这一拍的真实针心和朝向。反弹后用扫掠留下的转向。</summary>
        internal (Vector3 Point, Vector2 Heading) Pose(in SpellFrame frame) =>
            Direction.sqrMagnitude > .000001f ? (Confirmed, Direction) : (frame.Position, frame.Forward);
        internal float Settle => grand == null ? RicochetNeedleDrawing.ContactLife : RicochetNeedleGrandDrawing.ContactLife;

        internal Vector3 At(SpellInstance part, float age)
        {
            Vector3 point = part.PlannedAt(age);
            if (reflections == 0) return point;
            Vector3 delta = point - nominalKnee;
            return knee + (Vector3)(basisX * delta.x + basisY * delta.y) + Vector3.forward * delta.z;
        }

        private WorldTile Tile(Vector3 point) => World.world.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        private bool Open(WorldTile tile) => tile != null && cast.Allows(new Vector2(tile.x + .5f, tile.y + .5f));

        internal void Sweep(WorldSpellCast world, SpellInstance part, in SpellFrame next, List<SpellContact> results)
        {
            windup = part.Recipe.Windup;
            foot = part.Recipe.Origin == (OriginRule)AtHand ? cast.Foot : part.Step.Origin;
            if (part.Recipe.ArtScale > 1f)
                grand ??= new RicochetNeedleGrandDrawing(root,
                    new SpellAppearance(part.Recipe.ArtScale, part.Recipe.GrowthSeconds));
            float start = actualAge, finish = next.Age;
            if (finish <= start) return;
            var enemies = new CombatTargeting.CastEnemies(world.Caster.id, world.AttackKingdom ?? world.Caster.kingdom);
            CombatTargeting.CaptureBodies(part.Step.Origin, RicochetNeedleCast.Range, enemies, excluded, bodies);
            float radius = Radius * scale, length = Length * scale;
            int limit = scale < 1f ? 2 : 1;
            while (actualAge < finish)
            {
                Vector3 from = At(part, actualAge), to = At(part, finish);
                Vector2 heading = (Vector2)(to - from);
                heading = heading.sqrMagnitude > .000001f ? heading.normalized :
                    Direction == Vector2.zero ? part.Step.Forward : Direction;
                Direction = heading;
                Vector3 half = heading * Mathf.Max(0f, length * .5f - radius);
                var first = new AbilityCapsule(0, from - half, from + half, radius, null);
                var last = new AbilityCapsule(0, to - half, to + half, radius, null);
                Bounds bounds = AbilityContactIndex.Swept(first, last);
                bounds.Expand(.00004f);
                Meeting hit = FindLimits(first, last, bounds, World.world, Open, radius);
                hit = FindWall(first, last, bounds, hit, World.world, heading, faces);
                foreach (var member in bodies)
                {
                    AbilityCapsule current = Body(member);
                    AbilityCapsule old = prior.TryGetValue(member.Id, out var previous) ? previous : current;
                    AbilityCapsule before = old.At(current, Mathf.InverseLerp(start, finish, actualAge));
                    if (!AbilityPairSweep.Find(first, last, before, current, out float at, out Vector3 point, out _) ||
                        at > hit.Fraction || at == hit.Fraction && (hit.Target == 0 || hit.Target <= member.Id)) continue;
                    WorldTile beneath = Tile(Vector3.Lerp(before.A, current.A, at));
                    if (Open(beneath) && !beneath.Type.liquid)
                        hit = new Meeting(at, point, RicochetNeedleCast.End.Enemy, target: member.Id);
                }
                Confirmed = Vector3.Lerp(from, to, hit.Fraction);
                if (hit.Reason == RicochetNeedleCast.End.Open)
                {
                    actualAge = finish;
                    break;
                }
                actualAge = Mathf.Lerp(actualAge, finish, hit.Fraction);
                float fraction = Mathf.InverseLerp(start, finish, actualAge);
                if (hit.Reason == RicochetNeedleCast.End.Wall)
                {
                    bool reflects = reflections < limit && actualAge < part.Duration;
                    drawing.TouchWall(Project(hit.Point), hit.Normal, heading, windup + actualAge, reflects ? reflections : -1);
                    if (reflects)
                    {
                        reflections++;
                        knee = Confirmed;
                        nominalKnee = part.PlannedAt(actualAge);
                        turnedAt = actualAge;
                        basisX = Vector2.Reflect(basisX, hit.Normal);
                        basisY = Vector2.Reflect(basisY, hit.Normal);
                        Direction = Vector2.Reflect(heading, hit.Normal);
                        if (world.Redirect(part, knee, Direction, out var steered) && Vector2.Dot(steered, hit.Normal) > .01f)
                        {
                            var turn = Quaternion.AngleAxis(Vector2.SignedAngle(Direction, steered), Vector3.forward);
                            basisX = turn * basisX;
                            basisY = turn * basisY;
                            Direction = steered;
                        }
                        grand?.Turn(knee, hit.Point, hit.Normal, windup + actualAge);
                        results.Add(new SpellContact(fraction, new SpellEvent(SpellEventKind.Reflected, hit.Point,
                            amount: reflections, direction: Direction)));
                        continue;
                    }
                }
                SpellEventKind kind = hit.Reason == RicochetNeedleCast.End.Enemy ? SpellEventKind.Actor :
                    hit.Reason == RicochetNeedleCast.End.Shore ? SpellEventKind.WaterReached : SpellEventKind.Obstacle;
                results.Add(new SpellContact(fraction, new SpellEvent(kind, hit.Point, hit.Target, direction: Direction)));
                break;
            }
            prior.Clear();
            foreach (var body in bodies) prior[body.Id] = Body(body);
        }

        private static AbilityCapsule Body(CombatTargeting.TargetBody body)
        {
            Actor actor = World.world.units.get(body.Id);
            ActionSimulation.StartingPose(actor, out Vector3 at, out float height);
            return ActorHitBoundary.Create(at, height, Vector3.zero);
        }

        internal float End(in SpellEvent hit, float age)
        {
            endAt = windup + age;
            if (hit.Kind == SpellEventKind.Actor)
            {
                drawing.TouchEnemy(Project(hit.Point), hit.DirectionOr(Direction), endAt);
                grand?.Touch(hit.Point, endAt);
            }
            return endAt;
        }

        internal void Draw(Vector3 point, Vector2 axis, float time, bool released, bool visible)
        {
            drawing.Draw(point, axis, time, visible, released, windup + turnedAt, Speed, windup, HeightAboveGround(point));
            grand?.Draw(foot, point, axis, time, windup, visible, endAt);
        }

        public void Dispose()
        {
            drawing.Dispose();
            grand?.Dispose();
        }
    }
}
