using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Core.ActorAI;
using Cultiway.Core.SubWorlds;
using Cultiway.Core.SubWorlds.Generation;
using Cultiway.Core.SubWorlds.Model;
using Cultiway.Core.SubWorlds.Objects;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.SubWorlds;

/// <summary>宗门自行开辟、建设和迁入云台洞天。</summary>
internal sealed partial class SubWorldSimulation
{
    /// <summary>开辟需要六成灵气，施工时每名弟子每班完成一份进度。</summary>
    private const float OpeningCost = 0.6f;
    private const int WorkPerBuilding = 3;
    private const int ResidentsPerHome = 3;

    /// <summary>先确认开辟者及灵眼，再从灵眼附近挑选一块能步行到达的空地。</summary>
    private void ConsiderOpening(SubWorldManager worlds, Sect sect)
    {
        WorldTile residence = sect.GetResidenceTile();
        if (sect.isRekt() || residence == null) return;
        Actor leader = sect.GetLeaderActor();
        Actor candidate = sect.GetLivingMembers()
            .Where(member => !travelling.ContainsKey(member.getID()) && CanDepart(worlds, member) &&
                Distance(member.current_tile, residence) <= 64 && EligibleFounder(member, sect))
            .OrderBy(member => member != leader).ThenBy(member => Distance(member.current_tile, residence))
            .ThenBy(member => member.getID()).FirstOrDefault();
        if (candidate == null) return;

        var eyes = WorldboxGame.I.SpiritVeins.Eyes.Select(eye => World.world.tiles_list[eye.TileId])
            .Where(tile => Distance(residence, tile) <= 44 && Distance(candidate.current_tile, tile) <= 64)
            .OrderBy(tile => Distance(residence, tile)).ThenBy(tile => tile.tile_id).Take(4).ToArray();
        if (eyes.Length == 0) return;
        BuildingAsset asset = AssetManager.buildings.get(CloudTerraceGenerator.GateAsset);
        var reachable = OpeningRoutes(candidate.current_tile, 64);
        WorldTile gate = null;
        int best = int.MaxValue;
        foreach (WorldTile eyeTile in eyes)
        for (int y = eyeTile.y - 9; y <= eyeTile.y + 9; y++)
        for (int x = eyeTile.x - 9; x <= eyeTile.x + 9; x++)
        {
            WorldTile site = World.world.GetTile(x, y);
            WorldTile approach = World.world.GetTile(x, y - 1);
            if (site == null || approach == null || !reachable.Contains(approach.tile_id)) continue;
            int score = Distance(eyeTile, site) * 3 + Distance(residence, site);
            if (score >= best || !CanPlaceEntrance(worlds, site, asset)) continue;
            best = score;
            gate = site;
        }
        if (gate == null || !MainWorldActorTasks.Instance.TryJourney(candidate,
            World.world.GetTile(gate.x, gate.y - 1), true, result => arrivals.Enqueue(() =>
            {
                opening.Remove(sect.getID());
                if (result == ActorTaskResult.Completed) OpenDomain(worlds, sect, candidate, gate, asset);
            }))) return;
        opening.Add(sect.getID());
    }

    /// <summary>沿安全地面踏勘门址。能看见对岸的灵眼时仍须有实际步行路线。</summary>
    private static HashSet<int> OpeningRoutes(WorldTile origin, int radius)
    {
        var reached = new HashSet<int> { origin.tile_id };
        var remaining = new Queue<WorldTile>();
        remaining.Enqueue(origin);
        while (remaining.Count > 0)
        {
            WorldTile tile = remaining.Dequeue();
            Add(tile.x + 1, tile.y);
            Add(tile.x - 1, tile.y);
            Add(tile.x, tile.y + 1);
            Add(tile.x, tile.y - 1);
        }
        return reached;

        void Add(int x, int y)
        {
            if (Math.Abs(x - origin.x) + Math.Abs(y - origin.y) > radius) return;
            WorldTile tile = World.world.GetTile(x, y);
            if (tile == null || !tile.Type.ground || tile.Type.block || tile.Type.damage_units ||
                !reached.Add(tile.tile_id)) return;
            remaining.Enqueue(tile);
        }
    }

