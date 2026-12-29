using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.VillageMilitary;
using strings;

namespace Cultiway.Content.Administration;

/// <summary>各村在本地建设，镇治、县治与所在村共用住宅和基础设施。</summary>
internal static class DistrictConstruction
{
    /// <summary>只在有城建任务时初始化新城的制度，逐格选址沿用本轮缓存。</summary>
    /// <param name="city">发起建设的原版城市。</param>
    internal static VillageMilitaryData Active(City city)
    {
        if (city?.kingdom == null || city.data == null) return null;
        var state = VillageMilitaryService.FindCachedState(city.id) ?? VillageMilitaryService.Get(city);
        return state.Policy.Administration.Enabled ? state : null;
    }

    /// <summary>帐篷和各级民房都使用住宅类型，特殊建筑必须先成立县。</summary>
    /// <param name="asset">当前种族实际使用的建筑。</param>
    internal static bool Local(BuildingAsset asset) =>
        asset.type is S_BuildingType.type_house or S_BuildingType.type_bonfire or "type_docks" || asset.docks;

    /// <summary>县和直辖镇都可申请公建，未完成首次分区的殖民地按村处理。</summary>
    /// <param name="city">安排建设的城市。</param>
    /// <param name="asset">申请建造的建筑。</param>
    internal static bool Allowed(City city, BuildingAsset asset)
    {
        if (Active(city) is not { } state) return true;
        if (asset.type == S_BuildingType.type_bonfire)
            return city.countBuildingsType(asset.type, false) < FireLimit(state);
        return Local(asset) || state.Districts.Root()?.Level >= 1;
    }

    /// <summary>每村一座。新殖民地尚未登记村界时只保留首座名额。</summary>
    internal static int FireLimit(VillageMilitaryData state) =>
        System.Math.Max(1, state.Districts.Settlements().Count());

    /// <summary>正在施工的篝火同样占用村庄名额和周边空间。</summary>
    internal static bool FireFits(City city, VillageMilitaryData state, WorldTile tile)
    {
        var fires = city.getBuildingListOfType(S_BuildingType.type_bonfire);
        if (fires == null || fires.Count == 0) return true;
        if (!state.Local.Owners.TryGetValue(tile.zone.id, out var home)) return false;
        foreach (var fire in fires)
        {
            var t = fire.current_tile;
            if (t == null || !fire.isUsable()) continue;
            if (state.Local.Owners.TryGetValue(t.zone.id, out var village) &&
                state.Districts.Manager(village) == state.Districts.Manager(home) ||
                !AdministrationRules.FarEnough(tile.x - t.x, tile.y - t.y)) return false;
        }
        return true;
    }

    /// <summary>只给县治内的建筑和地块规划城防。未启用行政制度时沿用原版城市范围。</summary>
    internal static bool WallZone(VillageMilitaryData state, TileZone zone) => state == null ||
        zone != null && state.Local.Owners.TryGetValue(zone.id, out var village) && state.Districts.InCountySeat(village);

    /// <summary>独立村、独立镇和未完成划界的城市不发起筑墙。</summary>
    internal static bool CanWall(City city) => Active(city) is not { } state || state.Districts.Root()?.Level == 2;

    /// <summary>整块地基须由同一驻地管理，县级建筑限县城或直辖镇镇区。</summary>
    /// <param name="city">地块所属城市。</param>
    /// <param name="asset">新建筑或升级后的样式。</param>
    /// <param name="anchor">地基中心。</param>
    internal static bool Fits(City city, BuildingAsset asset, WorldTile anchor)
    {
        var state = Active(city);
        if (state == null) return true;
        if (asset.type == S_BuildingType.type_bonfire && !FireFits(city, state, anchor)) return false;
        var owners = state.Local.Owners;
        bool local = Local(asset);
        if (owners.Count == 0) return local;
        if (!owners.TryGetValue(anchor.zone.id, out var home)) return false;
        var office = state.Districts.Manager(home);
        if (!local && !state.Districts.AllowsPublicBuildings(office)) return false;
        var f = asset.fundament;
        // 同一区块只检查一次，区块边长为八格。
        for (int y = anchor.y - f.bottom; y <= anchor.y + f.top; y += Config.CITY_ZONE_SIZE - y % Config.CITY_ZONE_SIZE)
        for (int x = anchor.x - f.left; x <= anchor.x + f.right; x += Config.CITY_ZONE_SIZE - x % Config.CITY_ZONE_SIZE)
        {
            var zone = World.world.GetTile(x, y)?.zone;
            if (zone == null || zone.city != city || !owners.TryGetValue(zone.id, out var village)) return false;
            if (village != home && state.Districts.Manager(village) != office) return false;
        }
        return true;
    }

    /// <summary>已有或在建的设施都计入所在村，调界后按实际地块重新核对。</summary>
    /// <param name="city">统计范围。</param>
    /// <param name="state">当前分区。</param>
    /// <param name="type">篝火或码头类型。</param>
    internal static HashSet<int> Served(City city, VillageMilitaryData state, string type)
    {
        var served = new HashSet<int>();
        var buildings = city.getBuildingListOfType(type);
        if (buildings != null)
            foreach (var b in buildings)
                if (b.isUsable() && state.Local.Owners.TryGetValue(b.current_tile.zone.id, out var village))
                    served.Add(state.Districts.Manager(village).Id);
        return served;
    }

    /// <summary>原版整城住房限制。只有明确缺床的驻地可以申请额外住房。</summary>
    internal static bool Full(City city) => city.status.housing_free > 10 ||
        city.countBuildingsType(S_BuildingType.type_house, false) >= city.getHouseLimit();

