using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Administration;
using Cultiway.Content.UI.Atlas;
using Cultiway.Content.VillageMilitary;
using Cultiway.UI;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;
using Tab = Cultiway.UI.UiJournal.Tab;

namespace Cultiway.Content.UI.VillageDuties;

public sealed partial class WindowVillageDuties
{
    private readonly InputField[] localFields = new InputField[6];
    private readonly Toggle[] laws = new Toggle[4];
    private readonly Tab[] authority = new Tab[3];
    private Tab ruleBack, calculate;
    private Text prediction;
    private int defence;
    private static readonly string[] lawKeys = { "LocalRule", "Direct", "Flat", "Joint" };


    /// <summary>制度与军制共用草稿和颁布操作。编辑期间不占地、不迁居、不改编。</summary>
    private void BuildRules()
    {
        var host = rulesPage;
        void Caption(string key, float x, float y, float width)
        {
            var label = UiJournal.Label(host, key, x, y, width, 23, 10, Style.Gold);
            translated.Add((label, key));
        }
        Caption("Boundaries", 3, 0, 260);
        Caption("Defence", 310, 0, 200);
        Rule(host, 3, 25, 290);
        Rule(host, 310, 25, 206);
        for (int i = 0; i < laws.Length; i++)
        {
            var toggle = laws[i] = UiElements.CreateToggle(host, lawKeys[i], T(lawKeys[i]), false, 142, 26);
            Place((RectTransform)toggle.transform, 3 + i % 2 * 147, 31 + i / 2 * 29, 142, 26);
            var label = toggle.GetComponentInChildren<Text>();
            label.fontSize = 10;
            translated.Add((label, lawKeys[i]));
            toggle.onValueChanged.AddListener(_ => { if (!binding) ChangedRule(); });
        }
        string[] names = { "MinLand", "MaxLand", "NewRange", "VillageSuffix", "TownSuffix", "CountySuffix" };
        for (int i = 0; i < localFields.Length; i++)
        {
            int x = 4 + (i / 3) * 148, y = 100 + i % 3 * 37;
            Caption(names[i], x, y, 69);
            var field = localFields[i] = Input(host, names[i], 70, names[i], i < 3);
            field.characterLimit = i < 3 ? 6 : 12;
            Place((RectTransform)field.transform, x + 68, y - 2, 70, 26);
            field.onValueChanged.AddListener(_ => { if (!binding) ChangedRule(); });
        }
        for (int i = 0; i < authority.Length; i++)
        {
            int value = i;
            authority[i] = new Tab(host, "Authority" + i, 310 + i * 69, 33, 67, 28, null,
                () => { defence = value; ChangedRule(); });
        }
        CivicArt.Picture(host, 310, 68, 205, 61, 11);
        prediction = UiJournal.Label(host, "Forecast", 311, 133, 204, 72, 10, Style.Ivory);
        prediction.horizontalOverflow = HorizontalWrapMode.Wrap;
        ruleBack = new Tab(host, "Return", 3, 210, 290, 28, CivicArt.CityIcon, () => { editing = false; Refresh(); });
        calculate = new Tab(host, "Calculate", 310, 210, 206, 28, CivicArt.Folder + "book", () =>
        {
            prediction.text = ReadDraft(out var policy) ? PlanDistricts(City, policy, out _) : T("InvalidDistrict");
        });
    }

    private void ChangedRule()
    {
        prediction.text = T("RuleHint");
        Refresh();
    }

    private void BindRules(AdministrationRules rules)
    {
        string[] values = { rules.Village.ToString(), rules.VillageMaximum.ToString(), rules.ColonyDistance.ToString(),
            rules.VillageSuffix, rules.TownSuffix, rules.CountySuffix };
        for (int i = 0; i < values.Length; i++) localFields[i].SetTextWithoutNotify(values[i]);
        bool[] flags = { rules.Enabled, rules.Direct, rules.Flat, rules.Joint };
        for (int i = 0; i < flags.Length; i++) laws[i].SetIsOnWithoutNotify(flags[i]);
        defence = (int)rules.Defence;
        prediction.text = T("RuleHint");
    }