    /// <summary>掌门优先，其余具备管理权限的化神也可受宗门派遣。</summary>
    private static bool EligibleFounder(Actor actor, Sect sect)
    {
        ActorExtend cultivator = actor.GetExtend();
        if (cultivator.sect != sect || actor != sect.GetLeaderActor() && !actor.CanManageSect(sect) ||
            !YuanshenNodeCombatService.CanUseSoulAbilities(cultivator) || YuanshenLifecycleService.IsBodiless(cultivator))
            return false;
        return cultivator.GetCultisys<Xian>().wakan >= WakanResourceService.ResolveMaximum(cultivator) * OpeningCost;
    }

    /// <summary>开辟成功后一起登记两端的门和驻地归属，并支付灵气。</summary>
    private static void OpenDomain(SubWorldManager worlds, Sect sect, Actor actor, WorldTile tile, BuildingAsset asset)
    {
        if (!OpportunityWorld.Current.CanExpand(worlds,96) || sect.isRekt() || !actor.isAlive() || actor.current_tile == null || Distance(actor.current_tile, tile) > 2 ||
            !EligibleFounder(actor, sect) || !CanPlaceEntrance(worlds, tile, asset)) return;
        ActorExtend cultivator = actor.GetExtend();
        using var payment = WakanResourceService.BeginAbilityRatio(cultivator, OpeningCost);
        if (payment == null) return;
        Building gate = World.world.buildings.addBuilding(asset, tile, true);
        if (gate == null) return;
        long id = 0;
        try
        {
            id = worlds.Create(SubWorldTemplates.CloudTerrace.id, new SubWorldAnchor(tile.x, tile.y),
                SiteSeed(sect.getID()), purpose: SubWorldPurpose.SectDomain, sectId: sect.getID(), automatic: true);
            if (!worlds.BindPermanentEntrance(id, gate))
                throw new InvalidOperationException("洞天入口未能登记");
            var state = worlds.Get(id).Settlement;
            state.Name = sect.name;
            state.Founder = actor.getID();
            payment.Commit();
        }
        catch (Exception error)
        {
            if (id > 0) worlds.Destroy(id);
            gate.startDestroyBuilding();
            UnityEngine.Debug.LogException(error);
            return;
        }
        new WorldLogMessage(WorldLogs.LogSectDomainOpened, sect.name, actor.getName())
        {
            location = tile.posV3,
            unit = actor
        }.add();
    }

    /// <summary>按本地身份稳定定位迁居席位。</summary>
    private static readonly IComparer<(Actor Actor, long Local)> ResidentOrder =
        Comparer<(Actor Actor, long Local)>.Create((a, b) => a.Local.CompareTo(b.Local));

