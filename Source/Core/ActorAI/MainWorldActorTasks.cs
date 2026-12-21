using System;
using System.Collections.Generic;
using ai;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.Performance;
using Friflo.Engine.ECS.Systems;

namespace Cultiway.Core.ActorAI;

/// <summary>用原版建筑、移动和时间运行与小世界共用的设施任务。</summary>
internal sealed class MainWorldActorTasks : BaseSystem, IActorTaskWorld
{
    internal static MainWorldActorTasks Instance { get; } = new();
    private readonly ActorTaskRunner runner;
    private readonly Dictionary<long, (long Version, int Tile)> moves = new();
    /// <summary>主世界差事等待完成的通知。</summary>
    private readonly Dictionary<long, Action<ActorTaskResult>> journeys = new();
    private readonly List<long> poll = new();

    private MainWorldActorTasks()
    {
        runner = new ActorTaskRunner(this);
        runner.Finished += (actor, _, _, result) =>
        {
            if (!journeys.TryGetValue(actor, out var finished)) return;
            journeys.Remove(actor);
            finished(result);
        };
    }

    /// <summary>让人物自行走到现场，开辟时到场后还需运功。回调只记录结果。</summary>
    internal bool TryJourney(Actor actor, WorldTile destination, bool prepare, Action<ActorTaskResult> finished)
    {
        if (destination == null || actor?.data == null || !actor.isAlive() || actor.isInsideSomething() ||
            actor.isInMagnet() || ControllableUnit.isControllingUnit(actor) ||
            !runner.TryStart(prepare ? ActorTaskPlan.PrepareAtSite : ActorTaskPlan.Roam,
                actor.getID(), TileIndex(destination))) return false;
        journeys.Add(actor.getID(), finished);
        actor.cancelAllBeh();
        PathFinder.Instance.Cancel(actor);
        actor.stopMovement();
        return true;
    }

    /// <summary>给选定的原版角色接一次试点任务。</summary>
    internal bool TryAssign(Actor actor, Building building)
    {
        if (actor?.data == null || !actor.isAlive() || actor.current_tile == null || actor.isInsideSomething() ||
            building == null || !building.isUsable() || ControllableUnit.isControllingUnit(actor) ||
            !runner.TryAssign(actor.getID(), building.getID())) return false;
        actor.cancelAllBeh();
        PathFinder.Instance.Cancel(actor);
        return true;
    }

    /// <summary>正在执行新任务的角色由对应任务决定动作。</summary>
    internal bool Owns(Actor actor) => actor?.data != null && runner.Owns(actor.getID());

    /// <summary>跨界交接发生在原版移动权撤回之后。</summary>
    internal event Action<long> Departed;

    /// <summary>跨界前撤回本地订单、预留和规划缓存。</summary>
    internal void Depart(Actor actor)
    {
        Cancel(actor);
        Departed?.Invoke(actor.id);
    }

    /// <summary>取消当前试点任务。原版会在之后的正常更新中重选行为。</summary>
    internal void Cancel(Actor actor)
    {
        if (actor?.data != null) runner.Cancel(actor.getID());
    }

    /// <summary>在换地图前释放主世界任务。</summary>
    internal void Clear()
    {
        AerialActors.Clear();
        Wildlife.Clear();
        runner.Clear();
    }

    /// <inheritdoc />
    protected override void OnUpdateGroup() => Tick(SimulationTime.Now);

    /// <summary>提取已有移动的完成反馈，推进已唤醒的任务。</summary>
    internal void Tick(double time)
    {
        AerialActors.Tick(time, runner);
        poll.Clear();
        poll.AddRange(moves.Keys);
        poll.Sort();
        foreach (long id in poll)
        {
            var request = moves[id];
            Actor actor = World.world.units.get(id);
            bool alive = actor != null && actor.isAlive() && !ControllableUnit.isControllingUnit(actor);
            if (alive && !actor.is_moving && actor.tile_target != null) actor.updatePathMovement();
            bool arrived = alive && actor.current_tile != null && TileIndex(actor.current_tile) == request.Tile &&
                           !actor.is_moving;
            if (alive && !arrived && (actor.tile_target != null || actor.isUsingPath() || actor.is_moving)) continue;
            moves.Remove(id);
            runner.PostMove(id, request.Version, arrived ? ActorMoveResult.Arrived : ActorMoveResult.Failed);
        }
        runner.Tick(time);
    }

    /// <inheritdoc />
    public bool TryGetActorTile(long id, out int tile)
    {
        tile = -1;
        Actor actor = World.world.units.get(id);
        if (actor == null || !actor.isAlive() || actor.current_tile == null ||
            ControllableUnit.isControllingUnit(actor)) return false;
        tile = TileIndex(actor.current_tile);
        return true;
    }

    /// <inheritdoc />
    public bool TryGetUseTile(long actor, long target, out int tile)
    {
        tile = -1;
        Building building = World.world.buildings.get(target);
        WorldTile anchor = building?.current_tile;
        if (anchor == null || !building.isUsable()) return false;
        BuildingFundament footprint = building.asset.fundament;
        for (int x = anchor.x - footprint.left; x <= anchor.x + footprint.right; x++)
        {
            WorldTile point = World.world.GetTile(x, anchor.y - footprint.bottom - 1);
            if (point == null || !point.Type.ground || point.Type.block || point.hasBuilding()) continue;
            tile = TileIndex(point);
            return true;
        }
        return false;
    }

    /// <inheritdoc />
    public bool StartMove(long id, long version, int tile)
    {
        Actor actor = World.world.units.get(id);
        if (actor == null || (uint)tile >= (uint)(MapBox.width * MapBox.height)) return false;
        WorldTile point = World.world.GetTileSimple(tile % MapBox.width, tile / MapBox.width);
        if (actor.goTo(point) != ExecuteEvent.True) return false;
        moves.Add(id, (version, tile));
        return true;
    }

    /// <inheritdoc />
    public void StopMove(long id)
    {
        moves.Remove(id);
        Actor actor = World.world.units.get(id);
        if (actor == null || !actor.isAlive()) return;
        PathFinder.Instance.Cancel(actor);
        actor.stopMovement();
    }

    /// <summary>转换成与小世界一致的连续格子编号。</summary>
    private static int TileIndex(WorldTile tile) => tile.y * MapBox.width + tile.x;
}
