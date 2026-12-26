using System.Collections.Generic;
using Cultiway.Content.YaoBeasts;
using Cultiway.Core.ActorAI;
using Cultiway.Core.Combat;
using Cultiway.Core.Components;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content;

/// <summary>每个世界只登记同场的真实契约。移动和战场在本地步末交接，不接管别处的原人物。</summary>
internal sealed class LocalRides
{
    /// <summary>一组同行者的本地状态，过门重新取得支撑。</summary>
    private sealed class Crew
    {
        /// <summary>未接战时保留当前步态。</summary>
        internal Riding Ride;
        /// <summary>分开抵达时限制寻路频率。</summary>
        internal double Seek;
    }

    /// <summary>副座所属驾驶者和相对地面脚点的偏移。</summary>
    private record struct Place(long Driver, Vector3 Offset);
    /// <summary>所有索引只在主线程读写。空场不建表。</summary>
    private static readonly Dictionary<long, LocalRides> spaces = new();
    /// <summary>按人物稳定编号保存，出入时才增删。</summary>
    private readonly Dictionary<long, Crew> crews = new();
    /// <summary>本拍已处于承重状态的坐骑。</summary>
    private readonly Dictionary<long, long> mounts = new();
    /// <summary>本拍真实占用的副座。</summary>
    private readonly Dictionary<long, Place> seats = new();
    /// <summary>离场或解约后在遍历结束时移除。</summary>
    private readonly List<long> ended = new();

    /// <summary>地图重置后禁止复用原世界的登记。</summary>
    internal static void Clear() => spaces.Clear();

    /// <summary>只有双方都实际到达才会调用。重复通知不重置姿态。</summary>
    internal static void Join(SubWorldRuntime space, long driver)
    {
        if (!spaces.TryGetValue(space.InstanceId, out var list)) spaces.Add(space.InstanceId, list = new());
        if (!list.crews.ContainsKey(driver)) list.crews.Add(driver, new Crew());
    }

    /// <summary>战斗和可见人物共用同一个占座结论。</summary>
    internal static bool Passenger(SubWorldRuntime space, long actor, out Vector3 offset)
    {
        offset = default;
        if (!spaces.TryGetValue(space.InstanceId, out var list) || !list.seats.TryGetValue(actor, out var place) ||
            !list.crews.TryGetValue(place.Driver, out var crew) || crew.Ride.Companion == 0) return false;
        offset = place.Offset;
        return true;
    }

    /// <summary>视图只读现成结果，不触发合队。</summary>
    internal static bool Read(SubWorldRuntime space, long driver, out Riding ride)
    {
        ride = default;
        if (!spaces.TryGetValue(space.InstanceId, out var list) || !list.crews.TryGetValue(driver, out var crew)) return false;
        ride = crew.Ride;
        return ride.Companion > 0;
    }

    /// <summary>合成画面后隐藏已被画过的兽身。</summary>
    internal static bool Carrying(SubWorldRuntime space, long animal) =>
        spaces.TryGetValue(space.InstanceId, out var list) && list.mounts.ContainsKey(animal);

    /// <summary>旧世界立刻放手。返回时另由抵达事件重新决定。</summary>
    internal static void Leave(long instance, long actor)
    {
        if (!spaces.TryGetValue(instance, out var list)) return;
        list.seats.Remove(actor);
        long driver = list.mounts.TryGetValue(actor, out long id) ? id : actor;
        if (list.crews.TryGetValue(driver, out var crew))
        {
            list.mounts.Remove(crew.Ride.Companion);
            list.crews.Remove(driver);
        }
        if (list.crews.Count == 0) spaces.Remove(instance);
    }

    /// <summary>在世界完成本拍移动和战斗后推进非战斗骑乘，实际交战时只复制战场结论。</summary>
    internal static void Step(SubWorldRuntime space)
    {
        if (!spaces.TryGetValue(space.InstanceId, out var list)) return;
        list.mounts.Clear();
        list.seats.Clear();
        foreach (var pair in list.crews)
            if (!list.Advance(space, pair.Key, pair.Value)) list.ended.Add(pair.Key);
        foreach (long id in list.ended) list.crews.Remove(id);
        list.ended.Clear();
        if (list.crews.Count == 0) spaces.Remove(space.InstanceId);
    }

    /// <summary>核对身份和世界，不使用主图入口当作本地位置。</summary>
    private static bool Find(SubWorldRuntime space, long person, out long local, out Entity member)
    {
        member = default;
        return ModClass.I.SubWorldManager.TryGetVisitor(person, out var world, out local) &&
            world == space.InstanceId && space.TryGetActor(local, out member);
    }

