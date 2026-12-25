using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.FamilyFarming;
using Cultiway.Content.KingdomPolicies;
using Cultiway.Content.Railways;
using Cultiway.Content.Territories;
using Cultiway.Content.UI.KingdomPolicies;
using Cultiway.Content.UI.Railways;
using Cultiway.Content.UI.Territories;
using Cultiway.Content.UI.VillageDuties;
using Cultiway.Core;
using Cultiway.Const;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Core.SubWorlds.Objects;
using Cultiway.Core.Components;
using Cultiway.UI.SubWorlds.Render;
using Cultiway.UI;
using Cultiway.Utils.Extension;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.Content.UI.Atlas;

internal sealed partial class WorldAtlas
{
    /// <summary>每条资料可带一个真实地点，或链接到另一个对象。</summary>
    private sealed class Entry
    {
        internal string Name, Note;
        internal Sprite Icon;
        internal Vector2? Point;
        internal Action Choose;
        internal long PersonId, BookId;
    }

    private static readonly string[] symbols = { "cultiway/icons/iconSect", "ui/icons/iconKingdomList", "ui/icons/iconCity",
        "cultiway/icons/plots/iconTrainStation", "ui/icons/iconZones", UiIcons.World, "cultiway/icons/iconWakan" };

    private void Header(string name, string note, Sprite face, WorldTile tile, Action manage, params string[] tabs)
    {
        title.text = name;
        description.text = note;
        emblem.sprite = face ?? Icon(symbols[(int)layer]);
        landmark.transform.GetChild(0).GetComponent<Image>().sprite = tile?.building?.getLastColoredSprite() ?? emblem.sprite;
        anchor = tile == null ? null : Centre(tile);
        openDetail = manage;
        topics = tabs;
    }

    /// <summary>图标摘要仅使用已读取的地点资料，完整数值和说明可悬停查看。</summary>
    private void Fact(int slot, string icon, int amount, string label)
    {
        description.enabled = false;
        var view = facts[slot];
        view.icon.enabled = view.amount.enabled = true;
        view.icon.sprite = CivicArt.Icon(icon);
        view.amount.text = amount.ToString();
        UiTooltip.Set(view.icon.gameObject, label + " · " + amount, description.text);
    }

    private void Add(string name, string note, WorldTile tile = null, Action choose = null, Sprite icon = null, long bookId = 0)
    {
        entries.Add(new Entry { Name = name, Note = note, Point = tile == null ? null : Centre(tile),
            Choose = choose, BookId = bookId, Icon = icon ?? Icon(symbols[(int)layer]) });
    }

    private void Link(Layer target, long key, string name, string note, WorldTile tile, Sprite icon = null) =>
        Add(name, note, mapRealm.HasValue ? null : tile, () => Select(target, key), icon ?? Icon(symbols[(int)target]));

    private static WorldTile Gate(SubWorldRuntime world) => World.world.buildings.get(world.EntranceId)?.current_tile ??
        World.world.GetTile(world.Anchor.X, world.Anchor.Y);

    private static string RealmName(SubWorldRuntime world) => world.Settlement?.Name ??
        ($"Cultiway.SubWorld.Purpose.{world.Purpose}").Localize();

    private void RealmLink(SubWorldRuntime world) => Link(Layer.Realm, world.InstanceId, RealmName(world),
        F("WorldSize", world.Grid.Width, world.Grid.Height, world.Buildings.Count), Gate(world), Icon(world.VisualProfile.navigation_icon_path));

    private void CityLink(City city) => Link(Layer.Village, city.id, city.name,
        F("PeopleFood", Cultiway.Content.Autonomy.PopulationRegister.Residents(city), city.getTotalFood()), city.getTile(), city.kingdom?.getElementIcon());

    private void KingdomLink(Kingdom country) => Link(Layer.Kingdom, country.id, country.name,
        F("Cities", country.cities.Count, country.capital?.name ?? T("None")), country.capital?.getTile(), country.getElementIcon());

    private void SectLink(Sect sect) => Link(Layer.Sect, sect.getID(), sect.name,
        F("SectPlace", sect.GetResidenceName(), sect.countUnits()), sect.GetResidenceTile(), sect.getBannerIcon());

