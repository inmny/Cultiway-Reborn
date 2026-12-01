using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.SearThreadCast;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>烙线按热头的实际路段碰人或挡面，燃烧作为可换的命中效果。</summary>
internal static class SearThreadV4
{
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Blocked;
    private static readonly ConditionalWeakTable<SpellInstance, PathState> states = new();
    private static readonly HashSet<long> excluded = new();

    internal static SpellRecipe Recipe { get; } = new(new ThreadShape())
    {
        Origin = AtFoot,
        Windup = Windup,
        Trajectory = SpellTrajectories.Advance(SearThreadCast.Range / Travel),
        Duration = Travel,
        Contact = new ContactRule(Stops, Stops),
        Effects = [new(SpellEventKind.Actor, Burn, SpellRepeat.OncePerPart, emits: SpellEventKind.StatusApplied)],
    };

    private static Vector3 AtFoot(in CastAim aim, Vector3 slot) =>
        new(aim.Source.x, aim.Source.y, Lift);

    private static void Burn(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        SpellEvent contact = context.Result;
        Actor actor = World.world.units.get(contact.Target);
        if (actor?.data == null || !world.Allows(contact.Point) || QuenchAllyCast.HasActiveBurning(actor)) return;
        var applied = CombatStatusEffects.ApplyContactStatusValues(actor, StatusEffects.Burn, BurnDuration,
            world.Caster, world.Caster.GetExtend().GetPowerLevel(), ConstructionStatusApplication.Stack, null,
            tickValue: BurnPerSecond, tickElement: ElementComposition.Static.Fire);
        if (applied.Instance.IsNull) return;
        if (applied.Created)
            StatusService.RecordContact(applied.Instance, actor, contact.Point, contact.Direction);
        context.Emit(new SpellEvent(SpellEventKind.StatusApplied, contact.Point, contact.Target,
            applied.Remaining, contact.Direction));
    }

    private sealed class PathState
    {
        internal readonly List<CombatTargeting.TargetBody> Bodies = new();
        internal readonly Dictionary<long, AbilityCapsule> Previous = new();
    }

    private sealed class ThreadShape : SpellShape, IWorldSpellContacts, IWorldSpellLaunch
    {
        public void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            if (part.IsFollowUp || part.Recipe.Origin != (OriginRule)AtFoot) return;
            Vector2 foot = world.Caster.current_position;
            Vector2 direction = (Vector2)part.Step.Aim - foot;
            if (direction.sqrMagnitude <= 1e-8f) direction = part.Step.Forward;
            part.MoveOrigin(new Vector3(foot.x, foot.y, Lift), direction.normalized);
        }

        public SpellEventKind CollectContacts(WorldSpellCast world, SpellInstance part, in SpellFrame next,
            List<SpellContact> results)
        {
            Vector3 from = part.Frame.Position, to = next.Position;
            AbilityCapsule first = Front(from, part.Frame.Forward, HalfWidth * part.Frame.Size.x);
            AbilityCapsule last = Front(to, next.Forward, HalfWidth * next.Size.x);
            Predicate<WorldTile> open = tile => IsOpen(tile) && world.Allows(tile.posV3);
            float block = FindGroundBlock(World.world, open, first, last, next.Forward,
                out Vector3 surface, out Vector2 away, out _);
            SpellEventKind blockedBy = SpellEventKind.Obstacle;
            Kingdom kingdom = world.AttackKingdom ?? world.Caster.kingdom;
            if (ConstructedAbilityService.TryClipCrossBlades(first, last, kingdom, world.Caster.id,
                    out float wardAt, out Vector3 ward) && wardAt < block)
            {
                block = wardAt;
                surface = ward;
                away = -next.Forward;
                blockedBy = SpellEventKind.Blocked;
            }
            if (block <= 1f) results.Add(new SpellContact(block, new SpellEvent(blockedBy, surface, direction: -away)));

            PathState state = states.GetValue(part, static _ => new());
            Vector2 centre = (from + to) * .5f;
            var enemies = new CombatTargeting.CastEnemies(world.Caster.id, kingdom, part.Step.TargetId);
            CombatTargeting.CaptureBodies(centre, Vector2.Distance(from, to) * .5f + 1.2f, enemies, excluded, state.Bodies);
            foreach (var body in state.Bodies)
            {
                if (!state.Previous.TryGetValue(body.Id, out var before)) before = body.Boundary;
                if (!AbilityPairSweep.FindWithin(first, last, before, body.Boundary, 0f, 1f, block,
                        out float at, out Vector3 touch, out _) || !world.Allows(touch)) continue;
                Vector3 head = Vector3.Lerp(from, to, at);
                Vector3 foot = Vector3.Lerp(before.A, body.Boundary.A, at);
                Vector3 sidePoint = new(foot.x, foot.y, head.z);
                if (FindGroundBlock(World.world, open, Front(head, next.Forward, 0f),
                        Front(sidePoint, next.Forward, 0f), next.Forward, out _, out _, out _) <= 1f) continue;
                results.Add(new SpellContact(at, new SpellEvent(SpellEventKind.Actor, touch, body.Id, direction: next.Forward)));
            }
            state.Previous.Clear();
            foreach (var body in state.Bodies) state.Previous[body.Id] = body.Boundary;
            return SpellEventKind.None;
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, new Vector3(.035f * frame.Size.y, HalfWidth * frame.Size.x, .035f * frame.Size.z),
                frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame).Prepare(frame.Position, frame.Progress);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame).Fly(frame.Position, TravelDistance(frame));
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if ((result.Kind & (Stops | SpellEventKind.Expired)) == 0 || brush is not WorldSpellBrush world) return;
            SearThreadDrawing art = Art(world, frame);
            Vector3 head = frame.Position, touch = result.Point;
            float distance = TravelDistance(frame);
            Vector2 retreat = -result.DirectionOr(frame.Forward);
            EffectEventKind kind = result.Kind == SpellEventKind.Actor ? EffectEventKind.Contact :
                result.Kind == SpellEventKind.Expired ? EffectEventKind.WorldResult : EffectEventKind.Clash;
            world.KeepArt(frame.Seed, Recovery, age => art.Collapse(head, touch, distance, retreat, kind, age));
        }

        private static float TravelDistance(in SpellFrame frame) =>
            Mathf.Min(frame.Velocity.magnitude * frame.Age, SearThreadCast.Range);

        private static SearThreadDrawing Art(WorldSpellBrush world, in SpellFrame frame)
        {
            Vector2 forward = frame.Forward;
            float width = frame.Size.x;
            var art = world.UseArt(frame.Seed, root => new SearThreadDrawing(root, forward, width, false));
            art.Face(forward);
            return art;
        }
    }
}