    /// <summary>各自有撤离命令、被强推或失去控制时不劫持路径。</summary>
    private static bool Free(SubWorldRuntime space, long local, Actor person)
    {
        var body = space.Combat?.ReadBody(local);
        return !space.Evacuating && !space.Tasks.IsRunning(local, ActorTaskPlan.Withdraw) &&
            !CombatControl.CannotHoldOn(person) && body?.Forced != true &&
            body?.LostSupport(space.Clock.LocalTime) != true;
    }

    /// <summary>短距离上座也不能隔墙吸附。行军途中已重叠的脚点不重复采样。</summary>
    private static bool ClearPath(SubWorldRuntime space, Vector3 from, Vector3 to)
    {
        if ((from - to).sqrMagnitude <= .01f) return true;
        if (space.Combat != null) return space.Combat.Scene.ClearPath(from, to);
        int samples = Mathf.CeilToInt(Vector2.Distance(from, to) * 4);
        for (int i = 1; i < samples; i++)
        {
            var cell = Vector3.Lerp(from, to, i / (float)samples);
            int tile = space.Grid.GetIndex(Mathf.FloorToInt(cell.x), Mathf.FloorToInt(cell.y));
            if (!space.Navigation.IsTerrainPassable(tile) || space.Navigation.BlocksBuilding?.Invoke(tile) == true) return false;
        }
        return true;
    }

    /// <summary>先靠近再上鞍，途中不可越过障碍或替代已有任务。</summary>
    private static bool Approach(SubWorldRuntime space, long local, Entity member, Entity driver, bool seek)
    {
        Vector3 from = member.GetComponent<Position>().value;
        Vector3 at = driver.GetComponent<Position>().value;
        if ((at - from).sqrMagnitude <= 4 && from.z <= .1f && at.z <= .1f &&
            space.Navigation.IsTerrainPassable(driver.GetComponent<SubWorldMovement>().CurrentTileIndex) &&
            ClearPath(space, from, at)) return true;
        if (seek && (at - from).sqrMagnitude <= 144 && !space.Tasks.Owns(local) &&
            space.Combat?.Engaged(local) != true)
            space.Tasks.TryStart(ActorTaskPlan.Roam, local, driver.GetComponent<SubWorldMovement>().CurrentTileIndex);
        return false;
    }

    /// <summary>人兽共用本地脚点，副座跟随本拍背线。不能满足条件的成员继续独立行动。</summary>
    private bool Advance(SubWorldRuntime space, long id, Crew crew)
    {
        var driver = World.world.units.get(id);
        if (driver?.data == null || !driver.isAlive() || !SpiritBond.IsKeeper(driver) ||
            SpiritBond.Other(driver) is not { } beast || !Find(space, id, out long lead, out var main) ||
            !Find(space, beast.id, out long pet, out var animal)) return false;
        double now = space.Clock.LocalTime;
        bool seek = now >= crew.Seek;
        if (seek) crew.Seek = now + 1;
        ref var ride = ref crew.Ride;
        if (!Free(space, lead, driver) || !Free(space, pet, beast)) { ride = default; return true; }
        if (ride.Companion == 0 && !seek && space.Combat == null) return true;
        var battle = space.Combat?.ReadBody(lead);
        if (battle != null && space.Combat.ReadBody(pet) != null)
        {
            ride = battle.Ride;
            if (ride.Companion != beast.id || ride.Unsteady) { ride = default; return true; }
        }
        else
        {
            Vector3 foot = main.GetComponent<Position>().value;
            if (space.Combat?.Engaged(pet) == true || !Approach(space, pet, animal, main, seek)) { ride = default; return true; }
            if (ride.Companion == 0 && (!seek || !RidingSystem.Begin(driver.GetExtend(), beast, foot, now, out ride))) return true;
            ride.Move(foot, now);
            if (battle == null) RidingPractice.Travel(driver, beast, ref ride);
            ride.Motion.Advance(ride.Back, now, ride.Speed > .05f, -1,
                space.Grid.GetMainType(main.GetComponent<SubWorldMovement>().CurrentTileIndex).liquid, true);
            space.FollowPosition(pet, animal, main);
        }
        mounts[beast.id] = id;
        for (int i = 0; i < ride.Back.Capacity; i++)
        {
            if (RidingParty.Guest(driver, beast.id, i) is not { } guest ||
                !Find(space, guest.id, out long local, out var member) || !Free(space, local, guest) ||
                !Approach(space, local, member, main, seek) || crews.ContainsKey(guest.id)) continue;
            space.FollowPosition(local, member, main);
            var offset = ride.SeatOffset(i, now, main.GetComponent<SubWorldMovement>().FacingRight);
            seats[guest.id] = new Place(id, offset);
        }
        return true;
    }
}
