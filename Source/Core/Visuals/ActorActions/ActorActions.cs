using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using UnityEngine;

namespace Cultiway.Core.Visuals.ActorActions;

/// <summary>动作替换顺序。轻微受击和日常动作让位给实际招式。</summary>
internal enum ActorActionSource { Activity, Reaction, NativeAttack, Ability }

/// <summary>一个角色当前的一次动作。用本次实例结束，旧回调无法移除新动作。</summary>
internal sealed class ActorAction(Actor actor, ActorActionId id, ActorActionSource source, Vector2 direction,
    double now, bool driven, float duration) : IDisposable
{
    internal readonly Actor Actor = actor;
    internal readonly ActorData Identity = actor.data;
    internal readonly ActorActionId Id = id;
    internal readonly ActorActionSource Source = source;
    internal readonly ActorActionClip Clip = ActorActionClips.Get(id);
    internal bool Driven { get; private set; } = driven;
    private double startedAt = source == ActorActionSource.NativeAttack
        ? now - ActorActionClips.Get(id).Preparation : now;
    private readonly bool looping = source == ActorActionSource.Activity && duration > ActorActionClips.Get(id).Total;
    private readonly long actorId = actor.id;
    private double endAt = now + duration;
    private ActorActionPhase phase;
    private float progress;
    internal Vector2 Direction { get; private set; } = direction;
    internal bool IsCurrent => Actor.data == Identity && Actor.isAlive() && !Actor.isInMagnet();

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
        if (Driven) return Clip.Sample(phase, progress);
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
    private static double nextSweep;
    internal static bool HasActive => !active.IsEmpty;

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
    }

    /// <summary>换图清除所有动作。</summary>
    internal static void Clear()
    {
        active.Clear();
        nextSweep = 0d;
    }
}
