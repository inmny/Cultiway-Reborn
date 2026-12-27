using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Railways;
using Cultiway.Content.VillageDuties;

namespace Cultiway.Content.FamilyFarming;

/// <summary>家庭矩形选址、无主田认领和内城退耕。</summary>
public static partial class FamilyFarmService
{
    /// <summary>土地必须在本村并可耕作，铁路预留带和内城不允许新农活。</summary>
    /// <param name="state">本村土地索引。</param>
    /// <param name="tile">待检查地格。</param>
    internal static bool CanFarm(FarmState state, WorldTile tile) => tile != null && tile.zone?.city == state.City &&
        Arable(tile) && !IsInner(state, tile) && !state.Data.Retiring.ContainsKey(Cell(tile)) &&
        !RailTrackRoutePlanner.IsReservedForTrack(tile);

    /// <summary>尚未入境的候选地也能检查土质和障碍，实际分田时再核对归属。</summary>
    private static bool Arable(WorldTile tile) =>
        (tile.Type.can_be_farm || tile.Type.farm_field) && !tile.Type.road && !tile.Type.block && !tile.isTemporaryFrozen() &&
        (!tile.hasBuilding() || tile.building.asset.wheat || tile.building.canRemoveForFarms());

    /// <summary>扩地优先挑能放下一户田的区块。大于一个区块的田先找成片可耕地。</summary>
    internal static bool FitsFarm(TileZone zone, FamilyFarmData data)
    {
        int size = Config.CITY_ZONE_SIZE;
        int width = Math.Min(data.Width, size), height = Math.Min(data.Height, size);
        foreach (var (x, y) in FamilyFarmSites.InZone(zone.x * size, zone.y * size, width, height))
        {
            bool free = true;
            for (int i = x; free && i < x + width; i++)
            for (int j = y; j < y + height; j++)
            {
                var tile = World.world.GetTile(i, j);
                if (tile != null && Arable(tile) && !RailTrackRoutePlanner.IsReservedForTrack(tile)) continue;
                free = false;
                break;
            }
            if (free) return true;
        }
        return false;
    }

    /// <summary>不同家庭的整田之间保留田埂。单格菜地和同户田可以紧邻，但不得抢占别家的地。</summary>
    /// <param name="state">村庄土地索引。</param>
    /// <param name="plot">准备申请的矩形。</param>
    /// <param name="origin">实际开工位置。</param>
    private static bool CanReserve(FarmState state, FamilyFarmPlot plot, WorldTile origin, Administration.District office, Administration.DistrictRuntime local,
        int remaining, out int added)
    {
        added = plot.Area;
        HashSet<FamilyFarmPlot> overlaps = null;
        for (int y = plot.Y - 1; y <= plot.Y + plot.Height; y++)
        for (int x = plot.X - 1; x <= plot.X + plot.Width; x++)
        {
            var tile = World.world.GetTile(x, y);
            if (tile == null) return false;
            bool inside = x >= plot.X && x < plot.X + plot.Width && y >= plot.Y && y < plot.Y + plot.Height;
            if (inside && (!CanFarm(state, tile) || !tile.isSameIsland(origin))) return false;
            if (inside && office != null && (!local.Offices.TryGetValue(tile.zone.id, out var owner) ||
                owner != office)) return false;
            if (!state.Land.TryGetValue(Cell(tile), out var other)) continue;
            if (!inside)
            {
                if (other.Owner != plot.Owner && plot.Area > 1 && other.Area > 1) return false;
                continue;
            }
            if (other.Owner != plot.Owner) return false;
            overlaps ??= new HashSet<FamilyFarmPlot>();
            if (!overlaps.Add(other)) continue;
            added -= other.Area;
            // 扩田只合并完整原田，避免吃掉一块残田后丢失已建住宅的记录。
            var original = other.Footprint;
            if (original.X < plot.X || original.Y < plot.Y || original.X + original.Width > plot.X + plot.Width ||
                original.Y + original.Height > plot.Y + plot.Height) return false;
        }
        return added > 0 && added <= remaining;
    }