    private void RegionLink(GeoRegion region) => Link(Layer.Region, region.getID(), region.name,
        F("Area", region.GetCategory().GetDisplayName(), region.data.TileCount),
        World.world.GetTile(region.data.CenterX, region.data.CenterY), region.GetCategory().GetSpriteIcon());

    private void StationLink(Building station) => Link(Layer.Railway, station.id, WindowRailwayInfo.StationName(station),
        WindowRailwayInfo.T(station.isNormal() ? "Ready" : "Incomplete"), station.current_tile, station.getLastColoredSprite());

    /// <summary>名录按对象编号翻页。天然地区和玩家划区分开，避免同号误选。</summary>
    private void ReadDirectory()
    {
        if (layer == Layer.Wakan)
        {
            ShowWakan();
            return;
        }
        bool regions = layer == Layer.Region;
        Header(T(layer.ToString()), "", null, null,
            null, regions ? new[] { "Natural", "Custom" } : Array.Empty<string>());
        switch (layer)
        {
            case Layer.Sect:
                foreach (Sect item in WorldboxGame.I.Sects) if (!item.isRekt()) SectLink(item);
                break;
            case Layer.Kingdom:
                foreach (var country in World.world.cities.list.Where(c => c.isAlive() && c.kingdom != null)
                             .Select(c => c.kingdom).Distinct()) KingdomLink(country);
                break;
            case Layer.Village:
                foreach (City city in World.world.cities.list) if (city.isAlive()) CityLink(city);
                break;
            case Layer.Railway:
                foreach (var station in World.world.buildings.getSimpleList())
                    if (station.asset == Buildings.TrainStation) StationLink(station);
                break;
            case Layer.Region:
                if (chapter == 0)
                {
                    foreach (GeoRegion region in WorldboxGame.I.GeoRegions) if (!region.isRekt()) RegionLink(region);
                }
                else foreach (var area in TerritoryService.Regions)
                {
                    if (area.Zones.Count == 0) continue;
                    Link(layer, -area.Id, TerritoryService.GetName(area), F("Zones", area.Zones.Count),
                        World.world.zone_calculator.getZoneByID(area.Zones.First()).centerTile);
                }
                break;
            case Layer.Realm:
                foreach (var world in ModClass.I.SubWorldManager.Worlds) RealmLink(world);
                break;
        }
        if (!regions) description.text = F("DirectoryCount", entries.Count);
        if (layer == Layer.Realm)
        {
            inspect.Text.text = T("Create");
            openDetail = () => Cultiway.UI.SubWorlds.SubWorldCreationWindow.Open(ModClass.I.SubWorldManager);
        }
    }

    /// <summary>两次刷新之间对象可能消亡。调用编辑或观察命令前按当前世界复核。</summary>
    private bool StillPresent() => id == DirectoryId || layer switch
    {
        Layer.Sect => WorldboxGame.I.Sects.get(id) is { } sect && !sect.isRekt(),
        Layer.Kingdom => World.world.kingdoms.get(id)?.isAlive() == true,
        Layer.Village => World.world.cities.get(id)?.isAlive() == true,
        Layer.Railway => World.world.buildings.get(id)?.asset == Buildings.TrainStation,
        Layer.Region when id < 0 => TerritoryService.Regions.Any(a => a.Id == -id),
        Layer.Region => WorldboxGame.I.GeoRegions.get(id) is { } region && !region.isRekt(),
        Layer.Realm => ModClass.I.SubWorldManager.Worlds.Any(w => w.InstanceId == id),
        _ => false
    };

    /// <summary>低频重取对象，失效时由上层退回名录。</summary>
    private bool ReadSelection()
    {
        switch (layer)
        {
            case Layer.Sect:
                var sect = WorldboxGame.I.Sects.get(id);
                if (sect == null || sect.isRekt()) return false;
                ShowSect(sect);
                break;
            case Layer.Kingdom:
                var country = World.world.kingdoms.get(id);
                if (country == null || !country.isAlive()) return false;
                ShowKingdom(country);
                break;
            case Layer.Village:
                var village = World.world.cities.get(id);
                if (village == null || !village.isAlive()) return false;
                ShowVillage(village);
                break;
            case Layer.Railway:
                var station = World.world.buildings.get(id);
                if (station?.asset != Buildings.TrainStation) return false;
                ShowRail(station);
                break;
            case Layer.Region when id < 0:
                var area = TerritoryService.Regions.FirstOrDefault(a => a.Id == -id);
                if (area == null || area.Zones.Count == 0) return false;
                ShowTerritory(area);
                break;
            case Layer.Region:
                var region = WorldboxGame.I.GeoRegions.get(id);
                if (region == null || region.isRekt()) return false;
                ShowRegion(region);
                break;
            case Layer.Realm:
                var world = ModClass.I.SubWorldManager.Worlds.FirstOrDefault(w => w.InstanceId == id);
                if (world == null) return false;
                ShowRealm(world);
                break;
        }
        return true;
    }

