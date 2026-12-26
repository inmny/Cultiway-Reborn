using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Administration;
using Cultiway.Content.VillageDuties;
using Cultiway.Content.VillageMilitary;
using Cultiway.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Cultiway.Content.UI.VillageDuties;

/// <summary>在现有作息与军队窗口编辑制度，修改全国设置前统一试算。</summary>
public sealed partial class WindowVillageDuties
{
    private readonly Toggle[] adminFlags = new Toggle[4];
    private readonly InputField[] suffix = new InputField[3];
    private InputField minimumVillage, maximumVillage, colonyDistance;
    private Button defenceChoice, lockZone, changeVillage, changeTown, selectLayer;
    private DistrictChart districtChart;
    private Text districtInfo, adminSummary;
    private int selectedZone = -1, selectedLevel;
    private DefenceAuthority defence;

    /// <summary>复用已有页签、滚动窗、选项菜单和确认弹窗。</summary>
    private void BuildAdministration()
    {
        var root = pages[7].transform;
        UiLayout.SetSize(root, 500, 380);
        var row = UiLayout.Create(root, "Administration", true, 500, 24, 4);
        string[] keys = { "Admin.Enable", "Admin.Direct", "Admin.Flat", "Admin.Joint" };
        for (int i = 0; i < keys.Length; i++)
        {
            var flag = adminFlags[i] = UiElements.CreateToggle(row.transform, keys[i], T(keys[i]), false, 120, 24);
            translated.Add((flag.GetComponentInChildren<Text>(), keys[i]));
            flag.onValueChanged.AddListener(_ => { if (!binding) RefreshPreview(); });
        }
        var names = UiLayout.Create(root, "Names", true, 500, 28, 4);
        for (int i = 0; i < 3; i++)
        {
            string key = "Admin.Level" + i;
            translated.Add((UiElements.CreateText(names.transform, key, T(key), 52, 28, 8), key));
            suffix[i] = Input(names.transform, key + "Name", 70, "Admin.Empty");
            suffix[i].characterLimit = 12;
        }
        Button(names.transform, "Admin.Default", 104, () => { for (int i = 0; i < 3; i++) suffix[i].text = T("Admin.Suffix" + i); });
        var rules = UiLayout.Create(root, "Rules", true, 500, 28, 4);
        translated.Add((UiElements.CreateText(rules.transform, "Land", "", 62, 28, 8), "Admin.Minimum"));
        minimumVillage = Input(rules.transform, "Minimum", 48, "Quantity", true);
        translated.Add((UiElements.CreateText(rules.transform, "Cap", "", 62, 28, 8), "Admin.Maximum"));
        maximumVillage = Input(rules.transform, "Maximum", 48, "Quantity", true);
        defenceChoice = UiElements.CreateButton(rules.transform, "Defence", "", 138, 24, ChooseDefence);
        Button(rules.transform, "Admin.Preview", 120, () => { if (ReadDraft(out var p)) ShowReview(City, p, false); });
        var colony = UiLayout.Create(root, "Colonization", true, 500, 36, 4);
        translated.Add((UiElements.CreateText(colony.transform, "Distance", "", 76, 28, 8), "Admin.Distance"));
        colonyDistance = Input(colony.transform, "DistanceInput", 48, "Quantity", true);
        adminSummary = UiElements.CreateText(colony.transform, "Hint", "", 368, 36, 8, TextAnchor.MiddleLeft);
        var line = UiLayout.Create(root, "Districts", true, 500, 170, 8);
        var holder = UiLayout.Create(line.transform, "Holder", true, 236, 170, 0, TextAnchor.MiddleCenter);
        var surface = new GameObject("DistrictChart", typeof(RectTransform), typeof(CanvasRenderer), typeof(DistrictChart));
        surface.transform.SetParent(holder.transform, false);
        districtChart = surface.GetComponent<DistrictChart>();
        districtChart.Pick = id => { selectedZone = id; Refresh(); };
        var side = UiLayout.Create(line.transform, "Details", false, 248, 170, 4);
        districtInfo = UiElements.CreateText(side.transform, "District", "", 248, 110, 8, TextAnchor.MiddleLeft);
        districtInfo.supportRichText = false;
        var controls = UiLayout.Create(side.transform, "Edit", true, 248, 24, 4);
        selectLayer = Button(controls.transform, "Admin.Layer", 120, ChooseLayer);
        lockZone = Button(controls.transform, "Admin.Lock", 120, () => EditDistrict(0, 0));
        var move = UiLayout.Create(side.transform, "Move", true, 248, 24, 4);
        changeVillage = Button(move.transform, "Admin.Transfer", 120, () => ChooseDestination(1));
        changeTown = Button(move.transform, "Admin.Move", 120, () => ChooseDestination(2));
        Text(root, "Admin.Legend", 46);
    }

