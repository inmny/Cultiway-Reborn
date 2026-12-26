using System;
using System.Linq;
using Cultiway.Core.SubWorlds.Generation;
using Cultiway.Core.SubWorlds.Runtime;

namespace Cultiway.Core.SubWorlds;

internal sealed partial class SubWorldManager
{
    /// <summary>每处空间的横向开口上限。深层门与原有回程不占此额。</summary>
    internal const int PortalLimit = 3;

    /// <summary>只向当前管理器中可通行的真实空间开放通道。</summary>
    internal bool Available(SubWorldRuntime room)
    {
        if (room == null || !runtimes.TryGetValue(room.InstanceId, out var current) || room != current ||
            room.Clock.IsPaused || room.Evacuating || !room.AllowsVisitors) return false;
        return room.Layer?.Parent > 0 || room.EntranceId > 0 &&
            World.world.buildings.get(room.EntranceId)?.isUsable() == true;
    }

    /// <summary>排除建筑、受保护地格与既有门。以入口连通分量内的实际地面作落点。</summary>
    private static int FindLanding(SubWorldRuntime room)
    {
        if (!room.SpawnPoints.TryGet(SubWorldSpawnPointNames.Entry, out int entry)) return -1;
        var doors = room.Battle.Doors;
        int width = room.Grid.Width;
        foreach (int tile in room.ReachableGround(entry, 16))
        {
            if (tile == entry || Math.Abs(tile % width - entry % width) + Math.Abs(tile / width - entry / width) < 4 || room.Buildings.TryGetAtTile(tile, out _) || room.IsProtectedLocalTile(tile)) continue;
            if (doors.Any(d => Math.Abs(tile % width - d.Tile % width) <= 4 &&
                               Math.Abs(tile / width - d.Tile / width) <= 4)) continue;
            return tile;
        }
        return -1;
    }

    /// <summary>主线程在同一提交点创建两个相反方向的端点，归属树、原有深层和返程不变。</summary>
    /// <param name="a">起始空间。</param>
    /// <param name="b">另一处空间。</param>
    /// <param name="until">通道开放到的主世界月份。</param>
    internal bool Link(SubWorldRuntime a, SubWorldRuntime b, long until)
    {
        if (a == b || !Available(a) || !Available(b) || until <= Content.FortuneWorld.Current.Month) return false;
        var first = a.Battle.Doors;
        var second = b.Battle.Doors;
        if (first.Any(d => d.Destination == b.InstanceId) || second.Any(d => d.Destination == a.InstanceId) ||
            first.Count(d => d.Horizontal) >= PortalLimit || second.Count(d => d.Horizontal) >= PortalLimit) return false;
        int x = FindLanding(a), y = FindLanding(b);
        if (x < 0 || y < 0) return false;
        first.Add(new SubWorldPassage { Tile = x, Arrival = y, Destination = b.InstanceId, Until = until });
        second.Add(new SubWorldPassage { Tile = y, Arrival = x, Destination = a.InstanceId, Until = until });
        a.GateRippleAt = a.Clock.LocalTime;
        b.GateRippleAt = b.Clock.LocalTime;
        return true;
    }

    /// <summary>按主图月撤销临时通路。过期门即使有在途寻路也不能再次提交。</summary>
    internal int ExpireLinks(long month)
    {
        int removed = 0;
        foreach (var room in runtimes.Values)
        {
            var doors = room.Connections?.Doors;
            if (doors == null) continue;
            var reports = room.Connections.Reports;
            if (reports.Count > 0)
                foreach (var key in reports.Where(item => item.Value <= month).Select(item => item.Key).ToArray())
                    reports.Remove(key);
            for (int i = doors.Count - 1; i >= 0; i--)
            {
                var gate = doors[i];
                if (!gate.Horizontal || gate.Until > month && !gate.Sealed) continue;
                if (room.InstanceId < gate.Destination) removed++;
                doors.RemoveAt(i);
            }
        }
        return removed;
    }

    /// <summary>恢复和过门用同一验证。损坏、缺失或一端封闭的通道不能借用邻近格。</summary>
    private static bool Reciprocal(SubWorldRuntime from, SubWorldPassage gate, SubWorldRuntime to) =>
        from != to && (uint)gate.Arrival < to.Grid.TileCount && to.Connections?.Doors.Any(other =>
            other.Tile == gate.Arrival && other.Arrival == gate.Tile && other.Destination == from.InstanceId &&
            other.Until == gate.Until && !other.Sealed) == true;
}
