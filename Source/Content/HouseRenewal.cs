using System.Collections.Generic;
using System.Linq;
using ai.behaviours;
using Cultiway.Content.Systems.Logic;
using Newtonsoft.Json;
using strings;

namespace Cultiway.Content;

/// <summary>为村庄办理住宅新建、配额重建和同级迁建。</summary>
internal static class HouseRenewal
{
    /// <summary>村庄一次办理一个重建项目，未兑现的名额随村庄存档。</summary>
    private const string PermitKey = "cw.content.city.house_rebuild";
    /// <summary>迁建房施工时，在它的存档中记录要交接的旧房编号。</summary>
    private const string MoveFromKey = "cw.content.house_move_from";

    /// <summary>记住拆除的是哪一户、原址在哪里，以及这次能建哪一种住宅。</summary>
    private sealed class Permit
    {
        /// <summary>只允许这条升级链上的下一级住宅使用名额。</summary>
        public string Target;
        /// <summary>原住宅中心格的编号。</summary>
        public int Origin;
        /// <summary>重建时优先安置的原住户。</summary>
        public long[] Residents;
    }

    /// <summary>判断城市能否从零建这种住宅。没有帐篷建造令的族群仍可以建自己的基础房型。</summary>
    /// <param name="city">准备建设的村庄。</param>
    /// <param name="asset">申请建设的房型。</param>
    internal static bool NeedsPermit(City city, BuildingAsset asset)
    {
        if (asset.type != S_BuildingType.type_house) return false;
        if (asset.upgrade_level > 0) return true;
        if (string.IsNullOrEmpty(asset.upgraded_from)) return false;
        var people = city.getActorAsset();
        var orders = AssetManager.city_build_orders.get(people.build_order_template_id);
        var styles = people.architecture_asset.building_ids_for_construction;
        return orders.list.Any(order => !order.upgrade && styles.TryGetValue(order.id, out string id) &&
                                        id == asset.upgraded_from);
    }

    /// <summary>沿房型的升级顺序取得恰好下一级住宅。</summary>
    /// <param name="asset">准备拆除的房型。</param>
    internal static BuildingAsset NextHouse(BuildingAsset asset)
    {
        if (!asset.can_be_upgraded || string.IsNullOrEmpty(asset.upgrade_to)) return null;
        var next = AssetManager.buildings.get(asset.upgrade_to);
        return next?.type == S_BuildingType.type_house && next != asset ? next : null;
    }

    /// <summary>在原版建造令允许的地段内选址，按普通住宅的费用和施工方式开工。</summary>
    /// <param name="city">要新建住宅的村庄。</param>
    /// <param name="asset">可以直接建造的基础房型。</param>
    internal static Building BuildNew(City city, BuildingAsset asset)
    {
        if (!city.hasEnoughResourcesFor(asset.cost)) return null;
        var zones = new List<TileZone>();
        CityBehBuild.fillPossibleZones(asset, city, zones);
        if (zones.Count == 0) return null;
        var site = Administration.DistrictConstruction.FindHome(city, asset, zones);
        return site == null ? null : BuildAt(city, asset, site);
    }

