using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Cultiway.Core.Combat;
using UnityEngine;

namespace Cultiway.Core.Visuals.ActorActions;

/// <summary>动作替换顺序。轻微受击和日常动作让位给实际招式。</summary>
internal enum ActorActionSource { Activity, Reaction, NativeAttack, Ability }

/// <summary>受者此刻实际表现的结果，可与人物的主动作同时读取。</summary>
internal enum ActorReactionKind { Resisted, Immune, Hit, Stagger, Guard, Slide, Airborne, Land }

/// <summary>只作用于原版整图。角度已经带世界方向，宽高是相对主姿态的倍率。</summary>
internal readonly struct ActorReactionPose(ActorReactionKind kind, float rotation, Vector2 scale)
{
    /// <summary>本次取样所依据的结算或运动。</summary>
    internal ActorReactionKind Kind { get; } = kind;
    /// <summary>加到图片最终 Z 角的度数。</summary>
    internal float Rotation { get; } = rotation;
    /// <summary>乘到图片最终宽高的比例。</summary>
    internal Vector2 Scale { get; } = scale;
}

/// <summary>由运动执行者提供仍属于同一次外力的实际速度。</summary>
internal interface IActorReactionMotion
{
    /// <summary>被替换、结束或已交还人物的运动返回 false。</summary>
    bool TryRead(Actor actor, out bool sliding, out Vector3 velocity);
}

/// <summary>一个角色当前的一次动作。用本次实例结束，旧回调无法移除新动作。</summary>
internal sealed class ActorAction(Actor actor, ActorActionId id, ActorActionSource source, Vector2 direction,
    double now, bool driven, float duration) : IDisposable
{
    internal readonly Actor Actor = actor;
    internal readonly ActorData Identity = actor.data;
    internal ActorActionId Id = id;
    internal readonly ActorActionSource Source = source;
    internal ActorActionClip Clip => ActorActionClips.Get(Id);
    internal bool Driven { get; private set; } = driven;
    /// <summary>上一个动作结束前的姿态快照。只用于下一次蓄势，不保留旧动作的控制权。</summary>
    private ActorActionPose? previous;
    private double blendAt;
    private float facing;

    /// <summary>读取前一拍的真实收势，换侧时把持物和重心换到新朝向。</summary>
    internal void ContinueFrom(ActorAction prior, double at)
    {
        previous = prior.Pose(at);
        blendAt = at;
        facing = Direction.x * prior.Direction.x < 0f ? -1f : 1f;
    }

    private double startedAt = source == ActorActionSource.NativeAttack
        ? now - ActorActionClips.Get(id).Preparation : now;
    private readonly bool looping = source == ActorActionSource.Activity && duration > ActorActionClips.Get(id).Total;
    private readonly long actorId = actor.id;
    private double endAt = now + duration;
    /// <summary>附体读条与角色姿态共用执行器发布的阶段和进度。</summary>
    internal ActorActionPhase Phase => phase;
    internal float Progress => Mathf.Clamp01(progress);
    private ActorActionPhase phase;
    private float progress;
    internal Vector2 Direction { get; private set; } = direction;
    internal bool IsCurrent => Actor.data == Identity && Actor.isAlive() && !Actor.isInMagnet();

    /// <summary>技能换段时只换本实例的样式，结束凭据仍是最初取得的实例。</summary>
    /// <param name="style">新作用段已编译的整身样式。</param>
    internal void SetStyle(ActorActionId style) => Id = style;

    /// <summary>执行器发布已经推进的段落。</summary>
    internal void Set(ActorActionPhase next, float elapsed, Vector2 forward)
    {
        phase = next;
        progress = elapsed;
        Direction = forward;
    }

    /// <summary>同一持续行为在下一次实际推进时延续。</summary>
    internal void Extend(double until) => endAt = Math.Max(endAt, until);

    /// <summary>实际作用结束后，沿相同朝向播完发力帧及收势。</summary>
    internal void ReleaseToRecovery(double time, float actionAge)
    {
        float act = Mathf.Clamp(actionAge, 0f, Clip.Action);
        startedAt = time - Clip.Preparation - act;
        endAt = time + Clip.Action - act + Clip.Recovery;
        Driven = false;
    }

    /// <summary>显示状态由取样时钟和本次活动决定。</summary>
    internal bool IsActive(double time) => IsCurrent && (Driven || time < endAt);

    /// <summary>读取当轮整身姿态。日常动作按世界时钟推进。</summary>
    internal ActorActionPose Pose(double time)
    {
        if (Driven)
        {
            var pose = Clip.Sample(phase, progress);
            if (previous is not { } from || phase != ActorActionPhase.Prepare) return pose;
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.Max((float)(time - blendAt) / .105f, Progress * 2.5f));
            return new ActorActionPose(Mathf.Lerp(from.Lean * facing, pose.Lean, blend),
                Mathf.Lerp(from.Scale.x, pose.Scale.x, blend), Mathf.Lerp(from.Scale.y, pose.Scale.y, blend),
                Mathf.Lerp(from.Reach * facing, pose.Reach, blend), Mathf.LerpAngle(from.ItemAngle * facing, pose.ItemAngle, blend),
                blend < .45f ? from.Frame : pose.Frame);
        }
        float age = (float)(time - startedAt);
        if (age < Clip.Preparation) return Clip.Sample(ActorActionPhase.Prepare, age / Clip.Preparation);
        age -= Clip.Preparation;
        if (looping)
            return Clip.Sample(ActorActionPhase.Act, age % Clip.Action / Clip.Action);
        if (age < Clip.Action) return Clip.Sample(ActorActionPhase.Act, age / Clip.Action);
        return Clip.Sample(ActorActionPhase.Recover, (age - Clip.Action) / Clip.Recovery);
    }

    /// <summary>结束本次动作。</summary>
    public void Dispose() => ActorActions.End(actorId, this);
}

