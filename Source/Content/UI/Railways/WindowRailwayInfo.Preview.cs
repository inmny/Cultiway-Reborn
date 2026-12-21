using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Railways;
using Cultiway.Content.UI.Atlas;
using Cultiway.UI;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;
using Train = Cultiway.Content.ActorComponents.Train;

namespace Cultiway.Content.UI.Railways;

/// <summary>站场、逐节车辆和装载共用现有铁路快照。界面选择不会改变编组。</summary>
public sealed partial class WindowRailwayInfo
{
    private RectTransform stationView, consist, trainSummary;
    /// <summary>列车总览的行程、载量与两种定位入口。</summary>
    private Tab journey, passengers, freight, locateTrain, homeStation;
    private CivicMap surroundings;
    private CivicFlow stationFlow;
    private Text stationState, entranceState, carTitle, carInfo;
    private Tab boarding, track;
    private Image stationSprite, loadBar;
    private readonly List<(Button button, Image sprite, Text number)> cars = new();
    private int selectedCar;
    private long trainId;

    /// <summary>在目录顶端创建一次，列车和车站视角互斥。</summary>
    private void BuildPreview(Transform parent)
    {
        stationView = CivicArt.Panel(parent, "StationPreview", 520, 242);
        surroundings = CivicMap.Create(stationView, 2, 3, 298, 184, Locate);
        Rule(stationView, 2, 193, 298);
        stationFlow = CivicFlow.Create(stationView, 2, 200, 298, 3, connected: false);
        Art(stationView, "Shadow", 339, 91, 152, 17, UiResources.Shadow);
        stationSprite = Block(stationView, "Station", 342, 6, 146, 94, Color.white);
        stationSprite.preserveAspect = true;
        stationState = Label(stationView, "Status", 310, 106, 210, 23, 14, Style.Gold, TextAnchor.MiddleCenter);
        entranceState = Label(stationView, "Access", 310, 130, 210, 33, 10, Style.Ivory, TextAnchor.MiddleCenter);
        Rule(stationView, 315, 168, 200);
        boarding = new Tab(stationView, "Boarding", 330, 176, 171, 27, UiIcons.Select, () =>
        {
            var station = World.world.buildings.get(stationId);
            if (station != null) Locate(RailwayStationService.GetPassengerTile(station) ?? station.current_tile);
        });
        track = new Tab(stationView, "Track", 330, 210, 171, 27, CivicArt.Network, () =>
        {
            var station = World.world.buildings.get(stationId);
            if (station != null) Locate(RailwayStationService.TrackAnchor(station));
        });
        UiTooltip.Set(track.Button.gameObject, "Cultiway.Railways.Entrance", "Cultiway.Railways.EntranceDescription");

        consist = CivicArt.Panel(parent, "Consist", 520, 134);
        // 车轮落在地图使用的东西向轨道上，车号单独写在轨下。
        var rail = "tiles/" + TopTileTypes.TrainTrack.id + "/0011";
        // 8 像素图块的左右各有 1 个透明像素，按可见的 6 像素衔接。
        for (int i = 0; i < 43; i++)
            Art(consist, "Rail", 12 * i, 56, 16, 16, rail);
        Rule(consist, 0, 93, 520);
        carTitle = Label(consist, "Selected", 4, 96, 172, 23, 12, Style.Gold);
        carInfo = Label(consist, "Contents", 181, 95, 335, 26, 11, Style.Ivory, TextAnchor.MiddleRight);
        Art(consist, "Capacity", 4, 122, 512, 9, UiResources.Channel);
        loadBar = Art(consist, "Load", 6, 123, 508, 7, UiResources.Liquid);
        loadBar.color = Style.Jade;

        trainSummary = CivicArt.Panel(parent, "TrainSummary", 520, 100);
        journey = new Tab(trainSummary, "Journey", 0, 0, 520, 29, CivicArt.Network, () => SelectPage(3));
        passengers = new Tab(trainSummary, "Passengers", 0, 31, 296, 29, CivicArt.People, () => SelectCar(0));
        freight = new Tab(trainSummary, "Cargo", 300, 31, 220, 29, CivicArt.Cargo, () => SelectPage(2));
        locateTrain = new Tab(trainSummary, "Locate", 0, 68, 255, 28, UiIcons.Select,
            () => Locate(World.world.units.get(actorId)?.current_tile));
        homeStation = new Tab(trainSummary, "Home", 263, 68, 257, 28, CivicArt.Station, () =>
        {
            var vehicle = RailwayFleetService.Get(World.world.units.get(actorId));
            if (vehicle != null && World.world.buildings.get(vehicle.Home) is { } station) OpenStation(station);
        });
        SetKeySurface(locateTrain.Button.GetComponent<Image>(), false);
        SetKeySurface(homeStation.Button.GetComponent<Image>(), false);
    }