    private void BindAdministration()
    {
        var r = draft.Administration;
        bool[] flags = { r.Enabled, r.Direct, r.Flat, r.Joint };
        for (int i = 0; i < 4; i++) adminFlags[i].SetIsOnWithoutNotify(flags[i]);
        suffix[0].SetTextWithoutNotify(r.VillageSuffix);
        suffix[1].SetTextWithoutNotify(r.TownSuffix);
        suffix[2].SetTextWithoutNotify(r.CountySuffix);
        minimumVillage.SetTextWithoutNotify(r.Village.ToString());
        maximumVillage.SetTextWithoutNotify(r.VillageMaximum.ToString());
        colonyDistance.SetTextWithoutNotify(r.ColonyDistance.ToString());
        selectedZone = -1; selectedLevel = 0; defence = r.Defence;
    }

    private bool ReadAdministration(AdministrationRules r)
    {
        r.Enabled = adminFlags[0].isOn; r.Direct = adminFlags[1].isOn;
        r.Flat = adminFlags[2].isOn; r.Joint = adminFlags[3].isOn;
        r.VillageSuffix = suffix[0].text.Trim(); r.TownSuffix = suffix[1].text.Trim(); r.CountySuffix = suffix[2].text.Trim();
        r.Defence = defence;
        if (!int.TryParse(minimumVillage.text, out r.Village) ||
            !int.TryParse(colonyDistance.text, out r.ColonyDistance) ||
            !int.TryParse(maximumVillage.text, out int maximum)) return false;
        r.VillageMaximum = maximum;
        return r.Valid();
    }

    private void ChooseDefence()
    {
        options.Show(T("Admin.Authority"), Enumerable.Range(0, 3).Select(i => new UiOptionMenuOption
        {
            Label = T("Admin.Defence" + i),
            Selected = (int)defence == i,
            Select = () => { defence = (DefenceAuthority)i; Refresh(); }
        }).ToList());
    }

    private void ChooseLayer()
    {
        var map = VillageMilitaryService.Get(City).Districts;
        options.Show(T("Admin.Layer"), map.Areas.Select(a => a.Level).Distinct().OrderBy(i => i)
            .Select(i => new UiOptionMenuOption
            {
                Label = T("Admin.Layer" + i),
                Selected = selectedLevel == i,
                Select = () => { selectedLevel = i; Refresh(); }
            }).ToList());
    }

    /// <summary>只展示可调整的同级目标，实际提交前再次核实边界。</summary>
    private void ChooseDestination(int op)
    {
        var data = VillageMilitaryService.Get(City);
        var map = data.Districts;
        var village = map.At(selectedZone);
        if (village == null) return;
        var source = op == 1 ? village : map.Get(village.Parent);
        if (source == null) return;
        var choices = map.Offices().Where(a => a.Level == source.Level && a.Parent == source.Parent && a != source &&
            (op == 2 ? a.Chief != 0 && a.Parts.Count < a.Capacity : data.Local.Blocks[selectedZone].Neighbours.Any(a.Parts.Contains)))
            .Select(a => new UiOptionMenuOption { Label = map.Label(City.name, a), Select = () => EditDistrict(op, a.Id) }).ToList();
        if (choices.Count == 0) { WorldTip.showNowTop(T("Admin.Rejected"), false); return; }
        options.Show(T(op == 1 ? "Admin.Transfer" : "Admin.Move"), choices);
    }

    private void EditDistrict(int op, int target)
    {
        var city = City;
        int block = selectedZone;
        var map = VillageMilitaryService.Get(city).Districts;
        modalInput.gameObject.SetActive(false);
        modalText.text = op == 0 ? T("Admin.ConfirmLock") : F("Admin.ConfirmMove", map.Label(city.name, map.Get(target)));
        modalAction = () =>
        {
            if (City != city || city.kingdom?.id != draftKingdomId) return;
            var data = VillageMilitaryService.Get(city);
            if (map != data.Districts || !DistrictRuntime.Edit(city, data, block, target, op))
            { WorldTip.showNowTop(T("Admin.Rejected"), false); return; }
            VillageMilitaryService.Save(city);
        };
        modal.Show();
    }