    private void Person(Actor actor, string duty)
    {
        if (actor == null || !actor.isAlive()) return;
        long key = actor.id;
        var worlds = ModClass.I.SubWorldManager;
        var away = worlds.TryGetVisitor(key, out long visiting, out _) ? worlds.Get(visiting) : null;
        string task = away == null ? WindowVillageDuties.TaskText(actor) : RealmName(away);
        var tile = away == null ? actor.current_tile : Gate(away);
        Add(actor.getName() + " · " + duty, task, mapRealm.HasValue ? null : tile, () =>
        {
            Actor selected = World.world.units.get(key);
            if (selected == null || !selected.isAlive()) { Refresh(); return; }
            priorUnits = SelectedUnit.getAllSelected().Select(unit => unit.id).ToArray();
            primary = SelectedUnit.unit?.id ?? -1;
            SelectedUnit.clear();
            SelectedUnit.select(selected);
            WindowNewCreatureInfo.Show();
        }, Icon("ui/icons/iconPopulation"));
        entries[entries.Count - 1].PersonId = key;
    }

    private void ShowWakan()
    {
        string tide = "";
        var record = ModClass.I.WorldRecord.E;
        if (!record.IsNull && record.HasComponent<WakanTideStatus>())
        {
            var status = record.GetComponent<WakanTideStatus>();
            tide = F(status.rise ? "Rising" : "Ebb", status.switch_timer / TimeScales.SecPerYear);
        }
        Header(T("Wakan"), tide, null, null, null);
        if (!WorldWakanService.IsInitialized) return;
        Describe("Pure", WorldWakanService.GetCleanStatistics());
        Describe("Turbid", WorldWakanService.GetDirtyStatistics());
        foreach (var city in World.world.cities.list.Where(c => c.isAlive() && c.getTile() != null))
        {
            var tile = city.getTile();
            Link(Layer.Village, city.id, city.name, F("Breath", WorldWakanService.GetClean(tile),
                WorldWakanService.GetDirty(tile)), tile, tile.building?.getLastColoredSprite() ?? Icon(symbols[(int)Layer.Village]));
        }
        void Describe(string key, WorldWakanStatistics value)
        {
            Add(T(key), F("TotalMean", value.Sum, value.Average), icon: Icon(symbols[(int)layer]));
            Add(T(key + "Range"), F("Limits", value.Minimum, value.Maximum), icon: CivicArt.Icon("field"));
        }
    }