    private void ShowRules(City city)
    {
        ruleBack.Text.text = F("BackToDistrict", city.name);
        calculate.Text.text = T("Forecast");
        for (int i = 0; i < authority.Length; i++)
        {
            authority[i].Text.text = T("Authority" + i);
            authority[i].Select(defence == i);
        }
    }

    private bool ReadAdministration(AdministrationRules rules)
    {
        if (!int.TryParse(localFields[0].text, out rules.Village) || !int.TryParse(localFields[1].text, out int max) ||
            !int.TryParse(localFields[2].text, out rules.ColonyDistance)) return false;
        rules.VillageMaximum = max;
        rules.VillageSuffix = localFields[3].text.Trim();
        rules.TownSuffix = localFields[4].text.Trim();
        rules.CountySuffix = localFields[5].text.Trim();
        rules.Enabled = laws[0].isOn; rules.Direct = laws[1].isOn;
        rules.Flat = laws[2].isOn; rules.Joint = laws[3].isOn;
        rules.Defence = (DefenceAuthority)defence;
        return rules.Valid();
    }

    private static bool SameRules(AdministrationRules a, AdministrationRules b) =>
        a.SamePlan(b) && a.Defence == b.Defence && a.VillageSuffix == b.VillageSuffix &&
        a.TownSuffix == b.TownSuffix && a.CountySuffix == b.CountySuffix;

    /// <summary>使用正式划分算法，只在试算和核阅时读取该城地块。</summary>
    private static string PlanDistricts(City city, KingdomMilitaryPolicy policy, out bool blocked)
    {
        blocked = false;
        if (!policy.Administration.Enabled) return T("SuspendRule");
        var blocks = DistrictRuntime.Inspect(city);
        if (blocks.Count == 0) { blocked = true; return T("NoLand"); }
        var plan = DistrictRuntime.Preview(city, policy, VillageMilitaryService.Get(city).Districts, blocks,
            out int teams, out bool locked, out bool limit);
        blocked = locked || limit;
        if (blocked) return T(locked ? "LockedConflict" : "UnitConflict");
        int Count(int level) => plan.Areas.Count(a => a.Level == level);
        return F("Projection", city.name, Count(0), Count(1), Count(2), teams, policy.Administration.Village,
            policy.Administration.VillageMaximum, T("Authority" + (int)policy.Administration.Defence));
    }

    private static bool BlockedPlan(City city, KingdomMilitaryPolicy policy)
    {
        PlanDistricts(city, policy, out bool blocked);
        return blocked;
    }

    private static readonly Color32[] landColors =
    {
        new(107,169,139,255), new(199,144,78,255), new(96,150,188,255),
        new(173,120,121,255), new(154,140,183,255), new(155,171,94,255)
    };

