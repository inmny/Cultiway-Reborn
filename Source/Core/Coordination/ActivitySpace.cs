using Cultiway.Core.ActorAI;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Core.Coordination;

public sealed partial class CoordinatedActivityService
{
    /// <summary>只有定义与长期群组来源共用。每个世界单独持有席位、时钟和移动订单。</summary>
    internal static readonly CoordinatedActivityService Main = new(null);
    internal readonly SubWorldRuntime Space;
    internal CoordinatedActivityService(SubWorldRuntime space) => Space = space;
    internal long SpaceId => Space?.InstanceId ?? 0;
    internal bool Occupied(long actor) => ActorAssignments.ContainsKey(actor);
    internal bool Invited(long actor) => Invitations.ContainsKey(actor);

    /// <summary>在本地步结束后分批唤醒有真实身份的访客。当地暂停时不推进。</summary>
    internal static event System.Action<CoordinatedActivityService, Actor> Idle;
    internal readonly DecisionSpace Opportunities = new();
    /// <summary>只保留正常结束、尚未交回日程的少量参与者，不占用旧席位。</summary>
    private readonly DecisionSpace handovers = new();

    /// <summary>收尾限制自然换工。玩家控制和紧急事项可立即接管。</summary>
    internal bool HandingOver(Actor actor)
    {
        if (handovers.Empty || actor?.data == null || !handovers.Pending(actor.id, CurrentTime)) return false;
        if (!Present(actor) || actor.has_attack_target || actor.isStarving() || actor.isInMagnet() ||
            ControllableUnit.isControllingUnit(actor) || actor.under_forces ||
            ControlledTasks.ControlledTaskOrderService.TryGetActiveOrderId(actor.id, out _) ||
            (Space == null ? actor.isFighting() || actor.city?.isInDanger() == true ||
                actor.isWarrior() && actor.city?.hasAttackZoneOrder() == true :
                Local(actor.id, out long id) && Space.Combat?.Engaged(id) == true))
        {
            return false;
        }
        return true;
    }

    internal void UpdateVisitors()
    {
        for (int i = 0; i < 32 && Opportunities.Take(CurrentTime, out var person); i++)
        {
            if (!Local(person, out _)) continue;
            Opportunities.Schedule(person, CurrentTime + 1 + person % 4);
            if (!Occupied(person) && ResolveActor(person) is { } actor && LocalFree(actor))
                Idle?.Invoke(this, actor);
        }
    }

    /// <summary>村内临时改派须保留已经接下并正在执行的协调任务。</summary>
    internal bool Working(Actor person) => HandingOver(person) || Occupied(person.id) && person.ai.task?.id == routineTaskId;

    /// <summary>赴约只借用本地移动，不占用工位。</summary>
    internal static readonly ActorTaskPlan Rendezvous = new("rendezvous", 0,
        new(ActorTaskAction.Travel, false, 1), new(ActorTaskAction.Complete, false, 1));

    /// <summary>检查本人的永久编号与所在界。原图人物挂起后不再执行原图订单。</summary>
    internal bool Present(Actor actor)
    {
        if (actor.isRekt() || actor.data == null || !actor.isAlive()) return false;
        var worlds = ModClass.I.SubWorldManager;
        return Space == null ? worlds?.IsAway(actor) != true :
            worlds.Locate(actor, out var location, out _) && location == Space;
    }

    internal Vector3 Foot(Actor actor) => Space == null ? actor.current_position :
        ModClass.I.SubWorldManager.Locate(actor, out _, out var point) ? point : default;

    internal int Tile(Actor actor)
    {
        if (Space == null) return actor.current_tile.tile_id;
        Vector3 point = Foot(actor);
        return Space.Grid.GetIndex(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
    }

    private bool Local(long id, out long local) =>
        ModClass.I.SubWorldManager.TryGetVisitor(id, out long space, out local) && space == SpaceId;

    internal bool LocalFree(Actor actor) => !HandingOver(actor) && Local(actor.id, out long id) &&
        (!Space.Tasks.Owns(id) || Space.Tasks.IsRunning(id, Rendezvous)) &&
        Space.Combat?.Engaged(id) != true;

    /// <summary>到场和移动均走本地网格，无法落脚时等待活动按正常规则超时。</summary>
    private bool LocalPlacement(Actor actor, ParticipantRecord participant, bool move)
    {
        var order = participant.Order;
        if (order.AnchorKind == CoordinationAnchorKind.None) return true;
        if (!Local(actor.id, out long id)) return false;
        int tile = order.TileId;
        if (order.AnchorKind == CoordinationAnchorKind.Actor)
        {
            var anchor = ResolveActor(order.ActorId);
            if (anchor == null) return false;
            tile = Tile(anchor);
        }
        var grid = Space.Grid;
        if ((uint)tile >= grid.TileCount) return false;
        int x = tile % grid.Width + order.Offset.x, y = tile / grid.Width + order.Offset.y;
        if (grid.Contains(x, y) && Space.Navigation.IsTerrainPassable(grid.GetIndex(x, y)))
            tile = grid.GetIndex(x, y);
        var delta = Foot(actor) - Space.GetTileCenter(tile);
        float radius = Mathf.Max(.5f, order.ArrivalRadius);
        bool here = delta.x * delta.x + delta.y * delta.y <= radius * radius;
        if (!move) return here;
        if (Space.Tasks.IsRunning(id, Rendezvous) &&
            (participant.LastResolvedTileId != tile || here && order.HoldPosition)) Space.Tasks.Cancel(id);
        if (!here && !Space.Tasks.Owns(id) && CurrentTime >= participant.NextPathRetryAt)
        {
            participant.NextPathRetryAt = CurrentTime + 1;
            participant.LastResolvedTileId = tile;
            Space.Tasks.TryStart(Rendezvous, id, tile);
        }
        return here;
    }

    /// <summary>过门前归还原界席位和未接邀请，不能留下可继续的回调。</summary>
    internal void Depart(long id)
    {
        Opportunities.Remove(id);
        handovers.Remove(id);
        RemoveInvitationsForActor(id);
        if (ActorAssignments.TryGetValue(id, out var seat) && Activities.TryGetValue(seat.ActivityId, out var activity))
        {
            RemoveParticipant(activity, id);
            if (HasUnrecoverableRequiredRoleLoss(activity)) CancelHere(activity.Id);
        }
    }
}
