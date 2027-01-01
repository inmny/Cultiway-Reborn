using System.Linq;
using Cultiway.Utils.Extension;
using System;
using System.Collections.Generic;
using Cultiway.Core.ActorAI;
using Cultiway.Core.Components;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.Performance;
using Cultiway.Core.SubWorlds.Generation;
using Cultiway.Core.SubWorlds.Objects;
using Cultiway.Core.SubWorlds.Runtime;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Core.SubWorlds;

/// <summary>把主世界人物借给一个小世界。唯一的原人物继续留在原版存档登记中。</summary>
internal sealed partial class SubWorldManager
{
    private readonly Dictionary<long, Visitor> visitors = new();
    private readonly BatchActors parked = new();

    /// <summary>登记洞天的固定入口，人物交接仍走共用入口。</summary>
    internal bool BindPermanentEntrance(long instanceId, Building building)
    {
        if (!runtimes.TryGetValue(instanceId, out var runtime) || runtime.Purpose != Model.SubWorldPurpose.SectDomain ||
            runtime.EntranceId > 0 || building?.current_tile == null ||
            building.current_tile.x != runtime.Anchor.X || building.current_tile.y != runtime.Anchor.Y) return false;
        return TrySetEntrance(instanceId, building);
    }

    /// <summary>洞天门绑定后一直由原宗门持有。</summary>
    internal bool IsPermanentEntrance(Building building)
    {
        if (building?.data == null) return false;
        foreach (var runtime in runtimes.Values)
            if (runtime.Purpose == Model.SubWorldPurpose.SectDomain && runtime.EntranceId == building.getID()) return true;
        return false;
    }

    /// <summary>保留门的占地及门外三乘三格的落脚台。</summary>
    internal bool IsProtectedEntranceTile(WorldTile tile)
    {
        if (tile == null) return false;
        if (tile.hasBuilding() && IsPermanentEntrance(tile.building)) return true;
        foreach (var runtime in runtimes.Values)
            if (runtime.Purpose == Model.SubWorldPurpose.SectDomain && runtime.EntranceId > 0 &&
                Math.Abs(tile.x - runtime.Anchor.X) <= 1 && Math.Abs(tile.y - (runtime.Anchor.Y - 1)) <= 1)
                return true;
        return false;
    }

    /// <summary>主世界人物赴门前使用的步行格。</summary>
    internal static WorldTile EntranceApproach(Building building) => building?.current_tile == null
        ? null
        : World.world.GetTile(building.current_tile.x, building.current_tile.y - 1);

    /// <summary>原版人物仍保留身份，但此时由小世界负责行动。</summary>
    internal bool IsAway(Actor actor) => actor?.data != null && visitors.ContainsKey(actor.getID());

    /// <summary>主地图暂时查不到单位时，核对其编号是否仍由小世界保管。</summary>
    internal bool HasVisitor(long id) => visitors.ContainsKey(id);

    /// <summary>真实身份的时钟随所在空间切换，离场记录不再拥有时间。</summary>
    internal double TimeOf(Actor actor) => actor?.data != null && visitors.TryGetValue(actor.id, out var guest) &&
        guest.Valid && guest.Actor == actor ? guest.Runtime.Clock.LocalTime : World.world.getCurWorldTime();

    /// <summary>取访客所属的场景和当前脚位。身份失效时不能借用主图入口。</summary>
    internal bool Locate(Actor actor, out SubWorldRuntime space, out Vector3 foot)
    {
        space = null;
        foot = default;
        if (actor?.data == null || !visitors.TryGetValue(actor.id, out var guest) ||
            !guest.Valid || guest.Actor != actor) return false;
        space = guest.Runtime;
        foot = guest.Local.GetComponent<Position>().value;
        return true;
    }

    /// <summary>从访客本地位置记事，不能拿主世界的入口冒充事发地点。</summary>
    internal bool TryHistoryPlace(Actor actor, out long space, out int x, out int y)
    {
        space = x = y = 0;
        if (!Locate(actor, out var runtime, out var point)) return false;
        space = runtime.InstanceId;
        x = Mathf.FloorToInt(point.x);
        y = Mathf.FloorToInt(point.y);
        return true;
    }

