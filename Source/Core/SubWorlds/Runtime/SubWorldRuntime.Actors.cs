using System;
using System.Collections.Generic;
using Cultiway.Core.ActorAI;
using Cultiway.Core.Components;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.SubWorlds.Objects;
using Friflo.Engine.ECS;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Core.SubWorlds.Runtime;

/// <summary>本地角色登记和任务的世界接点。</summary>
internal sealed partial class SubWorldRuntime : IActorTaskWorld
{
    /// <summary>由当地时钟驱动驻留者的持续能力。只在角色所属场景提交阶段调用。</summary>
    internal static event Action<ActorExtend, float> ResidentTick;

    private readonly Systems.Logic.StatusTickSystem.ResidentTicks statusTicks = new();

    /// <summary>重生失败可能撤走角色，离开枚举后再处理到期的身体。</summary>
    private readonly List<Entity> dueBodies = new();
    private readonly List<long> landed = new();

    /// <summary>独立动画按在场时钟越过关键帧，镜头隐藏时同样生效。</summary>
    private void TickResidents()
    {
        foreach (var entry in actors)
        {
            ref var motion = ref entry.Value.GetComponent<SubWorldMovement>();
            ref var resident = ref entry.Value.GetComponent<SubWorldActor>();
            long actorId = resident.SourceActorId;
            var self = Combat?.ReadBody(entry.Key);
            var actor = self?.Person ?? (actorId > 0 ? World.world.units.get(actorId) : null);
            if (actor?.data == null) continue;
            if (!actor.hasHealth() && motion.Animation is { } falling)
            {
                motion.MovementLocked = true;
                if (falling.Descend(Clock.Profile.fixed_step)) landed.Add(actorId);
                entry.Value.GetComponent<Position>().value.z = falling.Height;
                motion.Flying = falling.Height > 0;
                continue;
            }
            // 原版的逐帧缩放随人物批次一起挂起。切换形态期间，视图和接触每步取相同的当前尺度。
            bool morph = resident.ActorAssetId != actor.asset.id;
            bool scaling = actor.actor_scale != actor.target_scale && actor.target_scale > 0f;
            if (scaling) actor.updateChangeScale(Clock.Profile.fixed_step);
            if (morph)
            {
                resident.ActorAssetId = actor.asset.id;
                motion.Animation = null;
                motion.BindAppearance(actor);
                if (!motion.Flying) entry.Value.GetComponent<Position>().value.z = 0;
            }
            if (self != null && (morph || scaling))
            {
                self.Height = Content.Combat.SpatialActorPose.Height(actor);
                self.Maximum = actor.getMaxHealth();
            }
            // 挂起的批次不会替当地来客刷新属性。由本地时钟在生效、解除或换装后刷新一次。
            if (actor.isStatsDirty())
            {
                actor.updateStats();
                motion.MoveSpeedTilesPerSecond = Mathf.Max(.5f, actor.stats["speed"] * PathfindingConfig.Default.WalkSpeedScale);
                if (self != null) self.Maximum = actor.getMaxHealth();
            }
            motion.MovementLocked = Core.Combat.CombatControl.BlocksMovement(actor) || self != null && Combat.Scene.FrozenAt(self);
            if (actor.TryGetExtend(out var owner))
            {
                statusTicks.Advance(owner.E, Clock.Profile.fixed_step);
                if (owner.HasComponent<Content.Components.Nirvana>())
                {
                    motion.MovementLocked = true;
                    ref var phase = ref owner.E.GetComponent<Content.Components.Nirvana>();
                    if (Clock.LocalTime * Content.YaoBeasts.YaoTime.UnitsPerSecond >= phase.ExpiresAt ||
                        (long)Clock.LocalTime != (long)(Clock.LocalTime - Clock.Profile.fixed_step))
                        dueBodies.Add(owner.E);
                    continue;
                }
                if (owner.E.TryGetComponent(out Skills.Components.SkillCooldownRuntime cooldown))
                    cooldown.Advance(Clock.Profile.fixed_step);
                ResidentTick?.Invoke(owner, Clock.Profile.fixed_step);
            }
            var animation = motion.Animation;
            if (animation == null) continue;
            ref var position = ref entry.Value.GetComponent<Position>();
            var target = Combat?.TargetOf(entry.Key);
            if (Core.Combat.CombatControl.Incapacitated(actor) || self != null && Combat.Scene.FrozenAt(self)) continue;
            bool canLand = Navigation.IsTerrainPassable(motion.CurrentTileIndex);
            var memory = animation.Memory;
            if (Clock.LocalTime >= animation.Reconsider || (target?.Person?.id ?? 0) != memory.Target && target != null)
            {
                bool searching = memory.Remember(Clock.LocalTime, position.value, target?.Person?.id ?? 0,
                    target?.Foot, memory.Target != 0 && Combat?.Scene.FindPerson(memory.Target)?.Alive == true);
                memory.Intent = animation.Observe(actorId, actor.getHealthRatio(), position.value, target?.Foot, canLand, searching).Choose();
                animation.Reconsider = Clock.LocalTime + (target == null ? .55 : .18);
                if (animation.CanTurn && target != null) motion.FacingRight = target.Foot.x > position.x;
                if (animation.CanTurn && !Tasks.Owns(entry.Key) && animation.Destination(actorId, position.value) is { } goal)
                {
                    var cell = Vector2Int.FloorToInt(goal);
                    if (Grid.Contains(cell.x, cell.y)) Tasks.TryStart(ActorTaskPlan.Roam, entry.Key, Grid.GetIndex(cell.x, cell.y));
                }
            }
            if (animation.CanTurn) animation.Right = motion.FacingRight;
            bool attack = animation.Advance(Clock.Profile.fixed_step, canLand);
            if (!animation.CanTurn && Tasks.IsRunning(entry.Key, ActorTaskPlan.Roam)) CancelTask(entry.Key);
            motion.FacingRight = animation.Right;
            motion.Flying = animation.Airborne;
            position.value.z = animation.Height;
            if (attack && !Core.Combat.CombatControl.BlocksCast(actor)) Combat?.Strike(entry.Key, animation, motion.FacingRight);
        }
        statusTicks.Flush();
        foreach (var entity in dueBodies)
        {
            if (entity.IsNull || !entity.HasComponent<Content.Components.Nirvana>() ||
                !entity.TryGetComponent(out ActorBinder binder) || binder.Actor?.data?.id != binder.ID ||
                !ModClass.I.SubWorldManager.TryGetVisitor(binder.ID, out long world, out _) || world != InstanceId) continue;
            var phase = entity.GetComponent<Content.Components.Nirvana>();
            Content.YaoBeasts.YaoNirvanaService.Update(binder.Actor.GetExtend(), ref phase);
        }
        dueBodies.Clear();
        foreach (long person in landed) ModClass.I.SubWorldManager.ReleaseFallen(person, true);
        landed.Clear();
    }