    private void RefreshAdministration(City city, VillageMilitaryData data)
    {
        var map = data.Districts;
        var local = data.Local;
        UiElements.SetButtonLabel(defenceChoice, T("Admin.Defence" + (int)defence));
        bool visible = data.Policy.Administration.Enabled && map.Root() != null && local.Owners.Count > 0;
        districtChart.gameObject.SetActive(visible);
        selectLayer.interactable = lockZone.interactable = changeVillage.interactable = changeTown.interactable = visible;
        adminSummary.text = T("Admin.Hint");
        if (!visible) { districtInfo.text = T("Admin.Wait"); return; }
        if (!local.Owners.TryGetValue(selectedZone, out var village))
        {
            selectedZone = map.Root().Center;
            if (!local.Owners.TryGetValue(selectedZone, out village)) return;
        }
        var chain = new List<District>();
        var manager = map.Manager(village);
        for (var v = manager; v != null; v = map.Get(v.Parent)) chain.Add(v);
        if (map.AtLevel(village, selectedLevel) == null) selectedLevel = 0;
        var area = map.AtLevel(village, selectedLevel);
        bool urban = area.Level > selectedLevel;
        var land = local.Owners.Where(p => map.AtLevel(p.Value, selectedLevel) == area).Select(p => p.Key).ToList();
        var districtIds = new HashSet<int>(land.Select(i => local.Owners[i].Id));
        var units = data.Squads.Where(s => map.Guards.Any(p => districtIds.Contains(p.Key) && p.Value == s.Id)).ToList();
        string alert = local.Alerts.TryGetValue(map.Hub(village).Id, out int level) ? T("Admin.Alert" + level) : T("Admin.Peace");
        if (local.Conflict) alert = T("Admin.Conflict");
        else if (local.Pending) alert = T("PendingReorganization");
        string path = string.Join(" › ", chain.AsEnumerable().Reverse().Select(a => map.Label(city.name, a, a == manager)));
        if (map.IsDirectTown(chain[chain.Count - 1])) path += " · " + T("Admin.DirectTown");
        local.Population.TryGetValue(area.Id, out int population);
        if (urban) population = districtIds.Sum(id => local.Population.TryGetValue(id, out int n) ? n : 0);
        districtInfo.text = path + "\n" + F("Admin.Details", land.Count(i => local.Blocks[i].Effective), land.Count,
            population, units.Count, units.Sum(s => s.Members.Count), area.Seat.Count,
            area.Level == 0 ? area.Parts.Count : map.Offices().Count(a => a.Parent == area.Id)) + "\n" + alert;
        string chief = area.Chief == 0 ? "—" : World.world.units.get(area.Chief)?.name ?? "—";
        if (area.Level == 0)
            districtInfo.text += "\n" + F("Admin.Headman", chief, area.Leadership);
        else
            districtInfo.text += "\n" + F(area.Level == 1 ? "Admin.Mayor" : "Admin.Magistrate",
                chief, area.Leadership, area.Parts.Count, area.Capacity);
        UiElements.SetButtonLabel(selectLayer, T("Admin.Layer" + selectedLevel));
        UiElements.SetButtonLabel(lockZone, T(map.Locked.Contains(selectedZone) ? "Admin.Unlock" : "Admin.Lock"));
        changeVillage.interactable = manager == village && !map.Locked.Contains(selectedZone) && village.Center != selectedZone;
        changeTown.interactable = manager == village && map.Top(village).Level == 2 &&
            map.Get(village.Parent) is { Level: 1 } parent && parent.Parts.Count > AdministrationRules.MinimumChildren;
        districtChart.Draw(data, area, selectedZone, selectedLevel);
    }

    private bool CheckAdministration(City city, VillageDutyPolicy policy)
    {
        var old = VillageMilitaryService.GetKingdomPolicy(city.kingdom);
        if (!policy.Administration.Enabled || old.Administration.SamePlan(policy.Administration) &&
            old.HasSameStructure(policy)) return false;
        ShowReview(city, policy, true);
        return true;
    }

