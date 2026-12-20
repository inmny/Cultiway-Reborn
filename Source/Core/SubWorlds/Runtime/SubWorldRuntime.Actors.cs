using System;
using System.Collections.Generic;
using Cultiway.Core.ActorAI;
using Cultiway.Core.Components;
using Cultiway.Core.SubWorlds.Objects;
using Friflo.Engine.ECS;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Core.SubWorlds.Runtime;

/// <summary>本地角色登记和任务的世界接点。</summary>
internal sealed partial class SubWorldRuntime : IActorTaskWorld
{
    private readonly Systems.Logic.StatusTickSystem.ResidentTicks statusTicks = new();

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
            if (actor.TryGetExtend(out var owner))
            {
                statusTicks.Advance(owner.E, Clock.Profile.fixed_step);
                if (owner.E.TryGetComponent(out Skills.Components.SkillCooldownRuntime cooldown))
                    cooldown.Advance(Clock.Profile.fixed_step);
            }
            var animation = motion.Animation;
            if (animation == null) continue;
            ref var position = ref entry.Value.GetComponent<Position>();
            var target = Combat?.TargetOf(entry.Key);
            if (target != null && animation.CanTurn && Mathf.Abs(target.Foot.x - position.x) > .1f)
                motion.FacingRight = target.Foot.x > position.x;
            var attack = animation.Advance(Clock.Profile.fixed_step, position.value, target, self,
                Navigation.IsTerrainPassable(motion.CurrentTileIndex), motion.FacingRight);
            motion.Flying = animation.Airborne;
            position.value.z = animation.Height;
            if (attack) Combat?.Strike(entry.Key, animation, motion.FacingRight);
        }
        statusTicks.Flush();
    }

    private readonly Dictionary<long, Entity> actors = new();
    private readonly Dictionary<long, (long Version, int Target)> taskMoves = new();
    /// <summary>存档保留人物编号进度。</summary>
    internal long LastActorId { get; set; }

    /// <summary>小世界按自己的逻辑时间推进角色任务。</summary>
    internal ActorTaskRunner Tasks { get; }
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

    /// <summary>结束行为和寻路后删除角色。</summary>
    internal void RemoveActor(Entity entity)
    {
        long id = entity.GetComponent<SubWorldActor>().LocalId;
        long person = entity.GetComponent<SubWorldActor>().SourceActorId;
        if (person > 0 && (Layer != null || IndependentBattle != null))
        {
            Battle.Effects.Remove(person);
            Battle.Recovery.Remove(person);
            Battle.Shields.Remove(person);
            Battle.Cooldowns.Remove(person);
            Battle.Balance.Remove(person);
        }
        if (Layer != null)
        {
            Layer.Following.Remove(person);
            Layer.Arrival.Remove(person);
            Layer.Returning.Remove(person);
            Layer.InterruptedHarvest.Remove(person);
        }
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
        return (!Resources.TryGetValue((int)target, out var resource) || !resource.Depleted) &&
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