    private void ShowDistricts(City city, VillageMilitaryData data)
    {
        var view = districts;
        var map = data.Districts;
        var local = data.Local;
        bool enabled = data.Policy.Administration.Enabled && local.Owners.Count > 0;
        if (!local.Owners.TryGetValue(blockId, out var village) && enabled)
        {
            blockId = map.Root().Center;
            village = local.Owners[blockId];
        }
        var area = enabled ? map.Manager(village) : null;
        var sites = city.zones.Where(z => z.city == city).Select(z => z.centerTile);
        view.Heading.text = enabled ? map.Label(city.name) : city.name;
        view.Total.text = enabled ? F("AreaCount", map.Areas.Count(v => v.Level == 0), local.Blocks.Count) :
            T(data.Policy.Administration.Enabled ? "Surveying" : "Dormant");
        view.Map.Chart(BoundsOf(sites, 7), tile =>
        {
            Color ground = tile.getColor();
            if (tile.zone?.city != city) return ground * .48f;
            if (!enabled || !local.Offices.TryGetValue(tile.zone.id, out var owner)) return ground;
            var tint = landColors[owner.Id % landColors.Length];
            if (tile.Type.road || RoadBridge.IsDeck(tile)) return new Color32(200, 170, 112, 255);
            return Color.Lerp(ground, tint, .44f) * (owner == area ? 1.12f : .83f);
        }, region: z => enabled && z != null && local.Offices.TryGetValue(z.id, out var seat) ? seat.Id : 0);
        if (enabled)
        {
            foreach (var place in map.Settlements().Take(96))
                view.Map.Pin(Zone(place.Center)?.centerTile, CivicArt.Icon(place.Level == 0 ? "home" : "town"), 18);
            view.Map.Pin(Zone(blockId)?.centerTile, null, 15, true);
        }
        else view.Map.Pin(city.getTile(), CivicArt.Village(city), 26);
        view.Note.text = !enabled ? T(data.Policy.Administration.Enabled ? "PendingMap" : "EnableHint") :
            F("BlockHint", Zone(blockId).x, Zone(blockId).y, map.Label(city.name, village), T(map.Locked.Contains(blockId) ? "Sealed" : "Adjustable"));
        view.Title.text = enabled ? map.Label(city.name, area) : T("SingleCity");
        int people = enabled ? (local.Population.TryGetValue(area.Id, out int n) ? n : 0) : Autonomy.PopulationRegister.Residents(city);
        view.Values[0].text = F("Locals", people);
        view.Values[1].text = F("LocalLand", enabled ? local.FarmZones[area.Id].Count : city.zones.Count);
        view.Values[2].text = F("Officer", (enabled ? World.world.units.get(area.Chief) : city.leader)?.getName() ?? T("None"));
        bool assigned = enabled && map.Guards.TryGetValue(village.Id, out _);
        view.Values[3].text = assigned ? F("GuardPost", map.Guards[village.Id], local.Alerts.Count) : T("NoPost");
        view.Set(0, T("Manage"), true, true);
        view.Set(1, T("ChangeBoundary"), enabled);
        view.Set(2, T("BrowseDistrict"), enabled);
    }

    private void DistrictCommand(int slot)
    {
        if (slot == 0) { editing = true; Refresh(); return; }
        var city = City;
        var state = VillageMilitaryService.Get(city);
        var map = state.Districts;
        if (!state.Policy.Administration.Enabled || !state.Local.Owners.TryGetValue(blockId, out var source)) return;
        if (slot == 2)
        {
            Choose(T("BrowseDistrict"), map.Areas.OrderByDescending(a => a.Level).Select(a => new UiOptionMenuOption
            {
                Label = map.Label(city.name, a), IconPath = CivicArt.Folder + (a.Level == 0 ? "home" : "town"),
                Selected = a.Center == blockId, Select = () => { blockId = a.Center; Refresh(); }
            }));
            return;
        }
        int block = blockId;
        bool locked = map.Locked.Contains(block);
        var items = new List<UiOptionMenuOption>();
        void Offer(string label, int operation, District to)
        {
            items.Add(new UiOptionMenuOption { Label = label, IconPath = CivicArt.Folder + (operation == 0 ? "guard" : "town"), Select = () =>
                ConfirmChange(F("ConfirmBoundary", block, map.Label(city.name, source), label), () =>
                {
                    bool valid = map.At(block) == source && (to == null || map.Get(to.Id) == to) && locked == map.Locked.Contains(block) &&
                        DistrictRuntime.Edit(city, state, block, to?.Id ?? 0, operation);
                    if (valid) VillageMilitaryService.Save(city);
                    gazetteMessage = T(valid ? "BoundarySaved" : "ChangeDenied");
                }) });
        }
        Offer(T(locked ? "Unseal" : "Seal"), 0, null);
        foreach (var (to, operation) in DistrictRuntime.Targets(state, block))
            Offer(F(operation == 1 ? "MoveZone" : "MoveHome", map.Label(city.name, to)), operation, to);
        Choose(T("ChangeBoundary"), items);
    }
}
