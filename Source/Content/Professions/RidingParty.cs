using System.Collections.Generic;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Content.YaoBeasts;
using Cultiway.Core.SubWorlds;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

/// <summary>原人物只记同行约定。实际占座、脚点、冲势和战斗都留在各自的场地。</summary>
internal static class RidingParty
{
    /// <summary>乘员与主人双向核对，还要核对当时的坐骑。</summary>
    private const string Captain = "cw.ride.driver", Mount = "cw.ride.mount", Place = "cw.ride.seat";
    /// <summary>主图只轮询刚回来、需要等同伴靠拢的骑手。</summary>
    private static readonly Dictionary<long, double> waiting = new();
    /// <summary>遍历结束后撤销已完成或过期的等待。</summary>
    private static readonly List<long> done = new();
    /// <summary>下一次尝试接应的世界时刻。</summary>
    private static double next;
    /// <summary>座次键仅随实际制作的副座数扩充。</summary>
    private static readonly List<string> slots = new();

    /// <summary>按座次记录身份，不写入运行中的实体编号。</summary>
    private static string Slot(int seat)
    {
        while (slots.Count <= seat) slots.Add("cw.ride.guest." + slots.Count);
        return slots[seat];
    }

    /// <summary>只在成功登乘后写入。另投新队时旧座位自动失效。</summary>
    internal static void Remember(Actor driver, Actor guest, long mount, int seat)
    {
        driver.data.set(Slot(seat), guest.id);
        guest.data.set(Captain, driver.id);
        guest.data.set(Mount, mount);
        guest.data.set(Place, seat);
    }

    /// <summary>解约、主动下乘或受击失位会取消约定，过界时只归还当前控制。</summary>
    internal static void Forget(Actor guest)
    {
        if (guest?.data == null) return;
        guest.data.get(Captain, out long id, 0L);
        if (id <= 0) return;
        var driver = World.world.units.get(id);
        var worlds = ModClass.I.SubWorldManager;
        if (worlds.IsAway(guest) || worlds.IsAway(driver) ||
            driver?.data != null && worlds.IsAway(SpiritBond.Other(driver))) return;
        guest.data.set(Captain, 0L);
    }

    /// <summary>查找座次时拒绝单向记录、敌方、失效契约和被其他队接走的乘员。</summary>
    internal static Actor Guest(Actor driver, long animal, int seat)
    {
        driver.data.get(Slot(seat), out long id, 0L);
        if (id <= 0 || World.world.units.get(id) is not { data: not null } guest || !guest.isAlive() ||
            guest.kingdom != driver.kingdom || guest == driver || guest.isBaby() || !guest.isSapient()) return null;
        guest.data.get(Captain, out long leader, 0L);
        guest.data.get(Mount, out long expected, 0L);
        guest.data.get(Place, out int index, -1);
        return leader == driver.id && expected == animal && index == seat ? guest : null;
    }

    /// <summary>真实登乘成功才占用座位。原班成员优先，不能拉取仍在其他世界的人。</summary>
    internal static bool Board(Actor driver, in Riding ride)
    {
        bool complete = true;
        for (int seat = 0; seat < ride.Back.Capacity; seat++)
            if (Guest(driver, ride.Companion, seat) is { } guest && !ModClass.I.SubWorldManager.IsAway(guest) &&
                !ArtifactVehicleService.BoardAt(driver, guest, seat)) complete = false;
        return complete;
    }

    /// <summary>只在真实过界后登记，谁先抵达都可以。</summary>
    internal static void Arrived(Actor person)
    {
        RidingSystem.Depart(person);
        Register(person);
    }

    /// <summary>依据实际归属找到驾驶者，启动目的地的局部接应。</summary>
    private static void Register(Actor person)
    {
        if (person?.data == null || !person.isAlive()) return;
        var worlds = ModClass.I.SubWorldManager;
        Actor driver = SpiritBond.IsKeeper(person) ? person : SpiritBond.Other(person);
        if (driver == null)
        {
            person.data.get(Captain, out long id, 0L);
            if (id <= 0) return;
            driver = World.world.units.get(id);
        }
        if (driver?.data == null || SpiritBond.Other(driver) is not { } animal ||
            !worlds.Locate(driver, out var space, out _) && worlds.IsAway(driver)) return;
        if (space == null)
        {
            if (!worlds.IsAway(animal)) waiting[driver.id] = World.world.getCurWorldTime() + 15;
        }
        else if (worlds.Locate(animal, out var other, out _) && space == other)
            LocalRides.Join(space, driver.id);
    }

    /// <summary>访客表恢复后只重建有同伴的队伍。原地重新检查支撑，不从存档继承冲势。</summary>
    internal static void Restore()
    {
        var worlds = ModClass.I.SubWorldManager;
        foreach (var pair in worlds.Visitors())
            if (SpiritBond.IsKeeper(pair)) Register(pair);
    }

    /// <summary>从出口归来时主图已接管人物。回合外提交，避免嵌套修改乘员关系。</summary>
    internal static void Resume(double now)
    {
        if (waiting.Count == 0 || next > now) return;
        next = now + .25;
        foreach (var row in waiting)
        {
            var driver = World.world.units.get(row.Key);
            if (row.Value < now || driver?.data == null || !driver.isAlive() ||
                ModClass.I.SubWorldManager.IsAway(driver) || SpiritBond.Other(driver) is not { } beast)
            {
                done.Add(row.Key);
                continue;
            }
            RidingSystem.TryMount(driver, beast);
            if (!driver.GetExtend().TryGetComponent(out Riding ride)) continue;
            if (Board(driver, ride)) done.Add(row.Key);
        }
        foreach (long id in done) waiting.Remove(id);
        done.Clear();
    }

    /// <summary>没有静态人物或场景引用跨地图保留。</summary>
    internal static void Clear()
    {
        next = 0;
        waiting.Clear();
        done.Clear();
        LocalRides.Clear();
    }
}