    private void ShowSect(Sect sect)
    {
        var gate = sect.GetResidenceTile();
        var leader = sect.GetLeaderActor();
        var data = sect.data;
        var home = sect.GetHomeCity();
        var zones = sect.GetResidenceZones();
        Header(sect.name, F("SectHead", leader?.getName() ?? T("None"), sect.countUnits(), sect.GetResidenceName()),
            sect.getBannerIcon(), gate, () =>
            {
                WorldboxGame.I.SelectedSect = sect;
                ScrollWindow.showWindow(WorldboxGame.MetaTypes.Sect.window_name);
            },
            "Residence", "Members", "Heritage");
        Fact(0, "people", sect.countUnits(), T("Members"));
        Fact(1, "town", sect.CountBuildings(), T("BuildingSite"));
        Fact(2, "book", data.ScriptureBookIDs.Count, T("Heritage"));
        overlay.Zones(zones);
        if (chapter == 0)
        {
            foreach (var domain in ModClass.I.SubWorldManager.Worlds)
                if (BelongsToSect(domain) && domain.SectId == id) RealmLink(domain);
            if (gate != null) Add(sect.GetResidenceName(), F("SectLand", zones.Count, sect.CountBuildings()), gate,
                icon: gate.building?.getLastColoredSprite());
            if (home != null && home.isAlive()) CityLink(home);
            foreach (var building in sect.GetBuildings())
                if (building?.current_tile != null) Add(LMTools.GetOrFallback(building.asset.id, T("BuildingSite")),
                    T(building.isNormal() ? "Built" : "Building"), building.current_tile, icon: building.getLastColoredSprite());
            ShowVeins(zones);
            var teachers = new HashSet<Sect>();
            foreach (var member in sect.GetLivingMembers())
            {
                var master = member.GetExtend().GetMaster();
                if (master?.data != null && master.isAlive() && master.GetExtend().sect is { } school &&
                    school != sect && !school.isRekt() && teachers.Add(school))
                    Link(Layer.Sect, school.getID(), school.name, F("TeacherLink", master.getName(), member.getName()),
                        school.GetResidenceTile(), school.getBannerIcon());
            }
            foreach (var peer in WorldboxGame.I.Sects)
                if (peer != sect && !peer.isRekt() && !teachers.Contains(peer) && home != null && peer.GetHomeCity() == home) SectLink(peer);
        }
        else if (chapter == 1)
        {
            foreach (var member in sect.GetLivingMembers().OrderByDescending(a => a.GetSectDisplayRole()?.order ?? 0).ThenBy(a => a.id))
                Person(member, member.GetSectDisplayRole()?.GetName() ?? T("Member"));
        }
        else
        {
            Add(sect.getFoundedDate(), F("Founder", data.FounderActorName), icon: Icon("ui/icons/iconAge"));
            Person(leader, T("Leader"));
            Add(data.DoctrineCultibookName ?? T("Doctrine"), F("Books", data.CultibookCount, data.ElixirRecipeCount, data.SkillbookCount),
                choose: openDetail, icon: CivicArt.Icon("book"));
            Add(F("Level", data.Level, data.Reputation), F("Treasures", sect.GetItems().Count()), choose: openDetail, icon: CivicArt.Icon("store"));
            foreach (long bookId in sect.Scriptures.BookIds)
            {
                var book = World.world.books.get(bookId);
                if (book == null || book.isRekt()) continue;
                Add(book.data.name, F("Read", book.data.times_read), choose: openDetail,
                    icon: Visuals.BookArt.Cover(book) ?? Icon("books/book_covers/" + book.data.path_cover), bookId: book.id);
            }
            Add(Knowledge.BookVoices.Term("Sect"), sect.name, choose: () =>
                WindowChronicle.Open(new Cultiway.Core.Chronicles.Witness("sect:" + sect.id, sect.name)),
                icon: CivicArt.Icon("book"));
            SectHistory();
        }
    }

    private long historySect = -1;
    private int historyYear = -1;
    private readonly List<Cultiway.Tables.SectTableYearly1> records = new();

    /// <summary>沿用原版按年留存的门人数。仅进入传承、切宗或跨年时读取最近的记录。</summary>
    private void SectHistory()
    {
        if (Config.disable_db) return;
        int year = World.world.map_stats.history_current_year;
        if (historySect != id || historyYear != year)
        {
            records.Clear();
            var database = db.DBManager.getSyncConnection();
            if (database == null) return;
            long key = id;
            using (database.Lock())
                records.AddRange(database.Table<Cultiway.Tables.SectTableYearly1>().Where(row => row.id == key)
                    .OrderByDescending(row => row.timestamp).Take(12).ToList());
            historyYear = year;
            historySect = id;
        }
        foreach (var row in records)
            Add(F("Year", row.timestamp), F("Census", row.population, row.adults, row.children), icon: Icon("ui/icons/iconAge"));
    }