    /// <summary>处理离宗、施工、日常和分批迁驻。</summary>
    private void UpdateDomain(SubWorldManager worlds, SubWorldRuntime runtime, Sect sect)
    {
        SubWorldSettlement state = runtime.Settlement;
        bool active = sect != null && !sect.isRekt();
        var residents = new List<(Actor Actor, long Local)>();
        foreach (var visitor in worlds.GetVisitors(runtime))
        {
            if (!visitor.Actor.isAlive() || visitor.Actor.isRekt()) continue;
            if (active && runtime.AllowsMember(visitor.Actor)) residents.Add(visitor);
            else if (!runtime.Tasks.IsRunning(visitor.Local, ActorTaskPlan.Withdraw))
                runtime.TryWithdraw(visitor.Local);
        }
        if (!active || runtime.Clock.IsPaused) return;
        var members = sect.GetLivingMembers();
        if (state.Worksite > 0 && state.WorkDone >= WorkPerBuilding) runtime.CompleteWorksite();
        int homesNeeded = Math.Max(1, (members.Count + state.Households + ResidentsPerHome - 1) / ResidentsPerHome);
        if (state.Worksite == 0 && residents.Count > 0) PlanConstruction(runtime, homesNeeded);

        bool ready = EssentialBuildingsReady(state);
        if (ready) Autonomy.PopulationRegister.Domain(runtime, sect.GetHomeCity(), members.Count);
        if (ready) runtime.OpenGateDuty();
        residents.Sort(ResidentOrder);
        double localTime = runtime.Clock.LocalTime;
        for (int i = 0; i < residents.Count; i++)
            runtime.Decisions.Enroll(residents[i].Local, localTime);
        while (runtime.Decisions.Take(localTime, out long local))
        {
            int index = residents.BinarySearch((null, local), ResidentOrder);
            if (index < 0) continue;
            Actor actor = residents[index].Actor;
            runtime.Decisions.Schedule(local, localTime + 1);
            if (runtime.Tasks.Owns(local) || runtime.Activities.Occupied(actor.id) || runtime.Activities.HandingOver(actor)) continue;
            var choice = new WorkChoice(local, (int)localTime);
            int home = 0;
            if (ready && !state.MovedIn.Contains(local))
            {
                home = state.Homes[Math.Min(index / ResidentsPerHome, state.Homes.Count - 1)];
                if (home != state.Worksite) choice.Offer(ActorTaskPlan.MoveIn.Id, 80, WorkTier.Commitment);
            }
            var member = actor.GetExtend();
            // 只使用已经随本人入界的药品。洞天内的工作由本地时钟唤醒。
            if (ready && (member.HasItem<Elixir>() || member.HasComponent<Crafting.ElixirCourse>()) && Autonomy.Medicine.TryUse(member))
                Testing.SimulationLab.Active?.Session.Add("goods.domain.consumed");
            float reserve = member.HasCultisys<Xian>()
                ? member.GetCultisys<Xian>().wakan / Math.Max(1, WakanResourceService.ResolveMaximum(member)) : 1;
            var needs = new WorkNeeds(local, reserve, actor.hasTrait(ActorTraits.Cultivator.id),
                actor.data.health < actor.getMaxHealth() * .5f, false, 0).Evaluate();
            if (state.Worksite > 0 && runtime.Tasks.GetClaimOwner(state.Worksite) == 0 && actor.CanBuildSectBuilding(sect))
                choice.Offer(ActorTaskPlan.Build.Id, needs.Service, ready ? WorkTier.Routine : WorkTier.Goal);
            if (ready && state.SpringWakan >= 8 && reserve < .75f && runtime.Tasks.GetClaimOwner(SubWorldRuntime.SpringWork) == 0)
                choice.Offer(ActorTaskPlan.Cultivate.Id, needs.Train);
            if (Interaction.Meetings.Choose(runtime.Activities, actor, choice)) continue;
            if (choice.Selected != null)
            {
                var plan = ActorTaskPlan.Find(choice.Selected);
                long target = plan == ActorTaskPlan.MoveIn ? home : plan == ActorTaskPlan.Build ? state.Worksite : SubWorldRuntime.SpringWork;
                if (runtime.Tasks.TryStart(plan, local, target, choice.Score, plan != ActorTaskPlan.MoveIn)) continue;
            }
            if (ready) runtime.EnrollDuty(local);
        }

        Building gate = World.world.buildings.get(runtime.EntranceId);
        WorldTile point = SubWorldManager.EntranceApproach(gate);
        int inbound = travelling.Values.Count(id => id == runtime.InstanceId);
        int availableBeds = (state.Homes.Count - (state.Homes.Contains(state.Worksite) ? 1 : 0)) * ResidentsPerHome;
        int seats = ready ? Math.Max(2, availableBeds - state.Households) : 2;
        if (point != null && residents.Count + inbound < seats)
        {
            foreach (Actor actor in members.Where(actor => CanTravel(worlds, actor, point) &&
                         (ready || actor.CanBuildSectBuilding(sect)))
                         .OrderByDescending(actor => ready && state.SpringWakan >= 8 && availableBeds > state.Households &&
                             actor.TryGetExtend(out var owner) && GrowthOutlook.Read(owner).NeedsSupply)
                         .ThenBy(actor => Distance(actor.current_tile, point)).ThenBy(actor => actor.getID()))
                if (SendVisitor(worlds, runtime, actor, point) && ++inbound + residents.Count >= seats) break;
        }

        if (!ready || state.Relocated || state.MovedIn.Count < Math.Max(1, Math.Min(2, members.Count))) return;
        // 核心设施开用后再回收旧驻地。典籍和法宝仍由同一宗门保存。
        foreach (Building building in sect.GetBuildings().ToArray())
            if (building?.isAlive() == true) building.startDestroyBuilding();
        sect.ClearBuildingList();
        sect.under_construction_building = null;
        WorldboxGame.I.Sects.setDirtyBuildings(sect);
        state.Relocated = true;
    }

    /// <summary>正殿、库房和第一间住房就绪后开始正式迁驻。</summary>
    private static bool EssentialBuildingsReady(SubWorldSettlement state) =>
        state.Hall != 0 && state.Storehouse != 0 && state.Homes.Count > 0 &&
        state.Worksite != state.Hall && state.Worksite != state.Storehouse && state.Worksite != state.Homes[0];

