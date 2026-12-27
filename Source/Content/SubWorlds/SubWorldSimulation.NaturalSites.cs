using System;
using System.Linq;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Core;
using Cultiway.Content.Crafting;
using Cultiway.Content.YaoBeasts;
using Cultiway.Core.ActorAI;
using Cultiway.Core.ControlledTasks;
using Cultiway.Core.SubWorlds;
using Cultiway.Core.SubWorlds.Model;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.SubWorlds;

/// <summary>主世界生成观察用生态实例和门址，修士只会接附近已知的定点采集差事。</summary>
internal sealed partial class SubWorldSimulation
{
    /// <summary>首版每张地图各生成一处，读取已有世界时继续用存档中的实例。</summary>
    private static void PopulateWorld(SubWorldManager worlds)
    {
        int x = MapBox.width / 2;
        int y = MapBox.height / 2;
        if (FortuneWorld.Current.Month>=OpportunityWorld.Current.EcologyAfter && !worlds.Worlds.Any(world => world.Automatic && world.Purpose == SubWorldPurpose.Ecology))
        {
            worlds.Create(SubWorldTemplates.NaturalWorld.id, new SubWorldAnchor(x, y), SiteSeed(17),
                new SubWorldCreationParameters(48, 48), SubWorldPurpose.Ecology, automatic: true);
        }
        if (FortuneWorld.Current.Month<OpportunityWorld.Current.RuinsAfter || worlds.Worlds.Any(world => world.Automatic && world.TemplateId == SubWorldTemplates.RuinedDaoGround.id &&
            world.Purpose == SubWorldPurpose.Ruins)) return;

        var random = new Random(SiteSeed(29));
        var profiles = SpiritVeins.WonderField.Profiles;
        var asset = profiles[random.Next(profiles.Length)].Gate();
        // 有宗门时优先选其附近，初始空世界则在可步行的大陆上生成固定入口。
        WorldTile nearby = WorldboxGame.I.Sects.Select(sect => sect.GetResidenceTile())
            .FirstOrDefault(tile => tile != null);
        for (int attempt = 0; attempt < 96; attempt++)
        {
            WorldTile point = nearby != null && attempt < 24
                ? World.world.GetTile(nearby.x + random.Next(-12, 13), nearby.y + random.Next(-12, 13))
                : World.world.GetTile(random.Next(MapBox.width), random.Next(MapBox.height));
            if (point == null) continue;
            int seed = SiteSeed(point.x + point.y * MapBox.width);
            if (OpenNaturalSite(worlds, point, seed, asset, SubWorldTemplates.RuinedDaoGround.id) != 0) return;
        }
    }

    /// <summary>遗迹与自然奇观共用安全落脚点、空间创建、采集和撤离规则。</summary>
    internal static bool CanOpenNaturalSite(SubWorldManager worlds, WorldTile point, BuildingAsset gate)
    {
        if (!CanPlaceEntrance(worlds, point, gate)) return false;
        foreach (var existing in worlds.Worlds)
        {
            if (!existing.Automatic || existing.EntranceId <= 0) continue;
            if (Math.Max(Math.Abs(existing.Anchor.X - point.x), Math.Abs(existing.Anchor.Y - point.y)) < 20)
                return false;
        }
        return true;
    }

    /// <summary>只在自动门址补充自然阵营。兼顾旧档城建石像，已有归属的门不改色。</summary>
    internal static bool ValidateEntrance(Building door)
    {
        if (door == null || !door.isUsable()) return false;
        if (door.kingdom == null && door.city == null)
        {
            var nature = World.world.kingdoms_wild.get(strings.SK.nature);
            if (nature == null) return false;
            door.setKingdom(nature);
        }
        return door.kingdom != null;
    }

    /// <summary>先放门基，再绑定可进入的空间。开辟失败时撤回门基。</summary>
    internal static long OpenNaturalSite(SubWorldManager worlds, WorldTile point, int seed, BuildingAsset gate, string template,
        Core.SubWorlds.Generation.RegionLayout layout = null)
    {
        if (!CanOpenNaturalSite(worlds, point, gate)) return 0;
        Building entrance = World.world.buildings.addBuilding(gate, point, true);
        if (entrance == null) return 0;
        long id = 0;
        bool bound = false;
        try
        {
            if (!ValidateEntrance(entrance)) return 0;
            id = worlds.Create(template, new SubWorldAnchor(point.x, point.y),
                seed, layout == null ? null : new SubWorldCreationParameters(layout.Size, layout.Size) { Layout = layout },
                purpose: SubWorldPurpose.Ruins, automatic: true);
            bound = worlds.TrySetEntrance(id, entrance);
            return bound ? entrance.getID() : 0;
        }
        finally
        {
            if (!bound)
            {
                if (id > 0) worlds.Destroy(id);
                entrance.startDestroyBuilding();
            }
        }
    }

