using Cultiway.Content.Visuals.PixelFx;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.RollingCobbleCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class RollingCobbleV4
{
    /// <summary>推移结束后留给碎石落地的秒数。</summary>
    private const float DebrisTime = .34f;
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Interrupted;
    private static readonly HashSet<long> noExclusions = new();

    internal static SpellRecipe Recipe { get; } = new(new CobbleShape())
    {
        SurfaceBound = true,
        Origin = FromGround,
        Trajectory = Roll,
        Windup = ReleaseAt,
        Duration = (RollingCobbleCast.Range - Radius) / Speed,
        Contact = new ContactRule(Stops, Stops),
        ContactEvents = [new(SpellEventKind.Obstacle, TouchDryGround, emits: SpellEventKind.Ground)],
        Effects = [new(SpellEventKind.Actor, PushAtContact, SpellRepeat.OncePerPart, emits: SpellEventKind.Arrived) { Meaning = new("Push") }],
    };

    private static Vector3 FromGround(in CastAim aim, Vector3 slot) => (Vector2)aim.Source;

    private static Vector3 Roll(in CastStep step, float age) => step.Origin + (Vector3)(step.Forward * (Speed * age));

    private static void TouchDryGround(SpellEffectContext context)
    {
        if (context.World is WorldSpellCast { Local: not null })
        {
            SpellOperations.AtGround(context);
            return;
        }
        var cast = (WorldSpellCast)context.World;
        RollMotion motion = cast.Motion<RollMotion>(context.Part.Step.Index);
        Vector3 foot = context.Part.Frame.Position;
        if (foot.z <= FootTolerance && motion.CanRoll(foot))
            context.Emit(new SpellEvent(SpellEventKind.Ground, (Vector2)foot,
                direction: context.Part.Frame.Forward));
    }

    private static void PushAtContact(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        var target = new SpellOperations.Recipient(cast, context.Result.Target);
        if (!target.Alive) return;
        Vector2 axis = context.Result.DirectionOr(context.Part.Frame.Forward);
        var motion = cast.Motion<RollMotion>(context.Part.Step.Index);
        float distance = target.Body != null ? PushDistance : PushReach(World.world, motion.Scope, target.Person, axis);
        if (distance > 0) SpellOperations.Slide(context, target, axis, distance, SlideTime, float.Epsilon, DebrisTime);
    }

    private static AbilityCapsule Stone(Vector3 foot, float radius)
    {
        Vector3 centre = foot + Vector3.forward * radius;
        return new AbilityCapsule(0, centre, centre, radius, null);
    }

    private sealed class CobbleShape : SpellShape, IInkBody, IWorldSpellLaunch, IWorldSpellContacts
    {
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)FromGround)
                part.MoveOrigin(cast.Caster.current_position, part.Step.Forward);
        }

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            var motion = cast.Motion<RollMotion>(part.Step.Index) ?? cast.StartMotion(part.Step.Index, new RollMotion(cast));
            SpellFrame previous = part.Frame;
            if (previous.Age == 0f && !part.IsFollowUp && part.Recipe.Origin == (OriginRule)FromGround &&
                (!Grounded(cast.Caster) || cast.Caster.under_forces || !motion.CanRoll(previous.Position)))
            {
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, previous.Position)));
                return SpellEventKind.None;
            }
            Vector3 from = previous.Position, to = next.Position;
            float length = Vector3.Distance(from, to), start = motion.Distance, finish = start + length;
            float peak = Radius * next.Size.x;
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom);
            CombatTargeting.CaptureBodies((from + to) * .5f, length * .5f + peak + 2f, enemies,
                noExclusions, motion.Bodies);
            AbilityCapsule first = Stone(from, Mathf.Min(start, Radius * previous.Size.x));
            AbilityCapsule last = Stone(to, Mathf.Min(finish, peak));
            if (start < peak && peak < finish)
            {
                float at = (peak - start) / length;
                AbilityCapsule formed = Stone(Vector3.Lerp(from, to, at), peak);
                motion.Sweep(first, formed, next.Forward, 0f, at, contacts);
                if (contacts.Count == 0) motion.Sweep(formed, last, next.Forward, at, 1f, contacts);
            }
            else motion.Sweep(first, last, next.Forward, 0f, 1f, contacts);
            motion.Distance = contacts.Count == 0 ? finish : start + length * contacts[0].Fraction;
            motion.Before.Clear();
            foreach (var body in motion.Bodies) motion.Before[body.Id] = body.Boundary;
            return SpellEventKind.None;
        }

        public override SpellVolume Measure(in SpellFrame frame)
        {
            float radius = Radius * frame.Size.x;
            return new SpellVolume(frame.Position + Vector3.forward * radius, Vector3.one * radius, frame.Forward, true);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            float distance = world.Cast.Motion<RollMotion>(frame.Seed)?.Distance ?? Speed * frame.Age;
            float radius = Mathf.Min(distance, Measure(frame).Half.x);
            if (radius <= .01f) return;
            var pose = new InkPose(InkPose.Project(frame.Position) + Vector2.up * radius * WorldSpellBrush.HeightProjection,
                Vector2.right * radius, Vector2.up * radius, frame.Age,
                distance / radius * (frame.Forward.x < 0 ? -1 : 1), frame.DetailScale, world.Seed + frame.Seed);
            if (!world.Paint(InkPatterns.Facets, pose, Pigment.Rock, radius + 1f)) return;
            if (Config.shadows_active) world.Shade.Shadow(frame.Position, radius, radius * .56f);
            world.Paint(InkPatterns.Wake, new(InkPose.Project(frame.Position), -frame.Forward, frame.Side,
                frame.Age, 0, radius, pose.Seed), Pigment.Rock, radius + 1f);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world ||
                result.Kind is not (SpellEventKind.Actor or SpellEventKind.Obstacle or SpellEventKind.Expired)) return;
            var pose = new InkPose(InkPose.Project(result.Point), frame.Forward, frame.Side,
                0, 0, frame.DetailScale, world.Seed + frame.Seed);
            world.After(InkPatterns.Shatter, pose, Pigment.Rock, DebrisTime, frame.DetailScale);
            if (result.Kind != SpellEventKind.Expired)
                world.After(InkPatterns.Sparks, pose, Pigment.Bronze, .13f);
        }
    }

    /// <summary>扫过的距离、身体和地表许可只属于本次滚动。</summary>
    private sealed class RollMotion(WorldSpellCast owner)
    {
        internal readonly ConstructionWorldScope Scope = owner.Order.WorldScope is { } original
            ? new ConstructionWorldScope(original.IsValid, (_, tile) => original.Allows(owner.WorldAbility, tile)) : null;
        internal readonly List<CombatTargeting.TargetBody> Bodies = new();
        internal readonly Dictionary<long, AbilityCapsule> Before = new();
        internal float Distance;

        internal bool CanRoll(Vector2 point) => owner.Local != null ? !owner.Local.Wall(Vector2Int.FloorToInt(point)) : IsDry(TileAt(World.world, point), Scope);

        internal void Sweep(in AbilityCapsule first, in AbilityCapsule last, Vector2 forward, float start, float end,
            List<SpellContact> contacts)
        {
            MapBox map = World.world;
            float block = FirstBlock(map, Scope, first, last, out Vector3 wall);
            Actor actor = FirstBody(map, Scope, first, last, Bodies, Before, start, end, block,
                out float at, out Vector3 point);
            if (actor != null)
                contacts.Add(new SpellContact(Mathf.Lerp(start, end, at),
                    new SpellEvent(SpellEventKind.Actor, point, actor.id, direction: forward)));
            else if (block <= 1f)
                contacts.Add(new SpellContact(Mathf.Lerp(start, end, block),
                    new SpellEvent(SpellEventKind.Obstacle, wall, direction: forward)));
        }

    }
}
