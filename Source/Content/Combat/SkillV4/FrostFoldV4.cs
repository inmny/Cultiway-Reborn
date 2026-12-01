using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>霜折沿原来薄面的范围找第一处脚点，减速与飞行编排分别配置。</summary>
internal static class FrostFoldV4
{
    private const float Flight = FrostFoldCast.SlideUntil - FrostFoldCast.ReleaseAt;
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle;
    private static readonly ConditionalWeakTable<SpellInstance, Feet> feet = new();

    internal static SpellRecipe Recipe { get; } = new(new FoldShape())
    {
        Windup = FrostFoldCast.ReleaseAt,
        Origin = StartFold,
        Trajectory = AdvanceFold,
        Duration = Flight,
        Contact = new ContactRule(Stops, Stops),
        ContactEvents =
        [
            new(SpellEventKind.Expired, WorldSpellEffects.TouchGroundAtEnd, SpellRepeat.OncePerPart, emits: SpellEventKind.Ground),
        ],
        Effects = [new(SpellEventKind.Actor, Slow, SpellRepeat.OncePerPart, emits: SpellEventKind.StatusApplied)],
    };

    private static Vector3 StartFold(in CastAim aim, Vector3 slot) =>
        (Vector3)((Vector2)aim.Source + aim.Forward * FrostFoldCast.Length);

    private static Vector3 AdvanceFold(in CastStep step, float age) =>
        Vector3.Lerp(step.Origin, step.Aim, Mathf.Clamp01(age / Flight));

    private static void Slow(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        SpellEvent hit = context.Result;
        Actor actor = World.world.units.get(hit.Target);
        if (actor?.data == null || !world.Allows(hit.Point) ||
            CombatStatusEffects.TryGetActiveStatus(actor, StatusEffects.Slow, out _)) return;
        var status = CombatStatusEffects.ApplyContactStatus(actor, StatusEffects.Slow, FrostFoldCast.SlowTime,
            world.Caster, world.Caster.GetExtend().GetPowerLevel(), ConstructionStatusApplication.Stack, FrostFoldCast.SlowStats);
        if (!status.IsNull && !status.Tags.Has<TagRecycle>())
            context.Emit(new SpellEvent(SpellEventKind.StatusApplied, hit.Point, hit.Target,
                status.GetComponent<AliveTimeLimit>().value, hit.Direction));
    }

    private sealed class Feet
    {
        internal readonly Dictionary<long, Vector3> Previous = new();
        internal readonly Dictionary<long, Vector3> Current = new();
    }

    private sealed class FoldShape : SpellShape, IWorldSpellLaunch, IWorldSpellBody
    {
        public bool CanSchedule(SpellRecipe recipe) => true;

        public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast world)
        {
            Actor caster = world.Caster;
            BodyControlLease stance = null;
            if (!part.IsFollowUp && part.Recipe.Count == 1 && part.Recipe.Origin == (OriginRule)StartFold)
            {
                stance = BodyControlState.TryAcquire(caster.id, BodyOccupancy.Stance, part.Step.Forward);
                if (stance == null) return null;
                caster.stopMovement();
            }
            return new FoldControl(world, part, stance);
        }

