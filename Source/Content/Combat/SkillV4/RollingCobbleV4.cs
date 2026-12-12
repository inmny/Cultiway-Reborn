using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.RollingCobbleCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class RollingCobbleV4
{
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
        ContactEvents = [new(SpellEventKind.Obstacle, SpellOperations.Bind(TouchDryGround, SpellOperations.AtGround), emits: SpellEventKind.Ground)],
        Effects = [new(SpellEventKind.Actor, SpellOperations.Bind(PushAtContact, SpellOperations.Move(1.5f)), SpellRepeat.OncePerPart, emits: SpellEventKind.Arrived)],
    };

    private static Vector3 FromGround(in CastAim aim, Vector3 slot) => (Vector2)aim.Source;

    private static Vector3 Roll(in CastStep step, float age) => step.Origin + (Vector3)(step.Forward * (Speed * age));

    private static void TouchDryGround(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        CobbleArt art = cast.Visuals.FindArt<CobbleArt>(context.Part.Step.Index);
        Vector3 foot = context.Part.Frame.Position;
        if (foot.z <= FootTolerance && art.CanRoll(foot))
            context.Emit(new SpellEvent(SpellEventKind.Ground, (Vector2)foot,
                direction: context.Part.Frame.Forward));
    }

    private static void PushAtContact(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        CobbleArt art = cast.Visuals.FindArt<CobbleArt>(context.Part.Step.Index);
        SpellEvent hit = context.Result;
        MapBox map = World.world;
        Actor actor = map.units.get(hit.Target);
        Vector2 direction = hit.DirectionOr(context.Part.Frame.Forward);
        if (actor?.data == null || !actor.isAlive() || !Push(map, art.Scope, actor, direction, out Vector2 start)) return;
        context.AwaitResult(confirm =>
        {
            map.StartCoroutine(WorldSpellEffects.ConfirmSlide(map, cast, actor, start, direction, SlideTime,
                RollingCobbleDrawing.DebrisTime, float.Epsilon, false, confirm));
            return true;
        });
    }

    private static AbilityCapsule Stone(Vector3 foot, float radius)
    {
        Vector3 centre = foot + Vector3.forward * radius;
        return new AbilityCapsule(0, centre, centre, radius, null);
    }

    private sealed class CobbleShape : SpellShape, IWorldSpellLaunch, IWorldSpellContacts
    {
        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            Art(cast.Visuals, part.Step.Index);
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)FromGround)
                part.MoveOrigin(cast.Caster.current_position, part.Step.Forward);
        }

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            CobbleArt art = Art(cast.Visuals, part.Step.Index);
            SpellFrame previous = part.Frame;
            if (previous.Age == 0f && !part.IsFollowUp && part.Recipe.Origin == (OriginRule)FromGround &&
                (!Grounded(cast.Caster) || cast.Caster.under_forces || !art.CanRoll(previous.Position)))
            {
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, previous.Position)));
                return SpellEventKind.None;
            }
            Vector3 from = previous.Position, to = next.Position;
            float length = Vector3.Distance(from, to), start = art.Distance, finish = start + length;
            float peak = Radius * next.Size.x;
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, cast.AttackKingdom ?? cast.Caster.kingdom);
            CombatTargeting.CaptureBodies((from + to) * .5f, length * .5f + peak + 2f, enemies,
                noExclusions, art.Bodies);
            AbilityCapsule first = Stone(from, Mathf.Min(start, Radius * previous.Size.x));
            AbilityCapsule last = Stone(to, Mathf.Min(finish, peak));
            if (start < peak && peak < finish)
            {
                float at = (peak - start) / length;
                AbilityCapsule formed = Stone(Vector3.Lerp(from, to, at), peak);
                art.Sweep(first, formed, next.Forward, 0f, at, contacts);
                if (contacts.Count == 0) art.Sweep(formed, last, next.Forward, at, 1f, contacts);
            }
            else art.Sweep(first, last, next.Forward, 0f, 1f, contacts);
            art.Distance = contacts.Count == 0 ? finish : start + length * contacts[0].Fraction;
            art.Before.Clear();
            foreach (var body in art.Bodies) art.Before[body.Id] = body.Boundary;
            return SpellEventKind.None;
        }

        public override SpellVolume Measure(in SpellFrame frame)
        {
            float radius = Radius * frame.Size.x;
            return new SpellVolume(frame.Position + Vector3.forward * radius, Vector3.one * radius, frame.Forward, true);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(frame);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world ||
                result.Kind is not (SpellEventKind.Actor or SpellEventKind.Obstacle or SpellEventKind.Expired)) return;
            CobbleArt art = Art(world, frame.Seed);
            SpellFrame stopped = frame;
            Vector3 point = result.Point;
            world.KeepArt(frame.Seed, RollingCobbleDrawing.DebrisTime, age => art.Draw(stopped, age, point));
        }

        private static CobbleArt Art(WorldSpellBrush world, int index) => world.UseArt(index,
            root => new CobbleArt(root, world.Cast, unchecked((int)world.Cast.Id - index)));
    }

    private sealed class CobbleArt(Transform root, WorldSpellCast owner, int seed) : IDisposable
    {
        internal readonly ConstructionWorldScope Scope = owner.Order.WorldScope is { } original
            ? new ConstructionWorldScope(original.IsValid, (_, tile) => original.Allows(owner.WorldAbility, tile)) : null;
        internal readonly List<CombatTargeting.TargetBody> Bodies = new();
        internal readonly Dictionary<long, AbilityCapsule> Before = new();
        internal float Distance;
        private RollingCobbleDrawing drawing;
        private float visual;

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

        internal void Draw(in SpellFrame frame, float age = -1f, Vector3 contact = default)
        {
            float scale = frame.Size.z / frame.ContactSize.z;
            if (drawing == null || Mathf.Abs(scale - visual) > .025f)
            {
                drawing?.Dispose();
                visual = scale;
                drawing = new RollingCobbleDrawing(root, seed, new SpellAppearance(scale, 0f), CanRoll);
            }
            float radius = Radius * frame.ContactSize.x;
            if (owner.Local != null) Distance = Vector2.Distance(owner.Foot, frame.Position);
            drawing.Draw(frame.Position, frame.Forward, Mathf.Min(radius, Distance), Distance, radius,
                ReleaseAt + frame.Age, age, contact);
        }

        public void Dispose() => drawing?.Dispose();
    }
}