    /// <summary>只核对四条边的起点，拼接后沿用新田编号，原地表和作物不动。</summary>
    private static void JoinNeighbors(FarmState state, FamilyFarmPlot plot, FamilyFarmSites sites,
        Administration.District office, Administration.DistrictRuntime local)
    {
        bool Join(int x, int y)
        {
            var tile = World.world.GetTile(x, y);
            if (tile == null || !state.Land.TryGetValue(Cell(tile), out var other) || other.Owner != plot.Owner ||
                !sites.Contains(other) || !LocalPlot(office, local, other) ||
                !tile.isSameIsland(Tile(plot.X + plot.Y * MapBox.width)) || !FamilyFarmGeometry.TryJoin(plot, other)) return false;
            state.Data.Plots.Remove(other);
            foreach (int cell in other.Cells()) state.Land[cell] = plot;
            return true;
        }

        while (Join(plot.X - 1, plot.Y) || Join(plot.X + plot.Width, plot.Y) ||
               Join(plot.X, plot.Y - 1) || Join(plot.X, plot.Y + plot.Height)) { }
    }

    /// <summary>登记矩形并保存原地表；合并时只替换完整包住的旧田块。</summary>
    /// <param name="state">村庄土地索引。</param>
    /// <param name="plot">已经通过完整检查的矩形。</param>
    private static void AddPlot(FarmState state, FamilyFarmPlot plot)
    {
        var replaced = plot.Cells().Where(state.Land.ContainsKey).Select(c => state.Land[c]).Distinct().ToArray();
        foreach (var old in replaced)
        {
            state.Data.Plots.Remove(old);
            foreach (int cell in old.Cells()) state.Land.Remove(cell);
        }
        plot.Id = state.Data.NextId++; state.Data.Plots.Add(plot);
        foreach (int cell in plot.Cells())
        {
            state.Land.Add(cell, plot);
            if (!state.Data.Grounds.ContainsKey(cell))
            {
                var tile = Tile(cell);
                state.Data.Grounds.Add(cell, tile.Type.farm_field ? null : tile.top_type?.id);
            }
        }
    }

    /// <summary>城区变化时重排候选，其他时候全村共用由近到远的进度。</summary>
    /// <param name="state">本村土地索引。</param>
    private static FamilyFarmSites Sites(FarmState state, Actor actor) =>
        Sites(state, Administration.DistrictSettlement.Home(actor, out _));

    private static FamilyFarmSites Sites(FarmState state, Administration.District office)
    {
        int id = office?.Id ?? 0;
        var center = office == null ? null : World.world.zone_calculator.getZoneByID(office.Center).centerTile;
        var inner = office == null || office.Level == 2 ? Plots.GetInnerBounds(state.City) : null;
        var bounds = inner.HasValue ? (inner.Value.cx, inner.Value.cy, inner.Value.hx, inner.Value.hy) :
            (center?.x ?? (int)state.City.city_center.x, center?.y ?? (int)state.City.city_center.y, 3, 3);
        if (!state.Sites.TryGetValue(id, out var sites) || sites.Bounds != bounds || sites.HasWall != inner.HasValue)
            state.Sites[id] = sites = new FamilyFarmSites(bounds, inner.HasValue);
        return sites;
    }

    /// <summary>分村或迁居后原有作物保留到收获，下一次播种再用新驻地附近的田。</summary>
    private static bool LocalPlot(Actor actor, FamilyFarmPlot plot)
    {
        var office = Administration.DistrictSettlement.Home(actor, out var local);
        return LocalPlot(office, local, plot);
    }

    private static bool LocalPlot(Administration.District office, Administration.DistrictRuntime local, FamilyFarmPlot plot)
    {
        return office == null || plot.Cells().All(c => local.Offices.TryGetValue(Tile(c).zone.id, out var v) && v == office);
    }

    /// <summary>远处旧田收完后归还土地；仍有作物的矩形等待最后一轮收获。</summary>
    /// <param name="state">本村土地索引。</param>
    /// <param name="owner">正在整理田地的家庭。</param>
    private static void ReleaseDistantPlots(FarmState state, long owner, Administration.District office, Administration.DistrictRuntime local, FamilyFarmSites sites)
    {
        foreach (var plot in state.Data.Plots.Where(p => p.Owner == owner && (!sites.Contains(p) || !LocalPlot(office, local, p))).ToArray())
        {
            if (plot.Cells().Any(c => Tile(c).building?.asset.wheat == true)) continue;
            state.Data.Plots.Remove(plot);
            foreach (int cell in plot.Cells()) { state.Land.Remove(cell); RetireCell(state, cell); }
            sites.Reset();
        }
    }

