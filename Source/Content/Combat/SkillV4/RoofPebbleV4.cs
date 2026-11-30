using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.SkillLibV4;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.RoofPebbleCast;
using RoofTouch = Cultiway.Content.Combat.BasicSpells.RoofPebbleCast.Touch;

namespace Cultiway.Content.Combat.SkillV4;

internal static class RoofPebbleV4
{
    private const SpellEventKind Stops = SpellEventKind.ObjectContact | SpellEventKind.Obstacle | SpellEventKind.Interrupted;
    private static readonly ConditionalWeakTable<WorldSpellCast, Dictionary<int, RoofSite>> sites = new();

    internal static SpellRecipe Recipe { get; } = new(new RoofShape())
    {
        Origin = AtHand,
        Trajectory = Throw,
        Duration = .48f,
        DurationByStep = static step => Time(step),
        Windup = Release,
        Contact = new ContactRule(Stops, Stops),
        Effects = [new(SpellEventKind.ObjectContact, Chip, SpellRepeat.OncePerPart, emits: SpellEventKind.Damage)],
    };

    private static Vector3 AtHand(in CastAim aim, Vector3 slot) =>
        aim.Source + (Vector3)aim.Forward * .32f + Vector3.forward * .55f;

    private static float Time(in CastStep step) => FlightTime(Vector2.Distance(step.Origin, step.Aim) + .32f);

    private static Vector3 Throw(in CastStep step, float age) =>
        Curve(step.Origin, step.Aim, step.Forward, Mathf.Clamp01(age / Time(step)));

    private static RoofSite Site(WorldSpellCast world, int index) =>
        sites.GetValue(world, static _ => new()).TryGetValue(index, out RoofSite site) ? site : null;

    private static void Chip(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        RoofSite site = Site(cast, context.Part.Step.Index);
        SpellEvent contact = context.Result;
        if (site == null || !site.Valid(cast) || !cast.Allows(contact.Point) || contact.Target != site.House.id) return;
        int seed = 6 + Mathf.Abs(unchecked((int)(-cast.Id + context.Part.Step.Index)) % 3);
        Actor actor = cast.Caster.isAlive() ? cast.Caster : null;
        int damage = HitRoof(site.House, actor, Mathf.RoundToInt(seed * cast.EffectScale));
        if (damage > 0)
            context.Emit(new SpellEvent(SpellEventKind.Damage, contact.Point, contact.Target, damage, contact.Direction));
    }

    private sealed class RoofShape : SpellShape, IWorldSpellPlacement, IWorldSpellLaunch, IWorldSpellContacts, IWorldSpellPose
    {
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume)
        {
            RoofSite old = Site(cast, step.Index);
            if (old != null) return old.Valid(cast);
            WorldTile tile = TileAt(World.world, step.Aim);
            if (!IsHouse(tile?.building)) return false;
            RoofSite site = new(tile);
            if (!site.Valid(cast) || site.Probe.RoofFor(site.House) == null) return false;
            sites.GetValue(cast, static _ => new()).Add(step.Index, site);
            return true;
        }