    /// <summary>先找到合法地基，再拆一户并使用一个升级名额。</summary>
    /// <param name="city">决定改建的村庄。</param>
    /// <param name="old">本次选定的低一级住宅。</param>
    /// <param name="chooseFromOrder">普通建造令可以选同房型的外围旧房回填中心。</param>
    internal static bool Upgrade(City city, Building old, bool chooseFromOrder = false)
    {
        if (city == null || Pending(city) != null || IsBuilding(city)) return false;
        var target = NextHouse(old.asset);
        if (target == null || !city.hasEnoughResourcesFor(target.cost)) return false;

        var sites = Administration.DistrictConstruction.RenewalSites(city, old.current_tile);
        HouseSites.Site site = null;
        if (chooseFromOrder && Administration.DistrictConstruction.Active(city) == null)
        {
            var eligible = city.getBuildingListOfID(old.asset.id).Where(b => CanUpgrade(city, b)).ToArray();
            var outer = eligible.Where(b => sites.Area(b.current_tile, b.asset.fundament) != 0)
                .OrderBy(b => b.countResidents()).ThenBy(b => b.id).FirstOrDefault();
            if (outer != null)
            {
                site = sites.Find(target, city.zones, maximumArea: 0);
                if (site != null) old = outer;
            }
            if (!CanUpgrade(city, old)) old = eligible.FirstOrDefault();
        }
        if (old == null || !CanUpgrade(city, old)) return false;
        var origin = old.current_tile;
        site ??= sites.Find(target, city.zones, origin, old, isUpgrade: true);
        if (site == null) return false;
        var permit = new Permit
        {
            Target = target.id, Origin = origin.tile_id, Residents = old.residents.ToArray()
        };
        if (!Retire(old)) return false;
        city.data.set(PermitKey, JsonConvert.SerializeObject(permit));
        return Rebuild(city, target, permit, site) != null;
    }

    /// <summary>普通住宅升级只能选仍归本村且已完工的旧房。</summary>
    /// <param name="city">安排升级的村庄。</param>
    /// <param name="old">准备升级的旧房。</param>
    private static bool CanUpgrade(City city, Building old) =>
        old.isUsable() && old.city == city && old.canBeUpgraded();

    /// <summary>读档后也检查村庄已有的施工，避免为同一村安排并行的房屋项目。</summary>
    /// <param name="city">准备开工的村庄。</param>
    private static bool IsBuilding(City city) => city.getBuildingToBuild() != null ||
        city.buildings.Any(b => b.isUsable() && b.isUnderConstruction());

    /// <summary>没有待建项目的村庄直接返回，不分配临时对象。</summary>
    /// <param name="city">查询配额的村庄。</param>
    private static string Pending(City city)
    {
        city.data.get(PermitKey, out string json, null);
        return json;
    }

    /// <summary>重试尚未兑现的项目，指定房型时只兑现完全相符的名额。</summary>
    /// <param name="city">记录名额的村庄。</param>
    /// <param name="requested">指定兑现的房型，自动重试时由名额决定。</param>
    internal static Building Resume(City city, BuildingAsset requested = null)
    {
        string json = Pending(city);
        if (json == null || city.isCityUnderDangerFire() || IsBuilding(city)) return null;
        var permit = JsonConvert.DeserializeObject<Permit>(json);
        var target = AssetManager.buildings.get(permit.Target);
        if (target == null || requested != null && requested != target || !city.hasEnoughResourcesFor(target.cost))
            return null;
        var origin = World.world.tiles_list[permit.Origin];
        var site = Administration.DistrictConstruction.RenewalSites(city, origin).Find(target, city.zones, origin, isUpgrade: true);
        return site == null ? null : Rebuild(city, target, permit, site);
    }

    /// <summary>用掉一个升级名额，先安置原住户，再用剩余床位安置因扩建腾退的人。</summary>
    /// <param name="city">负责重建的村庄。</param>
    /// <param name="target">名额对应的新房。</param>
    /// <param name="permit">已拆除旧房后产生的名额。</param>
    /// <param name="site">已核实的目标地基。</param>
    private static Building Rebuild(City city, BuildingAsset target, Permit permit, HouseSites.Site site)
    {
        var displaced = site.Removed.SelectMany(building => building.residents).ToArray();
        var home = BuildAt(city, target, site);
        if (home == null) return null;
        city.data.removeString(PermitKey);
        foreach (long id in permit.Residents.Concat(displaced))
        {
            var actor = World.world.units.get(id);
            if (actor?.city != city || !actor.isAlive() || actor.getHomeBuilding() != null) continue;
            if (actor.inside_building is { } building && !building.isUsable()) actor.exitBuilding();
            if (home.hasResidentSlots()) actor.setHomeBuilding(home);
        }
        return home;
    }

