using Cultiway.Core.Visuals.ActorActions;
using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.Combat.Tactical;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal static class GroundStepV4
{
    private const SpellEventKind Stops = SpellEventKind.Arrived | SpellEventKind.Interrupted | SpellEventKind.Obstacle;
    private enum StepKind { Retreat, Shade, Wind, Void, Grapple }
    private const float AnchorDelay = GrappleStepCast.CastTime + GrappleStepCast.TightenTime;
    private const float GrappleTravel = AnchorDelay + GrappleStepCast.StepTime;

    internal static SpellRecipe Retreat { get; } =
        Build(StepKind.Retreat, WindRetreatCast.Windup, WindRetreatCast.Travel, RetreatPath);
    internal static SpellRecipe Shade { get; } =
        Build(StepKind.Shade, SideShadeStepCast.Windup, SideShadeStepCast.Travel, ShadePath);
    internal static SpellRecipe Wind { get; } =
        Build(StepKind.Wind, WindStepCast.Windup, WindStepCast.Travel, WindPath, WindStepCast.Settle);
    internal static SpellRecipe Void { get; } =
        Build(StepKind.Void, VoidStepCast.Windup, .01f, SpellTrajectories.ToAim(.01f));
    internal static SpellRecipe Grapple { get; } =
        Build(StepKind.Grapple, GrappleStepCast.Windup, GrappleTravel, GrapplePath, GrappleStepCast.RecoverTime);

    private static SpellRecipe Build(StepKind kind, float windup, float duration, TrajectoryRule path, float recovery = 0f) =>
        new(new StepShape(kind, windup))
        {
            Origin = AtFeet,
            Trajectory = path,
            Windup = windup,
            Duration = duration,
            AfterTravel = recovery,
            Contact = new ContactRule(kind == StepKind.Grapple ? Stops | SpellEventKind.Ground : Stops,
                recovery > 0f ? Stops & ~SpellEventKind.Arrived : Stops),
        };

    /// <summary>只看配方是否沿一条实际斜影步路线行进。</summary>
    internal static bool IsSingleShadeStep(SpellRecipe recipe) => recipe?.Shape == Shade.Shape && recipe.Count == 1;

    /// <summary>将已选站位换成本步法的选点。侧步和退步的固定落点必须能拉近与目标站位的距离。</summary>
    internal static bool TryAimMovement(Actor actor, SpellRecipe recipe, Vector2 goal, out Vector2 aim)
    {
        aim = default;
        if (recipe == null || recipe.Count != 1 && recipe.Arrangement?.Mode != SpellArrangementMode.Route) return false;
        Vector2 foot = actor.current_position, offset = goal - foot;
        if (recipe.Shape == Wind.Shape)
        {
            aim = foot + Vector2.ClampMagnitude(offset, WindStepCast.Range);
            return true;
        }
        if (recipe.Shape == Shade.Shape && Mathf.Abs(offset.y) > Mathf.Abs(offset.x))
        {
            Vector2 step = Vector2.up * (Mathf.Sign(offset.y) * SideShadeStepCast.StepDistance * recipe.Size.y);
            aim = foot + step;
            return (offset - step).sqrMagnitude < offset.sqrMagnitude;
        }
        if (recipe.Shape != Retreat.Shape || actor.attack_target is not Actor enemy) return false;
        Vector2 forward = (enemy.current_position - foot).normalized;
        Vector2 retreat = -forward * (WindRetreatCast.RetreatDistance * recipe.Size.y);
        aim = foot + forward;
        return (offset - retreat).sqrMagnitude < offset.sqrMagnitude;
    }

    /// <summary>从人物真实脚点试两侧。沿原步法取样实际进度，只考虑能走出已亮路径的方向。</summary>
    internal static bool TryAimShade(Actor actor, SpellRecipe recipe, CombatExchange window, double now, out Vector2 aim)
    {
        aim = default;
        if (now + recipe.Windup >= window.Until) return false;
        Vector2 start = actor.current_position;
        float distance = SideShadeStepCast.StepDistance * recipe.Size.y;
        float lead = Mathf.Clamp((float)(window.ActiveFrom - now) - recipe.Windup, 0f, recipe.Duration);
        // 两边同样可行时不偏爱地图上的某一侧。优先能在第一下生效前走出的路线。
        Vector2 side = Randy.randomBool() ? Vector2.up : Vector2.down;
        bool found = false;
        for (int i = 0; i < 2; i++, side = -side)
        {
            Vector2 goal = start + side * distance;
            var order = new ActiveAbilityTarget(null, goal, attackKingdom: actor.kingdom);
            if (!SideShadeStepCast.TryAim(actor, start, order, out var heading, out var ground) ||
                !WindStepCast.GroundStepPathIsOpen(actor, World.world, start, goal, ground, SideShadeStepCast.AbilityId) ||
                window.InPath(goal)) continue;
            var step = new CastStep(start, goal, heading, 0f, 0, shape: recipe.Shape);
            if (!found) { found = true; aim = goal; }
            if (window.InPath(recipe.Trajectory(step, lead))) continue;
            aim = goal;
            return true;
        }
        return found;
    }

    private static Vector3 AtFeet(in CastAim aim, Vector3 slot) => (Vector2)aim.Source;

    private static Vector3 RetreatPath(in CastStep step, float time)
    {
        float progress = Mathf.Clamp01(time / WindRetreatCast.Travel);
        return Vector3.Lerp(step.Origin, step.Aim, progress * (2f - progress));
    }

    private static Vector3 ShadePath(in CastStep step, float time) =>
        Vector3.Lerp(step.Origin, step.Aim, Mathf.SmoothStep(0f, 1f, time / SideShadeStepCast.Travel));

    private static Vector3 WindPath(in CastStep step, float time) =>
        Vector3.Lerp(step.Origin, step.Aim, Mathf.SmoothStep(0f, 1f, time / WindStepCast.Travel));

    private static Vector3 GrapplePath(in CastStep step, float time) =>
        Vector3.Lerp(step.Origin, step.Aim, Mathf.SmoothStep(0f, 1f, time / GrappleTravel));

    private sealed class StepShape(StepKind kind, float windup) : SpellShape, IWorldSpellPlacement, IWorldSpellBody,
        ISceneMotion, IWorldSpellRoute
    {
        /// <summary>可以以实际落脚为起点继续瞄准下一处地面。</summary>
        public bool ContinuesFromArrival => kind is StepKind.Wind or StepKind.Void;

        /// <summary>原来的站姿、距离和地面规则也用于新编排。</summary>
        public bool CanTraverse(Actor actor, Vector2 from, in ActiveAbilityTarget target, string ability) =>
            kind == StepKind.Void ? VoidStepCast.CanTraverse(actor, from, target, ability) :
                WindStepCast.CanTraverse(actor, from, target, ability);

        public bool CanSchedule(SpellRecipe recipe)
        {
            if (kind == StepKind.Grapple && recipe.Duration <= AnchorDelay) return false;
            if (recipe.Count > 1 && recipe.Interval < recipe.Windup + recipe.Duration + recipe.AfterTravel + .025f)
                return false;
            var aim = new CastAim(Vector3.zero, Vector3.right, Vector2.right);
            Vector3 origin = recipe.Origin(aim, aim.Target);
            var step = new CastStep(origin, aim.Target, aim.Forward, 0f, 0, shape: this);
            return origin == Vector3.zero && FitsFootRoute(recipe, step, recipe.Duration);
        }

        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume) =>
            step.Origin.z == 0f && (Vector2)step.Origin == cast.Caster.current_position;

        public Vector3 PositionAt(WorldSpellCast cast, SpellInstance part, float age, Vector3 planned) =>
            kind == StepKind.Grapple ? part.Recipe.Trajectory(part.Step,
                part.Duration * Mathf.InverseLerp(AnchorDelay, part.Duration, age)) : planned;

        public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
        {
            Actor actor = cast.Caster;
            if (!Stable(actor, kind)) return null;
            Vector2 foot = actor.current_position, heading;
            ConstructionWorldScope ground;
            ConstructionWorldScope permitted = cast.Order.WorldScope;
            var mapped = permitted == null ? null : new ConstructionWorldScope(permitted.IsValid,
                (_, tile) => permitted.Allows(cast.WorldAbility, tile));
            var order = new ActiveAbilityTarget(null, part.Step.Aim, worldScope: mapped);
            Vector2 goal = part.Step.Aim, direction;
            if (kind is StepKind.Wind or StepKind.Void or StepKind.Grapple)
            {
                bool valid = kind switch
                {
                    StepKind.Void => VoidStepCast.CanTraverse(actor, foot, order, cast.WorldAbility),
                    StepKind.Grapple => GrappleStepCast.CanTraverse(actor, foot, order, cast.WorldAbility),
                    _ => WindStepCast.CanTraverse(actor, foot, order, cast.WorldAbility),
                };
                if (!valid) return null;
                heading = direction = (goal - foot).normalized;
                ground = mapped;
            }
            else
            {
                bool valid = kind == StepKind.Retreat ? WindRetreatCast.TryAim(actor, order, out heading, out ground) :
                    SideShadeStepCast.TryAim(actor, foot, order, out heading, out ground);
                if (!valid) return null;
                direction = kind == StepKind.Retreat ? -heading : heading;
                float distance = kind == StepKind.Retreat ? WindRetreatCast.RetreatDistance : SideShadeStepCast.StepDistance;
                goal = foot + direction * (distance * part.Recipe.Size.y);
            }
            part.MoveOrigin(foot, direction, (Vector3)goal);
            if (!FitsFootRoute(part.Recipe, part.Step, part.Duration)) return null;

            bool right = kind != StepKind.Shade && Mathf.Abs(heading.x) > .01f ? heading.x > 0f : actor.flip;
            Vector2 facing = kind == StepKind.Shade ? right ? Vector2.right : Vector2.left : heading;
            ActorActionControl stance = ActorActionControl.TryStart(actor.id);
            if (stance == null) return null;
            PathFinder.Instance.Cancel(actor);
            actor.stopMovement();
            actor.setPossessedMovement(false);
            actor._jump_time = 0f;
            if (kind == StepKind.Void)
            {
                actor.move_jump_offset = Vector2.zero;
                actor.checkFlipAgainstTargetPosition(goal);
                actor.updatePos();
            }
            float size = part.Recipe.VisualScale;
            cast.Visuals.UseArt(part.Step.Index, root =>
                new StepArt(root, kind, foot, heading, goal, unchecked((int)cast.Id - part.Step.Index), size,
                    kind == StepKind.Grapple ? SpatialActorPose.Height(actor) : 0f));
            return new FootControl(cast, part, stance, right, kind, heading, ground);
        }

        private static bool FitsFootRoute(SpellRecipe recipe, in CastStep step, float duration)
        {
            if ((recipe.Trajectory(step, 0f) - step.Origin).sqrMagnitude > .0001f ||
                (recipe.Trajectory(step, duration) - step.Aim).sqrMagnitude > .0001f)
                return false;
            for (int index = 1; index < 12; index++)
                if (Mathf.Abs(recipe.Trajectory(step, duration * index / 12f).z) > .001f)
                    return false;
            return true;
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.Scale(new Vector3(.16f, .16f, .035f), frame.Size), frame.Forward, false);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush { Cast.Local: not null } local)
            {
                var start = frame.Position;
                var aim = frame.Aim;
                var heading = frame.Forward;
                int seed = local.Seed - frame.Seed;
                local.UseArt(frame.Seed, root => new StepArt(root, kind, start, heading, aim, seed, 1f, 1f));
            }
            if (brush is WorldSpellBrush world)
                world.ContinueArt<StepArt>(frame.Seed)?.Draw(frame.Position, frame.Progress, 0f,
                    frame.Progress * windup);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world && frame.LandedAge < 0f)
                world.ContinueArt<StepArt>(frame.Seed)?.Draw(frame.Position, 1f, frame.Progress, frame.Age + windup);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if ((result.Kind & Stops) == 0 || brush is not WorldSpellBrush world ||
                world.FindArt<StepArt>(frame.Seed) is not { } art) return;
            double now = world.Cast.Local?.Time ?? World.world.getCurWorldTime();
            bool arrived = result.Kind == SpellEventKind.Arrived;
            art.Stop(result.Point, now, arrived ? 1f : frame.Progress, frame.Age + windup, arrived);
            world.KeepArt(frame.Seed, art.Linger, age => art.DrawTail(now + age));
        }
    }

    private static bool Stable(Actor actor, StepKind kind) => kind == StepKind.Void ? VoidStepCast.CanStand(actor) :
        WindStepCast.CanStartGroundStep(actor) && !ConstructedActorImpulse.Owns(actor);

    private sealed class FootControl(WorldSpellCast cast, SpellInstance part, ActorActionControl stance,
        bool right, StepKind kind, Vector2 heading, ConstructionWorldScope ground) : IWorldSpellControl
    {
        private readonly Actor actor = cast.Caster;
        private readonly ActorData identity = cast.Caster.data;
        private Vector2 foot = part.Step.Origin;
        private readonly MapBox map = World.world;
        private float settledAt = -1f;
        private bool pinned;

        private bool OwnsFoot => map == World.world && stance.IsHeld && actor.data == identity &&
            Stable(actor, kind) && actor.current_position.Equals(foot) && ground?.IsValid() != false;

        public bool CanRelease() => OwnsFoot && Open(foot);

        private bool Open(Vector2 point) => kind == StepKind.Void
            ? VoidStepCast.RouteIsOpen(actor, map, foot, point, ground, cast.WorldAbility)
            : WindStepCast.GroundStepPathIsOpen(actor, map, foot, point, ground, cast.WorldAbility);

        public void CollectContacts(in SpellFrame next, List<SpellContact> contacts, WorldSpellBrush brush)
        {
            if (!OwnsFoot || Mathf.Abs(next.Position.z) > .001f)
            {
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, actor.current_position)));
                return;
            }
            if (settledAt >= 0f) return;
            if (kind == StepKind.Grapple)
            {
                if (!Open(part.Step.Aim))
                {
                    contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Obstacle, foot, actor.id)));
                    return;
                }
                if (!pinned && next.Age >= GrappleStepCast.CastTime)
                {
                    pinned = true;
                    contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Ground, part.Step.Aim,
                        direction: heading)));
                }
                if (next.Age < AnchorDelay) return;
            }
            Vector2 goal = next.Position;
            bool open = Open(goal);
            if (kind == StepKind.Void)
            {
                if (!open)
                    contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Obstacle, foot, actor.id)));
                else if (next.Progress >= 1f)
                {
                    Place(goal);
                    contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Arrived, foot, actor.id,
                        Vector2.Distance(foot, part.Step.Origin), part.Step.Forward)));
                }
                return;
            }
            if (!open)
            {
                Vector2 lower = foot, upper = goal;
                for (int attempt = 0; attempt < 7; attempt++)
                {
                    Vector2 middle = (lower + upper) * .5f;
                    if (Open(middle)) lower = middle;
                    else upper = middle;
                }
                goal = lower;
            }
            Place(goal);
            if (!open || next.Progress >= 1f)
            {
                if (open) settledAt = part.Recipe.Windup + next.Age;
                contacts.Add(new SpellContact(1f, new SpellEvent(open ? SpellEventKind.Arrived : SpellEventKind.Obstacle,
                    foot, actor.id, Vector2.Distance(foot, part.Step.Origin), part.Step.Forward)));
            }
        }

        private void Place(Vector2 point)
        {
            if (actor.asset.can_flip)
            {
                actor.setFlip(right);
                actor.updateFlipRotation(.3f);
            }
            foot = actor.current_position = point;
            WorldTile tile = map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
            if (actor.current_tile != tile) actor.setCurrentTile(tile);
            actor.dirty_current_tile = true;
            actor.move_jump_offset = Vector2.zero;
            actor.checkIsInLiquid();
            actor.updatePos();
        }

        public void Dispose() => stance.Dispose();
    }

    private sealed class StepArt(Transform root, StepKind kind, Vector2 foot, Vector2 heading, Vector2 goal,
        int seed, float size, float height) : IDisposable
    {
        private readonly WindRetreatDrawing wings = kind == StepKind.Retreat
            ? new WindRetreatDrawing(root, foot, heading, Vector2.Distance(foot, goal), seed, new SpellAppearance(size, 0f)) : null;
        private readonly SideShadeStepDrawing shades = kind == StepKind.Shade
            ? new SideShadeStepDrawing(root, foot, heading, new SpellAppearance(size, 0f)) : null;
        private readonly WindStepDrawing sails = kind == StepKind.Wind
            ? new WindStepDrawing(root, foot, goal, heading, new SpellAppearance(size, 0f)) : null;
        private readonly VoidStepDrawing voidStep = kind == StepKind.Void
            ? new VoidStepDrawing(root, foot, heading, seed) : null;
        private readonly VoidStepGrandDrawing voidGrand = kind == StepKind.Void && size > 1f
            ? new VoidStepGrandDrawing(root, foot, goal, new SpellAppearance(size, 0f)) : null;
        private readonly GrappleStepDrawing rope = kind == StepKind.Grapple
            ? new GrappleStepDrawing(root, foot, goal, heading, height, new SpellAppearance(size, 0f)) : null;
        private Vector2 landed;
        private double landedAt;
        private float windClock;
        private bool voidArrived, grappleArrived;
        internal float Linger => kind switch
        {
            StepKind.Retreat => size > 1f ? WindRetreatDrawing.HighWingTail : WindRetreatDrawing.Tail,
            StepKind.Shade => size > 1f ? SideShadeStepDrawing.GrandTail : SideShadeStepDrawing.Tail,
            StepKind.Void => voidArrived ? voidGrand != null ? VoidStepGrandDrawing.Lifetime : VoidStepDrawing.Tail : 0f,
            StepKind.Grapple => grappleArrived ? GrappleStepCast.RecoverTime : 0f,
            _ => WindStepCast.Settle,
        };

        internal void Draw(Vector2 point, float load, float progress, float time)
        {
            wings?.DrawWings(load, progress, time);
            if (progress > 0f || size > 1f) shades?.DrawTrail(point, Mathf.Max(0f, time - SideShadeStepCast.Windup));
            sails?.Wake(point, time, -1f, progress);
            sails?.Grand(point, time, -1f);
            voidStep?.DrawOrigin(load, 0f);
            voidGrand?.Gather(load);
            float ropeAge = time - GrappleStepCast.Windup;
            float pin = ropeAge - GrappleStepCast.CastTime;
            rope?.Draw(point, load, ropeAge < 0f ? -1f : Mathf.Clamp01(ropeAge / GrappleStepCast.CastTime),
                pin, Mathf.Clamp01(pin / GrappleStepCast.TightenTime), -1f, time);
        }

        internal void Stop(Vector2 point, double now, float progress, float time, bool arrived)
        {
            wings?.Settle(point, now, progress, time);
            shades?.Settle(point, now, Mathf.Max(0f, time - SideShadeStepCast.Windup));
            landed = point;
            landedAt = now;
            windClock = time;
            grappleArrived = rope != null && arrived;
            if (voidStep != null && arrived)
            {
                voidArrived = true;
                voidStep.Arrive(point, now);
                voidGrand?.Arrive(point, now);
            }
        }

        internal void DrawTail(double now)
        {
            wings?.Update(now);
            shades?.Update(now);
            wings?.Draw(null);
            shades?.Draw(null);
            float time = windClock + (float)(now - landedAt);
            sails?.Wake(landed, time, windClock, 1f);
            sails?.Grand(landed, time, windClock);
            rope?.Draw(landed, 1f, 1f, time - GrappleStepCast.Windup - GrappleStepCast.CastTime,
                1f, Mathf.Clamp01((time - windClock) / GrappleStepCast.RecoverTime), time);
            if (voidArrived)
            {
                voidStep.Update(now);
                voidGrand?.Update(now);
                voidStep.Draw(null);
                voidGrand?.Draw(null);
            }
        }

        public void Dispose()
        {
            wings?.Dispose();
            shades?.Dispose();
            sails?.Dispose();
            voidStep?.Dispose();
            voidGrand?.Dispose();
            rope?.Dispose();
        }
    }
}