    /// <summary>把真实访客的脚位投到所属视图。仅供画面使用，战斗查询仍用当地坐标。</summary>
    internal bool TryProject(Actor actor, out Vector3 foot)
    {
        foot = default;
        if (actor?.data == null || !visitors.TryGetValue(actor.id, out var current) || !current.Valid ||
            current.Actor != actor || !worldViews.TryGetValue(current.Runtime.InstanceId, out var view)) return false;
        var local = current.Local.GetComponent<Position>().value;
        var point = view.Origin.TransformPoint(new Vector3(local.x, local.y));
        foot = new Vector3(point.x, point.y, local.z);
        return true;
    }

    /// <summary>随身物件按同一时差换算截止时刻。读档恢复本地记录时不重复换算。</summary>
    internal static event Action<ActorExtend, double> PersonalClockShifted;
    /// <summary>日历进度按真实出发、抵达时刻换算，不依赖访客表更新先后。</summary>
    internal static event Action<ActorExtend, double> PersonalCalendarShifted;

    /// <summary>人物离开原空间并更新访客表后，通知依赖同场资格的服务。</summary>
    internal static event Action<Actor> Arrived;
    internal static event Action<long,long> VisitorDeparted;

    /// <summary>随身状态只换算时间原点。已读回的本地记录沿用原时间。</summary>
    private static void ShiftPersonal(Actor actor, double delta, double destination)
    {
        if (!actor.TryGetExtend(out var owner)) return;
        if (owner.TryGetComponent(out Qiyun luck) && luck.MaxValue > 0)
            owner.E.GetComponent<Qiyun>().Settled += Qiyun.Month(destination) - Qiyun.Month(destination - delta);
        owner.Balance = owner.Balance?.Shift(delta);
        owner.Protection?.Shift(delta);
        PersonalClockShifted?.Invoke(owner, delta);
        PersonalCalendarShifted?.Invoke(owner, WorldCalendar.DayAt(destination) - WorldCalendar.DayAt(destination - delta));
        foreach (var link in owner.E.GetRelations<StatusRelation>())
        {
            var status = link.status;
            if (status.IsNull || !status.HasComponent<StatusAnimationState>() ||
                status.GetIncomingLinks<StatusRelation>().Count != 1) continue;
            ref var view = ref status.GetComponent<StatusAnimationState>();
            if (view.HasStart) view.StartTime += delta;
            if (view.PulseTime != 0) view.PulseTime += delta;
        }
        if (!owner.HasComponent<Content.Components.Nirvana>()) return;
        ref var phase = ref owner.E.GetComponent<Content.Components.Nirvana>();
        float shift = (float)(delta * Content.YaoBeasts.YaoTime.UnitsPerSecond);
        phase.StartedAt += shift;
        phase.ExpiresAt += shift;
    }

    /// <summary>把现有原版建筑设为一个小世界的入口。</summary>
    internal bool TrySetEntrance(long instanceId, Building building)
    {
        if (building == null || !building.isUsable() || !runtimes.TryGetValue(instanceId, out var runtime) ||
            !runtime.AllowsVisitors || runtime.Purpose == Model.SubWorldPurpose.SectDomain && runtime.EntranceId > 0)
            return false;
        long buildingId = building.getID();
        foreach (SubWorldRuntime other in runtimes.Values)
            if (other != runtime && other.EntranceId == buildingId) return false;
        runtime.EntranceId = buildingId;
        return true;
    }

    /// <summary>位于入口附近的真实人物进入小世界。</summary>
    internal bool TryEnter(long instanceId, Actor actor) => AdmitVisitor(instanceId, actor, null);

