using Cultiway.Content.Visuals.PixelFx;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.ScourGritCast;

namespace Cultiway.Content.Combat.SkillV4;

internal static class ScourGritV4
{
    private const SpellEventKind Stops = SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Blocked;
    private static readonly ConditionalWeakTable<SpellInstance, GritPass> states = new();

    internal static SpellRecipe Recipe { get; } = new(new GritShape())
    {
        SurfaceBound = true,
        Origin = AtFoot,
        Trajectory = Skim,
        Windup = Windup,
        Duration = ScourGritCast.Range / Speed,
        DurationByStep = DurationAt,
        Contact = new ContactRule(Stops, Stops),
        ContactEvents =
        [
            new(SpellEventKind.Released, RememberPower, SpellRepeat.OncePerPart),
            new(SpellEventKind.Expired, SettleGround, SpellRepeat.OncePerPart, emits: SpellEventKind.Ground),
        ],
        Effects =
        [
            new(SpellEventKind.Actor, BreakArmor, SpellRepeat.OncePerPart, emits: SpellEventKind.StatusApplied) { Meaning = new("Hinder","armor_break",ScourGritCast.BreakDuration) },
        ],
    };

    private static Vector3 AtFoot(in CastAim aim, Vector3 slot) => aim.Source + Vector3.forward * Height;

    private static Vector3 Skim(in CastStep step, float age) =>
        Vector3.MoveTowards(step.Origin, new Vector3(step.Aim.x, step.Aim.y, step.Origin.z), age * Speed);

    private static float DurationAt(CastStep step) => Mathf.Max(.01f, Vector2.Distance(step.Origin, step.Aim) / Speed);

    private static GritPass State(SpellInstance part) => states.GetValue(part, static _ => new());

    private static void RememberPower(SpellEffectContext context) =>
        State(context.Part).Power = ((WorldSpellCast)context.World).CasterPower;

    private static void SettleGround(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        SpellInstance part = context.Part;
        Vector3 point = context.Result.Point;
        bool skims = part.Recipe.Trajectory == (TrajectoryRule)Skim;
        if (skims) point += (Vector3)part.Frame.Forward * State(part).Radius;
        if (point.z > Height + .01f || !cast.Allows(point) ||
            !cast.DryFoot(point, true)) return;
        context.Emit(new SpellEvent(SpellEventKind.Ground, (Vector2)point, direction: part.Frame.Forward));
    }

    private static void BreakArmor(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        var target = new SpellOperations.Recipient(cast, context.Result.Target);
        if (!target.Alive || (target.Body != null ? target.Foot.z > .01f : !WallSparkContact.IsGrounded(World.world, target.Person))) return;
        SpellOperations.Affect(context, "armor_break", ScourGritCast.BreakDuration,
            actor => ApplyBreak(actor, cast.PresentAuthor, State(context.Part).Power));
    }

    private sealed class GritPass
    {
        internal Vector2 Aim;
        internal bool HasLaunch;
        internal readonly List<CombatTargeting.TargetBody> Bodies = new();
        internal readonly Dictionary<long, AbilityCapsule> Prior = new();
        internal readonly HashSet<long> Excluded = new();
        internal float Radius = ScourGritCast.Radius;
        internal float Limit = float.PositiveInfinity;
        internal float Power;
    }

    private sealed class GritShape : SpellShape, IWorldSpellPlacement, IWorldSpellLaunch, IWorldSpellContacts, IInkBody, ISpellShadowArt
    {
        public bool CanPlace(WorldSpellCast cast, in CastStep step, in SpellVolume volume) =>
            CanAimAt(cast.Caster, step.Aim, cast.Order.WorldScope);