    /// <summary>本地随行者停止自身寻路，使用领队已提交的脚点和当前格。</summary>
    internal void FollowPosition(long local, Entity member, Entity driver)
    {
        if (Tasks.Owns(local)) CancelTask(local);
        ref var move = ref member.GetComponent<SubWorldMovement>();
        if (move.TargetTileIndex >= 0 || move.NextTileIndex >= 0) movementSystem.Stop(member);
        ref var lead = ref driver.GetComponent<SubWorldMovement>();
        move.CurrentTileIndex = lead.CurrentTileIndex;
        move.FacingRight = lead.FacingRight;
        member.GetComponent<Position>().value = driver.GetComponent<Position>().value;
    }

    /// <summary>本场的实际成员，按本地编号索引。</summary>
    private readonly Dictionary<long, Entity> actors = new();
    private readonly Dictionary<long, (long Version, int Target)> taskMoves = new();
    /// <summary>存档保留人物编号进度。</summary>
    internal long LastActorId { get; set; }

    /// <summary>小世界按自己的逻辑时间推进角色任务。</summary>
    internal ActorTaskRunner Tasks { get; }
    /// <summary>每一界独立持有协调活动和在场席位。</summary>
    internal Coordination.CoordinatedActivityService Activities { get; }
    /// <summary>仅接收本地编号和本地逻辑秒。</summary>
    internal DecisionSpace Decisions { get; } = new();

    /// <summary>在本地创建角色，读档继续使用原编号。</summary>
    internal Entity AddActor(string asset, Vector3 position, SubWorldVisual visual, SubWorldMovement movement,
        long localId = 0, long sourceActorId = 0)
    {
        if (localId == 0) localId = ++LastActorId;
        else LastActorId = Math.Max(LastActorId, localId);
        Actor source = sourceActorId > 0 ? World.world.units.get(sourceActorId) : null;
        movement.Flying = source?.isFlying() ?? AssetManager.actor_library.get(asset)?.flying == true;
        movement.FacingRight = source?.flip ?? false;
        Entity entity = entityStore.CreateEntity(new Position(position),
            new SubWorldActor(asset, localId, sourceActorId), visual, movement);
        actors.Add(localId, entity);
        if (sourceActorId > 0) Activities.Opportunities.Schedule(sourceActorId, Clock.LocalTime + 1);
        return entity;
    }

