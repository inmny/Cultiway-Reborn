using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.SkillLibV4;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal static class SnuffGleamV4
{
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Interrupted;
    private static readonly ConditionalWeakTable<WorldSpellCast, Dictionary<int, Target>> targets = new();
    private static readonly EffectRule clearBoost = new(SpellEventKind.Actor, RemoveBoost,
        SpellRepeat.OncePerPart, emits: SpellEventKind.StatusCleared);

    internal static SpellRecipe Recipe { get; } = new(new RibbonShape())
    {
        Origin = AtHand,
        Windup = SnuffGleamCast.Gather,
        Trajectory = SpellTrajectories.ToAim(SnuffGleamCast.Travel),
        Duration = SnuffGleamCast.Travel,
        Contact = new ContactRule(Stops, Stops),
        Effects = [clearBoost],
    };

    internal static bool CanReach(Actor caster, ActiveAbilityTarget request) =>
        request.Object is Actor actor && SnuffGleamCast.CanReach(caster, actor, request);

    private static Vector3 AtHand(in CastAim aim, Vector3 slot) => aim.Source + Vector3.forward * .48f;

    private static void RemoveBoost(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        Target target = Find(world, context.Part.Step.Index);
        if (target?.HoldsBoost(world) != true || !world.Allows(context.Result.Point)) return;
        target.Actor.finishStatusEffect(SnuffGleamCast.BoostId);
        if (target.Boost.is_finished)
            context.Emit(new SpellEvent(SpellEventKind.StatusCleared, context.Result.Point, target.Actor.id,
                1f, context.Result.Direction));
    }

    private static ActiveAbilityTarget AimAt(WorldSpellCast world, Actor actor) => new(actor, actor.current_position,
        attackKingdom: world.AttackKingdom, worldScope: world.Order.WorldScope);

    private static Target Find(WorldSpellCast world, int index) =>
        targets.TryGetValue(world, out var cast) && cast.TryGetValue(index, out Target target) ? target : null;

    private sealed class Target(Actor actor, Status boost)
    {
        private readonly ActorData identity = actor.data;
        private readonly StatusData boostData = boost?.data;
        private readonly double deadline = World.world.getCurWorldTime() + (boost?.getRemainingTime() ?? 0d);
        internal Actor Actor { get; } = actor;
        internal Status Boost { get; } = boost;
        internal AbilityCapsule Body = SnuffGleamCast.UpperBody(actor);
        internal Vector2 SourceOffset;

        internal bool CanReach(WorldSpellCast world) => Actor.data == identity &&
            SnuffGleamCast.CanReach(world.Caster, Actor, AimAt(world, Actor));

        internal bool HoldsBoost(WorldSpellCast world) => CanReach(world) && Boost != null &&
            ReferenceEquals(Boost.data, boostData) &&
            ReferenceEquals(SnuffGleamCast.SelectBoost(world.Caster, AimAt(world, Actor)), Boost) &&
            Math.Abs(World.world.getCurWorldTime() + Boost.getRemainingTime() - deadline) < .000001d;
    }

    private sealed class RibbonShape : SpellShape, IWorldSpellPlacement, IWorldSpellLaunch, IWorldSpellContacts
    {
        private static Target Track(WorldSpellCast world, in CastStep step)
        {
            var cast = targets.GetValue(world, static _ => new());
            if (cast.TryGetValue(step.Index, out Target existing)) return existing;
            Actor candidate = WorldSpellEffects.ActorAtSlot(step,
                actor => SnuffGleamCast.CanReach(world.Caster, actor, AimAt(world, actor)));
            if (candidate == null) return null;
            var target = new Target(candidate, SnuffGleamCast.SelectBoost(world.Caster, AimAt(world, candidate)));
            cast.Add(step.Index, target);
            return target;
        }

        public bool CanPlace(WorldSpellCast world, in CastStep step, in SpellVolume volume) =>
            Track(world, step)?.CanReach(world) != false;

        public void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            Target target = Track(world, part.Step);
            if (target?.CanReach(world) != true) return;
            target.Body = SnuffGleamCast.UpperBody(target.Actor);
            target.SourceOffset = world.Caster.move_jump_offset + world.Caster.shake_offset;
            var step = part.Step;
            bool nativeOrigin = part.Recipe.Origin == (OriginRule)AtHand && !part.IsFollowUp;
            Vector3 aim = part.Recipe.Trajectory == Recipe.Trajectory ? (target.Body.A + target.Body.B) * .5f : step.Aim;
            Vector2 delta = (Vector2)aim - world.Caster.current_position;
            Vector2 direction = delta.sqrMagnitude > .0001f ? delta.normalized : step.Forward;
            Vector3 start = nativeOrigin
                ? SpatialActorPose.Hand(world.Caster, direction, Mathf.Min(.24f, delta.magnitude * .22f)) : step.Origin;
            part.MoveOrigin(start, direction, aim, target.Actor.id);
        }

        public SpellEventKind CollectContacts(WorldSpellCast world, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            Target target = Find(world, part.Step.Index);
            if (target?.CanReach(world) == false ||
                target?.Boost != null && part.Recipe.Effects.Contains(clearBoost) && !target.HoldsBoost(world))
            {
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, part.Frame.Position)));
                return SpellEventKind.None;
            }
            AbilityCapsule from = Tip(part.Frame), to = Tip(next);
            float blocked = SnuffGleamCast.FirstBlock(World.world, world.Caster, world.Order, world.WorldAbility,
                from, to, out Vector3 wall, out _);
            if (blocked <= 1f)
                contacts.Add(new SpellContact(blocked, new SpellEvent(SpellEventKind.Obstacle, wall, direction: next.Forward)));
            if (target == null) return SpellEventKind.None;
            AbilityCapsule body = SnuffGleamCast.UpperBody(target.Actor);
            if (AbilityPairSweep.FindWithin(from, to, target.Body, body, 0f, 1f, blocked,
                    out float at, out Vector3 point, out _) && world.Allows(point))
                contacts.Add(new SpellContact(at, new SpellEvent(SpellEventKind.Actor, point, target.Actor.id,
                    direction: next.Forward)));
            target.Body = body;
            return SpellEventKind.None;
        }

        private static AbilityCapsule Tip(in SpellFrame frame) => new(0, frame.Position, frame.Position,
            SnuffGleamCast.TipRadius * WorldSpellEffects.GroundScale(frame.Size), null);

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, frame.Size * SnuffGleamCast.TipRadius, frame.Forward, true);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame.Seed).Draw(frame.Position, Offset(world.Cast, frame.Seed, 0f),
                    Heading(frame), frame.Progress, 0f, 0f, false, frame.Size);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame.Seed).Draw(frame.Position, Offset(world.Cast, frame.Seed, frame.Progress),
                    Heading(frame), 1f, frame.Progress, 0f, false, frame.Size);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if ((result.Kind & (Stops | SpellEventKind.Expired | SpellEventKind.StatusCleared)) == 0 ||
                brush is not WorldSpellBrush world) return;
            bool cleared = result.Kind == SpellEventKind.StatusCleared;
            Vector3 point = result.Point, size = frame.Size;
            Vector2 forward = Heading(frame), offset = Offset(world.Cast, frame.Seed, frame.Progress);
            float flight = frame.Progress;
            SnuffGleamDrawing drawing = Art(world, frame.Seed);
            world.KeepArt(frame.Seed, SnuffGleamCast.Recover, age => drawing.Draw(point, offset, forward, 1f,
                flight, age / SnuffGleamCast.Recover, cleared, size));
        }

        private static Vector2 Heading(in SpellFrame frame)
        {
            Vector2 projected = (Vector2)frame.Velocity + Vector2.up * frame.Velocity.z;
            return projected.sqrMagnitude > .0001f ? projected.normalized : frame.Forward;
        }

        private static Vector2 Offset(WorldSpellCast world, int seed, float progress)
        {
            Target target = Find(world, seed);
            return target?.CanReach(world) == true ? Vector2.Lerp(target.SourceOffset,
                target.Actor.move_jump_offset + target.Actor.shake_offset, progress) : Vector2.zero;
        }

        private static SnuffGleamDrawing Art(WorldSpellBrush world, int seed) =>
            world.UseArt(seed, static root => new SnuffGleamDrawing(root));
    }
}