/// <summary>从实际人物直接读取动作，绘制不查询活动技能。</summary>
internal static class ActorActions
{
    private static readonly ConcurrentDictionary<long, ActorAction> active = new();
    private static readonly ICollection<KeyValuePair<long, ActorAction>> entries = active;
    /// <summary>每人只保留最近一拍受击，结束后由世界时钟回收。</summary>
    private static readonly ConcurrentDictionary<long, Reaction> reactions = new();
    /// <summary>只追踪实际交付给人物的那一次运动。</summary>
    private static readonly ConcurrentDictionary<long, (Actor Actor, IActorReactionMotion Motion)> forces = new();
    /// <summary>保存原人物及其对象池身份，迟到的回报使用原接触时间。</summary>
    private readonly struct Reaction(Actor actor, ActorReactionKind kind, double start, float strength, float direction,
        DamageObservation pending = null)
    {
        /// <summary>受者和这一拍开始时的身份。</summary>
        internal readonly Actor Actor = actor;
        internal readonly ActorData Identity = actor.data;
        /// <summary>实际结果、原接触时间、强度及地图方向。</summary>
        internal readonly ActorReactionKind Kind = kind;
        internal readonly double Start = start;
        internal readonly float Strength = strength, Direction = direction;
        /// <summary>只有这次命中的出队回报可以修正本人的这一拍。</summary>
        internal readonly DamageObservation Pending = pending;
        /// <summary>无硬直的接触可等待扣血，期间继续绘出此前仍可见的姿态。</summary>
        internal bool Visible(double now) => Strength > 0f && now < Start + Duration;
        /// <summary>落地留出压低再站稳的一拍。</summary>
        internal float Duration => Kind == ActorReactionKind.Land ? .18f : HitDuration;
        /// <summary>复用、死亡、磁铁接管和过期都结束这一拍。</summary>
        internal bool Active(double now) => Actor.data == Identity && Actor.isAlive() &&
            !Actor.isInMagnet() && (Visible(now) || Pending != null && now < Pending.ContactTime + HitDuration);
    }
    /// <summary>受击从原次接触到收势的世界秒数。</summary>
    private const float HitDuration = .15f;
    private static double nextSweep;
    /// <summary>这一批存在主动作时才需要按人物查询主动作。</summary>
    internal static bool HasMain => !active.IsEmpty;
    /// <summary>这一批存在受击或外力时才需要按人物采样叠加。</summary>
    internal static bool HasReactions => !reactions.IsEmpty || !forces.IsEmpty;
    /// <summary>任一类显示仍需要取样或清理。</summary>
    internal static bool HasActive => HasMain || HasReactions;

    /// <summary>登记已经施加的力。取样不会推进运动或取得人物控制权。</summary>
    internal static void TrackForce(Actor actor, IActorReactionMotion motion, DamageObservation queued = null)
    {
        // 晚到的力仍实际移动人物，但只能收掉与自己对应的那一拍。
        if (reactions.TryGetValue(actor.id, out Reaction last) && (queued == null || last.Pending == queued))
            ((ICollection<KeyValuePair<long, Reaction>>)reactions).Remove(new(actor.id, last));
        forces[actor.id] = (actor, motion);
    }

    /// <summary>用实扣血量或护盾吸收选择受击姿态，按原接触时点衰减。</summary>
    internal static void ShowDamage(Actor actor, DamageSettlement damage, Vector2 away, double at,
        DamageObservation pending = null)
    {
        if (damage.SettledCount > 0) Store(DamageReaction(actor, damage, away, at, pending));
    }

