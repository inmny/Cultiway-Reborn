using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.DampenRayCast;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>折锋用原短签和真实碰撞，衰弱作为可更换的接触效果。</summary>
internal static class DampenRayV4
{
    private const SpellEventKind Stops =
        SpellEventKind.Actor | SpellEventKind.Obstacle | SpellEventKind.Blocked | SpellEventKind.Interrupted;
    private static readonly ConditionalWeakTable<WorldSpellCast, Dictionary<int, RayTarget>> targets = new();

    /// <summary>默认从实际身前锁定短签路线，只触及点选的敌人。</summary>
    internal static SpellRecipe Recipe { get; } = new(new RayShape())
    {
        Origin = AtChest,
        Trajectory = Fly,
        PursuitSpeed = Speed,
        Windup = Windup,
        Duration = DampenRayCast.Range / Speed + .10f,
        Contact = new ContactRule(Stops, Stops),
        Effects = [new(SpellEventKind.Actor, Weaken, SpellRepeat.OncePerPart, emits: SpellEventKind.StatusApplied) { Meaning = new("Hinder","weaken",Duration) }],
    };

    /// <summary>起手先放在预估胸高，准备中再读取原姿势。</summary>
    private static Vector3 AtChest(in CastAim aim, Vector3 slot) => aim.Source + Vector3.forward * .46f;

    /// <summary>按原速度送到离手时锁定的胸口。</summary>
    private static Vector3 Fly(in CastStep step, float age) => Vector3.MoveTowards(step.Origin, step.Aim, age * Speed);

    /// <summary>只有原状态系统确认衰弱生效后才发出实收结果。</summary>
    private static void Weaken(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        RayTarget state = Target(world, context.Part.Step.Index);
        if (world.Local == null && (!state.CanReach(world) || state.Actor.id != context.Result.Target)) return;
        SpellOperations.Affect(context, "weaken", Duration, actor =>
            CombatStatusEffects.TryGetActiveStatus(actor, StatusEffects.Weaken, out _) ? default :
                CombatStatusEffects.ApplyContactStatusValues(actor, StatusEffects.Weaken, Duration, world.PresentAuthor,
                    world.Local == null ? state.Power : world.CasterPower, ConstructionStatusApplication.Stack,
                    new BaseStats { [strings.S.multiplier_damage] = DamageMultiplierDelta }));
    }

    /// <summary>本份光签召回时仍认同一个原版人物，保存前一帧身体和起手战力。</summary>
    private sealed class RayTarget(Actor actor, float power)
    {
        internal Actor Actor { get; } = actor;
        internal float Power { get; } = power;
        private ActorData Data { get; } = actor?.data;
        internal AbilityCapsule Body { get; set; } = actor == null ? default : ReadBody(actor);
        internal Vector3 Start { get; set; }
        internal Vector3 Launch { get; set; }
        internal Vector3 FlashOffset { get; set; }

        internal bool CanReach(WorldSpellCast world) => Actor.data == Data &&
            DampenRayCast.CanReach(world.Caster, Actor, World.world, world.Order);
    }

    private static RayTarget Target(WorldSpellCast world, int part) => targets.GetValue(world, static _ => new())[part];
    private static AbilityCapsule ReadBody(Actor actor) =>
        ActorHitBoundary.Create(SpatialActorPose.Foot(actor), SpatialActorPose.Height(actor), Vector3.zero);

    /// <summary>短签的实芯前行，旧画稿和障碍查询都沿同一条签轴。</summary>
    private sealed class RayShape : SpellShape, ISpellShadowArt, IWorldSpellPlacement, IWorldSpellLaunch, IWorldSpellContacts, ISpellPartArt
    {
        public void Bind(WorldSpellCast cast, SpellInstance part) =>
            targets.GetValue(cast, static _ => new())[part.Step.Index] = new RayTarget(null, 0) { Launch = part.Step.Origin };

        public bool CanPlace(WorldSpellCast world, in CastStep step, in SpellVolume volume)
        {
            var parts = targets.GetValue(world, static _ => new());
            if (parts.TryGetValue(step.Index, out RayTarget old))
                return old.CanReach(world) && Vector2.Distance(old.Actor.current_position, world.Caster.current_position) <= DampenRayCast.Range;
            Actor actor = World.world.units.get(step.TargetId);
            if (actor?.data == null) return false;
            var target = new RayTarget(actor, world.Caster.GetExtend().GetPowerLevel());
            if (!target.CanReach(world)) return false;
            target.Start = world.Caster.current_position;
            target.Launch = step.Origin;
            parts.Add(step.Index, target);
            return true;
        }

