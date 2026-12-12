using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.ThunderKnockCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class ThunderKnockV4
{
    private const float OpenTime = FullAt - ReleaseAt;
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Interrupted |
        SpellEventKind.Expired;
    private static readonly HashSet<long> noExclusions = new();

    internal static SpellRecipe Recipe { get; } = new(new KnockShape())
    {
        Origin = FromFoot,
        Windup = ReleaseAt,
        Duration = .01f,
        AfterTravel = .18f,
        Contact = new ContactRule(Stops, Stops),
        Effects = [new(SpellEventKind.Actor, SpellOperations.Bind(StaggerAt, SpellOperations.Status("stagger", ThunderKnockCast.StaggerTime)), SpellRepeat.OncePerTarget,
            emits: SpellEventKind.StatusApplied | SpellEventKind.Intercepted)],
    };

    private static Vector3 FromFoot(in CastAim aim, Vector3 slot) => (Vector2)aim.Source;

    private static void StaggerAt(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellEvent touch = context.Result;
        Actor target = World.world.units.get(touch.Target);
        if (target?.data == null || !cast.Allows(touch.Point)) return;
        var applied = ApplyStagger(target, cast.Caster, cast.Caster.GetExtend().GetPowerLevel(), out bool interrupted);
        context.EmitStatus(applied);
        if (interrupted)
            context.Emit(new SpellEvent(SpellEventKind.Intercepted, touch.Point, target.id, applied.Remaining, touch.Direction));
    }

    private sealed class KnockShape : SpellShape, IWorldSpellLaunch, IWorldSpellContacts, ISpellPartArt
    {
        public void Bind(WorldSpellCast cast, SpellInstance part)
        {
            Art(cast.Visuals, part.Step.Index).Direction = part.Step.Forward;
        }

        public void UpdateLaunch(WorldSpellCast cast, SpellInstance part)
        {
            Art(cast.Visuals, part.Step.Index).Direction = part.Step.Forward;
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)FromFoot)
                part.MoveOrigin(cast.Caster.current_position, part.Step.Forward);
        }

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            if (next.LandedAge < 0f) return SpellEventKind.None;
            KnockArt art = Art(cast.Visuals, part.Step.Index);
            if (!art.Placed && (next.Position.z > .035f || !art.Open(next.Position)))
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Interrupted, next.Position)));
            else art.Advance(next, contacts);
            return SpellEventKind.None;
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position + Vector3.forward * EdgeHeight,
                new Vector3(EdgeSpan * frame.Size.x + EdgeRadius, EdgeRadius, EdgeRadius), frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(frame, frame.Progress);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Draw(frame, 1f);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || result.Kind is not
                (SpellEventKind.Actor or SpellEventKind.Obstacle or SpellEventKind.Expired)) return;
            KnockArt art = Art(world, frame.Seed);
            SpellFrame stopped = frame;
            Vector3 point = result.Point;
            var ending = result.Kind == SpellEventKind.Actor ? ThunderKnockDrawing.Ending.Contact :
                result.Kind == SpellEventKind.Obstacle ? ThunderKnockDrawing.Ending.Blocked : ThunderKnockDrawing.Ending.Spent;
            float duration = frame.Size.z > frame.ContactSize.z ? ThunderKnockGrandDrawing.Fade : ThunderKnockDrawing.Life;
            world.KeepArt(frame.Seed, duration, age => art.Settle(stopped, point, ending, age, duration));
        }

        private static KnockArt Art(WorldSpellBrush world, int index) => world.UseArt(index,
            root => new KnockArt(root, world.Cast));
    }

    private sealed class KnockArt(Transform root, WorldSpellCast cast) : IDisposable
    {
        internal Vector2 Direction;
        internal bool Placed;
        private Vector2 origin;
        private float clock;
        private readonly ConstructionWorldScope scope = cast.Order.WorldScope is { } original
            ? new ConstructionWorldScope(original.IsValid, (_, tile) => original.Allows(cast.WorldAbility, tile)) : null;
        private readonly List<CombatTargeting.TargetBody> bodies = new();
        private readonly Dictionary<long, AbilityCapsule> before = new();
        private ThunderKnockDrawing drawing;
        private ThunderKnockGrandDrawing grand;

        internal bool Open(Vector2 point) => OpenAt(World.world, scope, point);
        private bool Visible(Vector2 point) => !Placed || Open(point);
        private static float Form(float time) => Mathf.Clamp01(time / OpenTime);
        private AbilityCapsule Front(float time, float width) => FaceAt(origin + Direction * (Speed * time),
            Direction, width, Form(time));

        internal void Advance(in SpellFrame frame, List<SpellContact> contacts)
        {
            if (!Placed)
            {
                Placed = true;
                origin = frame.Position;
            }
            float width = frame.Size.x, reach = Mathf.Lerp(ThunderKnockCast.Range, 1.85f, width - 1f);
            float end = (reach - EdgeRadius) / Speed;
            float until = Mathf.Min(end, frame.LandedAge);
            if (until <= clock) return;
            Kingdom kingdom = cast.AttackKingdom ?? cast.Caster.kingdom;
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, kingdom);
            CombatTargeting.CaptureBodies(origin, reach + .85f, enemies, noExclusions, bodies);
            bool stopped = clock < OpenTime && Sweep(clock, Mathf.Min(until, OpenTime), until, width, kingdom, contacts);
            if (!stopped && until > OpenTime) stopped = Sweep(Mathf.Max(clock, OpenTime), until, until, width, kingdom, contacts);
            if (!stopped && until >= end)
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Expired,
                    (Vector3)(origin + Direction * reach) + Vector3.forward * EdgeHeight, direction: Direction)));
            clock = until;
            before.Clear();
            foreach (var body in bodies) before[body.Id] = body.Boundary;
        }

        private bool Sweep(float from, float to, float until, float width, Kingdom kingdom, List<SpellContact> contacts)
        {
            MapBox map = World.world;
            AbilityCapsule first = Front(from, width), last = Front(to, width);
            float block = FirstWall(map, scope, first, last, out Vector3 point, out _);
            if (ConstructedAbilityService.TryClipCrossBlades(first, last, kingdom, cast.Caster.id,
                    out float barrier, out Vector3 surface) && barrier < block)
            {
                block = barrier;
                point = surface;
            }
            float begin = Mathf.InverseLerp(clock, until, from), end = Mathf.InverseLerp(clock, until, to);
            long victim = 0;
            foreach (var body in bodies)
            {
                if (!before.TryGetValue(body.Id, out AbilityCapsule previous)) previous = body.Boundary;
                AbilityCapsule early = previous.At(body.Boundary, begin), late = previous.At(body.Boundary, end);
                if (!FindBody(map, scope, map.units.get(body.Id), first, last, early, late, 0f, block,
                        out float at, out Vector3 hit) ||
                    at > block || at == block && (victim == 0 || body.Id >= victim)) continue;
                block = at;
                victim = body.Id;
                point = hit;
            }
            if (block > 1f) return false;
            contacts.Add(new SpellContact(Mathf.Lerp(begin, end, block),
                new SpellEvent(victim == 0 ? SpellEventKind.Obstacle : SpellEventKind.Actor, point, victim,
                    direction: Direction)));
            return true;
        }

        internal void Draw(in SpellFrame frame, float charge)
        {
            Use(frame);
            float spread = frame.ContactSize.x, form = Placed ? Form(clock) : 0f;
            Vector3 face = Placed ? (Vector3)(origin + Direction * (Speed * clock)) + Vector3.forward * EdgeHeight :
                frame.Position + Vector3.forward * EdgeHeight;
            Vector2 foot = Placed ? origin : frame.Position;
            drawing.Travel(foot, face, EdgeSpan * spread * form, EdgeRadius * form, charge, clock, spread);
            if (Placed) grand?.Draw(foot, face, Mathf.Max(.08f, (EdgeSpan * spread + EdgeRadius) * form), ReleaseAt + clock, 0f);
        }

        internal void Settle(in SpellFrame frame, Vector3 point, ThunderKnockDrawing.Ending ending, float after, float duration)
        {
            Use(frame);
            float spread = frame.ContactSize.x;
            drawing.Finish(point, ending, Mathf.Clamp01(after / ThunderKnockDrawing.Life), spread);
            grand?.Draw(origin, point, (EdgeSpan * spread + EdgeRadius) * Form(clock), ReleaseAt + clock + after,
                after / duration);
        }

        private void Use(in SpellFrame frame)
        {
            drawing ??= new ThunderKnockDrawing(root, Direction, Visible);
            float visual = frame.Size.z / frame.ContactSize.z;
            if (visual > 1f) grand ??= new ThunderKnockGrandDrawing(root, Direction, Visible, new SpellAppearance(visual, 0f));
        }

        public void Dispose()
        {
            drawing?.Dispose();
            grand?.Dispose();
        }
    }
}