        public void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            var initial=State(part);
            if (!initial.HasLaunch) initial.Aim = part.Step.Aim;
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtFoot)
            {
                Vector2 foot = world.Caster.current_position;
                Vector2 offset = initial.Aim - foot;
                float distance = offset.magnitude;
                Vector2 forward = distance > .0001f ? offset / distance : part.Step.Forward;
                float lead = Mathf.Min(.24f, distance * .5f);
                float radius = Mathf.Min(Radius * WorldSpellEffects.GroundScale(part.Frame.Size), distance - lead);
                State(part).Limit = Mathf.Max(.01f, distance - lead);
                Vector3 origin = (Vector3)(foot + forward * lead) + Vector3.forward * Height;
                Vector3? aim = part.Recipe.Trajectory == (TrajectoryRule)Skim
                    ? (Vector3)(initial.Aim - forward * radius) : null;
                part.MoveOrigin(origin, forward, aim);
            }
            initial.HasLaunch = true;
        }

        public override SpellVolume Measure(in SpellFrame frame) => new(frame.Position, Radius * frame.Size, frame.Forward, true);

        public SpellEventKind CollectContacts(WorldSpellCast cast, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            GritPass state = State(part);
            Vector3 start = part.Frame.Position, end = next.Position;
            float radius = state.Radius = Mathf.Min(state.Limit, Radius * WorldSpellEffects.GroundScale(next.Size));
            var firstBody = new AbilityCapsule(0, start, start, radius, null);
            var lastBody = new AbilityCapsule(0, end, end, radius, null);
            Kingdom kingdom = cast.AttackKingdom ?? cast.Caster.kingdom;
            var wall = WallSparkContact.First(World.world, start, end, radius, null, cast.Order.WorldScope, kingdom,
                cast.Caster.id, cast.WorldAbility, useWallHeight: part.Recipe.Trajectory != (TrajectoryRule)Skim);
            if (wall.Fraction <= 1f)
                contacts.Add(new SpellContact(wall.Fraction,
                    new SpellEvent(SpellEventKind.Obstacle, wall.Point, direction: next.Forward)));
            float stop = wall.Fraction;
            if (WorldSpellCast.FindBarrier(cast.Caster, cast.Caster.id, kingdom, start, end, radius, out var ward) &&
                ward.Fraction < stop)
            {
                stop = ward.Fraction;
                contacts.Add(new SpellContact(stop, new SpellEvent(SpellEventKind.Blocked, ward.Point, direction: next.Forward)));
            }
            var enemies = new CombatTargeting.CastEnemies(cast.Caster.id, kingdom);
            CombatTargeting.CaptureBodies((start + end) * .5f, Vector2.Distance(start, end) * .5f + radius + 1.6f,
                enemies, state.Excluded, state.Bodies);
            foreach (var body in state.Bodies)
            {
                Actor actor = World.world.units.get(body.Id);
                if (actor?.data == null || !WallSparkContact.IsGrounded(World.world, actor)) continue;
                AbilityCapsule last = body.Boundary;
                if (!state.Prior.TryGetValue(body.Id, out AbilityCapsule first)) first = last;
                if (AbilityPairSweep.FindWithin(firstBody, lastBody, first, last, 0f, 1f, stop,
                        out float at, out Vector3 point, out _) && cast.Allows(point))
                    contacts.Add(new SpellContact(at, new SpellEvent(SpellEventKind.Actor, point, body.Id,
                        direction: next.Forward)));
            }
            state.Prior.Clear();
            foreach (var body in state.Bodies) state.Prior[body.Id] = body.Boundary;
            return SpellEventKind.None;
        }

        public override void DrawPreparation(in SpellFrame frame,ISpellBrush brush)=>Paint(frame,brush,true);
        public override void Draw(in SpellFrame frame,ISpellBrush brush)=>Paint(frame,brush,false);

        private static void Paint(in SpellFrame frame,ISpellBrush brush,bool prep)
        {
            if(brush is not WorldSpellBrush world)return;
            var sand=Wheel(world,frame,frame.Position,prep);
            world.Paint(Brushwork.EmeryWheel,sand,Pigment.Rock,sand.Scale*3.6f);
        }

        private static InkPose Wheel(WorldSpellBrush world,in SpellFrame frame,Vector3 point,bool prep,int state=0)
        {
            float radius=Radius*WorldSpellEffects.GroundScale(frame.ContactSize);
            var part=world.Cast.PartAt(frame.Seed);
            if(part!=null&&states.TryGetValue(part,out var flight))radius=Mathf.Min(radius,flight.Limit);
            Vector3 start=part?.Step.Origin??point;
            return new(InkPose.Project(point),frame.Forward,frame.Side,frame.Age,frame.Progress,
                radius,world.Seed+frame.Seed,new(frame.Size.z,frame.DetailScale),actionAge:prep?-1:frame.Age,ground:point.y,
                working:prep?frame.Progress:1,section:start-point,contents:state,tension:frame.Tension);
        }

        public override void DrawFeedback(in SpellFrame frame,in SpellEvent result,ISpellBrush brush)
        {
            if(brush is not WorldSpellBrush world||(result.Kind&(Stops|SpellEventKind.Expired))==0)return;
            var sand=Wheel(world,frame,result.Point,false,result.Kind==SpellEventKind.Actor?1:-1);
            world.After(Brushwork.EmeryWheel,sand,Pigment.Rock,frame.DetailScale>1?.57f:SettleTime,
                sand.Scale*4.7f,world.FeedbackAge);
        }
    }
}