        public void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            RayTarget target = Target(world, part.Step.Index);
            if (!target.CanReach(world)) return;
            target.Start = world.Caster.current_position;
            target.Body = ReadBody(target.Actor);
            Vector3 origin = !part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtChest
                ? SpatialActorPose.Foot(world.Caster) + Vector3.forward * (SpatialActorPose.Height(world.Caster) * .46f)
                : part.Step.Origin;
            Vector3 point = SpatialActorPose.Foot(target.Actor) + Vector3.forward * (SpatialActorPose.Height(target.Actor) * .46f);
            target.Launch = origin;
            Vector2 delta = point - origin;
            part.MoveOrigin(origin, delta.sqrMagnitude > 1e-6f ? delta.normalized : part.Step.Forward,
                part.Recipe.Trajectory == (TrajectoryRule)Fly ? point : null);
        }

        public SpellEventKind CollectContacts(WorldSpellCast world, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            RayTarget state = Target(world, part.Step.Index);
            SpellFrame previous = part.Frame;
            if (!state.CanReach(world) || Vector2.Distance(state.Actor.current_position, state.Start) > DampenRayCast.Range)
            {
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, previous.Position)));
                return SpellEventKind.None;
            }

            AbilityCapsule from = Blade(previous, part.Step.Origin), to = Blade(next, part.Step.Origin);
            float barrier = DampenRayCast.FindObstruction(World.world, world.Order, world.Caster, from, to,
                out Vector3 wall, out string phase);
            if (WorldSpellCast.FindBarrier(world.Caster, world.Caster.id, world.AttackKingdom ?? world.Caster.kingdom,
                    from.B, to.B, to.Radius, out var ward) && ward.Fraction < barrier)
            {
                barrier = ward.Fraction;
                wall = ward.Point;
                phase = "折锋屏障挡";
            }
            AbilityCapsule body = ReadBody(state.Actor);
            if (AbilityPairSweep.FindWithin(from, to, state.Body, body, 0f, 1f, barrier,
                    out float fraction, out Vector3 point, out _) && world.Allows(point))
            {
                state.FlashOffset = point - (state.Body.At(body, fraction).A - Vector3.forward * body.Radius);
                contacts.Add(new SpellContact(fraction,
                    new SpellEvent(SpellEventKind.Actor, point, state.Actor.id, direction: next.Forward)));
            }
            else if (barrier <= 1f)
                contacts.Add(new SpellContact(barrier, new SpellEvent(
                    phase == "折锋屏障挡" ? SpellEventKind.Blocked : SpellEventKind.Obstacle, wall)));
            else if (part.Recipe.Trajectory == (TrajectoryRule)Fly && (next.Position - part.Step.Aim).sqrMagnitude < 1e-6f)
                contacts.Add(new SpellContact(1f, new SpellEvent(SpellEventKind.Interrupted, next.Position)));
            state.Body = body;
            return SpellEventKind.None;
        }

        public override SpellVolume Measure(in SpellFrame frame) => new(frame.Position,
            new Vector3(Radius * frame.Size.x, ShaftLength * frame.Size.y, Radius * frame.Size.z), frame.Forward, false);

        private static Vector3 Direction(in SpellFrame frame) =>
            frame.Velocity.sqrMagnitude > 1e-6f ? frame.Velocity.normalized : (Vector3)frame.Forward;

        private static AbilityCapsule Blade(in SpellFrame frame, Vector3 origin)
        {
            float radius = Radius * WorldSpellEffects.GroundScale(frame.Size);
            float span = Mathf.Min(ShaftLength * frame.Size.y, Vector3.Distance(origin, frame.Position));
            return new AbilityCapsule(0, frame.Position - Direction(frame) * span, frame.Position, radius, null);
        }

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) Art(world, frame.Seed).Prepare(frame.Position, frame.Forward, frame.Progress);
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            RayTarget target = Target(world.Cast, frame.Seed);
            Vector3 direction = Direction(frame);
            var blade = Blade(frame, target.Launch);
            Art(world, frame.Seed).Fly(blade.A - direction * blade.Radius, blade.B + direction * blade.Radius,
                direction, blade.Radius, frame.Progress);
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || (result.Kind & (Stops | SpellEventKind.Expired | SpellEventKind.StatusApplied)) == 0)
                return;
            DampenRayDrawing drawing = Art(world, frame.Seed);
            RayTarget state = Target(world.Cast, frame.Seed);
            Vector3 point = result.Point, direction = Direction(frame);
            bool weakened = result.Kind == SpellEventKind.StatusApplied;
            bool blocked = result.Kind is SpellEventKind.Blocked or SpellEventKind.Obstacle;
            float fade = weakened ? HitFade : EmptyFade;
            world.KeepArt(frame.Seed, fade, age =>
            {
                Vector3? flash = weakened && state.Actor?.isAlive() == true
                    ? SpatialActorPose.Foot(state.Actor) + state.FlashOffset : null;
                drawing.Settle(point, direction, age / fade, blocked, flash);
            });
        }

        private static DampenRayDrawing Art(WorldSpellBrush world, int part) =>
            world.UseArt(part, static root => new DampenRayDrawing(root));
    }
}
