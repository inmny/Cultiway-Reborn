using System;
using System.Collections.Generic;
using Cultiway.Core.ActorAI;
using Cultiway.Core.Components;
using Cultiway.Core.SubWorlds.Objects;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Core.SubWorlds.Runtime;

/// <summary>本地角色登记和任务的世界接点。</summary>
internal sealed partial class SubWorldRuntime : IActorTaskWorld
{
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
        movement.Flying = AssetManager.actor_library.get(asset)?.flying == true ||
            sourceActorId > 0 && World.world.units.get(sourceActorId)?.isFlying() == true;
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
        if (Layer != null)
        {
            long person = entity.GetComponent<SubWorldActor>().SourceActorId;
            Layer.Following.Remove(person);
            Layer.Arrival.Remove(person);
            Layer.InterruptedHarvest.Remove(person);
            Layer.Effects.Remove(person);
            Layer.Recovery.Remove(person);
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