    /// <summary>镇区、县城各自合计接管土地的床位，已开工的住宅也占用名额。</summary>
    internal static IEnumerable<District> HousingOrder(City city, VillageMilitaryData state, bool shortageOnly)
    {
        var beds = new Dictionary<int, int>();
        var houses = city.getBuildingListOfType(S_BuildingType.type_house);
        if (houses != null)
            foreach (var b in houses)
            {
                if (!b.isUsable() || b.isAbandoned() || b.current_tile == null ||
                    !state.Local.Offices.TryGetValue(b.current_tile.zone.id, out var office)) continue;
                beds.TryGetValue(office.Id, out int count);
                beds[office.Id] = count + b.asset.housing_slots;
            }
        return state.Districts.HousingOrder(state.Local.Housing, beds, shortageOnly);
    }

    /// <summary>各驻地沿用所属城市的文化。县城和直辖镇优先围绕本地大厅，其他村镇使用篝火。</summary>
    private static HouseSites Sites(City city, VillageMilitaryData state, District office)
    {
        var center = World.world.zone_calculator.getZoneByID(office.Center).centerTile;
        WorldTile Anchor(string type)
        {
            var buildings = city.getBuildingListOfType(type);
            return buildings?.Where(b => b.isUsable() && !b.isUnderConstruction() && b.current_tile != null &&
                    state.Local.Offices.TryGetValue(b.current_tile.zone.id, out var owner) && owner == office)
                .OrderBy(b => Toolbox.SquaredDistTile(center, b.current_tile)).FirstOrDefault()?.current_tile;
        }
        var hall = state.Districts.AllowsPublicBuildings(office) ? Anchor(S_BuildingType.type_hall) : null;
        return new HouseSites(city, hall ?? Anchor(S_BuildingType.type_bonfire) ?? center, office.Level == 2);
    }

    /// <summary>升级或恢复施工时仍围绕原住宅所属驻地选址。</summary>
    internal static HouseSites RenewalSites(City city, WorldTile origin)
    {
        var state = Active(city);
        return state != null && origin?.zone != null && state.Local.Offices.TryGetValue(origin.zone.id, out var office)
            ? Sites(city, state, office) : new HouseSites(city);
    }

    /// <summary>先核对各村床位，再按缺口依次试建，上一村没有空地时继续下一村。</summary>
    /// <param name="city">提供统一建材和施工队的城市。</param>
    /// <param name="asset">本轮住宅样式。</param>
    /// <param name="zones">符合原版选址要求的区块。</param>
    internal static HouseSites.Site FindHome(City city, BuildingAsset asset, List<TileZone> zones)
    {
        var state = Active(city);
        if (state == null || state.Local.Owners.Count == 0) return new HouseSites(city).Find(asset, zones);
        var available = zones.Where(z => state.Local.Offices.ContainsKey(z.id))
            .ToLookup(z => state.Local.Offices[z.id].Id);
        foreach (var village in HousingOrder(city, state, Full(city)))
        {
            if (!available.Contains(village.Id)) continue;
            var site = Sites(city, state, village).Find(asset, available[village.Id]);
            if (site != null) return site;
        }
        return null;
    }

    /// <summary>没有可用仓库时交给已完工的篝火保管。库存跟随实际建筑读写存档。</summary>
    internal static void SyncStore(City city)
    {
        var fires = city.getBuildingListOfType(S_BuildingType.type_bonfire);
        if (fires == null || fires.Count == 0) return;
        Building fallback = null;
        foreach (var fire in fires)
        {
            if (!fire.isUsable() || fire.isUnderConstruction()) continue;
            if (fallback == null || fire.resources != null && fallback.resources == null) fallback = fire;
        }
        if (fallback == null) return;

        // 在建的仓库也会进入原版列表，不能让工人把货送到工地。
        city.stockpiles.RemoveAll(b => b.asset.type == S_BuildingType.type_bonfire || !b.isUsable() || b.isUnderConstruction());
        city.storages.RemoveAll(b => b.asset.type == S_BuildingType.type_bonfire ||
            b.asset.type == "type_stockpile" && (!b.isUsable() || b.isUnderConstruction()));
        bool temporary = city.stockpiles.Count == 0;
        if (temporary)
        {
            fallback.data.resources ??= new CityResources();
            city.stockpiles.Add(fallback);
        }

        foreach (var fire in fires)
        {
            if (!fire.isUsable() || fire.isUnderConstruction() || fire.resources == null) continue;
            if (temporary && fire == fallback) city.storages.Add(fire);
            else if (MoveStock(fire.resources, city.stockpiles)) city.storages.Add(fire);
        }
    }

    /// <summary>仓库接手时只转入能装下的数量。仍有余货的篝火保留在可取货列表中。</summary>
    private static bool MoveStock(CityResources source, List<Building> destinations)
    {
        bool remaining = false;
        foreach (var slot in source.getSlots())
        {
            if (slot.amount <= 0) continue;
            foreach (var store in destinations)
            {
                if (store.resources == null || store.resources == source || store.asset.storage_only_food && !slot.asset.food) continue;
                int before = store.getResourcesAmount(slot.id);
                int moved = System.Math.Min(slot.amount, slot.asset.maximum - before);
                if (moved <= 0) continue;
                store.resources.set(slot.id, before + moved);
                slot.amount -= moved;
                if (slot.amount == 0) break;
            }
            remaining |= slot.amount > 0;
        }
        return remaining;
    }
}
