using System;
using System.Collections.Generic;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core.Combat;
using Cultiway.Core.Performance;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using UnityEngine;
using strings;

namespace Cultiway.Core.ActorAI;

/// <summary>主地图在场的飞行者。只收已创建对应身体的实例，交接后由所在空间继续推进。</summary>
internal static class AerialActors
{
    /// <summary>在场人物与动作配对，防止原版角色池复用旧进度。</summary>
    private sealed class Member(Actor actor, AerialAction action)
    {
        internal readonly Actor Actor = actor;
        internal readonly long Id = actor.id;
        internal readonly AerialAction Action = action;
        internal bool Valid => Actor?.data?.id == Id && Actor.isAlive() && Actor.asset.has_avatar_prefab &&
            (Action.Vertical ? Actor.getActorComponent<UFO>() != null : Actor.getActorComponent<Dragon>() != null);
    }

    private static readonly Dictionary<long, Member> active = new();
    private static readonly List<Member> order = new();
    private static readonly DecisionSpace decisions = new();
    private static readonly List<Member> choosing = new();
    private static readonly List<CreatureNeeds> needs = new();
    private static CreatureIntent[] results = Array.Empty<CreatureIntent>();
    private static readonly List<Actor> victims = new();
    private static readonly List<Vector2Int> cells = new();

    /// <summary>忽略暂停和临时控制。接管的角色在没有行动时也不会退回原版决策。</summary>
    internal static bool Owns(Actor actor) => actor?.asset?.has_avatar_prefab == true && actor.data != null &&
        (actor.getActorComponent<Dragon>() != null || actor.getActorComponent<UFO>() != null);

    /// <summary>只在逻辑线程登记。正在离场和已经死亡的角色不能由旧回调重新加入。</summary>
    internal static AerialAction Enroll(Actor actor, AerialAction resume = null)
    {
        if (!SimulationTime.IsBound || !Owns(actor) || !actor.isAlive() || ModClass.I.SubWorldManager?.IsAway(actor) == true) return null;
        if (active.TryGetValue(actor.id, out var current) && current.Actor == actor && current.Valid) return current.Action;
        if (actor.hasTask()) actor.cancelAllBeh();
        var action = resume ?? AerialAction.Create(actor);
        action.Bind(actor);
        action.LastTick = SimulationTime.Now;
        active[actor.id] = new Member(actor, action);
        decisions.Schedule(actor.id, action.LastTick);
        return action;
    }

    /// <summary>取消待办，交给另一世界时只留下动作。</summary>
    internal static AerialAction Depart(Actor actor)
    {
        decisions.Remove(actor.id);
        if (!active.Remove(actor.id, out var entry) || entry.Actor != actor) return null;
        if (entry.Action.Vertical) actor.getActorComponent<UFO>()?.hideBeam();
        entry.Action.Memory.Target = 0;
        entry.Action.Memory.Intent = CreatureIntent.Roam;
        entry.Action.Reconsider = 0;
        return entry.Action;
    }

    /// <summary>受击后下一步重查敌我，现场攻击仍然通过出手帧确认。</summary>
    internal static void WakeUp(Actor actor, BaseSimObject attacker)
    {
        if (Enroll(actor) is not { } action) return;
        if (attacker is Actor enemy && enemy != actor && enemy.isAlive()) actor.addAggro(enemy);
        action.Wake = true;
        decisions.Schedule(actor.id, SimulationTime.Now);
    }

    /// <summary>地图清场不保留原版引用。</summary>
    internal static void Clear()
    {
        active.Clear();
        decisions.Clear();
        order.Clear();
        choosing.Clear();
        needs.Clear();
        victims.Clear();
    }

    private static bool Suspended(Actor actor) => actor.current_tile == null || actor.under_forces || actor.isInMagnet() ||
        actor.isInsideSomething() || ControllableUnit.isControllingUnit(actor) || CombatControl.Incapacitated(actor);