    /// <summary>同行者沿本人实际走过的门换层。未到达或封路时继续受当地通行约束。</summary>
    private static bool Accompany(SubWorldManager worlds, SubWorldRuntime space, Actor actor, long local)
    {
        if (space.Connections == null || !actor.TryGetExtend(out var owner)) return false;
        long keeper;
        if (owner.TryGetComponent(out DeviceCarrier link) && !link.Source.IsNull &&
            link.Source.TryGetComponent(out InscribedDevice device) && device.Carrier == actor.id)
            keeper = device.Owner;
        else if (!SpiritBond.IsKeeper(actor) && SpiritBond.Other(actor) is { } partner)
            keeper = partner.id;
        else return false;
        if (!worlds.TryGetVisitor(keeper, out long destination, out long guide)) return false;
        if (space.Tasks.Owns(local)) return true;
        if (!space.TryGetActor(local, out var body)) return false;
        int tile = body.GetComponent<SubWorldMovement>().CurrentTileIndex;
        if (destination == space.InstanceId && space.TryGetActor(guide, out var leader))
        {
            int aim = leader.GetComponent<SubWorldMovement>().CurrentTileIndex;
            if ((space.GetTileCenter(tile) - space.GetTileCenter(aim)).sqrMagnitude > 16)
                space.Tasks.TryStart(ActorTaskPlan.Roam, local, aim);
            return true;
        }
        var door = space.Connections.Doors.FirstOrDefault(d => d.Destination == destination && !d.Sealed);
        if (door == null) return false;
        if (tile == door.Tile) return worlds.Cross(actor.id, door);
        return space.Tasks.TryStart(ActorTaskPlan.Roam, local, door.Tile);
    }

    /// <summary>一次由一名附近的筑基修士去已知资源点，采完走原路返回。</summary>
    /// <summary>按所在地步长检查追击到达，避免主地图暂停或资源采尽时错过门。</summary>
    internal static void AfterTick(SubWorldManager worlds, SubWorldRuntime runtime)
    {
        FortuneWorld.Current.AdvanceLocal(runtime);
        AdvancePursuit(worlds, runtime);
    }

    private static void AdvancePursuit(SubWorldManager worlds, SubWorldRuntime runtime)
    {
        var layer = runtime.Connections;
        if (layer == null || layer.Following.Count == 0) return;
        foreach (var pair in layer.Following.ToArray())
        {
            long id = pair.Key;
            var pursuit = pair.Value;
            if (!worlds.TryGetVisitor(id, out long home, out long local) || home != runtime.InstanceId)
            {
                layer.Following.Remove(id);
                continue;
            }
            var passage = layer.Doors.FirstOrDefault(d => d.Tile == pursuit.Tile && !d.Sealed && d.Destination == pursuit.Destination);
            if (passage != null && runtime.Clock.LocalTime < pursuit.Until &&
                worlds.TryGetVisitor(pursuit.Target, out long current, out _) && current == passage.Destination)
            {
                if (runtime.Tasks.Owns(local) || worlds.Get(current).Clock.IsPaused) continue;
                if (worlds.Cross(id, passage))
                {
                    layer.Pursued++;
                    var destination = worlds.Get(current);
                    destination.Battle.NextEncounter = 0;
                    MeetResidents(worlds, destination);
                    continue;
                }
            }
            runtime.CancelTask(local);
            layer.Following.Remove(id);
        }
    }