    /// <summary>列出当前驻地覆盖的实际脉节，连至其直接下游。相同脉节只出现一次。</summary>
    private void ShowVeins(IEnumerable<TileZone> zones)
    {
        var veins = WorldboxGame.I.SpiritVeins;
        if (veins?.IsReady != true) return;
        var visited = new HashSet<int>();
        foreach (var zone in zones)
        foreach (var tile in zone.tiles)
        {
            var section = veins.GetSectionAtTile(tile.tile_id);
            if (section == null || !visited.Add(section.Id)) continue;
            var centre = World.world.tiles_list[section.CenterTileId];
            string name = veins.GetVeinAtTile(tile.tile_id)?.name;
            Add(string.IsNullOrEmpty(name) ? T("Vein") : name, F("Supply", section.CurrentAmount, section.EffectiveSupply),
                centre, icon: Icon("cultiway/icons/iconWakan"));
            foreach (var nextId in section.DownstreamSectionIds)
                if (veins.GetSection(nextId) is { } down)
                    overlay.Flow(Centre(centre), Centre(World.world.tiles_list[down.CenterTileId]));
        }
    }

    private void ShowKingdom(Kingdom country)
    {
        var cities = country.cities.Where(c => c.isAlive()).OrderByDescending(c => c == country.capital).ThenBy(c => c.id).ToList();
        var law = KingdomPolicyService.Get(country);
        Header(country.name, F("Cities", cities.Count, country.capital?.name ?? T("None")), country.getElementIcon(),
            country.capital?.getTile() ?? cities.FirstOrDefault()?.getTile(), () => WindowKingdomPolicies.Open(country),
            "CitiesTab", "Law", "Food");
        inspect.Text.text = T("Law");
        overlay.Zones(cities.SelectMany(city => city.zones));
        if (chapter == 0)
        {
            Person(country.king, T("King"));
            foreach (var city in cities) CityLink(city);
        }
        else if (chapter == 1)
        {
            foreach (KingdomPolicyCard card in Enum.GetValues(typeof(KingdomPolicyCard)))
                if (law.Has(card)) Add(WindowKingdomPolicies.T(card + ".Name"),
                    F("Impact", cities.Count, KingdomPolicyData.LoyaltyImpact(card)),
                    choose: () => WindowKingdomPolicies.InspectPolicy(country, card), icon: WindowKingdomPolicies.Symbol(card));
        }
        else foreach (var city in cities.OrderBy(c => c.getTotalFood()))
            Link(Layer.Village, city.id, city.name, F("Stocks", city.getTotalFood(), city.amount_wood, city.amount_stone), city.getTile(), icon: CivicArt.Icon("store"));
    }

    private void ShowVillage(City city)
    {
        Header(city.name, F("PeopleFood", Cultiway.Content.Autonomy.PopulationRegister.Residents(city), city.getTotalFood()), city.kingdom?.getElementIcon(),
            city.getTile(), () => WindowVillageDuties.Open(city, chapter == 1 ? 5 : chapter == 2 ? 3 : 0),
            "Food", "Fields", "Residents");
        inspect.Text.text = T("Duties");
        overlay.Zones(city.zones);
        if (chapter == 0)
        {
            if (city.kingdom != null) KingdomLink(city.kingdom);
            Add(T("Grain"), F("Mill", city.getResourcesAmount(FamilyFarmService.RawGrainId), city.countBuildingsType("type_windmill")),
                choose: () => WindowVillageDuties.Open(city, 5), icon: CivicArt.Icon("mill"));
            Add(T("Stores"), F("Stocks", city.getTotalFood(), city.amount_wood, city.amount_stone), city.getTile(), icon: CivicArt.Icon("store"));
            foreach (Building building in city.buildings)
            {
                if (building.asset == Buildings.TrainStation) StationLink(building);
                else if (building.asset.type == "type_windmill") Add(T("Windmill"),
                    T(building.isNormal() ? "Built" : "Building"), building.current_tile, icon: building.getLastColoredSprite());
            }
            if (WorldboxGame.I.GeoRegions.GetPrimaryGeoRegionForTile(city.getTile()) is { } region) RegionLink(region);
        }
        else if (chapter == 1)
        {
            var farms = FamilyFarmService.State(city);
            foreach (var plot in farms.Data.Plots)
            {
                var family = plot.Owner > 0 ? World.world.families.get(plot.Owner) : null;
                var farmer = plot.Owner < 0 ? World.world.units.get(-plot.Owner) : null;
                var tile = World.world.GetTile(plot.X + plot.Width / 2, plot.Y + plot.Height / 2);
                overlay.Field(new Rect(plot.X, plot.Y, plot.Width, plot.Height));
                farms.Farmers.TryGetValue(plot.Owner, out var workers);
                Add(family?.name ?? farmer?.getName() ?? WindowVillageDuties.T("Farm.Unowned"),
                    F("Plot", plot.Width, plot.Height, workers?.Count ?? 0), tile, icon: CivicArt.Icon("field"));
            }
        }
        else
        {
            if (Autonomy.PopulationRegister.Count(city) > 0)
            {
                Add(T("Residents"), F("Households", Autonomy.PopulationRegister.Adults(city),
                    Autonomy.PopulationRegister.Count(city) - Autonomy.PopulationRegister.Adults(city),
                    Autonomy.PopulationRegister.Jobs(city)), icon: CivicArt.Icon("people"));
                foreach (var visitor in Autonomy.PopulationRegister.Visitors(city).Take(12))
                {
                    var spot = World.world.GetTile((int)visitor.Point.x, (int)visitor.Point.y);
                    Add(T("Resident"), F("Street", visitor.Age, visitor.Count), spot,
                        () => { if (visitor.Open() is { } actor) WindowNewCreatureInfo.Visit(actor); }, visitor.Sprite);
                }
            }
            foreach (var actor in city.units.Where(a => a.isAlive()).OrderBy(a => a.id))
                Person(actor, actor == city.leader ? T("Mayor") : T("Resident"));
        }
    }