    /// <summary>按宗门当前需要挑选殿阁或弟子住处，再依占地寻找合适的施工地点。</summary>
    private static void PlanConstruction(SubWorldRuntime runtime, int homesNeeded)
    {
        var state = runtime.Settlement;
        bool hall = state.Hall == 0;
        bool storehouse = !hall && state.Storehouse == 0;
        bool library = !hall && !storehouse && state.Homes.Count > 0 && state.Library == 0;
        if (!hall && !storehouse && !library && state.Homes.Count >= homesNeeded) return;
        BuildingAsset asset = (hall, storehouse, library) switch
        {
            (true, _, _) => Buildings.SectHall,
            (_, true, _) => Buildings.SectTreasurePavilion,
            (_, _, true) => Buildings.SectScripturePavilion,
            _ => AssetManager.buildings.get($"house_{Actors.EasternHuman.id}_0")
        };
        int entry = runtime.SpawnPoints.GetRequired(SubWorldSpawnPointNames.Entry);
        int spring = runtime.SpawnPoints.GetRequired(SubWorldSpawnPointNames.Spring);
        int preferred = storehouse ? entry : spring;
        if (!TryFindSite(runtime, asset, entry, spring, preferred, hall, out int site) ||
            !runtime.TryPlaceBuilding(asset.id, site, out LocalObjectId id) || !runtime.MarkWorksite(id.Value)) return;

        if (hall) state.Hall = id.Value;
        else if (storehouse) state.Storehouse = id.Value;
        else if (library) state.Library = id.Value;
        else state.Homes.Add(id.Value);

        if (!runtime.TryGetUseTile(id.Value, out int use)) return;
        var previous = runtime.GroundRoutes(entry).Previous;
        var route = new List<int>();
        for (int tile = use; previous.TryGetValue(tile, out int from) && from >= 0; tile = from) route.Add(tile);
        runtime.PaveRoad(route);
    }

    /// <summary>按地形筛选少量候选，再验证门、灵泉和在用设施仍然走得通。</summary>
    private static bool TryFindSite(SubWorldRuntime runtime, BuildingAsset asset, int entry, int spring,
        int preferred, bool hall, out int site)
    {
        site = -1;
        var grid = runtime.Grid;
        var routes = runtime.GroundRoutes(entry);
        var occupied = new List<int> { spring };
        var state = runtime.Settlement ?? runtime.Outpost;
        foreach (int resource in runtime.Resources.Keys)
            if (runtime.TryGetUseTile(resource, out int use)) occupied.Add(use);
        foreach (int building in new[] { state.Hall, state.Storehouse, state.Library }.Concat(state.Homes))
            if (runtime.TryGetUseTile(building, out int use)) occupied.Add(use);
        int px = grid.GetX(preferred), py = grid.GetY(preferred);
        var candidates = routes.Tiles.Select(tile => (
                Tile: tile, Score: Math.Abs(grid.GetX(tile) - px) + Math.Abs(grid.GetY(tile) - py) +
                    (runtime.Grid.GetMainType(tile).id == "soil_high" ? 0 : 4)))
            .OrderBy(item => item.Score).ThenBy(item => item.Tile);
        int assessed = 0;
        foreach (var item in candidates)
        {
            int tile = item.Tile;
            if (!runtime.CanPlaceBuilding(asset, tile, out var bounds)) continue;
            bool clear = true;
            for (int y = bounds.MinY - (hall ? 2 : 1); y <= bounds.MaxY && clear; y++)
            for (int x = bounds.MinX; x <= bounds.MaxX; x++)
            {
                if (!grid.Contains(x, y)) { clear = false; break; }
                int cell = grid.GetIndex(x, y);
                if (!routes.Previous.ContainsKey(cell) || occupied.Contains(cell) ||
                    y >= bounds.MinY && grid.GetTile(cell).TopAssetId == "road") { clear = false; break; }
            }
            if (!clear) continue;
            if (++assessed > 24) break;
            var around = runtime.GroundRoutes(entry, reserved: bounds).Previous;
            int door = grid.GetIndex((bounds.MinX + bounds.MaxX) / 2, bounds.MinY - 1);
            if (!around.ContainsKey(door) || occupied.Any(cell => !around.ContainsKey(cell))) continue;
            site = tile;
            return true;
        }
        return false;
    }
}