    private void UpdateRuin(SubWorldManager worlds, SubWorldRuntime runtime)
    {
        CheckOutpost(runtime);
        if (runtime.Clock.IsPaused) return;
        var claim = OpportunityWorld.Current.Active(runtime.InstanceId);
        if(claim?.Closed==true)
        {
            OpportunityWorld.Current.Pursue(claim,worlds,runtime);
            if (claim.DroppedAt>=0 && claim.Raider==0) Invite(worlds,runtime,claim);
            return;
        }
        claim?.Present.Clear();
        bool occupied = false;
        foreach (var visitor in worlds.GetVisitors(runtime).ToArray())
        {
            if (runtime.Layer is { } layer)
            {
                long id = visitor.Actor.id;
                if (layer.Following.ContainsKey(id)) continue;
                if (layer.Arrival.TryGetValue(id, out var until))
                {
                    if (until > runtime.Clock.LocalTime) continue;
                    layer.Arrival.Remove(id);
                }
            }
            if (runtime.Animals.ContainsKey(visitor.Local)) continue;
            occupied = true;
            if (runtime.Combat?.Engaged(visitor.Local) == true || Accompany(worlds, runtime, visitor.Actor, visitor.Local)) continue;
            if (Wildlife.Owns(visitor.Actor) && runtime.Layer?.Returning.Contains(visitor.Actor.id) != true &&
                !runtime.Withdrawals.Contains(visitor.Actor.id) && runtime.TryGetActor(visitor.Local, out var animal))
            {
                ref var move = ref animal.GetComponent<SubWorldMovement>();
                if (!runtime.Tasks.Owns(visitor.Local) && runtime.Clock.LocalTime >= move.NextRoam)
                {
                    move.NextRoam = runtime.Clock.LocalTime + 1.5 + (visitor.Actor.id % 13) * .07;
                    var goal = Wildlife.Wander(visitor.Actor.id, ++move.RoamTurn, runtime.GetTileCenter(move.CurrentTileIndex));
                    int x = (int)goal.x, y = (int)goal.y;
                    if (runtime.Grid.Contains(x, y) && runtime.Navigation.IsTerrainPassable(runtime.Grid.GetIndex(x,y)))
                        runtime.Tasks.TryStart(ActorTaskPlan.Roam, visitor.Local, runtime.Grid.GetIndex(x, y));
                }
                continue;
            }
            if (runtime.Layer?.Returning.Contains(visitor.Actor.id) == true)
            {
                if (!runtime.Tasks.IsRunning(visitor.Local, ActorTaskPlan.Withdraw)) runtime.TryWithdraw(visitor.Local);
                continue;
            }
            if (claim != null && Approach(claim, runtime, visitor.Actor, visitor.Local)) continue;
            if (runtime.Layer != null && runtime.Layer.InterruptedHarvest.Remove(visitor.Actor.id, out int resource) &&
                runtime.TryGather(visitor.Local, resource)) continue;
            if (runtime.WithdrawalFailures.ContainsKey(visitor.Local))
            {
                runtime.TryWithdraw(visitor.Local);
                continue;
            }
            if (!runtime.Tasks.Owns(visitor.Local) && !runtime.Withdrawals.Contains(visitor.Actor.getID()) &&
                !Explore(worlds, runtime, visitor.Actor, visitor.Local) &&
                !ContinueBuilding(runtime, visitor.Actor, visitor.Local))
                runtime.TryWithdraw(visitor.Local);
        }
        if (claim != null)
        {
            ResolveVisits(worlds,runtime,claim);
            return;
        }
        if (runtime.Layer?.Parent > 0 || occupied || travelling.ContainsValue(runtime.InstanceId) || runtime.Clock.IsPaused) return;
        var gate = World.world.buildings.get(runtime.EntranceId);
        WorldTile point = SubWorldManager.EntranceApproach(gate);
        if (point == null || !gate.isUsable()) return;
        // 先读当地见闻，再与本人已有承诺、返程风险及材料需求比较。
        long month = FortuneWorld.Current.Month;
        var reports = runtime.Connections?.Reports;
        bool Enter(Actor candidate, Action accepted)
        {
            if (worlds.Get(runtime.InstanceId) != runtime || runtime.Evacuating || runtime.Clock.IsPaused ||
                gate == null || !gate.isUsable() || travelling.ContainsValue(runtime.InstanceId) ||
                worlds.GetVisitors(runtime).Any(v => !runtime.Animals.ContainsKey(v.Local)) ||
                !candidate.TryReadExtend(out var owner) || !owner.HasCultisys<Xian>() ||
                owner.GetCultisys<Xian>().CurrLevel < XianLevels.XianBase) return false;
            void Gather(long local)
            {
                OpportunityWorld.Current.Evolution.Expeditions++;
                if (ContinueBuilding(runtime, candidate, local)) return;
                if (!ContinueVisit(worlds, runtime, candidate, local)) runtime.TryWithdraw(local);
            }
            // 批次中的原地进门也走到达队列，避免从职业选择器递归推进模拟。
            if (Distance(candidate.current_tile, point) <= 1 &&
                !Core.Performance.CooperativeSimulationRunner.Instance.Executing)
            {
                if (!worlds.AdmitVisitor(runtime.InstanceId, candidate, accepted) ||
                    !worlds.TryGetVisitor(candidate.id, out _, out long local)) return false;
                Gather(local);
                return true;
            }
            if (!SendVisitor(worlds, runtime, candidate, point, Gather)) return false;
            accepted?.Invoke();
            OpportunityWorld.Current.Evolution.Departures++;
            return true;
        }
        var nearby = Finder.getUnitsFromChunk(point, 2, 17).Where(a => a?.asset.civ == true);
        var candidates = reports == null || reports.Count == 0 ? nearby :
            nearby.Concat(reports.Where(x => x.Value > month).Select(x => World.world.units.get(x.Key))).Distinct();
        foreach (Actor actor in candidates)
        {
            if (actor?.current_tile == null || travelling.ContainsKey(actor.id) || !CanTravel(worlds, actor, point) ||
                ControlledTaskOrderService.TryGetActiveOrderId(actor.id, out _)) continue;
            int range = Distance(actor.current_tile, point);
            bool informed = reports != null && reports.TryGetValue(actor.id, out long end) && end > month;
            if (range > (informed ? Core.Pathfinding.PathfindingConfig.Default.LongRangeTiles : 17) || !actor.TryReadExtend(out var cultivator) ||
                !cultivator.HasCultisys<Xian>() || cultivator.GetCultisys<Xian>().CurrLevel < XianLevels.XianBase) continue;
            var route = Choose(worlds, runtime, actor, true, range);
            int value = route.Value;
            if (value == int.MinValue && runtime.Layer?.Doors.Any(d => !d.Sealed && d.Destination == 0) == true)
                value = 36;
            if (value <= 0) continue;
            if (actor.isHungry() || actor.getHealthRatio() < .5f) continue;
            OpportunityWorld.Current.PassageOffer(runtime.InstanceId, actor, point,
                value + (informed ? 18 : 0), Enter);
        }
    }
}