    /// <summary>显式操作时才检查全国，不在界面心跳中反复扫描。</summary>
    private void ShowReview(City city, VillageDutyPolicy policy, bool commit)
    {
        if (city == null || city.kingdom.id != draftKingdomId) return;
        var r = policy.Administration;
        if (!r.Enabled) { WorldTip.showNowTop(T("Admin.Wait"), false); return; }
        int villages = 0, towns = 0, counties = 0, teams = 0, excess = 0;
        bool blocked = false, limited = false;
        foreach (var member in city.kingdom.cities)
        {
            var blocks = DistrictRuntime.Inspect(member);
            if (blocks.Count == 0) continue;
            var current = VillageMilitaryService.Get(member);
            var plan = DistrictRuntime.Preview(member, policy, current.Districts, blocks, out int n, out bool conflict, out bool overLimit);
            villages += plan.Offices().Count(a => a.Level == 0);
            towns += plan.Offices().Count(a => a.Level == 1);
            counties += plan.Offices().Count(a => a.Level == 2);
            teams += n;
            if (!overLimit) excess += (int)Math.Max(0L, member.status.warriors_current - (long)n * policy.SquadSize);
            limited |= overLimit;
            blocked |= conflict;
        }
        modalInput.gameObject.SetActive(false);
        modalText.supportRichText = false;
        string stem = VillageMilitaryService.Get(city).Districts.CityStem(city.name);
        modalText.text = F("Admin.PreviewText", villages, towns, counties, teams, excess, r.WithSuffix(stem, 0),
            r.WithSuffix(stem, 1), r.WithSuffix(stem, 2)) + (limited ? "\n" + T("Admin.MilitaryLimit") : "") +
            "\n" + T(blocked ? "Admin.Conflict" : commit ? "Admin.Confirm" : "Admin.PreviewOnly");
        modalAction = null;
        if (commit && !blocked)
            modalAction = () => { if (City == city && ReadFarmDraft(out int w, out int h, out int a)) CommitDraft(city, policy, w, h, a); };
        modal.Show();
    }
}

/// <summary>一张像素图展示本城范围，按世界区块坐标反查点击位置。</summary>
internal sealed class DistrictChart : RawImage, IPointerClickHandler
{
    internal Action<int> Pick;
    private Texture2D image;
    private int x0, y0;
    private readonly Dictionary<int, int> cells = new();
    private const int Size = 5;

    internal void Draw(VillageMilitaryData data, District area, int selected, int level)
    {
        var map = data.Districts;
        var blocks = data.Local.Blocks.Values;
        x0 = blocks.Min(b => b.X); y0 = blocks.Min(b => b.Y);
        int w = (blocks.Max(b => b.X) - x0 + 1) * Size, h = (blocks.Max(b => b.Y) - y0 + 1) * Size;
        if (image == null || image.width != w || image.height != h)
        {
            Release();
            image = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            texture = image;
            float scale = Mathf.Min(236f / w, 170f / h);
            UiLayout.SetSize(transform, w * scale, h * scale);
        }
        cells.Clear();
        var colors = new Color32[w * h];
        var seat = new HashSet<int>(area.Level == 0 ? area.Seat : area.Seat.SelectMany(id => DistrictPlanner.Land(map, map.Get(id))));
        foreach (var b in blocks)
        {
            if (!data.Local.Owners.TryGetValue(b.Id, out var part)) continue;
            part = map.AtLevel(part, level) ?? map.Manager(part);
            int index = (b.Y - y0) * Size * w + (b.X - x0) * Size;
            cells[index] = b.Id;
            Color color = Color.HSVToRGB(part.Id * .618034f % 1f, .5f, b.Effective ? .87f : .45f);
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    bool edge = x == 0 || y == 0 || x == Size - 1 || y == Size - 1;
                    colors[index + y * w + x] = edge && b.Id == selected ? Color.yellow :
                        x == 2 && y == 2 && map.Locked.Contains(b.Id) ? Color.black :
                        x == 2 && y == 2 && part.Center == b.Id ? Color.white :
                        seat.Contains(b.Id) && (x + y) % 4 == 0 ? Color.Lerp(color, Color.white, .55f) : color;
                }
        }
        image.SetPixels32(colors); image.Apply(false);
    }

    public void OnPointerClick(PointerEventData e)
    {
        if (image == null || e.button != PointerEventData.InputButton.Left ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, e.position, e.pressEventCamera, out var p)) return;
        var rect = rectTransform.rect;
        if (!rect.Contains(p)) return;
        int x = (int)((p.x - rect.xMin) * image.width / rect.width) / Size;
        int y = (int)((p.y - rect.yMin) * image.height / rect.height) / Size;
        if (cells.TryGetValue((y * image.width + x) * Size, out int id)) Pick?.Invoke(id);
    }

    internal void Release() { texture = null; if (image != null) Destroy(image); image = null; cells.Clear(); }
    protected override void OnDestroy() { Release(); base.OnDestroy(); }
}
