using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.ActorActions;
using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal static class FootJumpV4
{
    private const float HighestStep = 1.2f;
    private const SpellEventKind Stop = SpellEventKind.Interrupted | SpellEventKind.Expired;
    private const SpellEventKind Landing = SpellEventKind.Ground | SpellEventKind.Arrived;

    internal static SpellRecipe Stone { get; } = new(new JumpShape(false))
    {
        Origin = AtFoot,
        Windup = StoneHopCast.Windup,
        Trajectory = StoneArc,
        Duration = .36f,
        DurationByStep = static step => StoneHopCast.TimeFor(Vector2.Distance(step.Origin, step.Aim)),
        AfterTravel = StoneHopCast.Recovery + StoneHopCast.BlockedFall,
        Contact = new ContactRule(Landing | SpellEventKind.Obstacle | Stop, Stop),
    };

    internal static SpellRecipe Thunder { get; } = new(new JumpShape(true))
    {
        Origin = AtFoot,
        Windup = ThunderStompCast.Windup,
        Trajectory = SpellTrajectories.ArcToAim(ThunderStompCast.FlightTime, ThunderStompCast.Peak),
        Duration = ThunderStompCast.FlightTime,
        AfterTravel = ThunderStompCast.Recovery,
        Contact = new ContactRule(Landing | Stop, Stop),
        ContactEvents = [new(SpellEventKind.Ground, TouchFeet, emits: SpellEventKind.Actor)],
        Effects = [WorldSpellEffects.Damage(ThunderStompCast.BaseDamage, ElementComposition.Static.Lightning)],
    };

    internal static SpellRecipe Soar(InkPattern ink,Pigment color,float crossing=0,float seconds=.93f,float peak=1.14f)
    {
        var recipe = Stone.Copy(new JumpShape(false,ink,color,crossing));
        recipe.Duration = seconds;
        recipe.DurationByStep = null;
        recipe.Trajectory = SpellTrajectories.ArcToAim(recipe.Duration,Mathf.Min(HighestStep,peak));
        recipe.Windup = .28f;
        return recipe;
    }

    private static Vector3 AtFoot(in CastAim aim, Vector3 slot) => (Vector2)aim.Source;

    private static Vector3 StoneArc(in CastStep step, float time)
    {
        float distance = Vector2.Distance(step.Origin, step.Aim);
        float at = Mathf.Clamp01(time / StoneHopCast.TimeFor(distance));
        return Vector3.Lerp(step.Origin, step.Aim, at) + Vector3.forward * (4f * StoneHopCast.PeakFor(distance) * at * (1f - at));
    }

    private static void TouchFeet(SpellEffectContext effect)
    {
        var cast = (WorldSpellCast)effect.World;
        var drawing = cast.Visuals.FindArt<JumpArt>(effect.Part.Step.Index);
        var jump = drawing?.Control;
        if (jump == null && cast.Local == null) return;
        WorldSpellEffects.ContactGroundCircle(effect, ThunderStompCast.GroundReach, skipSwimming: true, preferSelected: false,
            accepts: actor => !actor.isInAir() && jump.RouteIsOpen(effect.Result.Point, actor.current_position));
    }

    private sealed class JumpShape(bool thunder,InkPattern ink = null,Pigment color = default,float crossing=0) : SpellShape, IWorldSpellPlacement, ISpellTravel, IWorldSpellBody, IWorldSpellMotion, ISpellPartArt, ICombatTravel
    {
        /// <summary>使用本形态的身法画法。</summary>
        public StepKind Step => thunder ? StepKind.Thunder : StepKind.Stone;

        /// <summary>踏击优先落在敌人附近，普通跳跃按落脚位置选用。</summary>
        public CombatTravel Travel => thunder ? new(Minimum: ThunderStompCast.MinRange, Strikes: true) :
            new(Minimum: StoneHopCast.MinRange);

        public void Bind(WorldSpellCast cast, SpellInstance part)
        {
            float peak = part.Recipe.Trajectory(part.Step, part.Duration * .5f).z;
            var control = new JumpControl(cast, part, null, null, thunder, Recovery, peak, crossing>0);
            cast.Visuals.UseArt(part.Step.Index, root => new JumpArt(root, control, thunder, part.Step.Origin,
                part.Step.Aim, part.Step.Forward, cast.Visuals.Seed - part.Step.Index,
                ThunderStompCast.Radius * WorldSpellEffects.GroundScale(part.Recipe.Size), part.Recipe.ArtScale));
        }

        private float Recovery => thunder ? ThunderStompCast.Recovery : StoneHopCast.Recovery;

        public bool CanSchedule(SpellRecipe recipe)
        {
            if (recipe.Count > 1 && recipe.Interval < recipe.Windup + recipe.Duration + recipe.AfterTravel + .02f)
                return false;
            var aim = new CastAim(Vector3.zero, Vector3.right * 1.75f, Vector2.right);
            Vector3 foot = recipe.Origin(aim, aim.Target);
            var step = new CastStep(foot, aim.Target, aim.Forward, 0f, 0, shape: this);
            float duration = recipe.DurationByStep?.Invoke(step) ?? recipe.Duration;
            return foot == Vector3.zero && FindPeak(recipe, step, duration) > 0f;
        }

        private static float FindPeak(SpellRecipe recipe, in CastStep step, float duration)
        {
            if ((recipe.Trajectory(step, 0f) - step.Origin).sqrMagnitude > .0001f ||
                (recipe.Trajectory(step, duration) - step.Aim).sqrMagnitude > .0001f) return 0f;
            float peak = 0f;
            for (int index = 1; index < 12; index++)
            {
                float height = recipe.Trajectory(step, duration * index / 12f).z;
                if (height < 0f || height > HighestStep) return 0f;
                peak = Mathf.Max(peak, height);
            }
            return peak;
        }

        public bool CanPlace(WorldSpellCast world, in CastStep step, in SpellVolume space) =>
            !step.IsFollowUp && step.Origin.z == 0f && (Vector2)step.Origin == world.Caster.current_position;

        public IWorldSpellControl Prepare(SpellInstance part, WorldSpellCast cast)
        {
            Actor actor = cast.Caster;
            if (!StoneHopCast.CanHop(actor) || actor.position_height != 0f) return null;
            Vector2 origin = actor.current_position;
            Vector2 goal = part.Recipe.Count == 1 ? (Vector2)part.Step.Aim :
                origin + (Vector2)(part.Step.Aim - part.Step.Origin);
            Vector2 direction = (goal - origin).normalized;
            ConstructionWorldScope previous = cast.Order.WorldScope;
            var scope = previous == null ? null :
                new ConstructionWorldScope(previous.IsValid, (_, tile) => previous.Allows(cast.WorldAbility, tile));
            var order = new ActiveAbilityTarget(null, goal, worldScope: scope);
            if (!(thunder ? ThunderStompCast.CanReach(actor, order) :
                crossing>0 ? StoneHopCast.CanCross(actor,order,crossing,cast.WorldAbility) : StoneHopCast.CanReach(actor, order))) return null;
            part.MoveOrigin(origin, direction, goal);
            float duration = part.Recipe.DurationByStep?.Invoke(part.Step) ?? part.Duration;
            float peak = FindPeak(part.Recipe, part.Step, duration);
            if (peak <= 0f) return null;

            ActorActionControl stance = ActorActionControl.TryStart(actor.id, controlsHeight: true);
            if (stance == null) return null;
            var control = new JumpControl(cast, part, stance, scope, thunder, Recovery, peak, crossing>0);
            PathFinder.Instance.Cancel(actor);
            actor.stopMovement();
            actor._jump_time = 0f;
            actor.checkFlipAgainstTargetPosition(goal);
            control.Place(origin, 0f);
            float size = part.Recipe.ArtScale;
            int seed = unchecked((int)cast.Id - part.Step.Index);
            float radius = ThunderStompCast.Radius * WorldSpellEffects.GroundScale(part.Recipe.Size);
            cast.Visuals.UseArt(part.Step.Index, root => new JumpArt(root, control, thunder, origin, goal, direction, seed,
                radius, size));
            return control;
        }

        public Vector3 PositionAt(WorldSpellCast cast, SpellInstance part, float age, Vector3 planned) =>
            cast.Visuals.FindArt<JumpArt>(part.Step.Index)?.Control.BlockedPosition(age) ?? planned;

        public override SpellVolume Measure(in SpellFrame frame) =>
            WorldSpellEffects.GroundVolume(frame, thunder ? ThunderStompCast.Radius : .20f);

        private bool Paint(in SpellFrame frame,ISpellBrush brush,float fade)
        {
            if (ink == null || brush is not WorldSpellBrush world) return false;
            float size = frame.DetailScale;
            var pose = new InkPose(InkPose.Project(frame.Position),frame.Forward,frame.Side*size,
                frame.Age,frame.Progress,size,frame.Seed,working:fade);
            world.Paint(ink,pose,color,size*3+2);
            return true;
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (Paint(frame,brush,frame.Progress)) return;
            if (brush is WorldSpellBrush world) world.ContinueArt<JumpArt>(frame.Seed)?.Approach(frame.Progress, -1f);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (Paint(frame,brush,1-Mathf.Clamp01(frame.LandedAge*6))) return;
            if (brush is WorldSpellBrush world && world.FindArt<JumpArt>(frame.Seed) is { Control.Landed: false })
                world.ContinueArt<JumpArt>(frame.Seed).Approach(1f, frame.Age);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (ink != null || result.Kind != SpellEventKind.Ground || brush is not WorldSpellBrush world ||
                world.FindArt<JumpArt>(frame.Seed) is not { } art) return;
            Vector2 point = result.Point;
            world.KeepArt(frame.Seed, art.Linger, age => art.Land(point, age));
        }
    }

    private sealed class JumpControl(WorldSpellCast cast, SpellInstance part, ActorActionControl stance,
        ConstructionWorldScope scope, bool thunder, float recovery, float peak, bool water) : IWorldSpellControl
    {
        internal Actor Actor { get; } = cast.Caster;
        private Vector3 foot = part.Step.Origin;
        private Vector2 safe = part.Step.Origin;
        internal Vector3 Foot { get => cast.LocalCaster?.Foot ?? foot; private set => foot = value; }
        internal float Windup => part.Recipe.Windup;
        internal float Peak { get; } = peak;
        internal Vector2 Direction => part.Step.Forward;
        private readonly ActorData identity = cast.Caster?.data;
        private readonly MapBox map = World.world;
        private float blockedAt = -1f, blockedHeight, landedAt = -1f;
        internal bool Blocked => blockedAt >= 0f;
        internal bool Landed => landedAt >= 0f;
        internal float LandedAt => landedAt;

        private bool OwnsPose => map == World.world && stance?.IsHeld == true && Actor.data == identity &&
            Actor.current_position.Equals((Vector2)Foot) && Actor.position_height == Foot.z;

        private bool CanContinue() => OwnsPose && StoneHopCast.CanHop(Actor) && scope?.IsValid() != false;

        public bool CanRelease() => CanContinue() && RouteIsOpen(Foot, part.Step.Aim) &&
            (!water || StoneHopCast.LandingAllowed(Actor,map,part.Step.Aim,scope));

        internal bool RouteIsOpen(Vector2 from, Vector2 to) => thunder
            ? ThunderStompCast.RouteIsOpen(Actor, map, from, to, scope)
            : StoneHopCast.RouteIsOpen(Actor, map, from, to, scope,water);

        internal Vector3? BlockedPosition(float age)
        {
            if (!Blocked) return null;
            float fall = Mathf.Clamp01((age - blockedAt) / StoneHopCast.BlockedFall);
            return new Vector3(Foot.x, Foot.y, blockedHeight * (1f - fall * fall));
        }

        public void CollectContacts(in SpellFrame next, List<SpellContact> contacts, WorldSpellBrush brush)
        {
            if (!CanContinue())
            {
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, SpatialActorPose.Foot(Actor))));
                return;
            }
            if (Landed)
            {
                if (next.Age - landedAt >= recovery)
                    contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Expired, Foot)));
                return;
            }
            if (!Blocked && !RouteIsOpen(Foot, next.Position))
            {
                if (thunder || Foot.z <= 0f || !StoneHopCast.LandingAllowed(Actor, map, Foot, scope))
                    contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, Foot)));
                else
                {
                    blockedAt = next.Age;
                    blockedHeight = Foot.z;
                    contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Obstacle, Foot)));
                }
                return;
            }
            Vector3 point = next.Position;
            bool dropped = Blocked && point.z <= .001f;
            bool arrived = !Blocked && point.z <= .001f && ((Vector2)(point - part.Step.Aim)).sqrMagnitude <= .00001f;
            if ((dropped || water && arrived) && !StoneHopCast.LandingAllowed(Actor, map, point, scope))
            {
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, Foot)));
                return;
            }
            if (water && StoneHopCast.LandingAllowed(Actor,map,point,scope)) safe=point;
            Place(point, dropped || arrived ? 0f : point.z);
            if (!dropped && !arrived) return;
            landedAt = next.Age;
            contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Ground, Foot, direction: Direction)));
            if (arrived)
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Arrived, Foot, Actor.id,
                    Vector2.Distance(part.Step.Origin, Foot), Direction)));
        }

        internal void Place(Vector2 point, float height)
        {
            Actor.current_position = point;
            Actor.position_height = height;
            Foot = new Vector3(point.x, point.y, height);
            WorldTile tile = map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
            if (Actor.current_tile != tile) Actor.setCurrentTile(tile);
            Actor.dirty_current_tile = true;
            Actor.move_jump_offset = Vector2.zero;
            Actor.checkIsInLiquid();
            Actor.updatePos();
        }

        public void Dispose()
        {
            if (Foot.z > 0f && OwnsPose && StoneHopCast.CanHop(Actor))
            {
                bool retreat=water && !StoneHopCast.LandingAllowed(Actor,map,Foot,scope) &&
                    StoneHopCast.LandingAllowed(Actor,map,safe,scope);
                Place(retreat?safe:(Vector2)Foot,0f);
            }
            stance.Dispose();
        }
    }

    private sealed class JumpArt(Transform root, JumpControl control, bool thunder, Vector2 origin, Vector2 goal,
        Vector2 direction, int seed, float radius, float size) : IDisposable
    {
        private readonly ThunderStompDrawing thunderArt = thunder
            ? new ThunderStompDrawing(root, origin, goal, direction, seed, radius, new SpellAppearance(size, 0f)) : null;
        private readonly StoneHopDrawing stone = thunder
            ? null : new StoneHopDrawing(root, origin, goal, direction, seed, new SpellAppearance(size, 0f));
        internal JumpControl Control { get; } = control;
        internal float Linger => thunder ? size > 1f ? ThunderStompCast.GrandFade : ThunderStompCast.Fade : StoneHopCast.Recovery;

        internal void Approach(float load, float age)
        {
            Vector3 foot = Control.Foot;
            Vector3 hand = Control.Actor == null ? foot + Vector3.forward * .55f : SpatialActorPose.Hand(Control.Actor, direction, .17f);
            thunderArt?.Approach(foot, foot.z, hand, load, age);
            float time = age < 0f ? load * Control.Windup : age + Control.Windup;
            stone?.Draw(foot, Control.Actor?.actor_scale ?? 1f, time, age < 0f ? -1f : Control.Windup, -1f,
                Control.Blocked, foot.z, Control.Peak);
        }

        internal void Land(Vector2 point, float age)
        {
            thunderArt?.Impact(point, age);
            float at = Control.Windup + Control.LandedAt;
            stone?.Draw(point, Control.Actor?.actor_scale ?? 1f, at + age, Control.Windup, at, Control.Blocked, 0f, Control.Peak);
        }

        public void Dispose()
        {
            thunderArt?.Dispose();
            stone?.Dispose();
        }
    }
}