    /// <summary>先收拢远处空田和认领近处无主田，再优先延伸本户田块并分级寻找空地。</summary>
    /// <param name="state">当前村庄的土地与找地进度。</param>
    /// <param name="owner">实际农户编号。</param>
    /// <param name="farmers">本户参加农业的人物。</param>
    /// <param name="origin">农户出发点。</param>
    internal static void EnsureLand(FarmState state, long owner, int farmers, WorldTile origin, Actor actor = null, int domicile = 0)
    {
        if (state.Data.ConstructionCropOwners.ContainsValue(owner))
        {
            state.Reasons[owner] = "ConstructionHarvest";
            return;
        }
        double now = World.world.getCurWorldTime();
        if (state.NextExpansion.TryGetValue(owner, out double next) && next > now) return;
        state.NextExpansion[owner] = now + Math.Min(5, Cultiway.Const.TimeScales.SecPerMonth);
        var office = Administration.DistrictSettlement.Farm(state.City, domicile, actor, out var local);
        var sites = Sites(state, office);
        ReleaseDistantPlots(state, owner, office, local, sites);
        int area = state.Data.Plots.Where(p => p.Owner == owner).Sum(p => p.Area);
        var size = FamilyFarmGeometry.Size(state.Data, farmers);
        int desired = size.width * size.height;
        if (area >= desired) { state.Data.Relocating.Remove(owner); state.Reasons.Remove(owner); return; }
        bool relocating = state.Data.Relocating.Contains(owner);
        if (!relocating)
        {
            foreach (var plot in state.Data.Plots.Where(p => p.Owner == 0 && sites.Contains(p)).OrderBy(sites.Distance))
            {
                if (area + plot.Area > desired || !LocalPlot(office, local, plot) ||
                    !Tile(plot.Cells().First()).isSameIsland(origin)) continue;
                plot.Owner = owner; area += plot.Area;
                JoinNeighbors(state, plot, sites, office, local);
                if (area >= desired) { state.Reasons.Remove(owner); return; }
            }
        }
        if (area > 0 && !relocating)
        {
            int cultivated = state.Data.Plots.Where(p => p.Owner == owner).SelectMany(p => p.Cells()).Count(c => Tile(c).Type.farm_field);
            if (cultivated * 4 < area * 3) return;
            if (state.City.getResourcesAmount(RawGrainId) > Math.Max(20, state.City.status.population / 4))
            { state.Reasons[owner] = "WaitingMill"; return; }
        }
        int remaining = desired - area;
        bool TryPlace(int x, int y, int width, int height)
        {
            var plot = new FamilyFarmPlot { Owner = owner, X = x, Y = y, Width = width, Height = height };
            if (!sites.Contains(plot) || relocating && plot.Cells().Any(state.Land.ContainsKey) ||
                !CanReserve(state, plot, origin, office, local, remaining, out int added)) return false;
            AddPlot(state, plot);
            JoinNeighbors(state, plot, sites, office, local);
            if (added == remaining) state.Data.Relocating.Remove(owner);
            state.Reasons.Remove(owner);
            return true;
        }

        // 先尝试原地扩成整田，受阻时沿短边逐行补齐，避免另开零散菜地。
        if (area > 0 && !relocating)
        {
            foreach (var old in state.Data.Plots.Where(p => p.Owner == owner && p.Original == null).Take(4))
            {
                if (!sites.Contains(old) || !LocalPlot(office, local, old) || !Tile(old.X + old.Y * MapBox.width).isSameIsland(origin)) continue;
                if (old.Width <= size.width && old.Height <= size.height &&
                    TryPlace(old.X, old.Y, size.width, size.height)) return;
                bool Column() => old.Width < size.width && old.Height <= remaining &&
                    (TryPlace(old.X + old.Width, old.Y, 1, old.Height) || TryPlace(old.X - 1, old.Y, 1, old.Height));
                bool Row() => old.Height < size.height && old.Width <= remaining &&
                    (TryPlace(old.X, old.Y + old.Height, old.Width, 1) || TryPlace(old.X, old.Y - 1, old.Width, 1));
                if (old.Width <= old.Height ? Column() || Row() : Row() || Column()) return;
            }
        }

        bool Search(int width, int height)
        {
            var positions = sites.Next(width, height);
            if (office != null && local.FarmZones.TryGetValue(office.Id, out var parts))
                positions = positions.Concat(sites.LocalSites(parts, width, height));
            foreach (var position in positions)
                if (TryPlace(position.x, position.y, width, height)) return true;
            return false;
        }

        int w = Math.Min(size.width, remaining), h = Math.Min(size.height, Math.Max(1, remaining / w));
        if (Search(w, h)) return;
        for (int side = Math.Min(4, Math.Min(w, h)); side >= 1; side--)
        {
            if (w == side && h == side) continue;
            if (Search(side, side)) return;
        }
        if (relocating) state.Reasons[owner] = "HousingRelocation";
        else if (!state.Reasons.TryGetValue(owner, out string reason) || reason != "InnerRetirement") state.Reasons[owner] = "NoLand";
    }