        public bool PaintCaster(Actor actor, SpriteRenderer renderer, Vector2 forward, float elapsed) =>
            RoofPebbleCast.PaintCaster(actor, renderer, forward, elapsed);

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            RoofSite site = Site(cast, part.Step.Index);
            if (site == null || !site.Valid(cast) || site.Probe.RoofFor(site.House) is not { } roof) return;
            Vector3 aim = roof.Aim(), from = part.Step.Origin;
            Vector2 axis = part.Step.Forward;
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtHand)
            {
                Vector2 direction = (Vector2)site.House.current_tile.posV3 - cast.Caster.current_position;
                if (direction.sqrMagnitude > .0001f) axis = direction.normalized;
                from = LaunchAt(cast.Caster, axis, aim, Vector2.Distance(cast.Caster.current_position, aim));
            }
            if (part.Recipe.Trajectory != (TrajectoryRule)Throw) aim.z = part.Step.Aim.z;
            part.MoveOrigin(from, axis, aim, site.House.id);
        }

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            RoofSite site = Site(cast, part.Step.Index);
            if (site == null || !site.Valid(cast) || site.Probe.RoofFor(site.House) == null)
            {
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, part.Frame.Position)));
                return SpellEventKind.None;
            }
            Vector3 from = part.Frame.Position;
            MapBox map = World.world;
            site.Probe.Capture(map, cast.Caster, from);
            Kingdom kingdom = cast.AttackKingdom ?? cast.Caster.kingdom;
            float elapsed = part.Frame.Age, end = next.Age;
            float radius = Radius * Mathf.Max(next.ContactSize.z, WorldSpellEffects.GroundScale(next.ContactSize));
            for (float start = elapsed; start < end;)
            {
                float stop = Mathf.Min(end, start + Step);
                Vector3 to = stop == end ? next.Position : part.Recipe.Trajectory(part.Step, stop);
                bool descending = to.z < from.z && (part.Recipe.Trajectory != (TrajectoryRule)Throw ||
                    start / part.Duration >= .64f);
                float first = Mathf.InverseLerp(elapsed, end, start), last = Mathf.InverseLerp(elapsed, end, stop);
                RoofTouch hit = site.Probe.First(map, site.House, kingdom, cast.Caster.id, from, to, radius, descending, first, last);
                if (hit.Fraction <= 1f)
                {
                    site.Impact = hit;
                    site.Stone = Vector3.Lerp(from, to, hit.Fraction);
                    SpellEventKind kind = hit.Roof && cast.Allows(hit.Point) ? SpellEventKind.ObjectContact : SpellEventKind.Obstacle;
                    contacts.Add(new SpellContact(Mathf.Lerp(first, last, hit.Fraction),
                        new SpellEvent(kind, hit.Point, hit.Target, direction: part.Step.Forward)));
                    break;
                }
                if (!cast.Allows(to))
                {
                    contacts.Add(new SpellContact(last, new SpellEvent(SpellEventKind.Interrupted, from)));
                    break;
                }
                start = stop;
                from = to;
            }
            site.Probe.Remember();
            return SpellEventKind.None;
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, frame.Size * Radius, frame.Forward, true);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame).Flight(frame.Position, frame.Forward, 0f, frame.Progress * Release,
                    Mathf.InverseLerp(.02f, .09f, frame.Progress * Release));
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame).Flight(frame.Position, frame.Forward, frame.Progress, Release + frame.Age, 1f);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || (result.Kind & (Stops | SpellEventKind.Expired)) == 0) return;
            RoofArt art = Art(world, frame);
            RoofSite site = Site(world.Cast, frame.Seed);
            Vector3 point = result.Point;
            Vector2 axis = result.DirectionOr(frame.Forward);
            float age = frame.Age, travel = frame.Progress;
            if (result.Kind is SpellEventKind.Interrupted or SpellEventKind.Expired || site == null)
            {
                world.KeepArt(frame.Seed, Withdraw, after =>
                    art.Flight(point, axis, travel, Release + age, 1f - Mathf.Clamp01(after / Withdraw)));
                return;
            }
            RoofTouch hit = site.Impact;
            Vector3 stone = site.Stone;
            world.KeepArt(frame.Seed, art.ScatterTime, after =>
                art.Break(stone, hit, axis, age, travel, after));
        }

        private static RoofArt Art(WorldSpellBrush world, in SpellFrame frame)
        {
            int index = frame.Seed;
            float size = frame.Size.z / frame.ContactSize.z;
            return world.UseArt(index, root => new RoofArt(root, unchecked((int)world.Cast.Id - index), size));
        }
    }

    private sealed class RoofSite(WorldTile picked)
    {
        internal Building House { get; } = picked.building;
        private readonly WorldTile footing = picked.building.current_tile;
        private readonly BuildingData identity = picked.building.data;
        private readonly BuildingAsset material = picked.building.asset;
        private readonly long id = picked.building.id;
        internal readonly RoofProbe Probe = new();
        internal RoofTouch Impact;
        internal Vector3 Stone;

        internal bool Valid(WorldSpellCast cast) => footing != null && picked.building == House &&
            footing.building == House && House.current_tile == footing && ReferenceEquals(identity, House.data) &&
            House.id == id && House.asset == material && IsHouse(House) && cast.Allows(picked.posV3) &&
            cast.Allows(footing.posV3);
    }

    private sealed class RoofArt(Transform root, int seed, float size) : IDisposable
    {
        private readonly RoofPebbleDrawing drawing = size <= 1f ? new RoofPebbleDrawing(root, seed) : null;
        private readonly RoofPebbleGrandDrawing grand =
            size > 1f ? new RoofPebbleGrandDrawing(root, seed, new SpellAppearance(size, 0f)) : null;
        internal float ScatterTime => grand == null ? Scatter : RoofPebbleGrandDrawing.Scatter;

        internal void Flight(Vector3 point, Vector2 axis, float progress, float age, float form)
        {
            drawing?.Flight(point, GroundAt(point), axis, progress, form);
            grand?.Flight(point, GroundAt(point), axis, progress, age, form);
        }

        internal void Break(Vector3 stone, RoofTouch hit, Vector2 axis, float age, float progress, float after)
        {
            drawing?.Breaking(stone, hit.Point, hit.Normal, axis, progress, after, hit.Roof, GroundAt);
            grand?.Breaking(hit.Point, hit.Normal, axis, Release + age, after, hit.Roof, GroundAt);
        }

        public void Dispose()
        {
            drawing?.Dispose();
            grand?.Dispose();
        }
    }
}