    /// <summary>直接结算和队列结算共用同样的倾角、宽高与伤害强度。</summary>
    private static Reaction DamageReaction(Actor actor, DamageSettlement damage, Vector2 away, double at,
        DamageObservation pending = null)
    {
        ActorReactionKind kind = damage.HealthLost > 0 ? ActorReactionKind.Hit :
            damage.ShieldAbsorbed > 0f ? ActorReactionKind.Guard :
            damage.Immune ? ActorReactionKind.Immune : ActorReactionKind.Resisted;
        float ratio = (damage.HealthLost + damage.ShieldAbsorbed) / Mathf.Max(1f, actor.getMaxHealth());
        return new Reaction(actor, kind, at, Mathf.Clamp01(.30f + Mathf.Sqrt(ratio) * 1.6f), away.normalized.x, pending);
    }

    /// <summary>接触、守住或落地只留下短暂偏斜，不能替换已经受理的施法。</summary>
    internal static void Pulse(Actor actor, ActorReactionKind kind, Vector2 away, double at, float strength = 1f,
        DamageObservation pending = null)
    {
        if (actor?.data != null) Store(new Reaction(actor, kind, at, strength, away.normalized.x, pending));
    }

    /// <summary>尚无可见结果的命中先登记原回报；同刻已经显示的另一击保留自己的姿态。</summary>
    internal static void WaitForDamage(Actor actor, DamageObservation pending) =>
        Store(new Reaction(actor, default, pending.ContactTime, 0f, 0f, pending));

    /// <summary>先比较接触先后，再替换原记录。等待扣血本身不会擦掉正在画的上一拍。</summary>
    private static void Store(Reaction next)
    {
        Actor actor = next.Actor;
        if (!actor.isAlive() || actor.isInMagnet()) return;
        while (true)
        {
            if (!reactions.TryGetValue(actor.id, out Reaction last))
            {
                if (reactions.TryAdd(actor.id, next)) return;
                continue;
            }
            Reaction updated = next;
            if (last.Identity == next.Identity)
            {
                if ((last.Pending?.ContactTime ?? last.Start) > next.Start) return;
                if (next.Strength == 0f && last.Visible(next.Start))
                {
                    if (last.Start == next.Start) return;
                    updated = new Reaction(actor, last.Kind, last.Start, last.Strength, last.Direction, next.Pending);
                }
            }
            if (reactions.TryUpdate(actor.id, updated, last)) return;
        }
    }

    /// <summary>只修正仍等这份回报的原接触。沿用原时钟；过期、换人和同刻新命中都不能重播。</summary>
    internal static void ConfirmQueuedDamage(Actor actor, DamageObservation receipt, DamageSettlement damage,
        Vector2 away, double now)
    {
        if (damage.SettledCount == 0 || now >= receipt.ContactTime + HitDuration ||
            !reactions.TryGetValue(actor.id, out Reaction last) || last.Pending != receipt ||
            last.Actor != actor || !last.Active(now)) return;
        Reaction result = DamageReaction(actor, receipt.ContactDamage + damage, away, receipt.ContactTime);
        reactions.TryUpdate(actor.id, result, last);
    }

    /// <summary>在可见人物的主姿态之上读取受击；实际脚点与高度始终由运动执行者提供。</summary>
    /// <param name="actor">本帧可见人物。</param><param name="now">当前世界时间。</param>
    /// <param name="pose">可直接相加的转角和相乘的宽高。</param>
    internal static bool TrySampleReaction(Actor actor, double now, out ActorReactionPose pose)
    {
        pose = default;
        if (forces.TryGetValue(actor.id, out var force) && force.Actor == actor &&
            force.Motion.TryRead(actor, out bool slide, out Vector3 speed))
        {
            float horizontal = ((Vector2)speed).magnitude;
            float side = horizontal > .001f ? speed.x / horizontal : 0f;
            if (slide && horizontal > .001f)
            {
                float weight = Mathf.Clamp01(horizontal / 8f);
                pose = new(ActorReactionKind.Slide, -18f * side * weight, new(1f + .10f * weight, 1f - .16f * weight));
                return true;
            }
            if (!slide && actor.position_height > .0001f)
            {
                float stretch = Mathf.Clamp(speed.z / 9f, -.65f, 1f);
                pose = new(ActorReactionKind.Airborne, -12f * side,
                    new(1f - .09f * stretch, 1f + .15f * stretch));
                return true;
            }
        }
        if (!reactions.TryGetValue(actor.id, out Reaction hit) || hit.Actor != actor || !hit.Active(now) || !hit.Visible(now)) return false;
        float progress = Mathf.Clamp01((float)(now - hit.Start) / hit.Duration);
        float fade = (1f - progress) * hit.Strength;
        // 挡实回弹快，重击先保持倾斜再回稳。受力轨迹和控制时长由原结算负责。
        float response = hit.Kind switch
        {
            ActorReactionKind.Guard => Mathf.Cos(progress * 4.5f),
            ActorReactionKind.Hit or ActorReactionKind.Stagger => 1f + .46f * Mathf.Sin(progress * 5.8f),
            _ => 1f
        };
        (float lean, float squash) = hit.Kind switch
        {
            ActorReactionKind.Hit => (22f, .15f),
            ActorReactionKind.Stagger => (16f, .20f),
            ActorReactionKind.Guard => (-10f, .19f),
            ActorReactionKind.Land => (0f, .24f),
            ActorReactionKind.Immune => (1.5f, .024f),
            _ => (5f, .065f)
        };
        pose = new(hit.Kind, -hit.Direction * lean * fade * response, new(1f + squash * fade * .65f, 1f - squash * fade));
        return true;
    }

