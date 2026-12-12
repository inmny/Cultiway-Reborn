using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.WoodStitchCast;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>缝春使用原叶丝绘制，碰到已核对的友人脚点后才执行单独配置的效果。</summary>
internal static class WoodStitchV4
{
    private const float FootRadius = .16f;
    private const SpellEventKind Stop = SpellEventKind.Actor | SpellEventKind.Interrupted;
    private static readonly ConditionalWeakTable<WorldSpellCast, Dictionary<int, ThreadState>> states = new();

    /// <summary>保留原手边两折送丝以及原版治疗。</summary>
    internal static SpellRecipe Recipe { get; } = new(new StitchShape())
    {
        Origin = AtHand,
        Trajectory = FollowFoot,
        Windup = Windup,
        Duration = Travel,
        Contact = new ContactRule(Stop, Stop),
        Effects = [new(SpellEventKind.Actor, SpellOperations.Bind(HealRecipient, SpellOperations.Restore(Heal)), SpellRepeat.OncePerPart, emits: SpellEventKind.Healed)],
    };

    /// <summary>默认走掌边；实际准备时随施术者更新。</summary>
    private static Vector3 AtHand(in CastAim aim, Vector3 slot) => aim.Source + Vector3.forward * .45f;

    /// <summary>原叶丝交错折向持续移动的脚点。</summary>
    private static Vector3 FollowFoot(in CastStep step, float age)
    {
        Actor target = WorldSpellEffects.NativeTarget(step);
        var recipient = (step.World as WorldSpellCast)?.Local?.Find(step.TargetId);
        if (recipient == null && (target?.data == null || !target.isAlive())) return step.Origin;
        Vector3 foot = recipient?.Foot ?? SpatialActorPose.Foot(target);
        Vector2 delta = foot - step.Origin;
        Vector2 forward = delta.sqrMagnitude > 1e-6f ? delta.normalized : step.Forward;
        Vector3 side = new(-forward.y, forward.x, 0f);
        float bend = Mathf.Min(.38f, delta.magnitude * .16f);
        Vector3 first = Vector3.Lerp(step.Origin, foot, FirstBendAt) + side * bend;
        Vector3 second = Vector3.Lerp(step.Origin, foot, SecondBendAt) - side * (bend * .67f);
        return ReadThread(step.Origin, first, second, foot, Mathf.Clamp01(age / Travel));
    }

    /// <summary>结算前复核指定目标，只以实际增加的生命触发开瓣或接续。</summary>
    private static void HealRecipient(SpellEffectContext context)
    {
        var world = (WorldSpellCast)context.World;
        ThreadState state = State(world, context.Part.Step.Index);
        Actor actor = state.Recipient;
        if (!state.CanReach(world) || actor.id != context.Result.Target) return;
        int before = actor.getHealth();
        actor.restoreHealth(Mathf.Max(1, Mathf.RoundToInt(Heal * world.EffectScale)));
        int restored = actor.getHealth() - before;
        if (restored > 0)
            context.Emit(new SpellEvent(SpellEventKind.Healed, context.Result.Point, actor.id, restored,
                context.Result.Direction));
    }

    /// <summary>同一份叶丝只认排阵时指定的原版人物。</summary>
    private sealed class ThreadState(Actor recipient)
    {
        internal Actor Recipient { get; } = recipient;
        private ActorData Identity { get; } = recipient?.data;
        private long Id { get; } = recipient?.id ?? 0;
        internal Vector3 Foot { get; set; } = recipient == null ? default : SpatialActorPose.Foot(recipient);
        internal CastStep Step;
        internal TrajectoryRule Trajectory;
        internal float Duration;

        internal bool CanReach(WorldSpellCast world) =>
            Recipient.data == Identity && Recipient.data.id == Id && World.world.units.get(Id) == Recipient &&
            WoodStitchCast.CanReach(world.Caster, new ActiveAbilityTarget(Recipient, Recipient.current_position,
                attackKingdom: world.AttackKingdom, worldScope: world.Order.WorldScope));

        internal Vector3 Sample(float progress) => Trajectory(in Step, progress * Duration);
    }

    private static ThreadState State(WorldSpellCast world, int part) => states.GetValue(world, static _ => new())[part];

    /// <summary>接触只找足边，叶丝与脚瓣直接使用原像素画稿。</summary>
    private sealed class StitchShape : SpellShape, IWorldSpellLaunch, IWorldSpellPlacement, IWorldSpellContacts, ISpellPartArt
    {
        public void Bind(WorldSpellCast cast, SpellInstance part) =>
            states.GetValue(cast, static _ => new())[part.Step.Index] = new ThreadState(null)
                { Step = part.Step, Duration = part.Duration, Foot = part.Step.Aim, Trajectory = part.Recipe.Trajectory };

