using System.Collections.Generic;
using System.Linq;
using Cultiway.Core.Performance;
using Cultiway.Core.SubWorlds.Generation;
using Cultiway.Core.SubWorlds.Objects;
using Cultiway.Core.SubWorlds.Runtime;
using Friflo.Engine.ECS;

namespace Cultiway.Core.SubWorlds;

/// <summary>通道两端分别使用本地格号。尚未展开的通道只保留预定种子。</summary>
internal sealed class SubWorldPassage
{
    public int Tile, Arrival, Seed;
    public long Destination;
    /// <summary>回程可有多个目的地，方向不依赖空间的唯一归属。</summary>
    public bool Sealed, Ascending;
}

/// <summary>归属和通行分离。门允许交叉连接，空间只能归一个上层所有。</summary>
internal sealed class SubWorldLayer
{
    public long Parent;
    public RegionLayout Layout;
    public List<SubWorldPassage> Doors = new();
    /// <summary>同一处未展开内景可由两个地域预约，先抵达的一端负责实际开辟。</summary>
    public long Neighbour;
    public int Months, Awakened, Improvements, Births, Battles, Wounds, Bonds, Releases;
    public double NextEncounter;
    public double LastImpact = -10;
    public long ImpactAt;
    public float LastDamage, Absorbed;

}

internal sealed partial class SubWorldManager
{
    /// <summary>仅在任务和寻路完成后跨过实际门槛。交接不重复解挂原人物。</summary>
    internal bool Cross(long person, SubWorldPassage gate)
    {
        if (gate == null || gate.Sealed || !visitors.TryGetValue(person, out var visitor) ||
            !runtimes.TryGetValue(gate.Destination, out var destination) || destination.Clock.IsPaused ||
            destination == visitor.Runtime || !destination.AllowsMember(visitor.Actor) ||
            visitor.Runtime.Layer?.Doors.Contains(gate) != true || !visitor.Actor.isAlive()) return false;
        CooperativeSimulationRunner.Instance.DrainToBoundary();
        var from = visitor.Runtime;
        var old = visitor.Local;
        var movement = old.GetComponent<SubWorldMovement>();
        if (movement.CurrentTileIndex != gate.Tile || !from.Navigation.IsTerrainPassable(gate.Tile) ||
            !destination.Navigation.IsTerrainPassable(gate.Arrival)) return false;
        bool follow = cameraNavigator.IsFollowing(old);
        Entity next = destination.AddActor(visitor.Actor.asset.id, destination.GetTileCenter(gate.Arrival),
            old.GetComponent<SubWorldVisual>(), new SubWorldMovement(movement.MoveSpeedTilesPerSecond, gate.Arrival),
            sourceActorId: person);
        try { from.RemoveActor(old); }
        catch
        {
            destination.RemoveActor(next);
            throw;
        }
        visitors[person] = new Visitor(destination, visitor.Actor, next, visitor.ReturnX, visitor.ReturnY);
        from.GateRippleAt = from.Clock.LocalTime;
        destination.GateRippleAt = destination.Clock.LocalTime;
        if (follow) cameraNavigator.ToggleFollow(destination.InstanceId, spatialLayout.Get(destination.InstanceId), next);
        return true;
    }

    /// <summary>同层有多个上界出口时优先从来处回家，原路失效后再寻找最近的开放入口。</summary>
    internal SubWorldPassage ReturnGate(SubWorldRuntime origin, long source)
    {
        if (visitors.TryGetValue(source, out var visitor))
            foreach (var link in origin.Layer.Doors)
            {
                if (link.Sealed || !link.Ascending || !runtimes.TryGetValue(link.Destination, out var above) ||
                    above.Clock.IsPaused || !origin.Navigation.IsTerrainPassable(link.Tile) ||
                    !above.Navigation.IsTerrainPassable(link.Arrival)) continue;
                if (System.Math.Abs(above.Anchor.X - visitor.ReturnX) <= 2 && System.Math.Abs(above.Anchor.Y - visitor.ReturnY) <= 2 &&
                    above.EntranceId > 0 && World.world.buildings.get(above.EntranceId)?.isUsable() == true) return link;
            }
        return RouteHome(origin);
    }

    /// <summary>按可用门逐层搜索。归属树上的父节点可以与实际返程的下一站不同。</summary>
    internal SubWorldPassage RouteHome(SubWorldRuntime origin)
    {
        var visited = new HashSet<long> { origin.InstanceId };
        var queue = new Queue<(SubWorldRuntime Space, SubWorldPassage First)>();
        queue.Enqueue((origin, null));
        while (queue.Count > 0)
        {
            var (space, first) = queue.Dequeue();
            if (space.EntranceId > 0 && World.world.buildings.get(space.EntranceId)?.isUsable() == true) return first;
            if (space.Layer == null) continue;
            foreach (var door in space.Layer.Doors)
            {
                if (door.Sealed || !runtimes.TryGetValue(door.Destination, out var next) || next.Clock.IsPaused ||
                    !space.Navigation.IsTerrainPassable(door.Tile) || !next.Navigation.IsTerrainPassable(door.Arrival) ||
                    !visited.Add(door.Destination)) continue;
                queue.Enqueue((next, first ?? door));
            }
        }
        return null;
    }

    /// <summary>直接点选本地门户查看另一端。生成动作交给原本绑定的内容服务。</summary>
    internal bool ObservePassage(SubWorldRuntime space, int tile)
    {
        if (space.Layer == null) return false;
        int width = space.Grid.Width;
        var door = space.Layer.Doors.FirstOrDefault(d => !d.Sealed && space.Navigation.IsTerrainPassable(d.Tile) &&
            System.Math.Abs(d.Tile % width - tile % width) <= 2 && System.Math.Abs(d.Tile / width - tile / width) <= 2);
        if (door == null) return false;
        if (door.Destination == 0 && !Content.SubWorlds.SubWorldSimulation.Unfold(this, space, door)) return false;
        if (!runtimes.ContainsKey(door.Destination)) return false;
        Focus(door.Destination);
        return true;
    }
}
