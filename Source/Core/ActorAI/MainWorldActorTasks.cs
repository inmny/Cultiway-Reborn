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
    private readonly Dictionary<long, (long Version, int Tile, long Submission)> moves = new();
    /// <summary>主世界差事等待完成的通知。</summary>
    private readonly Dictionary<long, (Action<ActorTaskResult> Finish, Func<TravelState> Check)> journeys = new();
    private readonly List<long> poll = new();

    private MainWorldActorTasks()
    {
        runner = new ActorTaskRunner(this);
        runner.Finished += (actor, _, _, result) =>
        {
            if (!journeys.TryGetValue(actor, out var finished)) return;
            journeys.Remove(actor);
            finished.Finish(result);
        };
    }

    /// <summary>让人物自行走到现场，开辟时到场后还需运功。回调只记录结果。</summary>
    internal bool TryJourney(Actor actor, WorldTile destination, bool prepare, Action<ActorTaskResult> finished,
        Func<bool> reached = null, Func<bool> valid = null) =>
        Travel(actor, destination, prepare ? ActorTaskPlan.PrepareAtSite : ActorTaskPlan.Roam, finished, reached, valid);

    /// <summary>饥饿不能中断求食或紧急撤离。其他任务仍向生存让位。</summary>
    internal bool CanSeekFood(Actor actor) => !runner.Serves(actor.id, TaskNeed.Food | TaskNeed.Safety);

    /// <summary>由玩法提供出行前检查，核心调度不读取物资和饮食配置。</summary>
    internal Func<Actor, WorldTile, ActorTaskPlan, bool> Provision { get; set; }

    /// <summary>共用行程的移动权、失效检查、战斗暂停和完成通知。</summary>
    internal bool Travel(Actor actor, WorldTile destination, ActorTaskPlan plan, Action<ActorTaskResult> finished,
        Func<bool> reached = null, Func<bool> valid = null)
    {
        if (destination == null || actor?.data == null || !actor.isAlive() || actor.isInsideSomething() ||
            actor.isInMagnet() || ControllableUnit.isControllingUnit(actor) ||
            runner.Owns(actor.id) || Provision?.Invoke(actor, destination, plan) == false ||
            !runner.TryStart(plan, actor.getID(), TileIndex(destination))) return false;
        long id = actor.id;
        int tile = TileIndex(destination);
        TravelState Check()
        {
            if (actor?.data?.id != id || !actor.isAlive() || ControllableUnit.isControllingUnit(actor) ||
                ControlledTasks.ControlledTaskOrderService.TryGetActiveOrderId(id, out _) ||
                actor.isStarving() && actor.needsFood() && CanSeekFood(actor) || valid?.Invoke() == false) return TravelState.Release;
            // 撤离本身就是脱战移动。只有实际限制移动、失去行动能力或不可撤退才需要暂停。
            if (Combat.CombatControl.BlocksMovement(actor) || actor.under_forces || actor.isInAir() ||
                actor.is_unconscious) return TravelState.Pause;
            bool contested = actor.has_attack_target || Combat.Tactical.CombatWorldService.IsEngaged(actor);
            if (contested && (!plan.Serves(TaskNeed.Safety) || !Combat.Tactical.CombatWorldService.CanRetreat(actor)))
                return TravelState.Pause;
            return (reached?.Invoke() ?? PathGoal.Reached(actor, tile)) ? TravelState.Reached : TravelState.Travel;
        }
        journeys.Add(id, (finished, Check));
        runner.WatchTravel(id, Check);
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
    internal WorldTile Destination(Actor actor, TaskNeed need) =>
        actor?.data != null && runner.Destination(actor.id, need, out var tile) && (ulong)tile < (ulong)(MapBox.width * MapBox.height)
            ? World.world.GetTileSimple((int)tile % MapBox.width, (int)tile / MapBox.width) : null;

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
            if (!moves.TryGetValue(id, out var request)) continue;
            Actor actor = World.world.units.get(id);
            bool alive = actor != null && actor.isAlive() && !ControllableUnit.isControllingUnit(actor);
            bool superseded = alive && PathFinder.Instance.TryGetCurrentSubmissionToken(actor, out long token) &&
                              token != request.Submission;
            if (journeys.TryGetValue(id, out var journey))
            {
                var state = journey.Check();
                if (superseded || state != TravelState.Travel)
                {
                    bool pause = state == TravelState.Pause;
                    bool reached = !superseded && state == TravelState.Reached;
                    Testing.ExperimentSession.Current?.Add(pause ? "move.interrupted" :
                        reached ? "move.arrived" : superseded ? "move.replaced" : "move.yielded");
                    if (superseded) moves.Remove(id);
                    else StopMove(id);
                    runner.PostMove(id, request.Version, pause ? ActorMoveResult.Interrupted :
                        reached ? ActorMoveResult.Arrived : ActorMoveResult.Yielded);
                    continue;
                }
            }
            if (alive && !superseded && !actor.is_moving && actor.tile_target != null) actor.updatePathMovement();
            bool arrived = alive && !superseded && !actor.is_moving &&
                           (journey.Check != null ? journey.Check() == TravelState.Reached : PathGoal.Reached(actor, request.Tile));
            if (alive && !superseded && !arrived && (actor.tile_target != null || actor.isUsingPath() || actor.is_moving)) continue;
            moves.Remove(id);
            Testing.ExperimentSession.Current?.Add(!alive ? "move.actorUnavailable" :
                superseded ? "move.replaced" : arrived ? "move.arrived" : "move.stopped");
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
        var foot = World.world.GetTile(UnityEngine.Mathf.FloorToInt(actor.current_position.x),
            UnityEngine.Mathf.FloorToInt(actor.current_position.y));
        if (foot == null) return false;
        tile = TileIndex(foot);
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
        WorldTile nearest = null;
        Actor owner = World.world.units.get(actor);
        for (int x = anchor.x - footprint.left; x <= anchor.x + footprint.right; x++)
        {
            WorldTile point = World.world.GetTile(x, anchor.y - footprint.bottom - 1);
            if (point == null || !point.Type.ground || point.Type.block || point.hasBuilding()) continue;
            if (nearest == null || owner != null && ((UnityEngine.Vector2)point.posV3 - owner.current_position).sqrMagnitude <
                ((UnityEngine.Vector2)nearest.posV3 - owner.current_position).sqrMagnitude) nearest = point;
        }
        if (nearest == null) return false;
        tile = TileIndex(nearest);
        return true;
    }

    /// <inheritdoc />
    public bool StartMove(long id, long version, int tile)
    {
        Actor actor = World.world.units.get(id);
        if (actor == null || (uint)tile >= (uint)(MapBox.width * MapBox.height)) return false;
        WorldTile point = World.world.GetTileSimple(tile % MapBox.width, tile / MapBox.width);
        if (actor.goTo(point) != ExecuteEvent.True)
        {
            Testing.ExperimentSession.Current?.Add("move.rejected");
            return false;
        }
        PathFinder.Instance.TryGetCurrentSubmissionToken(actor, out long token);
        moves[id] = (version, tile, token);
        return true;
    }

    /// <inheritdoc />
    public void StopMove(long id)
    {
        if (!moves.Remove(id, out var request)) return;
        Actor actor = World.world.units.get(id);
        if (actor == null || !actor.isAlive()) return;
        if (request.Submission > 0)
        {
            if (!PathFinder.Instance.CancelOwned(actor, request.Submission)) return;
        }
        else if (PathFinder.Instance.TryGetCurrentSubmissionToken(actor, out _) ||
                 actor.tile_target == null || TileIndex(actor.tile_target) != request.Tile) return;
        actor.stopMovement();
    }

    /// <summary>转换成与小世界一致的连续格子编号。</summary>
    private static int TileIndex(WorldTile tile) => tile.y * MapBox.width + tile.x;
}