        public void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            if (part.IsFollowUp || part.Recipe.Origin != (OriginRule)StartFold) return;
            Vector2 foot = world.Caster.current_position;
            Vector2 toward = (Vector2)part.Step.Aim - foot;
            Vector2 forward = toward.sqrMagnitude > 1e-6f ? toward.normalized : part.Step.Forward;
            float distance = Mathf.Clamp(toward.magnitude, FrostFoldCast.Length, FrostFoldCast.Range);
            part.MoveOrigin(foot + forward * FrostFoldCast.Length, forward,
                part.Recipe.Trajectory == (TrajectoryRule)AdvanceFold ? (Vector3)(foot + forward * distance) : part.Step.Aim);
        }

        internal static void Sweep(WorldSpellCast world, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            SpellFrame frame = part.Frame;
            AbilityCapsule before = Sheet(frame), after = Sheet(next);
            Kingdom kingdom = world.AttackKingdom ?? world.Caster.kingdom;
            float blocked = FrostFoldCast.ClipSheet(World.world, world.Allows, before, after, kingdom, world.Caster.id,
                out Vector3 wall);
            if (blocked <= 1f)
                contacts.Add(new SpellContact(blocked, new SpellEvent(SpellEventKind.Obstacle, wall, direction: next.Forward)));

            Feet tracked = feet.GetValue(part, static _ => new());
            tracked.Current.Clear();
            Vector2 centre = (frame.Position + next.Position) * .5f;
            float radius = Vector2.Distance(frame.Position, next.Position) * .5f + part.Volume.Reach + 1f;
            var enemies = new CombatTargeting.CastEnemies(world.Caster.id, kingdom, part.Step.TargetId);
            foreach (Actor actor in CombatTargeting.EnemiesAround(centre, radius, enemies))
            {
                if (!FrostFoldCast.IsGrounded(actor) || !world.Allows(actor.current_position)) continue;
                Vector3 last = SpatialActorPose.Foot(actor);
                tracked.Current[actor.id] = last;
                bool prior = tracked.Previous.TryGetValue(actor.id, out Vector3 first);
                if (!prior) first = last;
                if (!AbilityPairSweep.Find(prior ? before : after, after, Mark(first), Mark(last),
                        out float at, out _, out _))
                {
                    if (after.Prism.Pose.Line(last, last, out _, out _) > .00001f) continue;
                    at = 1f;
                }
                if (!prior) at = 1f;
                if (at >= blocked) continue;
                Vector3 touch = Vector3.Lerp(first, last, at);
                contacts.Add(new SpellContact(at, new SpellEvent(SpellEventKind.Actor, touch, actor.id, direction: next.Forward)));
            }
            tracked.Previous.Clear();
            foreach (var sample in tracked.Current) tracked.Previous.Add(sample.Key, sample.Value);
        }

        private static AbilityCapsule Sheet(in SpellFrame frame) => FrostFoldCast.MakeSheet(frame.Position,
            FrostFoldCast.Length * frame.Size.y, frame.Forward, FrostFoldCast.HalfWidth * frame.Size.x, frame.Size.z);

        private static AbilityCapsule Mark(Vector3 foot) => new(0, foot, foot, 0f, null);

        public override SpellVolume Measure(in SpellFrame frame) => new(frame.Position,
            new Vector3(FrostFoldCast.Length * .5f * frame.Size.y, FrostFoldCast.HalfWidth * frame.Size.x, .04f),
            frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            float depth = Mathf.Lerp(FrostFoldCast.FirstDepth, FrostFoldCast.Length, frame.Progress);
            Vector3 front = frame.Position - (Vector3)frame.Forward * (FrostFoldCast.Length - depth);
            Art(world, frame).Draw(Project(front), depth, FrostFoldCast.ReleaseAt * frame.Progress, -1f, default,
                FrostFoldEnding.Empty);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame).Draw(Project(frame.Position), FrostFoldCast.Length,
                    FrostFoldCast.ReleaseAt + Flight * frame.Progress, -1f, default, FrostFoldEnding.Empty);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if ((result.Kind & (Stops | SpellEventKind.Expired)) == 0 || brush is not WorldSpellBrush world) return;
            FrostFoldDrawing art = Art(world, frame);
            Vector2 front = Project(frame.Position), point = Project(result.Point);
            float time = FrostFoldCast.ReleaseAt + frame.Progress * Flight;
            FrostFoldEnding ending = result.Kind == SpellEventKind.Actor ? FrostFoldEnding.Contact :
                result.Kind == SpellEventKind.Obstacle ? FrostFoldEnding.Wall : FrostFoldEnding.Empty;
            world.KeepArt(frame.Seed, FrostFoldDrawing.TailTime, age =>
                art.Draw(front, FrostFoldCast.Length, time + age, time, point, ending));
        }

        private static Vector2 Project(Vector3 point) => (Vector2)point + Vector2.up * point.z;

        private static FrostFoldDrawing Art(WorldSpellBrush world, in SpellFrame frame)
        {
            Vector2 forward = frame.Forward;
            var art = world.UseArt(frame.Seed, root =>
                new FrostFoldDrawing(root, forward, new Vector2(-forward.y, forward.x), FrostFoldCast.HalfWidth, default));
            art.Face(forward, frame.Size);
            return art;
        }
    }

    private sealed class FoldControl(WorldSpellCast world, SpellInstance part, BodyControlLease stance) : IWorldSpellControl
    {
        private readonly Vector2 foot = world.Caster.current_position;

        public bool CanRelease() =>
            (stance == null || stance.IsHeld && FrostFoldCast.IsGrounded(world.Caster) &&
                (world.Caster.current_position - foot).sqrMagnitude <= .16f * .16f) &&
            ((ISpellWorld)world).CanPlace(part.Step, part.Volume);

        public void CollectContacts(in SpellFrame next, List<SpellContact> results, WorldSpellBrush brush)
        {
            if (next.Age >= FrostFoldCast.PoseUntil - FrostFoldCast.ReleaseAt) stance?.Dispose();
            FoldShape.Sweep(world, part, next, results);
        }

        public bool PaintBody(Actor person, SpriteRenderer renderer, float elapsed) =>
            person == world.Caster && stance?.IsHeld == true && FrostFoldCast.PaintFold(person, renderer,
                part.Step.Forward, elapsed - (part.Step.Start - part.Recipe.Windup));

        public void Dispose() => stance?.Dispose();
    }
}