    /// <summary>分批扫描玩家直接制造或尚未登记的田地，形成无主矩形供认领。</summary>
    /// <param name="state">本村调查进度。</param>
    private static void SurveyUnowned(FarmState state)
    {
        if (state.City.zones.Count == 0) return;
        for (int n = 0; n < 64; n++)
        {
            var zone = state.City.zones[state.ZoneCursor % state.City.zones.Count];
            if (state.TileCursor >= zone.tiles.Length) { state.TileCursor = 0; state.ZoneCursor++; continue; }
            var tile = zone.tiles[state.TileCursor++];
            int cell = Cell(tile);
            if (!tile.Type.farm_field || state.Land.ContainsKey(cell) || state.Data.Retiring.ContainsKey(cell)) continue;
            if (!CanFarm(state, tile)) { RetireCell(state, cell); continue; }
            int w = 1, h = 1;
            bool Free(int x, int y)
            {
                var t = World.world.GetTile(x, y);
                return t != null && t.Type.farm_field && CanFarm(state, t) && !state.Land.ContainsKey(Cell(t));
            }
            while (w < state.Data.Width && Free(tile.x + w, tile.y)) w++;
            while (h < state.Data.Height)
            {
                bool row = true;
                for (int dx = 0; dx < w; dx++) if (!Free(tile.x + dx, tile.y + h)) { row = false; break; }
                if (!row) break;
                h++;
            }
            AddPlot(state, new FamilyFarmPlot { X = tile.x, Y = tile.y, Width = w, Height = h });
        }
    }

    /// <summary>判断是否有施工中或已完工的建筑占用这格田地。</summary>
    /// <param name="cell">待检查的原田地格。</param>
    private static bool HasConstruction(int cell)
    {
        var building = Tile(cell).building;
        return building != null && !building.asset.wheat && !building.asset.flora &&
            building.asset.type != "type_mineral" && !building.isRuin() && !building.isOnRemove() && !building.isRemoved();
    }

    /// <summary>建筑落地后立即结束被占用田块的日常耕作。</summary>
    /// <param name="building">刚放置或扩建的村庄建筑。</param>
    internal static void BuildingPlaced(Building building)
    {
        if (!building.asset.city_building || building.city is not { } city || !IsPrivate(city)) return;
        var state = State(city);
        foreach (var tile in building.tiles)
            if (state.Land.TryGetValue(Cell(tile), out var plot)) ReleaseForConstruction(state, plot.Footprint.Id);
    }

    /// <summary>整块田退出日常经营，现有作物收完后再为原农户找地。</summary>
    /// <param name="state">村庄当前的土地和农户记录。</param>
    /// <param name="originalId">最初完整田块的编号。</param>
    private static void ReleaseForConstruction(FarmState state, int originalId)
    {
        foreach (var part in state.Data.Plots.Where(p => p.Footprint.Id == originalId).ToArray())
        {
            state.Data.Plots.Remove(part);
            foreach (int cell in part.Cells())
            {
                state.Land.Remove(cell);
                RetireCell(state, cell, keepCurrentCrop: true);
                if (part.Owner != 0 && state.Data.Retiring.ContainsKey(cell))
                    state.Data.ConstructionCropOwners[cell] = part.Owner;
            }
            if (part.Owner == 0) continue;
            state.Data.Relocating.Add(part.Owner);
            state.NextExpansion.Remove(part.Owner);
            state.Reasons[part.Owner] = state.Data.ConstructionCropOwners.ContainsValue(part.Owner)
                ? "ConstructionHarvest" : "HousingRelocation";
        }
        foreach (var sites in state.Sites.Values) sites.Reset();
    }

