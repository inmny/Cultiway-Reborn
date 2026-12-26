using System;
using System.Linq;
using Cultiway.Content.KingdomPolicies;
using Cultiway.Content.Railways;
using Cultiway.Content.VillageDuties;

namespace Cultiway.Content.FamilyFarming;

/// <summary>公有原版农务与家庭农务共用原粮、农时和制度切换入口。</summary>
public static partial class FamilyFarmService
{
    /// <summary>当前村庄是否按家庭经营土地。</summary>
    /// <param name="city">农田所属村庄。</param>
    public static bool IsPrivate(City city) => KingdomPolicyService.Has(city, KingdomPolicyCard.PrivateFarms);

    /// <summary>家庭农务总是使用新任务，公有制只借该任务完成原粮运输与加工。</summary>
    /// <param name="actor">原版农民。</param>
    public static bool NeedsFamilyTask(Actor actor) => actor.city != null && (IsPrivate(actor.city) ||
        FamilyCropCatalog.CarriedResource(actor) != null || actor.city.getResourcesAmount(RawGrainId) > 0 || Autonomy.PopulationRegister.HasGrain(actor.city));

    /// <summary>关闭原粮制度后直接获得麦粮；已存在的原粮仍能按原流程加工。</summary>
    /// <param name="city">实际采收人物的村庄。</param>
    public static string HarvestResource(City city) => KingdomPolicyService.Has(city, KingdomPolicyCard.GrainMilling) ? RawGrainId : "wheat";

    /// <summary>收割前确定入库物，避免作物移除后丢失品种。</summary>
    /// <param name="city">交割城市。</param><param name="crop">真实植株。</param>
    internal static string Product(City city, Building crop)
    {
        var id = FamilyCropCatalog.Product(crop);
        return id == RawGrainId ? HarvestResource(city) : id;
    }

    /// <summary>复种面积写在原版作物上，建筑损毁、被收割或被占领时跟随同一株作物。</summary>
    private const string StandsKey = "cw.farm.stands";

    /// <summary>个人与家庭批次用同一农历与田契交工，建档时恢复旧作物才直接使用 Sow。</summary>
    internal static bool Plant(FarmState state, WorldTile tile, int month, int units)
    {
        if (IsPrivate(state.City) && (!state.Land.ContainsKey(Cell(tile)) || !CanFarm(state, tile))) return false;
        int season = FarmSeasonRules.SowingSeason(month);
        return (!KingdomPolicyService.Has(state.City, KingdomPolicyCard.SeasonalFarming) || season != 0) &&
               SowCrop(tile, units, season, 0, FamilyCropCatalog.SelectBuilding(tile, month));
    }

    internal static bool Sow(WorldTile tile, int units, int season = 0, int age = 0) =>
        SowCrop(tile, units, season, age, "wheat");

    /// <summary>旧档中的未落地麦田继续种麦，新工次按选定品种落地。</summary>
    private static bool SowCrop(WorldTile tile, int units, int season, int age, string building)
    {
        if (units <= 0 || occupants.ContainsKey(Cell(tile)) || !tile.Type.farm_field || tile.hasBuilding() || tile.isOnFire()) return false;
        var crop = World.world.buildings.addBuilding(building, tile);
        if (crop == null) return false;
        FamilyCropCalendar.Register(crop, season, age);
        if (units > 1) crop.data.set(StandsKey, checked(units * Bundle(crop)));
        return true;
    }

    /// <summary>现场与离屏作业从同一株作物取剩余产量。</summary>
    internal static int Yield(Building crop)
    {
        crop.data.get(StandsKey, out int amount, -1);
        if (amount >= 0) return amount;
        return Bundle(crop);
    }

    internal static int Bundle(Building crop)
    {
        int total = 0;
        foreach (var resource in crop.asset.resources_given)
            if (resource.id == FamilyCropCatalog.Product(crop)) total += resource.amount;
        return total;
    }

    internal static void Cut(Building crop, int amount, Actor actor)
    {
        int remaining = Yield(crop) - amount;
        if (amount <= 0 || remaining < 0) throw new InvalidOperationException("收割量超出剩余产量");
        crop.data.set(StandsKey, remaining);
        if (remaining == 0) crop.extractResources(actor);
    }