    /// <summary>主图只在到期时读邻域。数值评分与其他角色共享线程预算，逐步推进动作与伤害。</summary>
    internal static void Tick(double now, ActorTaskRunner tasks)
    {
        if (active.Count == 0) return;
        order.Clear();
        order.AddRange(active.Values);
        choosing.Clear();
        needs.Clear();
        while (decisions.Take(now, out long id))
        {
            if (!active.TryGetValue(id, out var member) || !member.Valid) continue;
            var actor = member.Actor;
            var action = member.Action;
            if (!Suspended(actor))
            {
                var foot = actor.current_position;
                var memory = action.Memory;
                Actor seen = null;
                float best = float.PositiveInfinity;
                if (!WorldLawLibrary.world_law_peaceful_monsters.isEnabled() || action.Vertical)
                    CombatTargeting.ForEachActor(actor, foot, 20, CombatTargeting.TargetDisposition.Any, other =>
                    {
                        if (!Enemy(actor, other)) return;
                        float score = (other.current_position - foot).sqrMagnitude * (other.id == memory.Target ? .65f : 1f);
                        if (score > best || score == best && seen != null && other.id > seen.id) return;
                        best = score;
                        seen = other;
                    });
                bool searching = memory.Remember(now, foot, seen?.id ?? 0, seen?.current_position,
                    memory.Target != 0 && Enemy(actor, World.world.units.get(memory.Target)));
                needs.Add(action.Observe(id, actor.getHealthRatio(), foot, seen?.current_position, CanLand(actor), searching));
                choosing.Add(member);
            }
            decisions.Schedule(id, now + (action.Memory.Target == 0 ? .55 : .18));
        }
        if (needs.Count > results.Length) results = new CreatureIntent[Mathf.NextPowerOfTwo(needs.Count)];
        tasks.ComputeRanges(needs.Count, (begin, end) =>
        {
            for (int i = begin; i < end; ++i) results[i] = needs[i].Choose();
        });
        for (int i = 0; i < choosing.Count; ++i)
        {
            var member = choosing[i];
            if (!member.Valid) continue;
            var action = member.Action;
            action.Memory.Intent = results[i];
            var actor = member.Actor;
            if (!action.CanTurn) continue;
            if (action.Memory.Target != 0) action.Right = action.Memory.Point.x > actor.current_position.x;
            if (action.Destination(actor.id, actor.current_position) is { } goal)
            {
                if (actor.is_moving && action.Memory.Intent == CreatureIntent.Roam) continue;
                var tile = World.world.GetTile(Mathf.Clamp((int)goal.x, 0, MapBox.width - 1), Mathf.Clamp((int)goal.y, 0, MapBox.height - 1));
                if (tile != null && tile != actor.tile_target) actor.goTo(tile, true, true, true);
            }
            else if (actor.is_moving || actor.isUsingPath()) actor.stopMovement();
        }
        foreach (var member in order)
        {
            if (!active.TryGetValue(member.Id, out var registered) || registered != member) continue;
            if (!member.Valid || ModClass.I.SubWorldManager.IsAway(member.Actor))
            {
                decisions.Remove(member.Id);
                active.Remove(member.Id);
                continue;
            }
            var actor = member.Actor;
            var action = member.Action;
            float delta = (float)(now - action.LastTick);
            action.LastTick = now;
            if (delta <= 0 || Suspended(actor)) continue;
            var before = action.State;
            bool strike = action.Advance(delta, CanLand(actor));
            if (before != action.State || action.Age <= delta) Present(actor, action);
            var animation = action.Vertical ? actor.getActorComponent<UFO>().beamAnim : actor.getActorComponent<Dragon>().spriteAnimation;
            if ((!action.Vertical || action.Projecting) && animation?.frames is { Length: > 0 } frames)
            {
                int frame = action.FrameIndex(animation.timeBetweenFrames, frames.Length);
                if (animation.currentFrameIndex != frame) animation.setFrameIndex(frame);
            }
            if (!action.Vertical && !action.CanTurn) actor.setFlip(!action.Right);
            actor.position_height = action.Height;
            if (strike && !CombatControl.BlocksCast(actor)) Strike(actor, action);
        }
        order.Clear();
        choosing.Clear();
    }

    private static bool CanLand(Actor actor) => actor.current_tile.Type.ground && !actor.current_tile.Type.block;

    private static bool Enemy(Actor actor, Actor other) => other?.data != null && other != actor && other.isAlive() &&
        other.asset.can_be_killed_by_stuff && !other.isInsideSomething() && !other.isInMagnet() &&
        SkillTargetRelationResolver.HasHostileRelation(actor, other);

    /// <summary>只驱动已有的身体与光束帧，不交付原版任务。</summary>
    private static void Present(Actor actor, AerialAction action)
    {
        if (action.Vertical)
        {
            var projection = actor.getActorComponent<UFO>();
            if (action.Projecting) projection.startBeam();
            else projection.hideBeam();
            return;
        }
        actor.setFlying(action.Airborne);
        actor.setFlip(!action.Right);
        var dragon = actor.getActorComponent<Dragon>();
        dragon.setFrames(action.State, true);
        dragon.spriteAnimation.looped = action.State is DragonState.Fly or DragonState.SleepLoop;
    }

    /// <summary>同一组地块交给地表、建筑和人体。写回前先收集，受击时允许目标退场。</summary>
    private static void Strike(Actor actor, AerialAction action)
    {
        if (!action.Vertical && WorldLawLibrary.world_law_peaceful_monsters.isEnabled()) return;
        var foot = actor.current_position;
        var origin = Vector2Int.FloorToInt(foot);
        cells.Clear();
        foreach (var delta in action.Coverage(action.Right)) cells.Add(origin + delta);
        var volume = new SpellVolume(foot, Vector3.one * action.Reach, Vector2.right, !action.Diving);
        WorldInfluence.Apply(new SpellGroundFootprint(volume, foot, cells: cells), action.Material, 2.5f, actor);
        victims.Clear();
        CombatTargeting.ForEachActor(actor, foot, action.Reach + 2, CombatTargeting.TargetDisposition.Any, other =>
        {
            if (Enemy(actor, other) && action.Covers(Vector2Int.FloorToInt(other.current_position) - origin, action.Right)) victims.Add(other);
        });
        foreach (var victim in victims)
        {
            if (!Enemy(actor, victim)) continue;
            var element = action.Element;
            victim.GetExtend().ResolveHit(action.Force(actor), ref element, actor, AttackType.Other, false, null);
        }
        victims.Clear();
    }
}