        public bool CanPlace(WorldSpellCast world, in CastStep step, in SpellVolume volume)
        {
            var parts = states.GetValue(world, static _ => new());
            if (parts.TryGetValue(step.Index, out ThreadState stored)) return stored.CanReach(world);
            Actor actor = WorldSpellEffects.NativeTarget(step);
            if (actor?.data == null) return false;
            var state = new ThreadState(actor);
            if (!state.CanReach(world)) return false;
            parts.Add(step.Index, state);
            return true;
        }

        public void UpdateLaunch(WorldSpellCast world, SpellInstance part)
        {
            ThreadState state = State(world, part.Step.Index);
            if (!state.CanReach(world)) return;
            Vector3 foot = SpatialActorPose.Foot(state.Recipient);
            if (!part.IsFollowUp && part.Recipe.Origin == (OriginRule)AtHand)
            {
                Vector2 delta = (Vector2)foot - world.Caster.current_position;
                Vector2 forward = delta.sqrMagnitude > 1e-6f ? delta.normalized : part.Step.Forward;
                float reach = Mathf.Min(Mathf.Min(SpatialActorPose.Height(world.Caster) * .24f, .38f), delta.magnitude * .38f);
                part.MoveOrigin(SpatialActorPose.Hand(world.Caster, forward, reach), forward);
            }
            state.Foot = foot;
            state.Step = part.Step;
            state.Trajectory = part.Recipe.Trajectory;
            state.Duration = part.Recipe.Duration;
        }

        public SpellEventKind CollectContacts(WorldSpellCast world, SpellInstance part, in SpellFrame next,
            List<SpellContact> contacts)
        {
            ThreadState state = State(world, part.Step.Index);
            if (!state.CanReach(world))
            {
                contacts.Add(new SpellContact(0f, new SpellEvent(SpellEventKind.Interrupted, part.Frame.Position)));
                return SpellEventKind.None;
            }
            Vector3 foot = SpatialActorPose.Foot(state.Recipient);
            if (part.Recipe.Trajectory == (TrajectoryRule)FollowFoot)
            {
                if (next.Progress >= 1f)
                    contacts.Add(new SpellContact(1f,
                        new SpellEvent(SpellEventKind.Actor, foot, state.Recipient.id, direction: next.Forward)));
            }
            else if (AbilityPairSweep.Find(Tip(part.Frame.Position, part.Frame.Size), Tip(next.Position, next.Size),
                         Tip(state.Foot, Vector3.one), Tip(foot, Vector3.one), out float at, out _, out _))
            {
                contacts.Add(new SpellContact(at, new SpellEvent(SpellEventKind.Actor, Vector3.Lerp(state.Foot, foot, at),
                    state.Recipient.id, direction: next.Forward)));
            }
            state.Foot = foot;
            return SpellEventKind.None;
        }

        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, Vector3.one * (FootRadius * WorldSpellEffects.GroundScale(frame.Size)), frame.Forward, true);

        private static AbilityCapsule Tip(Vector3 point, Vector3 size) =>
            new(0, point, point, FootRadius * WorldSpellEffects.GroundScale(size) * .5f, null);

        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                Art(world, frame.Seed).Draw(frame.Position, frame.Aim, frame.Position, frame.Forward,
                    Windup * frame.Progress, -1f, -1f, 0, 1f, null, WorldSpellEffects.GroundScale(frame.Size));
        }

        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            ThreadState state = State(world.Cast, frame.Seed);
            Art(world, frame.Seed).Draw(state.Step.Origin, state.Foot, frame.Position, state.Step.Forward,
                Windup + Travel * frame.Progress, Windup, -1f, 0, 1f, state.Sample, WorldSpellEffects.GroundScale(frame.Size));
        }

        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world ||
                (result.Kind & (Stop | SpellEventKind.Expired | SpellEventKind.Healed)) == 0) return;
            WoodStitchDrawing art = Art(world, frame.Seed);
            ThreadState state = State(world.Cast, frame.Seed);
            int restored = result.Kind == SpellEventKind.Healed ? Mathf.RoundToInt(result.Amount) : 0;
            float flower = restored > 0 && state.Recipient?.data != null
                ? Mathf.Clamp(SpatialActorPose.Height(state.Recipient) * .75f, .68f, 1.15f) : 1f;
            Vector3 point = result.Point;
            Vector2 forward = frame.Forward;
            float clock = Windup + Travel * frame.Progress;
            float size = WorldSpellEffects.GroundScale(frame.Size);
            world.KeepArt(frame.Seed, restored > 0 ? PetalTime : ScatterTime, age =>
                art.Draw(point, point, point, forward, clock + age, Windup, clock, restored, flower, null, size));
        }

        private static WoodStitchDrawing Art(WorldSpellBrush world, int part)
        {
            int seed = unchecked((int)world.Cast.Id - part);
            return world.UseArt(part, root => new WoodStitchDrawing(root, seed, default));
        }
    }
}
