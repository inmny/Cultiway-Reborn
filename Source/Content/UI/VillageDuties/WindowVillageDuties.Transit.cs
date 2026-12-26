using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.KingdomPolicies;
using Cultiway.Content.Railways;
using Cultiway.Content.Systems.Logic;
using Cultiway.Content.UI.Atlas;
using Cultiway.Content.UI.Railways;
using Cultiway.UI;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.UI.VillageDuties;

public sealed partial class WindowVillageDuties
{
    /// <summary>货单、位置和乘客数从实际车辆读取。当前窗口不保存车辆引用。</summary>
    private void ShowTransport(City city)
    {
        var routes = WagonTransportSystem.Inspect(city).OrderBy(r => r.key).ToArray();
        var route = routes.FirstOrDefault(r => r.key == routeKey);
        if (route.from == null) route = routes.FirstOrDefault();
        routeKey = route.key;
        var chart = transit;
        var station = city.getBuildingOfType(Buildings.TrainStation.type);
        var live = KingdomPolicyService.AllowsLogistics(city.kingdom);
        chart.Heading.text = F("Roads", city.name);
        chart.Total.text = F("Routes", routes.Length);
        var path = route.path ?? Array.Empty<int>();
        var tiles = World.world.tiles_list;
        var sites = city.zones.Select(z => z.centerTile)
            .Concat(path.Where(id => (uint)id < (uint)tiles.Length).Select(id => tiles[id]));
        chart.Map.Chart(BoundsOf(sites, 8), tile =>
        {
            if (RoadBridge.IsDeck(tile)) return UiJournal.Style.Gold;
            if (tile.top_type == TopTileTypes.TrainTrack) return Color.black;
            if (tile.Type.road) return new Color32(219, 187, 136, 255);
            return (Color)tile.getColor() * (tile.zone?.city == null ? .72f : 1f);
        });
        foreach (var line in routes)
            if (line.path.Length > 1) chart.Map.Route(line.path, line.key == route.key ? UiJournal.Style.Gold : UiJournal.Style.Jade);
        chart.Map.Pin(city.getTile(), CivicArt.Village(city), 23);
        var other = route.from == city ? route.to : route.from;
        if (other != null && other != city) chart.Map.Pin(other.getTile(), CivicArt.Village(other), 20);
        if (station != null) chart.Map.Pin(station.current_tile, UiResources.GetSprite(CivicArt.Station), 18);
        var vehicle = route.vehicle;
        if (vehicle?.isAlive() == true) chart.Map.Pin(vehicle.current_tile, CivicArt.Icon("cart"), 17, true);
        chart.Title.text = other == null ? T("CitySupply") : other == city ? T("InternalRoute") : other.name;
        var project = city.leader?.plot;
        chart.Note.text = project?.getAsset() == Plots.BuildTrainTrack && project.isActive() ?
            F("RailPlan", project.target_city?.name ?? T("None"), project.getProgressPercentage()) :
            T(!live ? "NoLogistics" : routes.Length > 0 ? "RoadLegend" : "NoLines");
        chart.Values[0].text = T(station?.isNormal() == true ? "Station" : "NoStation");
        chart.Values[1].text = path.Length == 0 ? T("NoCart") :
            F("Cart", T(route.repair ? "Repair" : route.moving ? "OnWay" : "Waiting"), path.Length);
        int food = WagonTransportSystem.Incoming(city.id);
        chart.Values[2].text = F("Food", city.countFoodTotal(), food);
        int cargo = vehicle?.inventory?.hasResources() == true ? vehicle.inventory.getResources().Sum(pair => pair.Value.amount) : 0;
        chart.Values[3].text = F("Manifest", vehicle?.getSimpleComponent<Boat>()?.countPassengers() ?? 0, cargo);
        chart.Set(0, T("ChooseLine"), routes.Length > 0);
        chart.Set(1, T("RailLinks"), true, true);
        chart.Set(2, T("RoadTools"));
    }

    private void PickRoute(WorldTile tile)
    {
        var route = WagonTransportSystem.Inspect(City).FirstOrDefault(r => r.path.Contains(tile.tile_id));
        if (route.from == null) return;
        routeKey = route.key;
        Refresh();
    }

    private void TransportCommand(int slot)
    {
        var city = City;
        if (slot == 0)
        {
            Choose(T("ChooseLine"), WagonTransportSystem.Inspect(city).Select(r => new UiOptionMenuOption
            {
                Label = F("Route", r.from == r.to ? T("InternalRoute") : r.from.name + " ↔ " + r.to.name, r.path.Length),
                IconPath = CivicArt.Folder + "cart", Selected = r.key == routeKey,
                Select = () => { routeKey = r.key; Refresh(); }
            }));
            return;
        }
        if (slot == 1)
        {
            var station = city.getBuildingOfType(Buildings.TrainStation.type);
            Choose(T("RailLinks"), new[]
            {
                new UiOptionMenuOption { Label = T("StationDetails"), IconPath = CivicArt.Station, Select = () =>
                    { if (station?.city == City) WindowRailwayInfo.OpenStation(station); else WindowRailwayInfo.OpenCity(City); } },
                new UiOptionMenuOption { Label = T("Propose"), IconPath = CivicArt.Network, Select = Propose }
            });
            return;
        }
        var tools = new List<UiOptionMenuOption>();
        void Tool(string label, string icon, Action activate) => tools.Add(new UiOptionMenuOption
        {
            Label = label, IconPath = icon, Select = () =>
            {
                GetComponent<ScrollWindow>().clickHide();
                WorldAtlas.YieldToMap();
                activate();
            }
        });
        foreach (BridgeGrade grade in Enum.GetValues(typeof(BridgeGrade)))
            Tool(F("Bridge", T("Material" + grade), (int)grade, RoadBridge.Width(grade)),
                grade == BridgeGrade.Steel ? "ui/icons/iconResCommonMetals" : "ui/icons/iconRes" + grade,
                () => GodPowers.SelectBridge(grade));
        Tool(T("RemoveBridge"), UiIcons.Delete, () => GodPowers.SelectBridge(0));
        Tool(T("Track"), CivicArt.Network, () => GodPowers.SelectRailwayTool(false));
        Tool(T("RemoveTrack"), UiIcons.Delete, () => GodPowers.SelectRailwayTool(true));
        Choose(T("RoadTools"), tools);
    }

    /// <summary>确认前后使用同一套选址规则，领主或目的地改变后不代为发起另一条线路。</summary>
    private void Propose()
    {
        var city = City;
        var leader = city.leader;
        string reason = RailwayProposal.Find(leader, true, out var target);
        if (reason != null)
        {
            gazetteMessage = reason == "StationGone" ? T("NeedStation") :
                WindowRailwayInfo.T(leader == null ? "TrackLeader" : reason);
            Refresh();
            return;
        }
        ConfirmChange(F("CheckTrack", city.name, target.name), () =>
        {
            bool current = city.leader == leader && RailwayProposal.Find(leader, true, out var now) == null && now == target;
            gazetteMessage = T(current && World.world.plots.tryStartPlot(leader, Plots.BuildTrainTrack)
                ? "Proposed" : "Stale");
        });
    }
}