    /// <summary>复核通过后，在原场地确认出发费用，再创建客身并移交人物。拒绝入场不确认。</summary>
    internal bool AdmitVisitor(long instanceId, Actor actor, Action accepted)
    {
        if (actor?.data == null || !actor.isAlive() || actor.batch == null || actor.current_tile == null ||
            actor.isInsideSomething() || actor.isInMagnet() || IsAway(actor) ||
            !runtimes.TryGetValue(instanceId, out SubWorldRuntime runtime) || runtime.Evacuating || !runtime.AllowsVisitors ||
            !runtime.AllowsMember(actor)) return false;
        Building entrance = World.world.buildings.get(runtime.EntranceId);
        if (runtime.Port?.Moving == true || entrance == null || !entrance.isUsable()) return false;
        WorldTile point = entrance.current_tile;
        if (point == null || Math.Abs(actor.current_tile.x - point.x) > 2 ||
            Math.Abs(actor.current_tile.y - point.y) > 2 ||
            !runtime.SpawnPoints.TryGet(SubWorldSpawnPointNames.Entry, out int tile) ||
            !runtime.Navigation.IsTerrainPassable(tile)) return false;

        if (CooperativeSimulationRunner.Instance.Executing) return false;
        CooperativeSimulationRunner.Instance.DrainToBoundary();
        if (runtime.EntranceId != entrance.id || !actor.isAlive() || actor.batch == null || !entrance.isUsable() || actor.isInsideSomething() ||
            !runtime.AllowsMember(actor) ||
            actor.current_tile == null || Math.Abs(actor.current_tile.x - point.x) > 2 ||
            Math.Abs(actor.current_tile.y - point.y) > 2) return false;
        long id = actor.getID();
        if (!actor.asset.has_sprite_renderer) return false;
        float speed = Mathf.Max(0.5f, actor.stats["speed"] * PathfindingConfig.Default.WalkSpeedScale);
        WorldTile origin = actor.current_tile;
        accepted?.Invoke();
        Entity local = runtime.AddActor(actor.asset.id, runtime.GetTileCenter(tile), new SubWorldVisual(),
            new SubWorldMovement(speed, tile), sourceActorId: id);
        bool following = MoveCamera.isCameraFollowingUnit(actor);
        ShiftPersonal(actor, runtime.Clock.LocalTime - World.world.getCurWorldTime(), runtime.Clock.LocalTime);
        Coordination.CoordinatedActivityService.Main.Depart(id);
        Suspend(runtime, actor, local, origin.x, origin.y);
        Chronicles.WorldChronicle.Travel(actor, "Enter");
        Arrived?.Invoke(actor);
        runtime.GateRippleAt = runtime.Clock.LocalTime;
        if (following)
        {
            cameraNavigator.ToggleFollow(instanceId, spatialLayout.Get(instanceId), local);
            navigationSection.Refresh();
        }
        return true;
    }

    /// <summary>正常从小世界出口返回。需要人物已经走到出口。</summary>
    internal bool TryLeave(long id)
    {
        if (!visitors.TryGetValue(id, out Visitor visitor) ||
            visitor.Runtime.Port?.Moving == true || !visitor.Runtime.TryExitTile(id, out int exit) ||
            visitor.Local.GetComponent<SubWorldMovement>().CurrentTileIndex != exit) return false;
        if (CooperativeSimulationRunner.Instance.Executing) return false;
        CooperativeSimulationRunner.Instance.DrainToBoundary();
        if (visitor.Runtime.Layer is { Parent: > 0 })
        {
            var gate = ReturnGate(visitor.Runtime, id);
            if (gate == null) return false;
            if (!Cross(id, gate)) return false;
            var next = visitors[id];
            next.Runtime.TryWithdraw(next.Local.GetComponent<SubWorldActor>().LocalId);
            return true;
        }
        WorldTile landing = GetLanding(visitor);
        if (landing == null) return false;
        visitor.Runtime.GateRippleAt = visitor.Runtime.Clock.LocalTime;
        Return(visitor, landing);
        if (!IsAway(visitor.Actor)) Arrived?.Invoke(visitor.Actor);
        return true;
    }

    /// <summary>在本地逻辑步结束后处理已经走到出口的人物。</summary>
    private void ProcessWithdrawals(SubWorldRuntime runtime)
    {
        while (runtime.Withdrawals.Count > 0)
        {
            long source = runtime.Withdrawals.Dequeue();
            if (!visitors.TryGetValue(source, out Visitor visitor) || visitor.Runtime != runtime) continue;
            long local = visitor.Local.GetComponent<SubWorldActor>().LocalId;
            bool following = cameraNavigator.IsFollowing(visitor.Local);
            bool selected = inputRouter.IsSelected(runtime.InstanceId, visitor.Local);
            if (runtime.Combat?.Engaged(local) == true || runtime.Layer?.Following.ContainsKey(source) == true) continue;
            if (!TryLeave(source)) runtime.FailWithdrawal(local, "NoLanding");
            else if (following && !visitors.ContainsKey(source))
            {
                cameraNavigator.Reset();
                MoveCamera.instance.focusOnAndFollow(visitor.Actor, null, null);
            }
            else if (selected && !runtime.Automatic) inputRouter.ShowReturned();
        }
    }

    /// <summary>通过现有访客关系将材料交给保有身份的原人物。</summary>
    private bool GiveResource(long source, SubWorldResourceState material) =>
        visitors.TryGetValue(source, out Visitor visitor) && giveResource?.Invoke(visitor.Actor, material) == true;