    /// <summary>每轮检查至多四块田，建筑重叠时整块退耕，其他失效地格按原范围处理。</summary>
    /// <param name="state">本村田块记录。</param>
    private static void ValidatePlots(FarmState state)
    {
        for (int n = 0, count = Math.Min(4, state.Data.Plots.Count); n < count && state.Data.Plots.Count > 0; n++)
        {
            var plot = state.Data.Plots[state.PlotCursor++ % state.Data.Plots.Count];
            if (!IsPrivate(state.City))
            {
                if (plot.Cells().Any(c => Tile(c).building?.asset.wheat == true && Tile(c).building.isUsable())) continue;
                state.Data.Plots.Remove(plot);
                foreach (int cell in plot.Cells()) { state.Land.Remove(cell); state.Data.Grounds.Remove(cell); }
                continue;
            }
            if (plot.Footprint.Cells().Any(HasConstruction))
            {
                ReleaseForConstruction(state, plot.Footprint.Id);
                continue;
            }
            int allowed = plot.Owner == 0 ? plot.Area : Math.Max(0, state.Data.MaxArea -
                state.Data.Plots.Where(p => p.Owner == plot.Owner && p != plot).Sum(p => p.Area));
            var removed = new HashSet<int>(); int seen = 0;
            foreach (int cell in plot.Cells())
            {
                if (seen++ < allowed && CanFarm(state, Tile(cell))) continue;
                removed.Add(cell);
                if (IsInner(state, Tile(cell))) state.Reasons[plot.Owner] = "InnerRetirement";
                RetireCell(state, cell);
            }
            if (removed.Count == 0) continue;
            foreach (var sites in state.Sites.Values) sites.Reset();
            state.Data.Plots.Remove(plot);
            foreach (int cell in plot.Cells()) state.Land.Remove(cell);
            var parts = FamilyFarmGeometry.Split(plot, removed);
            foreach (var part in parts)
            {
                part.Id = state.Data.NextId++; state.Data.Plots.Add(part);
                foreach (int cell in part.Cells()) state.Land.Add(cell, part);
            }
        }
    }

    /// <summary>立即停止新农活，当前作物可按退耕原因留到最后一次收割。</summary>
    /// <param name="state">本村退耕记录。</param>
    /// <param name="cell">已经失效的地格。</param>
    /// <param name="keepCurrentCrop">建筑占地时允许未成熟的作物继续生长。</param>
    private static void RetireCell(FarmState state, int cell, bool keepCurrentCrop = false)
    {
        var tile = Tile(cell);
        if (tile.zone?.city != state.City) { state.Data.Grounds.Remove(cell); return; }
        if (state.Data.Retiring.ContainsKey(cell)) return;
        var crop = tile.building;
        bool harvest = crop?.asset.wheat == true && crop.component_wheat != null && crop.isUsable() &&
            (keepCurrentCrop || crop.component_wheat.isMaxLevel());
        state.Data.Retiring.Add(cell, harvest ? crop.id : 0);
        if (!harvest && crop?.asset.wheat == true) crop.startDestroyBuilding();
        CleanRetired(state, cell);
    }

    /// <summary>成熟作物消失或完成最后收获后恢复原地表，不影响新建筑。</summary>
    /// <param name="state">本村退耕记录。</param>
    /// <param name="cell">等待清理的地格。</param>
    private static void CleanRetired(FarmState state, int cell)
    {
        var tile = Tile(cell); long cropId = state.Data.Retiring[cell];
        var crop = tile.building;
        if (tile.zone?.city == state.City && cropId != 0 && crop?.id == cropId && crop.isUsable()) return;
        if (tile.zone?.city == state.City && tile.Type.farm_field)
        {
            state.Data.Grounds.TryGetValue(cell, out string ground);
            tile.setTopTileType(ground == null ? null : AssetManager.top_tiles.get(ground));
        }
        state.Data.Retiring.Remove(cell); state.Data.Grounds.Remove(cell);
        state.Data.ConstructionCropOwners.Remove(cell);
    }

    /// <summary>作物更新时即刻拒绝在内城继续生长，地表整理仍分批完成。</summary>
    /// <param name="crop">原版麦类作物。</param>
    public static bool CanGrow(Building crop)
    {
        var city = crop.current_tile?.zone?.city ?? crop.city;
        if (city == null) return true;
        var state = State(city); int cell = Cell(crop.current_tile);
        if (state.Data.Retiring.TryGetValue(cell, out long finalCrop))
            return finalCrop == crop.id && crop.component_wheat != null && !crop.component_wheat.isMaxLevel() && FamilyCropCalendar.Update(crop);
        if (!IsPrivate(city)) return FamilyCropCalendar.Update(crop);
        if (IsInner(state, crop.current_tile)) { RetireCell(state, cell); return false; }
        return FamilyCropCalendar.Update(crop);
    }

