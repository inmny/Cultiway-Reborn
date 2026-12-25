using Cultiway.Utils.Extension;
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
    /// <summary>主图失效月。零值为固有的上下行通道。</summary>
    public long Until;
    /// <summary>横向连接只负责通行，不提供对方的归属或供养。</summary>
    internal bool Horizontal => Until > 0;
}

/// <summary>有无地貌层的空间都能保存通道与过门状态，旧层的字段名称和位置不变。</summary>
internal class SubWorldConnections
{
    /// <summary>真实门和各自的另一端。</summary>
    public List<SubWorldPassage> Doors = new();
    /// <summary>实际穿过的追兵数量。</summary>
    public int Pursued;
    /// <summary>跨层追击以真实人物身份和门口为准，存读后复核目的地和封闭状态。</summary>
    public Dictionary<long, Pursuit> Following = new();
    public sealed class Pursuit
    {
        public int Tile;
        public long Target, Destination;
        public double Until;
    }
    public Dictionary<long, double> Arrival = new();
}

/// <summary>所有可进入空间都拥有的战斗资料。旧自然空间沿用原字段名。</summary>
internal class SubWorldBattle : SubWorldConnections
{
    /// <summary>施放编号跨交锋及存读连续，在所属空间内唯一。</summary>
    public long LastAction;
    /// <summary>存档时的独立在途法体，原层重建后转交执行器。</summary>
    public List<Skills.Spells.SpellFlightArchive> Flights = new();
    /// <summary>控制衰减与未结束的近身动作，按真实身份查找。</summary>
    public Dictionary<long, Combat.CombatBalance> Balance = new();
    public List<Engagement> Engagements = new();
    internal sealed class Engagement
    {
        public long Person, Target, Strike;
        public List<long> Aggro = new();
        public double At, MotionStart;
        public float X, Y, Z, Duration;
        public Visuals.ActorActions.ActorActionId Motion;
    }
    public int Battles, Wounds, Releases, ConcurrentCasts, Pursuits, WeaponUses, Victories;
    public Dictionary<long, double> Recovery = new();
    /// <summary>绝对到期点只在本层有效。跨层按剩余时间迁移。</summary>
    public Dictionary<long, Dictionary<string, double>> Cooldowns = new();
    public Dictionary<long, float> Shields = new();
    public int GuardContacts, DeviceReleases;
    /// <summary>仅保存独立的局部状态。真实人物已持有的状态继续随本人保存。</summary>
    public Dictionary<long, List<SubWorldCombat.LocalStatus>> Effects = new();
    public double NextEncounter;
    public double LastImpact = -10;
    public long ImpactAt;
    public float LastDamage, Absorbed;

}

/// <summary>归属和通行分离。门允许交叉连接，空间只能归一个上层所有。</summary>
internal sealed class SubWorldLayer : SubWorldBattle
{
    public long Parent;
    public RegionLayout Layout;
    /// <summary>同一处未展开内景可由两个地域预约，先抵达的一端负责实际开辟。</summary>
    public long Neighbour;
    public int Months, Awakened, Improvements, Births, Bonds;
    /// <summary>生态时钟的小数月、分区食物和年度尝试结果。</summary>
    public float Fraction, Available;
    public int AffectedTiles, Repaired;
    public HashSet<long> Returning = new();
    public Dictionary<long, int> InterruptedHarvest = new();
    public int Territories;
    public float Fortification = 1;
    public int Defeats, Captures;
    public long? Contender;
    public float[] Forage;
    public int Capacity, Deaths, Migrations, Hunts, Matured, PairAttempts, TooFull, Hungry, Unpaired;
    /// <summary>下层未展开时累计当地生产，首次打开再交给实际地域。</summary>
    public int DormantMonths;
    public float DormantReserve;

}