    /// <summary>麦株只从这里核销。背包和城仓共用末批肥料、剩余容量和工次，不让半批消耗整株。</summary>
    internal static int Reap(Building crop, Actor worker, int limit, ref int shifts)
    {
        if (crop?.asset.wheat != true || !crop.isUsable() || crop.current_tile == null || occupants.ContainsKey(Cell(crop.current_tile))) return 0;
        int bundle = Bundle(crop), available = Yield(crop);
        int amount = Crafting.Workload.Deliverable(available, limit, shifts, bundle);
        if (amount == 0) return 0;
        int bonus = 0;
        if (amount == available && FamilyCropFertilizer.IsFertilized(crop))
        {
            if (limit - amount < bundle) return 0;
            bonus = FamilyCropFertilizer.CollectBonus(crop);
        }
        Cut(crop, amount, worker);
        shifts -= 1 + (amount - 1) / bundle;
        return amount + bonus;
    }

    /// <summary>统一检查收获资格。退耕田只允许最后一茬，仓储和背包均须实收。</summary>
    internal static bool Harvestable(FarmState state, WorldTile tile, Building crop, int month = 0)
    {
        if (crop?.asset.wheat != true || !crop.isUsable() || crop.current_tile != tile ||
            !crop.component_wheat.isMaxLevel() || Yield(crop) == 0) return false;
        int cell = Cell(tile);
        if (state.Data.Retiring.TryGetValue(cell, out long final)) return final == crop.id;
        return FamilyCropCalendar.ReadyAt(crop, month == 0 ? Date.getCurrentMonth() : month) && (!IsPrivate(state.City) ||
            state.Land.ContainsKey(cell) && CanFarm(state, tile));
    }

    /// <summary>单次收割占一个工次，未收完的部分继续随地块保存。</summary>
    internal static bool HarvestGrain(Actor actor, Building crop)
    {
        var product = Product(actor.city, crop);
        if (product == null) return false;
        int shifts = 1;
        int amount = Reap(crop, actor, int.MaxValue, ref shifts);
        if (amount == 0) return false;
        actor.addToInventory(product, amount);
        ExternalPotions.PotionWorld.Farm(actor, product);
        Core.Testing.ExperimentSession.Current?.Add("farm.carried", amount);
        return true;
    }

    /// <summary>产权切换保留在田作物，停止季节制时从当前外观继续原版生长。</summary>
    /// <param name="city">采用新政策的村庄。</param>
    /// <param name="previous">原来的政策。</param>
    /// <param name="next">即将生效的政策。</param>
    public static void PolicyChanged(City city, KingdomPolicyData previous, KingdomPolicyData next)
    {
        var state = State(city);
        state.NextEstimate = 0;
        bool becamePrivate = !previous.Has(KingdomPolicyCard.PrivateFarms) && next.Has(KingdomPolicyCard.PrivateFarms);
        if (!next.Has(KingdomPolicyCard.PrivateFarms))
        {
            foreach (var plot in state.Data.Plots) plot.Owner = 0;
            state.Data.Relocating.Clear();
        }
        if (becamePrivate || previous.Has(KingdomPolicyCard.SeasonalFarming) != next.Has(KingdomPolicyCard.SeasonalFarming))
        {
            foreach (var crop in city.zones.SelectMany(z => z.buildings_all).Where(b => b.asset.wheat && b.isUsable()).Distinct())
            {
                var tile = crop.current_tile;
                if (becamePrivate && !CanFarm(state, tile))
                {
                    int cell = Cell(tile);
                    state.Data.Retiring[cell] = crop.id;
                    if (!state.Data.Grounds.ContainsKey(cell)) state.Data.Grounds.Add(cell, null);
                }
                if (!next.Has(KingdomPolicyCard.SeasonalFarming))
                    if (crop.component_wheat != null)
                        crop.data.grow_time = Math.Max(crop.data.grow_time, crop.component_wheat._current_level * crop.asset.growth_time);
            }
        }
        state.NextExpansion.Clear(); state.Sites.Clear(); state.InnerDirty = true; Save(city);
    }