    /// <summary>短动作由世界时钟推进，显式持续时间可用于活动的定期续报。</summary>
    internal static void Play(Actor actor, ActorActionId id, ActorActionSource source, Vector2 direction = default,
        float duration = 0f) => Start(actor, id, source, direction, false, duration);

    /// <summary>为技能登记一次动作，技能提供各段实际进度。</summary>
    internal static ActorAction Begin(Actor actor, ActorActionId id, Vector2 direction) =>
        Start(actor, id, ActorActionSource.Ability, direction, true, 0f);

    private static ActorAction Start(Actor actor, ActorActionId id, ActorActionSource source, Vector2 direction,
        bool driven, float duration)
    {
        if (actor?.data == null || !actor.isAlive() || World.world == null) return null;
        long key = actor.id;
        double now = World.world.getCurWorldTime();
        ActorActionClip clip = ActorActionClips.Get(id);
        float seconds = duration > 0f ? duration : source == ActorActionSource.NativeAttack
            ? clip.Action + clip.Recovery : clip.Total;
        while (true)
        {
            if (!active.TryGetValue(key, out ActorAction current))
            {
                var first = new ActorAction(actor, id, source, direction, now, driven, seconds);
                if (active.TryAdd(key, first)) return first;
                continue;
            }
            if (current.Actor == actor && current.IsActive(now))
            {
                if (source < current.Source || driven && current.Driven) return null;
                if (source == ActorActionSource.Activity && current.Source == source && current.Id == id)
                {
                    current.Extend(now + seconds);
                    return current;
                }
            }
            var next = new ActorAction(actor, id, source, direction, now, driven, seconds);
            if (driven && current.Actor == actor && current.Identity == actor.data && current.IsActive(now) &&
                current.Source is ActorActionSource.NativeAttack or ActorActionSource.Ability && !actor.under_forces)
                next.ContinueFrom(current, now);
            if (active.TryUpdate(key, next, current)) return next;
        }
    }

    /// <summary>按人物读取已登记且仍有效的动作。</summary>
    internal static bool TryRead(Actor actor, double now, out ActorAction action)
    {
        if (active.TryGetValue(actor.id, out action) && action.Actor == actor && action.IsActive(now)) return true;
        action = null;
        return false;
    }

    /// <summary>日常动作所在行为结束时归还，保留同时开始的招式。</summary>
    internal static void EndActivity(Actor actor, ActorActionId id)
    {
        if (active.TryGetValue(actor.id, out ActorAction action) && action.Actor == actor &&
            action.Id == id && action.Source == ActorActionSource.Activity) action.Dispose();
    }

    /// <summary>按启动时的人物编号和本次实例移除，适用于回收或再分配。</summary>
    internal static void End(long actorId, ActorAction action) => entries.Remove(new(actorId, action));

    /// <summary>按实际结束时点回收镜头外的动作。</summary>
    internal static void Prune(double now)
    {
        if (now < nextSweep) return;
        nextSweep = now + .25d;
        foreach (var entry in active)
            if (!entry.Value.IsActive(now)) entries.Remove(entry);
        foreach (var entry in reactions)
            if (!entry.Value.Active(now)) ((ICollection<KeyValuePair<long, Reaction>>)reactions).Remove(entry);
        foreach (var entry in forces)
            if (!entry.Value.Motion.TryRead(entry.Value.Actor, out _, out _))
                ((ICollection<KeyValuePair<long, (Actor, IActorReactionMotion)>>)forces).Remove(entry);
    }

    /// <summary>换图清除所有动作。</summary>
    internal static void Clear()
    {
        active.Clear();
        reactions.Clear();
        forces.Clear();
        nextSweep = 0d;
    }
}