    private void ShowRail(Building station)
    {
        var links = TrainTrackRepairSystem.InspectLines().Where(l => l.StationA == id || l.StationB == id).ToArray();
        var fleet = RailwayFleetService.Vehicles.Where(v => (v.Home == id || v.Station == id) &&
            v.Actor != null && v.Actor.isAlive()).ToArray();
        Header(WindowRailwayInfo.StationName(station), F("Traffic", links.Length, fleet.Length), station.getLastColoredSprite(),
            station.current_tile, () => WindowRailwayInfo.OpenStation(station), "Lines", "Fleet", "Freight");
        inspect.Text.text = T("Station");
        if (chapter == 0)
        {
            foreach (var link in links)
            {
                var other = World.world.buildings.get(link.StationA == id ? link.StationB : link.StationA);
                var state = link.State;
                var tint = state == RailwayLinkState.Normal ? Style.Jade : state == RailwayLinkState.Damaged ? Style.Health : Style.Gold;
                if (state != RailwayLinkState.Revoked) overlay.Path(link.Tiles, tint);
                if (other?.asset == Buildings.TrainStation)
                    Link(layer, other.id, WindowRailwayInfo.StationName(other),
                        F("Length", WindowRailwayInfo.T("Line." + state), Mathf.Max(0, link.Tiles.Length - 1)), other.current_tile, other.getLastColoredSprite());
                if (state != RailwayLinkState.Damaged) continue;
                var bad = link.Tiles.Where(i => (uint)i < World.world.tiles_list.Length).Select(i => World.world.tiles_list[i])
                    .FirstOrDefault(t => !ActorComponents.Train.IsTrackTile(t));
                if (bad != null) Add(T("Broken"), F("Position", bad.x, bad.y), bad);
            }
            if (station.city != null) CityLink(station.city);
        }
        else if (chapter == 1)
        {
            foreach (var vehicle in fleet)
            {
                var train = vehicle.Actor;
                Add(train.getName(), WindowRailwayInfo.T("Mode." + vehicle.Mode), train.current_tile,
                    () =>
                    {
                        if (train.isAlive()) WindowRailwayInfo.Open(train);
                        else Refresh();
                    });
            }
        }
        else if (station.city is { } city)
        {
            var level = RailwayFreightService.GetTarget(city);
            foreach (string resource in RailwayFreightService.Resources)
                Add(WindowRailwayInfo.ResourceName(resource), F("Cargo", city.getResourcesAmount(resource),
                    RailwayFreightService.TargetAmount(level, resource, city), RailwayFreightService.Reserved(city.id, resource)), choose: openDetail);
        }
    }