    /// <summary>空闲家庭劳力只开垦已有合法耕作权、没有现场人物领取的地块。</summary>
    internal static int ExtendFields(FarmState state, int limit)
    {
        var city = state.City;
        int done = 0;
        IEnumerable<WorldTile> plots = IsPrivate(city) ? state.Land.Keys.Select(Tile) : city.calculated_place_for_farms;
        foreach (var tile in plots.ToArray())
        {
            if (done >= limit) break;
            if (tile == null || tile.Type.farm_field || !tile.Type.can_be_farm || tile.hasBuilding() || FieldBusy(tile) ||
                !CanFarm(state, tile) || !VillageDutyService.SafeWorkSite(city, tile) || !tile.isSameIsland(city.getTile())) continue;
            MapAction.terraformTop(tile, TopTileLibrary.field);
            if (tile.Type.farm_field) done++;
        }
        return done;
    }

    /// <summary>以已登记家庭田块替换原版风车半径缓存，保留其他系统读取原版列表的能力。</summary>
    /// <param name="city">准备刷新农务缓存的村庄。</param>
    public static void RefreshFarmCache(City city)
    {
        var state = State(city);
        city.calculated_place_for_farms.Clear(); city.calculated_farm_fields.Clear();
        city.calculated_crops.Clear(); city.calculated_grown_wheat.Clear();
        foreach (int cell in state.Land.Keys)
        {
            var tile = Tile(cell);
            if (!CanFarm(state, tile)) continue;
            if (!tile.Type.farm_field) city.calculated_place_for_farms.Add(tile);
            else
            {
                city.calculated_farm_fields.Add(tile);
                if (tile.building?.asset.wheat == true && tile.building.component_wheat != null)
                {
                    city.calculated_crops.Add(tile);
                    if (tile.building.component_wheat.isMaxLevel()) city.calculated_grown_wheat.Add(tile);
                }
            }
        }
        foreach (var pair in state.Data.Retiring)
        {
            var tile = Tile(pair.Key);
            var crop = tile.building;
            if (crop?.id == pair.Value && crop.asset.wheat && crop.component_wheat != null && crop.component_wheat.isMaxLevel())
                city.calculated_grown_wheat.Add(tile);
        }
        city.calculated_place_for_farms.checkAddRemove(); city.calculated_farm_fields.checkAddRemove();
        city.calculated_crops.checkAddRemove(); city.calculated_grown_wheat.checkAddRemove();
    }

    /// <summary>原版清理周期直接查询家庭经营记录，不因缓存刷新间隔把新田或已播种田误删。</summary>
    public static void UpdateDecay()
    {
        if (WorldBehaviourActions._last_used_world_id != MapBox.current_world_seed_id)
        {
            WorldBehaviourActions._last_used_world_id = MapBox.current_world_seed_id;
            WorldBehaviourActions._temp_wheat_list.Clear();
        }
        var pending = WorldBehaviourActions._temp_wheat_list;
        if (pending.Count == 0) pending.AddRange(TopTileLibrary.field.hashset);
        for (int n = 0; n < 10 && pending.Count > 0; n++)
        {
            var tile = pending[pending.Count - 1]; pending.RemoveAt(pending.Count - 1);
            if (!tile.Type.farm_field) continue;
            var city = tile.zone?.city;
            if (city == null) { MapAction.decreaseTile(tile, pDamage: false); continue; }
            var state = State(city); int cell = Cell(tile);
            if (state.Data.Retiring.ContainsKey(cell)) { CleanRetired(state, cell); continue; }
            if (!IsPrivate(city))
            {
                if (state.Land.ContainsKey(cell) && tile.building?.asset.wheat == true && tile.building.isUsable() ||
                    city.calculated_farm_fields.Contains(tile) || city.calculated_place_for_farms.Contains(tile)) continue;
                if (tile.building?.asset.wheat == true) tile.building.startDestroyBuilding();
                MapAction.decreaseTile(tile, pDamage: false); continue;
            }
            if (!CanFarm(state, tile)) { RetireCell(state, cell); continue; }
            if (!state.Land.ContainsKey(cell))
                AddPlot(state, new FamilyFarmPlot { X = tile.x, Y = tile.y, Width = 1, Height = 1 });
        }
    }
}