    /// <summary>查询本地人物是否来自主世界，供世界操作入口使用。</summary>
    internal bool TryGetVisitor(long id, out long instance, out long local)
    {
        instance = local = 0;
        if (!visitors.TryGetValue(id, out Visitor visitor) || !visitor.Valid) return false;
        instance = visitor.Runtime.InstanceId;
        local = visitor.Local.GetComponent<SubWorldActor>().LocalId;
        return true;
    }

    /// <summary>全部世界恢复完成后一次枚举有效访客，避免按世界重复扫描。</summary>
    internal IEnumerable<Actor> Visitors()
    {
        foreach (var guest in visitors.Values)
            if (guest.Valid) yield return guest.Actor;
    }

    /// <summary>列出这个世界内的原人物和本地编号，供宗门和遗迹续派差事。</summary>
    internal IEnumerable<(Actor Actor, long Local)> GetVisitors(SubWorldRuntime runtime)
    {
        foreach (Visitor visitor in visitors.Values)
            if (visitor.Runtime == runtime && visitor.Valid)
                yield return (visitor.Actor, visitor.Local.GetComponent<SubWorldActor>().LocalId);
    }

    /// <summary>把身份和返回位置加入自然存档记录。</summary>
    private void CaptureVisitor(long id, SubWorldActorSaveData snapshot)
    {
        if (!visitors.TryGetValue(id, out Visitor visitor)) return;
        snapshot.ReturnX = visitor.ReturnX;
        snapshot.ReturnY = visitor.ReturnY;
    }

    /// <summary>恢复目的地与人物的关系，原版人物在其他存档阶段已经创建。</summary>
    private void RestoreVisitor(SubWorldRuntime runtime, Entity entity, SubWorldActorSaveData snapshot)
    {
        Actor actor = World.world.units.get(snapshot.Source);
        if (actor?.data == null || actor.batch == null || !actor.isAlive() || IsAway(actor))
        {
            runtime.RemoveActor(entity);
            return;
        }
        Suspend(runtime, actor, entity, snapshot.ReturnX, snapshot.ReturnY);
    }

    /// <summary>把原人物从所有原版生物更新批次移到独立暂存批次。</summary>
    private void Suspend(SubWorldRuntime runtime, Actor actor, Entity local, int x, int y)
    {
        ref var motion = ref local.GetComponent<SubWorldMovement>();
        var previousFlight = AerialActors.Depart(actor);
        motion.Animation ??= previousFlight;
        if ((runtime.Layer != null || runtime.IndependentBattle != null) &&
            runtime.Battle.Balance.TryGetValue(actor.id, out var restored)) actor.GetExtend().Balance = restored;
        motion.BindAppearance(actor);
        Content.Combat.SkillV4.SpellFieldIndex.Main.ForgetFoot(actor.id);
        MainWorldActorTasks.Instance.Depart(actor);
        if (ControllableUnit.isControllingUnit(actor)) ControllableUnit.clear(false);
        actor.cancelAllBeh();
        PathFinder.Instance.Cancel(actor);
        actor.is_visible = false;
        World.world.units.getJobManager().removeObject(actor, actor.batch);
        parked.add(actor);
        runtime.Dormant=runtime.Quiet=false;
        visitors.Add(actor.getID(), new Visitor(runtime, actor, local, x, y));
        if (actor.TryGetExtend(out var owner)) Systems.Logic.StatusTickSystem.SetResident(owner.E, true);
    }

    /// <summary>销毁实例前先确定所有人物可落脚，再统一归还。</summary>
    private bool TryReturnVisitors(SubWorldRuntime runtime, bool clearing = false)
    {
        if (visitors.Count == 0) return true;
        var returns = new List<(Visitor Visitor, WorldTile Landing)>();
        var reserved = new HashSet<int>();
        foreach (Visitor visitor in visitors.Values)
        {
            if (visitor.Runtime != runtime) continue;
            WorldTile landing = GetLanding(visitor);
            if (!clearing && landing == null) return false;
            if (!clearing && runtime.Evacuating && Native(visitor) &&
                !Content.YaoBeasts.SpiritBond.Bound(visitor.Actor))
                landing = HabitatLanding(visitor.Actor, landing, reserved);
            returns.Add((visitor, landing));
        }
        // 先回主人，同行灵兽在主人已落地时再选位置。只在全体预检成功之后提交。
        foreach (var item in returns.OrderBy(x => !clearing && !Content.YaoBeasts.SpiritBond.IsKeeper(x.Visitor.Actor)))
        {
            var actor = item.Visitor.Actor;
            var landing = item.Landing;
            bool migrating = !clearing && runtime.Evacuating && Native(item.Visitor);
            if (migrating && !Content.YaoBeasts.SpiritBond.IsKeeper(actor) &&
                Content.YaoBeasts.SpiritBond.Other(actor) is { current_tile: { } point } keeper && !IsAway(keeper))
                landing = FindGround(point.x, point.y) ?? landing;
            Return(item.Visitor, landing);
            if (migrating)
                Content.OpportunityWorld.Current.ArriveWild(actor, landing);
        }
        return true;
    }