    /// <summary>公有制仍用原版风车缓存，只补入切换前仍在田里的作物。</summary>
    /// <param name="city">已经完成原版缓存扫描的村庄。</param>
    public static void AppendPublicCrops(City city)
    {
        var state = State(city);
        foreach (int cell in state.Land.Keys.Concat(state.Data.Retiring.Keys).Distinct())
        {
            var tile = Tile(cell);
            if (tile.zone?.city != city || tile.building?.asset.wheat != true || !tile.building.isUsable()) continue;
            city.calculated_crops.Add(tile);
            if (tile.building.component_wheat != null && tile.building.component_wheat.isMaxLevel()) city.calculated_grown_wheat.Add(tile);
        }
        foreach (var tile in city.calculated_grown_wheat.ToArray())
            if (!state.Data.Retiring.ContainsKey(Cell(tile)) && !FamilyCropCalendar.Ready(tile.building)) city.calculated_grown_wheat.Remove(tile);
        city.calculated_crops.checkAddRemove(); city.calculated_grown_wheat.checkAddRemove();
    }

    /// <summary>公有制可采收全村田块，施肥跳过已施过的作物，不套用家庭归属。</summary>
    /// <param name="actor">寻找实际劳动目标的人物。</param>
    /// <param name="action">收割或施肥。</param>
    internal static WorldTile FindPublicTarget(Actor actor, FarmAction action)
    {
        bool harvest = action == FarmAction.Harvest;
        if (!VillageDutyService.IsResident(actor) || !actor.canWork() || !VillageDutyService.CanTakeCivilianJob(actor) &&
            (!harvest || !KingdomPolicyService.Has(actor.city, KingdomPolicyCard.SeasonalFarming))) return null;
        var state = State(actor.city);
        var cells = (harvest ? actor.city.calculated_grown_wheat : actor.city.calculated_crops).Select(Cell);
        if (harvest) cells = cells.Concat(state.Data.Retiring.Keys);
        var office = Administration.DistrictSettlement.Home(actor, out var local);
        WorldTile best = null; int distance = int.MaxValue;
        bool foundLocal = false;
        foreach (int cell in cells.Distinct())
        {
            var tile = Tile(cell); var crop = tile.building;
            if (tile.zone?.city != actor.city || crop?.asset.wheat != true || !crop.isUsable() ||
                !tile.isSameIsland(actor.current_tile) || FieldBusy(tile, actor) ||
                RailTrackRoutePlanner.IsReservedForTrack(tile)) continue;
            bool retired = state.Data.Retiring.TryGetValue(cell, out long id) && id == crop.id;
            if (harvest ? crop.component_wheat == null || !(retired ? crop.component_wheat.isMaxLevel() : FamilyCropCalendar.Ready(crop)) :
                retired || !FamilyCropFertilizer.CanFertilize(crop)) continue;
            int value = Toolbox.SquaredDistTile(actor.current_tile, tile);
            bool nearby = office != null && local.Offices.TryGetValue(tile.zone.id, out var owner) && owner == office;
            if (!nearby && foundLocal || nearby == foundLocal && value >= distance) continue;
            foundLocal = nearby; distance = value; best = tile;
        }
        return best;
    }
}

/// <summary>只在原版农民工作中按制度选择任务，不更改其他职业的任务表。</summary>
internal sealed class CondFamilyFarmPolicy : BehaviourActorCondition
{
    /// <summary>是否只判断私有制，供家庭任务结束步骤使用。</summary>
    private readonly bool privateOnly;
    /// <summary>建立原版任务条件。</summary>
    /// <param name="privateOnly">只判断私有制而不包含公有制原粮收尾。</param>
    internal CondFamilyFarmPolicy(bool privateOnly = false) => this.privateOnly = privateOnly;
    /// <inheritdoc />
    public override bool check(Actor actor) => privateOnly ? FamilyFarmService.IsPrivate(actor.city) : FamilyFarmService.NeedsFamilyTask(actor);
}