internal sealed partial class SubWorldManager
{
    /// <summary>仅在任务和寻路完成后跨过实际门槛。交接不重复解挂原人物。</summary>
    internal bool Cross(long person, SubWorldPassage gate)
    {
        if (gate == null || gate.Sealed || !visitors.TryGetValue(person, out var visitor) ||
            !runtimes.TryGetValue(gate.Destination, out var destination) || destination.Clock.IsPaused || destination.Evacuating && !gate.Ascending ||
            destination == visitor.Runtime || !destination.AllowsMember(visitor.Actor) ||
            visitor.Runtime.Connections?.Doors.Contains(gate) != true || !visitor.Actor.isAlive()) return false;
        CooperativeSimulationRunner.Instance.DrainToBoundary();
        var from = visitor.Runtime;
        var old = visitor.Local;
        var movement = old.GetComponent<SubWorldMovement>();
        if (from.Connections?.Doors.Contains(gate) != true || gate.Sealed ||
            gate.Horizontal && (gate.Until <= Content.FortuneWorld.Current.Month || !Available(destination) || from.Evacuating) ||
            !Reciprocal(from, gate, destination) || !from.Owns(from.WorldKey, old.GetComponent<SubWorldActor>().LocalId, person) ||
            movement.CurrentTileIndex != gate.Tile || !from.Navigation.IsTerrainPassable(gate.Tile) ||
            !destination.Navigation.IsTerrainPassable(gate.Arrival)) return false;
        bool follow = cameraNavigator.IsFollowing(old);
        Entity next = destination.AddActor(visitor.Actor.asset.id, destination.GetTileCenter(gate.Arrival),
            old.GetComponent<SubWorldVisual>(), new SubWorldMovement(movement.MoveSpeedTilesPerSecond, gate.Arrival),
            sourceActorId: person);
        ref var arrived = ref next.GetComponent<SubWorldMovement>();
        arrived.FacingRight = movement.FacingRight;
        arrived.Animation = movement.Animation;
        arrived.Flying = movement.Flying;
        var previous = old.GetComponent<SubWorldActor>().LocalId;
        from.Animals.TryGetValue(previous, out var animal);
        // 休战期间也可能穿门，先摘取旧层已经保存的个人状态。
        from.Battle.Effects.TryGetValue(person, out var effects);
        from.Battle.Cooldowns.TryGetValue(person, out var timers);
        from.Battle.Shields.TryGetValue(person, out float shield);
        from.Battle.Balance.TryGetValue(person, out var balance);
        from.Battle.Recovery.TryGetValue(person, out double recovery);
        var departure = Chronicles.WorldChronicle.Stamp(visitor.Actor);
        try { from.RemoveActor(old); }
        catch
        {
            destination.RemoveActor(next);
            throw;
        }
        destination.Dormant=destination.Quiet=false;
        visitors[person] = new Visitor(destination, visitor.Actor, next, visitor.ReturnX, visitor.ReturnY);
        VisitorDeparted?.Invoke(from.InstanceId,person);
        if (animal != null)
        {
            animal.Home = gate.Arrival;
            animal.NextAt = destination.Clock.LocalTime + 1;
            animal.RememberOrigin(from.InstanceId, previous);
            destination.Animals.Add(next.GetComponent<SubWorldActor>().LocalId, animal);
        }
        double shift = destination.Clock.LocalTime - from.Clock.LocalTime;
        if (recovery > from.Clock.LocalTime) destination.Battle.Recovery[person] = recovery + shift;
        if (effects != null) destination.Battle.Effects[person] = effects.Where(e => e.Until > from.Clock.LocalTime)
            .Select(e => e.Shift(shift)).ToList();
        if (timers != null) destination.Battle.Cooldowns[person] = timers.Where(t => t.Value > from.Clock.LocalTime)
            .ToDictionary(t => t.Key, t => t.Value + shift);
        if (shield > 0) destination.Battle.Shields[person] = shield;
        if (balance != null) destination.Battle.Balance[person] = balance.Shift(shift);
        from.Combat?.Depart(previous, gate, destination);
        ShiftPersonal(visitor.Actor, shift, destination.Clock.LocalTime);
        Chronicles.WorldChronicle.Travel(visitor.Actor, "Exit", departure);
        Chronicles.WorldChronicle.Travel(visitor.Actor, "Enter");
        if (destination.Battle.Balance.TryGetValue(person, out var transferred))
            visitor.Actor.GetExtend().Balance = transferred;
        if (arrived.Animation != null)
        {
            arrived.Animation.Memory.Target = 0;
            arrived.Animation.Reconsider = 0;
        }
        from.GateRippleAt = from.Clock.LocalTime;
        destination.GateRippleAt = destination.Clock.LocalTime;
        if (gate.Horizontal)
        {
            Content.OpportunityWorld.Current.Evolution.Crossings++;
            Testing.ExperimentSession.Current?.Add("space.cross");
        }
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
            if (space.Connections == null) continue;
            foreach (var door in space.Connections.Doors)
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
        if (space.Connections == null) return false;
        int width = space.Grid.Width;
        var door = space.Connections.Doors.FirstOrDefault(d => !d.Sealed && space.Navigation.IsTerrainPassable(d.Tile) &&
            System.Math.Abs(d.Tile % width - tile % width) <= 2 && System.Math.Abs(d.Tile / width - tile / width) <= 2);
        if (door == null) return false;
        if (door.Horizontal && door.Until <= Content.FortuneWorld.Current.Month) return false;
        if (door.Destination == 0 && !Content.SubWorlds.SubWorldSimulation.Unfold(this, space, door)) return false;
        if (!runtimes.ContainsKey(door.Destination)) return false;
        Focus(door.Destination);
        return true;
    }
}