    /// <summary>按本地角色编号查询，跨世界人物和本地调试单位走同一路径。</summary>
    internal bool TryGetActor(long id, out Entity entity) => actors.TryGetValue(id, out entity) && !entity.IsNull;

    /// <summary>按当前已到达格子选中一个人物。</summary>
    internal bool TryGetActorAtTile(int tile, out Entity entity)
    {
        foreach (Entity candidate in actors.Values)
        {
            if (candidate.GetComponent<SubWorldMovement>().CurrentTileIndex != tile) continue;
            entity = candidate;
            return true;
        }
        entity = default;
        return false;
    }

    /// <summary>在当前空间短距转移。结束旧步和旧意图，保留原人物身份。</summary>
    internal bool TryRelocate(long local, int tile)
    {
        if (!TryGetActor(local, out var entity) || !Navigation.IsTerrainPassable(tile) ||
            Buildings.TryGetAtTile(tile, out _) || Tasks.Owns(local) && !Tasks.IsRunning(local, ActorTaskPlan.Roam) ||
            Combat?.Engaged(local) == true) return false;
        ref var movement = ref entity.GetComponent<SubWorldMovement>();
        if (movement.MovementLocked || movement.Flying) return false;
        if (Tasks.Owns(local)) CancelTask(local);
        movementSystem.Stop(entity);
        movement.CompleteIntent();
        movement.CurrentTileIndex = tile;
        entity.GetComponent<Position>().value = GetTileCenter(tile);
        return true;
    }

    /// <summary>结束行为和寻路后删除角色。</summary>
    internal void RemoveActor(Entity entity)
    {
        long id = entity.GetComponent<SubWorldActor>().LocalId;
        long person = entity.GetComponent<SubWorldActor>().SourceActorId;
        if (person > 0 && (Layer != null || IndependentBattle != null))
        {
            Battle.Travellers.Remove(person);
            Battle.Following.Remove(person);
            Battle.Arrival.Remove(person);
            Battle.Effects.Remove(person);
            Battle.Recovery.Remove(person);
            Battle.Shields.Remove(person);
            Battle.Cooldowns.Remove(person);
            Battle.Balance.Remove(person);
        }
        if (Layer != null)
        {
            Layer.Returning.Remove(person);
            Layer.InterruptedHarvest.Remove(person);
        }
        if (person > 0) Activities.Depart(person);
        Decisions.Remove(id);
        CancelTask(id);
        DutyRoster.Remove(id);
        Settlement?.MovedIn.Remove(id);
        Animals.Remove(id);
        movementSystem.Stop(entity);
        actors.Remove(id);
        entity.DeleteEntity();
    }

    /// <summary>把本次移动结束交给新 AI 记账。右键移动并不需要回报。</summary>
    internal void NotifyMovementEnded(Entity entity, int actual)
    {
        nextDutyCheck = 0;
        long actor = entity.GetComponent<SubWorldActor>().LocalId;
        if (!taskMoves.Remove(actor, out var request)) return;
        Tasks.PostMove(actor, request.Version, request.Target == actual ? ActorMoveResult.Arrived : ActorMoveResult.Failed);
    }

    /// <inheritdoc />
    bool IActorTaskWorld.TryGetActorTile(long actor, out int tile)
    {
        tile = -1;
        if (!TryGetActor(actor, out Entity entity)) return false;
        tile = entity.GetComponent<SubWorldMovement>().CurrentTileIndex;
        return true;
    }

    /// <inheritdoc />
    bool IActorTaskWorld.TryGetUseTile(long actor, long target, out int tile)
    {
        tile = -1;
        if (Settlement != null && target == SpringWork)
            return SpawnPoints.TryGet(Generation.SubWorldSpawnPointNames.Spring, out tile) &&
                   Navigation.IsTerrainPassable(tile);
        return (!Resources.TryGetValue((int)target, out var resource) || resource.AvailableAt(Clock.LocalTime)) &&
               TryGetUseTile(target, out tile);
    }

    /// <inheritdoc />
    bool IActorTaskWorld.StartMove(long actor, long version, int tile)
    {
        if (!TryGetActor(actor, out Entity entity) || !Navigation.IsTerrainPassable(tile)) return false;
        taskMoves[actor] = (version, tile);
        movementSystem.StartMove(entity, tile);
        return true;
    }

    /// <inheritdoc />
    void IActorTaskWorld.StopMove(long actor)
    {
        if (taskMoves.Remove(actor) && TryGetActor(actor, out Entity entity)) movementSystem.Stop(entity);
    }

}
