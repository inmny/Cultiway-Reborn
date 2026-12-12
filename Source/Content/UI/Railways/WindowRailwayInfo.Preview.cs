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
    private RectTransform stationView, consist;
    private CivicMap surroundings;
    private CivicFlow stationFlow;
    private Text stationState, carTitle, carInfo;
    private Image stationSprite, loadBar;
    private readonly List<(Button button, Image sprite, Text number)> cars = new();
    private int selectedCar;
    private long trainId;

    /// <summary>在目录顶端创建一次，列车和车站视角互斥。</summary>
    private void BuildPreview(Transform parent)
    {
        stationView = CivicArt.Panel(parent, "StationPreview", 460, 140);
        surroundings = CivicMap.Create(stationView, 1, 0, 242, 135, tile => Locate(tile));
        stationSprite = Block(stationView, "Station", 298, 0, 121, 69, Color.white);
        stationSprite.preserveAspect = true;
        stationState = Label(stationView, "Status", 250, 69, 216, 23, 11, Style.Gold, TextAnchor.MiddleCenter);
        stationFlow = CivicFlow.Create(stationView, 250, 94, 216, 3, connected: false);
        consist = CivicArt.Panel(parent, "Consist", 460, 118);
        CivicArt.Picture(consist, 0, 0, 460, 74, 9);
        Block(consist, "Track", 0, 53, 460, 2, Style.Muted);
        Block(consist, "Bed", 0, 55, 460, 19, Style.Dusk);
        carTitle = Label(consist, "Selected", 4, 77, 180, 20, 11, Style.Gold);
        carInfo = Label(consist, "Contents", 184, 76, 270, 28, 10, Style.Ivory, TextAnchor.MiddleRight);
        Art(consist, "Capacity", 4, 104, 450, 8, UiResources.Channel);
        loadBar = Art(consist, "Load", 6, 105, 446, 6, UiResources.Liquid);
        loadBar.color = Style.Jade;
    }

    private void BindStation(Building station, TrainLinkSaveData[] links, int waiting, int vehicles, string reason)
    {
        stationView.gameObject.SetActive(true);
        surroundings.Bind(station.city, station.current_tile, 32);
        foreach (var link in links)
        {
            if (link.State == RailwayLinkState.Revoked) continue;
            surroundings.Route(link.Tiles, link.State == RailwayLinkState.Normal ? Style.Jade : Style.Health);
        }
        stationSprite.sprite = station.getLastColoredSprite() ?? UiResources.GetSprite("cultiway/icons/plots/iconTrainStation");
        stationState.text = T(reason);
        stationFlow.Set(0, "people", CivicArt.F("Queue", waiting));
        stationFlow.Set(1, "town", CivicArt.F("Fleet", vehicles));
        stationFlow.Set(2, "cart", CivicArt.F("OpenLines", links.Count(l => l.State == RailwayLinkState.Normal)));
    }

    private void SelectCar(int index)
    {
        selectedCar = index;
        if (page == 0) SelectPage(1);
        else Refresh();
    }

    /// <summary>取座号对应的真实客厢，货物按既有的背包分配规则显示。</summary>
    private void BindCars(RailwayVehicle vehicle)
    {
        var body = vehicle.Body;
        var train = vehicle.Actor;
        if (trainId != train.id) { trainId = train.id; selectedCar = 0; }
        selectedCar = Mathf.Clamp(selectedCar, 0, body.Cars.Count);
        consist.gameObject.SetActive(true);
        int count = body.Cars.Count + 1;
        float w = Mathf.Min(102, 446f / count);
        for (int i = 0; i < count; i++)
        {
            if (cars.Count <= i)
            {
                int index = i;
                var slot = Block(consist, "Car" + i, 0, 0, w, 74, Color.clear);
                var button = Action(slot, () => SelectCar(index));
                var image = Block(slot.transform, "Sprite", 0, 0, w, 42, Color.white);
                image.preserveAspect = true;
                cars.Add((button, image, Label(slot.transform, "Index", 0, 54, w, 18, 10, Style.Ivory, TextAnchor.MiddleCenter)));
            }
            var view = cars[i];
            view.button.gameObject.SetActive(true);
            Place((RectTransform)view.button.transform, 230 + (count * .5f - i - 1) * w, 0, w, 74);
            var sprite = body.SectionFrame(i, 0);
            view.sprite.sprite = sprite;
            float h = Mathf.Min(48, w * sprite.rect.height / sprite.rect.width);
            Place(view.sprite.rectTransform, 0, 54 - h, w, h);
            view.sprite.color = i == selectedCar ? Color.white : new Color(.85f, .85f, .85f);
            Place(view.number.rectTransform, 0, 55, w, 18);
            view.number.text = i == 0 ? T("Locomotive") : i.ToString();
            view.number.color = i == selectedCar ? Style.Gold : Style.Muted;
            view.button.GetComponent<Image>().color = i == selectedCar ? new Color(1, .8f, .3f, .2f) : Color.clear;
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
        Place(loadBar.rectTransform, 6, 105, 446 * amount, 6);
    }
}