    private void ShowRegion(GeoRegion region)
    {
        var manager = WorldboxGame.I.GeoRegions;
        Header(region.name, F("Area", region.GetCategory().GetDisplayName(), region.data.TileCount), region.GetCategory().GetSpriteIcon(),
            World.world.GetTile(region.data.CenterX, region.data.CenterY), () =>
            {
                WorldboxGame.I.SelectedGeoRegion = region;
                ScrollWindow.showWindow(WorldboxGame.MetaTypes.GeoRegion.window_name);
            },
            "CitiesTab", "Adjacent", "Overlap");
        if (manager.CanResolveRegionTiles()) overlay.Region(region);
        if (chapter == 0)
        {
            var settlements = manager.GetCitiesInRegion(region, int.MaxValue);
            var countries = manager.GetKingdomsInRegion(region, int.MaxValue);
            Fact(0, "field", region.data.TileCount, region.GetCategory().GetDisplayName());
            Fact(1, "town", settlements.Count, T("Village"));
            Fact(2, "banner", countries.Count, T("Kingdom"));
            foreach (var city in settlements) CityLink(city);
            foreach (var country in countries) KingdomLink(country);
            var cities = new HashSet<City>(settlements);
            foreach (var sect in WorldboxGame.I.Sects)
                if (!sect.isRekt() && cities.Contains(sect.GetHomeCity())) SectLink(sect);
            foreach (var station in World.world.buildings.getSimpleList())
                if (station.asset == Buildings.TrainStation && cities.Contains(station.city)) StationLink(station);
        }
        else foreach (var nextRegion in chapter == 1 ? manager.GetAdjacentRegions(region, region.data.Layer, int.MaxValue) :
                          manager.GetOverlappingRegions(region, int.MaxValue)) RegionLink(nextRegion);
    }

    private void ShowTerritory(CustomTerritory area)
    {
        var zones = area.Zones.Select(i => World.world.zone_calculator.getZoneByID(i)).ToList();
        Header(TerritoryService.GetName(area), F("Zones", zones.Count), null, zones[0].centerTile,
            () => WindowRegionName.Open(area), "CitiesTab", "Vein");
        inspect.Text.text = T("Rename");
        overlay.Zones(zones);
        if (chapter == 1) ShowVeins(zones);
        else
        {
            var owner = TerritoryService.GetOwner(area);
            if (owner != null) CityLink(owner);
            foreach (var zone in zones) Add(T("Zone"), F("Position", zone.centerTile.x, zone.centerTile.y), zone.centerTile, icon: CivicArt.Icon("field"));
        }
    }

    private static bool BelongsToSect(SubWorldRuntime world) => world.Purpose is
        Core.SubWorlds.Model.SubWorldPurpose.Station or Core.SubWorlds.Model.SubWorldPurpose.SectDomain;

    /// <summary>引擎把草木、矿脉也登记为建筑。优先展示驻地职能和施工进度。</summary>
    private static string SiteName(SubWorldRuntime world, int key, BuildingAsset asset)
    {
        var home = world.Settlement;
        if (home != null)
        {
            if (key == home.Hall) return T("Hall");
            if (key == home.Gate) return T("Entrance");
            if (key == home.Storehouse) return T("Storehouse");
            if (key == home.Library) return T("Library");
            if (home.Homes.Contains(key)) return T("House");
        }
        string category = asset.building_type switch
        {
            BuildingType.Building_Tree => "Tree",
            BuildingType.Building_Hives => "Hive",
            BuildingType.Building_Wheat => "Grain",
            BuildingType.Building_Fruits => "Fruit",
            BuildingType.Building_Mineral => "Mineral",
            BuildingType.Building_Plant or BuildingType.Building_Nature => "Herb",
            _ when asset.is_vegetation => "Herb",
            _ => "LocalSite"
        };
        return LMTools.GetOrFallback(asset.id, T(category));
    }