    /// <summary>优先沿当前入口返回。入口拆除后使用进入时的主世界地块。</summary>
    private static WorldTile GetLanding(Visitor visitor)
    {
        Building entrance = World.world.buildings.get(visitor.Runtime.EntranceId);
        WorldTile point = entrance != null && entrance.isUsable()
            ? visitor.Runtime.Purpose == Model.SubWorldPurpose.SectDomain
                ? EntranceApproach(entrance) : entrance.current_tile
            : null;
        return FindGround(point?.x ?? visitor.ReturnX, point?.y ?? visitor.ReturnY) ??
               FindGround(visitor.ReturnX, visitor.ReturnY);
    }

    /// <summary>选择同一区域内离目标最近的一块安全地面。</summary>
    private static WorldTile FindGround(int x, int y)
    {
        for (int radius = 0; radius <= 8; radius++)
        for (int dy = -radius; dy <= radius; dy++)
        for (int dx = -radius; dx <= radius; dx++)
        {
            if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != radius) continue;
            WorldTile tile = World.world.GetTile(x + dx, y + dy);
            if (tile != null && tile.Type.ground && !tile.Type.block && !tile.Type.damage_units && !tile.isOnFire()) return tile;
        }
        return null;
    }

    /// <summary>撤掉本地人物，让原人物恢复自己的原版批次和当前位置。</summary>
    private void Return(Visitor visitor, WorldTile landing)
    {
        if (acceptingOperations && landing != null && visitor.Valid && visitor.Actor.isAlive())
            Chronicles.WorldChronicle.Travel(visitor.Actor, "Exit");
        if (!visitors.Remove(visitor.Identity)) return;
        if (acceptingOperations) VisitorDeparted?.Invoke(visitor.Runtime.InstanceId,visitor.Identity);
        if (visitor.Valid && SimulationTime.IsBound)
            ShiftPersonal(visitor.Actor, World.world.getCurWorldTime() - visitor.Runtime.Clock.LocalTime, World.world.getCurWorldTime());
        var action = visitor.Local.IsNull ? null : visitor.Local.GetComponent<SubWorldMovement>().Animation;
        if (!visitor.Local.IsNull)
        {
            visitor.Runtime.Combat?.Depart(visitor.Local.GetComponent<SubWorldActor>().LocalId);
            visitor.Runtime.RemoveActor(visitor.Local);
        }
        Actor actor = visitor.Actor;
        if (actor?.data?.id != visitor.Identity) return;
        if (actor.TryGetExtend(out var owner)) Systems.Logic.StatusTickSystem.SetResident(owner.E, false);
        if (actor.batch != parked) return;
        parked.remove(actor);
        parked.main.checkAddRemove();
        if (landing != null) actor.setCurrentTilePosition(landing);
        World.world.units.getJobManager().addNewObject(actor);
        if (action != null && actor.isAlive() && actor.hasHealth())
        {
            action.Memory.Target = 0;
            action.Memory.Intent = CreatureIntent.Roam;
            AerialActors.Enroll(actor, action);
        }
        actor.dirty_current_tile = true;
        actor.updatePos();
    }

    /// <summary>主世界身份与小世界实例对应关系。</summary>
    private sealed class Visitor(SubWorldRuntime runtime, Actor actor, Entity local, int x, int y)
    {
        internal readonly long Identity = actor.id;
        internal bool Valid => Actor?.data?.id == Identity && !Local.IsNull;
        internal readonly SubWorldRuntime Runtime = runtime;
        internal readonly Actor Actor = actor;
        internal readonly Entity Local = local;
        internal readonly int ReturnX = x;
        internal readonly int ReturnY = y;
    }
}
