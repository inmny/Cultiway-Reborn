using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.TileScatterCast;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed class TileScatterV4 : SpellShape, ISpellShadowArt, IWorldSpellLaunch, IWorldSpellContacts, ISpellPartArt
{
    public void Bind(WorldSpellCast cast, SpellInstance part)
    {
        Art(cast.Visuals, part);
    }

    private const SpellEventKind Stop = SpellEventKind.Obstacle | SpellEventKind.Ground | SpellEventKind.WaterReached;
    private const float Beat = .095f;
    private static readonly Flight[] volley = CreateVolley(1f);

    internal static SpellRecipe Recipe { get; } = new(new TileScatterV4())
    {
        Origin = AtHand,
        Layout = SpellLayout.Column,
        Count = 3,
        Spacing = .95f,
        Interval = Beat,
        Windup = FirstThrow,
        PoseOncePerFormation = true,
        Duration = .32f,
        DurationByStep = static step => Profile(step).Duration + .09f,
        Trajectory = Toss,
        Contact = new ContactRule(Stop, Stop),
        ContactEvents = [new(SpellEventKind.Ground, TouchFeet, emits: SpellEventKind.Actor)],
        Effects = [WorldSpellEffects.Damage(BaseDamage, ElementComposition.Static.Earth, repeat: SpellRepeat.OncePerFormationTarget)],
    };

    private static Flight Profile(in CastStep step) => volley[Mathf.Min(step.Member, volley.Length - 1)];
    private static Vector3 AtHand(in CastAim aim, Vector3 slot) =>
        aim.Source + (Vector3)aim.Forward * .18f + Vector3.forward * .62f;

    private static Vector3 Toss(in CastStep step, float age)
    {
        Flight profile = Profile(step);
        Vector3 end = step.Aim;
        end.z = Floor(end) + TileRadius;
        return FlightAt(step.Origin, end, age / profile.Duration, profile.Lift);
    }

    private static float Floor(Vector2 point) => ConstructedAbilityService.BodyTerrain?.Sample(point.x, point.y) ?? 0f;

    public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
    {
        Art(cast.Visuals, part).Prepare();
    }

    public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next, List<SpellContact> results)
    {
        Art(cast.Visuals, part).Sweep(next, results);
        return SpellEventKind.None;
    }

    private static TilePicture Art(WorldSpellBrush world, SpellInstance part) =>
        world.UseArt(part.Step.Index, root => new TilePicture(root, world.Cast, part));

    public override SpellVolume Measure(in SpellFrame frame) => WorldSpellEffects.GroundVolume(frame, Radius);

    private static void TouchFeet(SpellEffectContext context)
    {
        if (context.World is WorldSpellCast { Local: not null })
        {
            WorldSpellEffects.ContactGroundCircle(context, .01f, skipSwimming: true, preferSelected: false);
            return;
        }
        var cast = (WorldSpellCast)context.World;
        Art(cast.Visuals, context.Part).TouchFeet(context);
    }

    public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
    {
        if (brush is WorldSpellBrush world && world.ContinueArt<TilePicture>(frame.Seed) is { } art)
            art.Draw(art.Release - art.Windup * (1f - frame.Progress), false);
    }

    public override void Draw(in SpellFrame frame, ISpellBrush brush)
    {
        if (brush is WorldSpellBrush world && world.ContinueArt<TilePicture>(frame.Seed) is { } art)
            art.Draw(art.Release + frame.Age, true);
    }

    public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
    {
        if ((result.Kind & (Stop | SpellEventKind.Expired)) == 0 || brush is not WorldSpellBrush world ||
            world.FindArt<TilePicture>(frame.Seed) is not { } art) return;
        float at = art.Release + frame.Age;
        if (result.Kind == SpellEventKind.Expired) art.Expire(result.Point, at);
        world.KeepArt(frame.Seed, DebrisTime, age => art.Draw(at + age, true));
    }

    private sealed class TilePicture(Transform root, WorldSpellCast cast, SpellInstance part) : IDisposable
    {
        private readonly MapBox map = World.world;
        private readonly bool held = cast.Local == null && !part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtHand;
        private readonly Flight profile = Profile(part.Step);
        private readonly Dictionary<long, Vector3> previousFeet = new(), contactFeet = new();
        private TileScatterDrawing drawing;
        private Flight[] drawFlights;
        private Impact blockedLaunch;
        private Vector2 origin = part.Step.Origin;
        private Vector2 heading = part.Step.Forward;
        private AbilityHeightField Terrain => ConstructedAbilityService.BodyTerrain;
        private Flight Flight => drawFlights[0];
        internal float Windup => part.Recipe.Windup;
        internal float Release => FirstThrow + part.Step.Member * part.Recipe.Interval;
        private float SplashRadius => Radius * WorldSpellEffects.GroundScale(part.Frame.ContactSize);
        private bool Allowed(WorldTile tile) => tile != null && cast.Allows(new Vector2(tile.x + .5f, tile.y + .5f));
        private bool OnSplash(Vector3 impact, Vector2 foot) => TileScatterCast.OnSplash(impact, foot, map, Terrain, Allowed, SplashRadius);

        private Vector3 Hand(float time, int index) =>
            held ? HandAt(cast.Caster, heading, volley, time, Mathf.Min(part.Step.FormationIndex, 2), Terrain) : part.Step.Origin;

        internal void Prepare()
        {
            Vector3 aim = part.Step.Aim;
            if (part.Recipe.Source == null && part.Recipe.Layout == SpellLayout.Column && part.Recipe.Count == 3 && part.Recipe.Spacing == .95f)
            {
                Vector2 anchor = part.IsFollowUp ? origin : cast.Caster.current_position;
                Vector2 end = anchor + heading * profile.Distance + new Vector2(-heading.y, heading.x) * profile.Spread;
                aim = new Vector3(end.x, end.y, part.Step.Aim.z);
            }
            if (!held)
            {
                part.MoveOrigin(part.NominalOrigin, heading, aim);
                return;
            }
            origin = cast.Caster.current_position;
            Vector3 hand = Hand(Release, 0), shoulder = new(origin.x, origin.y, hand.z);
            float time = FirstBlock(shoulder, hand, Vector3.zero, 0f, false, map, Terrain, Allowed,
                out Vector3 point, out Vector3 normal, out Surface kind);
            blockedLaunch = new Impact(Release, point, normal, kind);
            part.MoveOrigin(kind == Surface.None ? hand : Vector3.Lerp(shoulder, hand, time), heading, aim);
        }

        private void CreateDrawing()
        {
            if (drawing != null) return;
            drawing = new TileScatterDrawing(root, origin, heading, 1, unchecked((int)cast.Id + part.Step.Index),
                new SpellAppearance(part.Recipe.ArtScale, part.Recipe.GrowthSeconds), Floor, OnSplash, SplashRadius);
            float duration = part.Recipe.Trajectory == (TrajectoryRule)Toss ? profile.Duration : part.Duration;
            drawFlights = [new Flight(Release, duration, 0f, 0f, 0f)
            {
                Route = at => part.PlannedAt(Mathf.Min(part.Duration, Mathf.Max(0f, at - Release))),
            }];
        }

        internal void Draw(float time, bool released)
        {
            CreateDrawing();
            if (released && !Flight.Released) Flight.Release(part.Step.Origin, part.Step.Aim);
            if (Flight.Released && Flight.Hit.Kind == Surface.None && part.Frame.Velocity.sqrMagnitude > .00001f)
                Flight.Direction = part.Frame.Forward;
            if (part.Recipe.FormsRing)
                drawing.Place((Vector2)part.Frame.Position + Vector2.up * (part.Frame.Position.z * .5f));
            drawing.Draw(time, cast.LocalCaster?.Alive ?? cast.Caster.isAlive(), cast.Foot.y, drawFlights, Hand,
                part.Step.Member, held ? volley.Length - 1 - part.Step.Member : 0);
        }

        internal void Sweep(in SpellFrame next, List<SpellContact> results)
        {
            CreateDrawing();
            if (!Flight.Released) Flight.Release(part.Step.Origin, part.Step.Aim);
            float first = part.Frame.Age, end = next.Age;
            if (blockedLaunch.Kind != Surface.None)
            {
                AddImpact(blockedLaunch, 0f, results);
                return;
            }
            for (float at = first; at < end;)
            {
                float until = Mathf.Min(end, at + SweepStep);
                if (part.Recipe.Trajectory == (TrajectoryRule)Toss && at < profile.Duration)
                    until = Mathf.Min(until, profile.Duration);
                Vector3 from = Flight.At(Release + at), to = Flight.At(Release + until);
                Vector2 axis = ((Vector2)(to - from)).normalized;
                if (axis == Vector2.zero) axis = Flight.Direction;
                float fraction = FindImpact(from, to, axis, map, Terrain, Allowed, out Vector3 point, out Vector3 normal,
                    out Surface kind);
                if (kind != Surface.None)
                {
                    float moment = Mathf.Lerp(at, until, fraction);
                    float alpha = Mathf.InverseLerp(first, end, moment);
                    Flight.Direction = axis;
                    CaptureFeet(point, alpha);
                    AddImpact(new Impact(Release + moment, point, normal, kind), alpha, results);
                    return;
                }
                at = until;
            }
            CaptureFeet(next.Position, -1f);
        }

        private void CaptureFeet(Vector3 centre, float alpha)
        {
            contactFeet.Clear();
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom);
            foreach (Actor actor in CombatTargeting.EnemiesAround(centre, TileScatterCast.Range + Radius + 2f, enemies))
            {
                Vector3 foot = SpatialActorPose.Foot(actor);
                if (actor.isInAir() || actor.under_forces || actor.isAffectedByLiquid()) foot.z = Mathf.Max(foot.z, 1f);
                contactFeet[actor.id] = alpha >= 0f && previousFeet.TryGetValue(actor.id, out Vector3 prior)
                    ? Vector3.Lerp(prior, foot, alpha) : foot;
            }
            previousFeet.Clear();
            foreach (var feet in contactFeet) previousFeet.Add(feet.Key, feet.Value);
        }

        internal void TouchFeet(SpellEffectContext context)
        {
            Vector3 contact = context.Result.Point;
            foreach (var foot in contactFeet)
            {
                if (foot.Value.z > .01f || !OnSplash(contact, foot.Value)) continue;
                Vector2 outward = ((Vector2)(foot.Value - contact)).normalized;
                context.Emit(new SpellEvent(SpellEventKind.Actor, foot.Value, foot.Key, direction: outward));
            }
        }

        private void AddImpact(Impact impact, float at, List<SpellContact> results)
        {
            Flight.Hit = impact;
            SpellEventKind kind = impact.Kind == Surface.Ground ? SpellEventKind.Ground :
                impact.Kind == Surface.Water ? SpellEventKind.WaterReached : SpellEventKind.Obstacle;
            results.Add(new SpellContact(at, new SpellEvent(kind, impact.Point, direction: Flight.Direction)));
        }

        internal void Expire(Vector3 point, float time)
        {
            CreateDrawing();
            Flight.Hit = new Impact(time, point, Vector3.zero, Surface.Boundary);
        }

        public void Dispose() => drawing?.Dispose();
    }
}