    /// <summary>只把界内建筑投影到当前槽位。索引与入口都使用主世界地块，不能混画。</summary>
    private void ShowLocalBuildings(SubWorldRuntime world, Rect bounds)
    {
        var settlement = world.Settlement;
        foreach (var entity in world.EntityStore.Query<SubWorldBuilding, Position, SubWorldVisual>().Entities)
        {
            var building = entity.GetComponent<SubWorldBuilding>();
            var local = entity.GetComponent<Position>().v2;
            var asset = AssetManager.buildings.get(building.BuildingAssetId);
            if (asset == null) continue;
            asset.checkSpritesAreLoaded();
            var sprite = SubWorldBuildingRenderSystem.SelectSprite(asset, entity.GetComponent<SubWorldVisual>(),
                building, world.Clock.LocalTime);
            var tint = building.Color ?? (settlement != null ? "navy" : null);
            if (sprite != null && asset.atlas_asset != null && tint != null)
                sprite = DynamicSprites.getRecoloredBuilding(sprite, AssetManager.kingdom_colors_library.get(tint), asset.atlas_asset);
            int localId = building.LocalObjectId.Value;
            string name = SiteName(world, localId, asset);
            if (localId == settlement?.Worksite) name += " · " + F("Progress", settlement.WorkDone);
            var point = bounds.min + local;
            Add(name, F("Position", (int)local.x, (int)local.y), icon: sprite);
            entries[entries.Count - 1].Point = point;
            overlay.Include(point);
        }
    }

    private void ShowRealm(SubWorldRuntime world)
    {
        long key = world.InstanceId;
        var worlds = ModClass.I.SubWorldManager;
        bool inside = worlds.FocusedInstanceId == key;
        Header(RealmName(world), F("WorldSize", world.Grid.Width, world.Grid.Height, world.Buildings.Count),
            Icon(world.VisualProfile.navigation_icon_path), Gate(world), () =>
            {
                if (!worlds.Worlds.Any(w => w.InstanceId == key)) { Refresh(); return; }
                if (worlds.FocusedInstanceId == key)
                {
                    worlds.FocusMainWorld();
                    Refresh();
                    FocusArea();
                    return;
                }
                worlds.Focus(key);
                chapter = 1;
                page = 0;
                Refresh();
                FocusArea();
            }, "Entrance", "Settlement", "Clock");
        inspect.Text.text = T(inside ? "Leave" : "Observe");
        if (chapter == 1)
        {
            Fact(0, "people", world.DutyRoster.Count, CivicArt.T("Duty"));
            Fact(1, "town", world.Buildings.Count, CivicArt.T("Sites"));
            Fact(2, "store", world.Resources.Count, CivicArt.T("Gather"));
        }
        if (inside)
        {
            mapRealm = key;
            anchor = worlds.WorldBounds(key).center;
        }
        if (chapter == 0)
        {
            if (BelongsToSect(world) && WorldboxGame.I.Sects.get(world.SectId) is { } sect && !sect.isRekt()) SectLink(sect);
            var gate = Gate(world);
            if (gate != null) Add(T(world.EntranceId > 0 ? "Entrance" : "Anchor"), F("Position", gate.x, gate.y),
                inside ? null : gate, inside ? openDetail : null);
            if (world.Settlement != null) Person(World.world.units.get(world.Settlement.Founder), T("FounderRole"));
        }
        else if (chapter == 1)
        {
            if (world.Settlement is { } home)
            {
                Add(T("Settlement"), F("Homes", home.Homes.Count, home.MovedIn.Count + home.Households), icon: CivicArt.Icon("home"));
                Add(T("Spring"), F("SpringStock", home.SpringWakan), icon: Icon("cultiway/icons/iconWakan"));
                Add(T("Work"), home.Worksite == 0 ? T("Idle") : F("Progress", home.WorkDone), icon: CivicArt.Icon("build"));
            }
            if (inside) ShowLocalBuildings(world, worlds.WorldBounds(key));
            Add(T("Residents"), F("Local", world.DutyRoster.Count, world.Animals.Count, world.Resources.Count), icon: CivicArt.Icon("people"));
            foreach (var visitor in worlds.GetVisitors(world)) Person(visitor.Actor, T("Guest"));
        }
        else
        {
            var clock = world.Clock;
            Add(T("Clock"), clock.IsPaused ? T("Paused") : F("Speed", clock.LocalSpeed), choose: () =>
            {
                worlds.IssueCommand(key, new PauseCommand(key, !clock.IsPaused));
                refreshAt = 0;
            }, icon: CivicArt.Icon("clock"));
            foreach (int speed in new[] { 1, 2, 4 })
                Add(F("Speed", speed), T("LocalTime"), choose: () => worlds.IssueCommand(key, new SetLocalSpeedCommand(key, speed)), icon: CivicArt.Icon("clock"));
        }
    }
}