    /// <summary>复查地基后开工并扣除材料，放置失败时恢复刚腾出的支路。</summary>
    /// <param name="city">负责施工的村庄。</param>
    /// <param name="target">本次允许建造的房型。</param>
    /// <param name="site">已核实的地基和需要腾让的支路。</param>
    private static Building BuildAt(City city, BuildingAsset target, HouseSites.Site site)
    {
        Building home = null;
        try
        {
            BuildingUpgradeRoads.Clear(site.Roads);
            if (HouseSites.CanBuild(city, site.Tile, target, site.Removed))
                home = World.world.buildings.addBuilding(target, site.Tile);
        }
        finally
        {
            if (home == null) BuildingUpgradeRoads.Restore(site.Roads);
        }
        if (home == null) return null;
        CityStreetSystem.KeepBuildingFootprint(home);
        home.setUnderConstruction();
        if (home.isUnderConstruction()) city.under_construction_building = home;
        city.spendResourcesForBuildingAsset(target.cost);
        return home;
    }

    /// <summary>正常城建没有开工时，为一栋外围满级住宅安排同级迁建，优先空屋。</summary>
    /// <param name="city">准备回填中心的村庄。</param>
    internal static bool TryMoveFinishedHouse(City city)
    {
        // 分村后的外围住宅服务当地居民，不再统一迁回原版城市中心。
        if (Administration.DistrictConstruction.Active(city) != null) return false;
        var homes = city.getBuildingListOfType(S_BuildingType.type_house);
        if (homes == null || city.units.Count == 0 || Pending(city) != null || IsBuilding(city) ||
            city.isGettingCaptured() || city.isInDanger() || city.isCityUnderDangerFire()) return false;

        var candidates = homes.Where(b => b.isUsable() && b.city == city && !b.isUnderConstruction() &&
            b.asset.hasHousingSlots() && NextHouse(b.asset) == null && city.hasEnoughResourcesFor(b.asset.cost))
            .OrderBy(b => b.countResidents()).ThenBy(b => b.id);
        var checkedAssets = new HashSet<BuildingAsset>();
        HouseSites sites = null;
        foreach (var old in candidates)
        {
            sites ??= new HouseSites(city);
            if (sites.Area(old.current_tile, old.asset.fundament) == 0 || !checkedAssets.Add(old.asset)) continue;
            var site = sites.Find(old.asset, city.zones, maximumArea: 0);
            if (site == null) continue;
            var home = BuildAt(city, old.asset, site);
            if (home == null) continue;
            home.data.set(MoveFromKey, old.id);
            if (!home.isUnderConstruction()) FinishMove(home);
            else if (DebugConfig.isOn(DebugOption.CityFastConstruction)) home.updateBuild(1000);
            return true;
        }
        return false;
    }

    /// <summary>同级新房落成后安置仍住在旧屋的人，再通过原版拆除流程释放旧屋和道路。</summary>
    /// <param name="home">已经完工的住宅。</param>
    internal static void FinishMove(Building home)
    {
        home.data.get(MoveFromKey, out long oldId, -1L);
        if (oldId < 0) return;
        home.data.removeLong(MoveFromKey);
        var city = home.city;
        var old = World.world.buildings.get(oldId);
        if (old == null || !old.isUsable() || city == null || old.city != city || old.asset != home.asset) return;

        var residents = old.residents.Select(id => World.world.units.get(id))
            .Where(actor => actor?.city == city && actor.isAlive() && actor.home_building == old).ToArray();
        if (residents.Length > home.asset.housing_slots - home.countResidents()) return;
        foreach (var actor in residents)
        {
            if (actor.inside_building == old) actor.exitBuilding();
            actor.setHomeBuilding(home);
        }
        Retire(old);
    }

    /// <summary>完成原版拆除并立即腾出旧地基，便于原址开工与存档。</summary>
    /// <param name="old">应退出使用的旧房。</param>
    private static bool Retire(Building old)
    {
        old.startDestroyBuilding();
        if (!old.isOnRemove()) return false;
        old.scale_helper.scale_final_action = null;
        old.removeBuildingFinal();
        return true;
    }
}
