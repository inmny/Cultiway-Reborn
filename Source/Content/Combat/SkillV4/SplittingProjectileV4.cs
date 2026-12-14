using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>分裂后的两翼在轴线旁各自飞行，演武布置侧靶时取这一条实际分支。</summary>
internal interface ISplitFlight
{
    float SideOffset(float distance, Vector3 size);
}

internal sealed class SplittingProjectileV4(bool isFrost, SplittingProjectileV4.Fragment piece = null)
    : SpellShape, ISpellPartArt, IWorldSpellLaunch, ISceneContacts, ISplitFlight
{
    private static readonly TrajectoryRule FrostFlight = SpellTrajectories.Advance(SplitFrostCast.LeafSpeed);
    private static readonly TrajectoryRule ChaosFlight = SpellTrajectories.Advance(ChaosSplintersCast.MainSpeed);
    private readonly bool frost = isFrost;
    private readonly Fragment fragment = piece;

    internal static SpellRecipe Frost { get; } = Create(true);
    internal static SpellRecipe Chaos { get; } = Create(false);

    private bool Mother => fragment == null;
    private float Lead => frost ? SplitFrostCast.LaunchLead : ChaosSplintersCast.LaunchLead;
    private float Windup => frost ? SplitFrostCast.ReleaseAt : ChaosSplintersCast.ReleaseAt;
    private float Reach => frost ? SplitFrostCast.Range : ChaosSplintersCast.Range;

    private float Spread => frost ? SplitFrostCast.Spread : ChaosSplintersCast.DefaultSpread;
    private float Fork => frost ? SplitFrostCast.SplitDistance : ChaosSplintersCast.SplitDistance;
    private Vector2 BranchOrigin(Vector3 size) => new Vector2(-(frost ? .13f : .16f), .22f) * (frost ? FrostScale(size) : 1f);

    public float SideOffset(float distance, Vector3 size)
    {
        var offset = BranchOrigin(size);
        return offset.y + Mathf.Max(0f, distance - Fork - offset.x) * Mathf.Tan(Spread * Mathf.Deg2Rad);
    }

    private static SpellRecipe Create(bool frost)
    {
        var shape = new SplittingProjectileV4(frost);
        float speed = frost ? SplitFrostCast.LeafSpeed : ChaosSplintersCast.MainSpeed;
        SpellEventKind stop = SpellEventKind.Obstacle | SpellEventKind.Split | (frost ? SpellEventKind.Actor : SpellEventKind.None);
        return new SpellRecipe(shape)
        {
            Origin = shape.AtHand,
            Trajectory = frost ? FrostFlight : ChaosFlight,
            Windup = shape.Windup,
            Duration = (shape.Fork - shape.Lead) / speed,
            Contact = new ContactRule(SpellEventKind.Actor | stop, stop),
            ContactEvents = [new(SpellEventKind.Split, shape.Split)],
            Effects = [new(SpellEventKind.Actor, shape.Damage, SpellRepeat.OncePerTarget,
                emits: SpellEventKind.Damage | SpellEventKind.Blocked)],
        };
    }

    private Vector3 AtHand(in CastAim aim, Vector3 slot) =>
        aim.Source + (Vector3)aim.Forward * Lead + Vector3.forward * .52f;

    public void Bind(WorldSpellCast cast, SpellInstance part) => Art(cast.Visuals, part);

    public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
    {
        if (Mother && !part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtHand)
        {
            Actor actor = cast.Caster;
            float height = SpatialActorPose.Height(actor);
            float rise = frost ? Mathf.Clamp(height * .54f, .25f, .85f) : Mathf.Clamp(height * .50f, .23f, .88f);
            Vector3 position = SpatialActorPose.Foot(actor) + (Vector3)part.Step.Forward * Lead + Vector3.forward * rise;
            part.MoveOrigin(position, part.Step.Forward);
        }
        Art(cast.Visuals, part);
    }

    private void Damage(SpellEffectContext context)
    {
        var shape = (SplittingProjectileV4)context.Part.Step.Shape;
        if (shape.fragment is { } shard && !shard.Family.Damaged.Add(context.Result.Target)) return;
        float amount = !frost ? ChaosSplintersCast.BaseDamage :
            shape.Mother ? SplitFrostCast.LeafDamage : SplitFrostCast.ShardDamage;
        WorldSpellEffects.ApplyDamage(context, amount, frost ? ElementComposition.Static.Ice : new ElementComposition(entropy: 1f));
    }

    private void Split(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellInstance part = context.Part;
        Vector3 split = context.Result.Point;
        Vector2 forward = context.Result.DirectionOr(part.Step.Forward);
        Vector2 side = new(-forward.y, forward.x);
        var family = Art(cast.Visuals, part).Family;
        Vector3 origin = part.Step.Origin - (Vector3)part.Step.Forward * Lead;
        var offset = BranchOrigin(part.Frame.ContactSize);
        float speed = frost ? SplitFrostCast.ShardSpeed : ChaosSplintersCast.ShardSpeed;
        SpellEventKind stop = SpellEventKind.Obstacle | (frost ? SpellEventKind.Actor : SpellEventKind.None);
        SpellEventKind available = stop | SpellEventKind.Actor | SpellEventKind.Released | SpellEventKind.Expired |
            SpellEventKind.Damage | SpellEventKind.Blocked;
        SpellEventKind previous;
        do
        {
            previous = available;
            foreach (EffectRule rule in part.Recipe.Effects)
                if ((rule.Events & available) != 0) available |= rule.Emits;
        } while (available != previous);
        var effects = part.Recipe.Effects.Where(rule => (rule.Events & available) != 0)
            .Select(rule => (rule.Events & ~available) == 0 ? rule :
                new EffectRule(rule.Events & available, rule.Apply, rule.Repeat, rule.Trait, rule.Emits)).ToArray();
        for (int lane = 1; lane >= -1; lane--)
        {
            if (lane == 0 && frost) continue;
            float angle = lane * Spread * Mathf.Deg2Rad;
            Vector2 axis = forward * Mathf.Cos(angle) + side * Mathf.Sin(angle);
            float half = frost ? lane > 0 ? .63f : .58f : lane == 0 ? .35f : lane > 0 ? .265f : .29f;
            float radius = frost ? lane > 0 ? .24f : .22f : lane == 0 ? .125f : .105f;
            float scale = frost ? FrostScale(part.Frame.ContactSize) : 1f;
            Vector3 start = split + (Vector3)(lane == 0 ? forward * .17f :
                side * (offset.y * lane) + forward * offset.x);
            Vector2 tip = (Vector2)(start - origin) + axis * (half * scale);
            float projection = Vector2.Dot(tip, axis);
            float distance = Mathf.Sqrt(Mathf.Max(0f, Reach * Reach - tip.sqrMagnitude + projection * projection)) - projection;
            if (distance <= 0f) continue;
            int index = frost ? lane : 2 - lane;
            var shape = new SplittingProjectileV4(frost, new Fragment(index, half, radius, family));
            var child = new SpellRecipe(shape)
            {
                Origin = SpellOrigins.AtSource,
                Trajectory = SpellTrajectories.Advance(speed),
                Duration = distance / speed,
                Size = part.Frame.ContactSize,
                VisualScale = part.Recipe.VisualScale,
                GrowthSeconds = part.Recipe.GrowthSeconds,
                KeepsCastDamageOrigin = !part.IsFollowUp || part.Recipe.KeepsCastDamageOrigin,
                Contact = new ContactRule(SpellEventKind.Actor | stop, stop),
                Effects = effects,
                Traits = part.Recipe.Traits,
            };
            context.Spawn(child, new CastAim(start, start + (Vector3)axis * distance, axis, part.Step.TargetId));
        }
    }

    private static float FrostScale(Vector3 size) => Mathf.Sqrt(WorldSpellEffects.GroundScale(size));
    private float Half(Vector3 size) => (fragment?.Half ?? (frost ? SplitFrostCast.LeafHalf : ChaosSplintersCast.MainLength * .5f))
        * (frost ? FrostScale(size) : 1f);
    private float Radius(Vector3 size) => (fragment?.Radius ?? (frost ? SplitFrostCast.LeafRadius : ChaosSplintersCast.MainRadius))
        * (frost ? FrostScale(size) : 1f);

    public override SpellVolume Measure(in SpellFrame frame) =>
        new(frame.Position, new Vector3(Radius(frame.Size), Half(frame.Size), Radius(frame.Size)), frame.Forward, true);

    private Picture Art(WorldSpellBrush world, SpellInstance part) =>
        world.UseArt(part.Step.Index, root => new Picture(root, world.Cast, part, this));

    public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next, List<SpellContact> results)
    {
        Art(cast.Visuals, part).Sweep(next, results);
        return part.Queries & SpellEventKind.Blocked;
    }

    public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
    {
        if (brush is WorldSpellBrush world)
            world.ContinueArt<Picture>(frame.Seed)?.Draw(frame.Progress * Windup, false);
    }

    public override void Draw(in SpellFrame frame, ISpellBrush brush)
    {
        if (brush is WorldSpellBrush world)
            world.ContinueArt<Picture>(frame.Seed)?.Draw((Mother ? Windup : 0f) + frame.Age, true);
    }

    public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
    {
        if (brush is not WorldSpellBrush world || world.FindArt<Picture>(frame.Seed) is not { } art) return;
        float at = (Mother ? Windup : 0f) + frame.Age;
        bool ended = (result.Kind & (SpellEventKind.Split | SpellEventKind.Obstacle | SpellEventKind.Expired)) != 0 ||
            frost && result.Kind == SpellEventKind.Actor;
        art.Feedback(result, at, ended);
        if (ended) world.KeepArt(frame.Seed, art.Linger, age => art.Draw(at + age, true));
    }

    internal sealed class Family
    {
        internal readonly HashSet<long> Damaged = new(), Touched = new();
        internal bool GrandContact;
    }

    internal sealed class Fragment(int index, float half, float radius, Family family)
    {
        internal int Index { get; } = index;
        internal float Half { get; } = half;
        internal float Radius { get; } = radius;
        internal Family Family { get; } = family;
    }

    private sealed class Picture(Transform root, WorldSpellCast cast, SpellInstance part, SplittingProjectileV4 shape) : IDisposable
    {
        internal Family Family { get; } = shape.fragment?.Family ?? new Family();
        private readonly List<CombatTargeting.TargetBody> bodies = new();
        private readonly Dictionary<long, AbilityCapsule> previous = new();
        private readonly HashSet<long> none = new();
        private readonly List<ChaosSplintersCast.Meeting> flashes = new();
        private ChaosSplintersCast.Meeting? grandContact;
        private SplitFrostDrawing iceDrawing;
        private ChaosSplintersDrawing chaosDrawing;
        private SplitFrostCast.Flight ice;
        private ChaosSplintersCast.Flight crystal;
        private ChaosSplintersCast.Flight[] crystals;
        private bool split;
        private float release => shape.Mother ? shape.Windup : 0f;
        private float half => shape.Half(part.Frame.ContactSize);
        private float radius => shape.Radius(part.Frame.ContactSize);
        private Vector2 Forward => part.Step.Forward;
        internal float Linger => shape.frost
            ? (part.Recipe.VisualScale > 1f ? SplitFrostDrawing.GrandBreakLife : SplitFrostDrawing.ShatterLife)
            : (part.Recipe.VisualScale > 1f ? ChaosSplintersDrawing.GrandWake : ChaosSplintersDrawing.WakeLife);

        private Vector3 At(float time) => part.PlannedAt(Mathf.Clamp(time - release, 0f, part.Duration));
        private bool Allowed(WorldTile tile) => tile != null && cast.Allows(new Vector2(tile.x + .5f, tile.y + .5f));

        private float Block(in AbilityCapsule first, in AbilityCapsule last, Vector2 heading, out Vector3 point)
        {
            if (cast.Local != null)
            {
                var segment = new SpellFlightSegment(first.B, last.B);
                float at = WorldSpellCast.FindFlightWall(segment, first.Radius, cast, part.Step.FollowPermission);
                point = at <= 1f ? segment.At(at) : default;
                return at;
            }
            return shape.frost
                ? SplitFrostCast.FirstBlock(first, last, heading, World.world, Allowed, cast.AttackKingdom ?? cast.Caster.kingdom,
                    cast.Caster.id, out point, out _)
                : ChaosSplintersCast.FirstBlock(first, last, World.world, Allowed, out point, out _);
        }

        private AbilityCapsule Capsule(Vector3 centre, Vector2 direction)
        {
            Vector3 inset = direction * (half - radius);
            return new AbilityCapsule(0, centre - inset, centre + inset, radius, null);
        }

        internal void Sweep(in SpellFrame next, List<SpellContact> results)
        {
            Vector2 forward = (Vector2)(next.Position - part.Frame.Position);
            forward = forward.sqrMagnitude > .000001f ? forward.normalized : Forward;
            var first = Capsule(part.Frame.Position, forward);
            var last = Capsule(next.Position, forward);
            float limit = Block(first, last, forward, out Vector3 blocker);
            cast.CaptureBodies(next.Position, shape.Reach, shape.frost ? none : Family.Touched, bodies,
                cast.Local == null ? cast.Order.Object?.getID() ?? 0L : part.Step.TargetId);
            float nearest = limit;
            long target = 0L;
            Vector3 hit = default;
            foreach (var body in bodies)
            {
                var before = previous.TryGetValue(body.Id, out var old) ? old : body.Boundary;
                if (!AbilityPairSweep.Find(first, last, before, body.Boundary, out float at, out Vector3 touch, out _) ||
                    at > nearest || at == nearest && (target == 0L || body.Id >= target)) continue;
                Vector3 foot = Vector3.Lerp(before.A, body.Boundary.A, at);
                foot.z = touch.z;
                if (Block(new AbilityCapsule(0, touch, touch, 0f, null), new AbilityCapsule(0, foot, foot, 0f, null),
                        forward, out _) <= 1f) continue;
                if (shape.frost)
                {
                    nearest = at;
                    hit = touch;
                    target = body.Id;
                }
                else if (Family.Touched.Add(body.Id))
                    results.Add(new SpellContact(at, new SpellEvent(SpellEventKind.Actor, touch, body.Id, direction: forward)));
            }
            previous.Clear();
            foreach (var body in bodies) previous[body.Id] = body.Boundary;
            if (target != 0L)
                results.Add(new SpellContact(nearest, new SpellEvent(SpellEventKind.Actor, hit, target, direction: forward)));
            else if (limit <= 1f)
                results.Add(new SpellContact(limit, new SpellEvent(SpellEventKind.Obstacle, blocker, direction: forward)));
            else if (shape.Mother && next.Progress >= 1f)
                results.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Split, next.Position, direction: forward)));
        }

        private void Open()
        {
            int index = shape.fragment?.Index ?? 0;
            int seed = unchecked((int)cast.Id + part.Step.Index);
            var look = new SpellAppearance(part.Recipe.VisualScale, part.Recipe.GrowthSeconds);
            if (shape.frost)
            {
                iceDrawing ??= new SplitFrostDrawing(root, new SpellAppearance(Mathf.Min(look.Target, 8f), look.Seconds), seed);
                ice ??= new SplitFrostCast.Flight(index, part.Step.Origin, Forward, release, release + part.Duration, 0f, half, radius)
                    { Route = At };
            }
            else
            {
                chaosDrawing ??= new ChaosSplintersDrawing(root, look, seed, 1, false);
                crystal ??= new ChaosSplintersCast.Flight(index, part.Step.Origin, Forward, half * 2f, radius, 0f,
                    release, release + part.Duration) { Route = At };
                crystals ??= [crystal];
            }
        }

        internal void Feedback(in SpellEvent result, float at, bool ended)
        {
            Open();
            split |= result.Kind == SpellEventKind.Split;
            EffectEventKind kind = result.Kind switch
            {
                SpellEventKind.Actor => EffectEventKind.Contact,
                SpellEventKind.Obstacle => EffectEventKind.Clash,
                _ => EffectEventKind.Recovering,
            };
            if (shape.frost)
            {
                if (!ended) return;
                ice.Direction = result.DirectionOr(ice.Direction);
                ice.EndAt = at;
                if (!split) ice.Stop = new SplitFrostCast.Meeting(ice, at, result.Point, result.Target, kind);
            }
            else
            {
                if (result.Direction != Vector2.zero) crystal.Direction = result.Direction;
                if (ended) crystal.EndAt = at;
                if (kind is not (EffectEventKind.Contact or EffectEventKind.Clash)) return;
                var meeting = new ChaosSplintersCast.Meeting(crystal, at, result.Point, result.Target, kind);
                flashes.Add(meeting);
                if (part.Recipe.VisualScale > 1f && result.Kind == SpellEventKind.Actor && !Family.GrandContact)
                {
                    Family.GrandContact = true;
                    grandContact = meeting;
                }
            }
        }

        internal void Draw(float at, bool released)
        {
            Open();
            Vector3 launch = part.Step.Origin;
            Vector3 origin = launch - (Vector3)Forward * (shape.Mother ? shape.Lead : 0f);
            if (shape.frost)
            {
                if (ice.Flying && released) ice.Direction = part.Frame.Forward;
                iceDrawing.Draw(origin, launch, Forward, FrostScale(part.Frame.ContactSize), at,
                    shape.Mother ? release + part.Duration : 0f, released ? ice : null, null, null, split);
            }
            else
            {
                if (float.IsPositiveInfinity(crystal.EndAt) && released) crystal.Direction = part.Frame.Forward;
                chaosDrawing.Draw(origin, launch, Forward, at, release + part.Duration,
                    released ? crystals : Array.Empty<ChaosSplintersCast.Flight>(), flashes, grandContact);
            }
        }

        public void Dispose()
        {
            iceDrawing?.Dispose();
            chaosDrawing?.Dispose();
        }
    }
}
