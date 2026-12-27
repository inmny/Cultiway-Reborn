using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.YaoBeasts;
using Cultiway.Core.Combat;
using Cultiway.Core.Performance;
using UnityEngine;

namespace Cultiway.Content;

/// <summary>围栏内的动物继续使用自己的身体和原版移动。每个位置只登记一位住客，空位不会生成替身。</summary>
internal static partial class Pasture
{
    /// <summary>相对建筑原点的四列两排。先分配容易看见的空位，再填补后排。</summary>
    private static readonly Vector2Int[] places =
    [
        new(-3,1), new(2,3), new(1,1), new(-2,3),
        new(-4,3), new(3,1), new(0,3), new(-1,1)
    ];

    /// <summary>建筑保存反向索引。实际归属以动物身上的登记为准，死亡或换主后旧位置随即空出。</summary>
    private static readonly string[] slots = Array.ConvertAll(places, p => $"cw.pen.{p.x}.{p.y}");
    internal static int Capacity => places.Length;

    /// <summary>只缓存住客下一次选点的时刻，读档后从真实位置继续。</summary>
    private sealed class Walk
    {
        internal double Next;
    }

    private static readonly ConditionalWeakTable<ActorData, Walk> walking = new();

    /// <summary>场内只使用建筑脚下的草坪，后沿的厩房、外侧立柱和前方栅栏不作落脚点。</summary>
    internal static bool Inside(Building barn, Actor a)
    {
        if (barn?.current_tile == null || a?.current_tile == null) return false;
        int x = a.current_tile.x - barn.current_tile.x;
        int y = a.current_tile.y - barn.current_tile.y;
        return x is >= -4 and <= 3 && y is >= 1 and <= 3;
    }

    private static WorldTile Offset(Building barn, int x, int y) =>
        World.world.GetTile(barn.current_tile.x + x, barn.current_tile.y + y);

    private static WorldTile Place(Building barn, int index) => Offset(barn, places[index].x, places[index].y);

    /// <summary>按固定栏位检查身份，不会漏掉离开门口几步的住客或重复计算同一个体。</summary>
    private static Actor Occupant(Building barn, int index)
    {
        barn.data.get(slots[index], out long id, 0L);
        if (id <= 0) return null;
        var animal = World.world.units.get(id);
        if (Resident(barn, animal)) return animal;
        barn.data.set(slots[index], 0L);
        return null;
    }

    private static List<Actor> Herd(Building barn)
    {
        var result = new List<Actor>(Capacity);
        for (int i = 0; i < Capacity; i++)
            if (Occupant(barn, i) is { } a) result.Add(a);
        return result;
    }

    /// <summary>既有住客保留位置，旧档只有牧场编号时在第一次行动中认领空位。</summary>
    private static int Slot(Building barn, Actor a)
    {
        int free = -1;
        for (int i = 0; i < Capacity; i++)
        {
            var occupant = Occupant(barn, i);
            if (occupant == a && a != null) return i;
            if (free < 0 && occupant == null) free = i;
        }
        return free;
    }

    /// <summary>登记新住客，取消此前野外闲逛的路线。幼体直接出生在分配到的位置。</summary>
    private static void Lodge(Building barn, Actor a, int index)
    {
        barn.data.set(slots[index], a.id);
        a.data.set(Home, barn.id);
        a.cancelAllBeh();
        Core.Pathfinding.PathFinder.Instance.Cancel(a);
        a.stopMovement();
    }

    /// <summary>原建筑失效或完成交接时释放预订和栏位。</summary>
    private static void Leave(Actor a)
    {
        a.data.set(Home, 0L);
        a.data.set(Claim, 0L);
        a.data.set(Until, 0f);
    }

    /// <summary>仅在主图的动物行为阶段读取，普通居民没有额外任务。</summary>
    internal static long HomeOf(Actor a)
    {
        if (a?.data == null || a.asset.is_humanoid || a.hasCity()) return 0;
        a.data.get(Home, out long id, 0L);
        return id;
    }

    /// <summary>沿用原版寻路和行走，先通过前门再分向栏位。战斗、玩家控制、跨界和外力优先。</summary>
    internal static bool Guide(Actor a)
    {
        long home = HomeOf(a);
        if (home <= 0) return false;
        if (!Local(a) || a._has_status_possessed || CombatControl.BlocksMovement(a)) return false;
        if (a.is_moving || a.isUsingPath() || a._update_done) return true;
        double now = SimulationTime.Now;
        var route = walking.GetOrCreateValue(a.data);
        if (route.Next > now && route.Next - now <= 1) return true;
        route.Next = now + .6;
        var barn = World.world.buildings.get(home);
        if (barn?.asset != Buildings.Pasture || !barn.isNormal() || !Resident(barn, a))
        {
            Leave(a);
            return false;
        }
        int index = Slot(barn, a);
        if (index < 0) { Leave(a); return false; }
        if (Occupant(barn, index) != a) barn.data.set(slots[index], a.id);
        var gate = Offset(barn, 0, 0);
        var outside = Offset(barn, 0, -1);
        var rider = Reserved(a);
        WorldTile next;
        if (rider > 0 && World.world.units.get(rider) is { } buyer && Near(barn, buyer))
        {
            if (a.current_tile == outside && (a.current_position - buyer.current_position).sqrMagnitude <= 4) return true;
            next = Inside(barn, a) ? gate : a.current_tile == gate ? outside : buyer.current_tile;
        }
        else if (a.current_tile == gate || Inside(barn, a))
        {
            var point = places[index];
            // 每只动物只在自己的相邻草格间觅食，分散起步时刻，避免整排同步转身。
            long turn = (long)((now + a.id % 5) / 4);
            int side = point.x < 0 ? 1 : -1;
            int dx = (turn + a.id) % 3 == 0 ? side : 0;
            if (dx != 0)
                for (int j = 0; j < places.Length; j++)
                    if (j != index && point.y == places[j].y && Math.Abs(point.x + dx - places[j].x) < 2 &&
                        Occupant(barn, j) != null) { dx = 0; break; }
            next = Offset(barn, point.x + dx, point.y);
        }
        else next = a.current_tile == outside ? gate : outside;
        if (next != null && next != a.current_tile && next.Type.ground && !next.Type.block &&
            !next.isOnFire() && next.isSameIsland(a.current_tile) && a.goTo(next) == ai.ExecuteEvent.True)
            route.Next = now;
        return true;
    }
}