    private void BindStation(Building station, TrainLinkSaveData[] links, int waiting, int vehicles, string reason)
    {
        stationView.gameObject.SetActive(true);
        surroundings.Bind(station.city, station.current_tile, 30);
        foreach (var link in links)
        {
            if (link.State == RailwayLinkState.Revoked) continue;
            surroundings.Route(link.Tiles, link.State == RailwayLinkState.Normal ? Style.Jade : Style.Health);
        }
        stationSprite.sprite = station.getLastColoredSprite() ?? UiResources.GetSprite(CivicArt.Station);
        stationState.text = T(reason);
        stationState.color = reason == "Ready" ? UiTheme.Current.Ink.Jade : UiTheme.Current.Ink.Gold;
        bool hasEntrance = RailwayStationService.GetPassengerTile(station) != null;
        entranceState.text = reason == "NoEntrance" ? T("EntranceDescription") :
            T(hasEntrance ? "EntranceReady" : "NoEntrance");
        boarding.Text.text = hasEntrance ? CivicArt.T("BoardingPoint") : T("Locate");
        track.Text.text = T("Entrance");
        stationFlow.Set(0, UiResources.GetSprite(CivicArt.People), CivicArt.F("Queue", waiting));
        stationFlow.Set(1, UiResources.GetSprite(CivicArt.Engine), CivicArt.F("Fleet", vehicles));
        stationFlow.Set(2, UiResources.GetSprite(CivicArt.Network), CivicArt.F("OpenLines", links.Count(l => l.State == RailwayLinkState.Normal)));
    }

    private void SelectCar(int index)
    {
        if (actorId != trainId)
        {
            var actor = World.world.units.get(trainId);
            if (actor == null || !actor.isAlive() || RailwayFleetService.Get(actor) == null) return;
            actorId = trainId;
            cityId = stationId = 0;
        }
        selectedCar = index;
        if (page == 0) SelectPage(1);
        else Refresh();
    }

    /// <summary>取座号对应的真实客厢，货物按既有的背包分配规则显示。</summary>
    private void BindCars(RailwayVehicle vehicle)
    {
        var body = vehicle.Body;
        var train = vehicle.Actor;
        if (trainId != train.id || page == 0 || stationId > 0)
        {
            trainId = train.id;
            selectedCar = 0;
        }
        selectedCar = Mathf.Clamp(selectedCar, 0, body.Cars.Count);
        consist.gameObject.SetActive(true);
        int count = body.Cars.Count + 1;
        float w = Mathf.Min(116, 506f / count);
        for (int i = 0; i < count; i++)
        {
            if (cars.Count <= i)
            {
                int index = i;
                var slot = Block(consist, "Car" + i, 0, 0, w, 74, Color.clear);
                SetRowSurface(slot, true);
                var button = Action(slot, () => SelectCar(index));
                var image = Block(slot.transform, "Sprite", 0, 0, w, 42, Color.white);
                image.preserveAspect = true;
                cars.Add((button, image, Label(slot.transform, "Index", 0, 54, w, 18, 10, Style.Ivory, TextAnchor.MiddleCenter)));
            }
            var view = cars[i];
            view.button.gameObject.SetActive(true);
            Place((RectTransform)view.button.transform, 260 + (count * .5f - i - 1) * w, 0, w, 90);
            var sprite = body.SectionFrame(i, 0);
            view.sprite.sprite = sprite;
            float h = Mathf.Min(56, w * sprite.rect.height / sprite.rect.width);
            Place(view.sprite.rectTransform, 0, 63 - h, w, h);
            view.sprite.color = i == selectedCar ? Color.white : new Color(.85f, .85f, .85f);
            Place(view.number.rectTransform, 0, 72, w, 18);
            view.number.text = i == 0 ? T("Locomotive") : i.ToString();
            view.number.color = i == selectedCar ? Style.Gold : UiTheme.Current.Ink.Muted;
            var cursor = view.button.GetComponent<Image>();
            cursor.color = i == selectedCar ? Color.white : Color.clear;
        }
        for (int i = count; i < cars.Count; i++) cars[i].button.gameObject.SetActive(false);
        int used = train.getHealth(), capacity = train.getMaxHealth();
        carTitle.text = T("Locomotive");
        carInfo.text = F("HealthValue", used, capacity);
        if (selectedCar > 0)
        {
            var kind = body.Cars[selectedCar - 1];
            int offset = body.Cars.Take(selectedCar - 1).Count(c => c == kind);
            bool passenger = kind == TrainCarKind.Passenger;
            capacity = passenger ? Train.SeatsPerCar : Train.CargoPerCar;
            carTitle.text = F("CarNumber", selectedCar, T(passenger ? "Passenger" : "Cargo"));
            if (passenger)
            {
                var passengers = body.Carrier.getPassengers().Where(p =>
                {
                    p.data.get(TrainPassengerService.SeatKey, out int seat, -1);
                    return seat >= 0 && seat / Train.SeatsPerCar == offset;
                }).ToList();
                used = passengers.Count;
                carInfo.text = F("CapacityValue", used, capacity);
                if (page == 1)
                    foreach (var person in passengers) Add(person.getName(), T("Onboard"), () => Locate(person.current_tile),
                        icon: ActorPortraitStage.Frame(person));
            }
            else
            {
                used = Mathf.Clamp(RailwayTradeService.CargoLoad(train) - offset * capacity, 0, capacity);
                carInfo.text = F("CapacityValue", used, capacity) + " · " + CargoInCar(train, offset);
            }
        }
        float amount = capacity > 0 ? Mathf.Clamp01((float)used / capacity) : 0;
        loadBar.enabled = amount > 0;
        Place(loadBar.rectTransform, 6, 123, 508 * amount, 7);
    }
}
