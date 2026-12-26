using System;
using System.Linq;
using Cultiway.Content.FamilyFarming;
using Cultiway.Content.VillageDuties;
using Cultiway.UI;
using UnityEngine;
using Cultiway.Content.UI.Atlas;
using UnityEngine.UI;

namespace Cultiway.Content.UI.VillageDuties;

/// <summary>在现有村庄窗口内配置家庭田块，并查看真实劳动、原粮和风车状态。</summary>
public sealed partial class WindowVillageDuties
{
    /// <summary>起步宽、高及家庭面积上限的编辑草稿。</summary>
    private readonly InputField[] farmFields = new InputField[3];
    private CivicMap farmMap;
    private CivicFlow grain;
    private RectTransform manageFarm, previewFarm, farmRoster;
    private readonly (Image row, Image icon, Text title, Text task)[] households = new (Image, Image, Text, Text)[4];
    private readonly System.Collections.Generic.List<Image> cells = new();
    private long[] owners = Array.Empty<long>();
    private int farmPage;
    private long farmFamily = long.MinValue, selectedFarm = long.MinValue;
    private bool editFarm;
    private Text farmPageText, farmDetail, sizeTitle, farmRules;
    private UiJournal.Tab settings, all, prevFarm, nextFarm, locateFarm, viewFamily;

    /// <summary>按实际家庭归属进入，取消筛选可返回本村全体农户。</summary>
    public static void OpenFamilyFarms(City city, Family family)
    {
        Open(city, 5);
        if (instance == null) return;
        instance.editFarm = false;
        instance.selectedFarm = instance.farmFamily = family.id;
        instance.farmPage = 0;
        instance.Refresh();
    }

    private void BuildFarms()
    {
        var host = pages[5].transform;
        farmMap = CivicMap.Create(host, 0, 2, 293, 184, ChoosePlot);
        UiJournal.Rule(host, 0, 193, 293);
        grain = CivicFlow.Create(host, 0, 200, 293, 4);
        settings = new UiJournal.Tab(host, "FarmSettings", 417, 0, 104, 24, CivicArt.Grain, () =>
        {
            editFarm = !editFarm;
            Refresh();
        });
        all = new UiJournal.Tab(host, "AllFarms", 301, 0, 110, 24, null, () =>
        {
            farmFamily = long.MinValue;
            farmPage = 0;
            selectedFarm = long.MinValue;
            editFarm = false;
            Refresh();
        });
        farmRoster = CivicArt.Panel(host, "FarmRoster", 220, 211);
        UiJournal.Place(farmRoster, 301, 27, 220, 211);
        for (int i = 0; i < households.Length; i++)
        {
            int slot = i;
            var row = UiJournal.Art(farmRoster, "Farm" + slot, 0, i * 30, 220, 30, UiResources.LitLeaf);
            UiJournal.Action(row, () =>
            {
                int at = farmPage * households.Length + slot;
                if (at < owners.Length) ChooseFarm(owners[at]);
            });
            var portrait = UiJournal.Block(row.transform, "Portrait", 6, 2, 25, 25, Color.white);
            portrait.preserveAspect = true;
            households[i] = (row, portrait,
                UiJournal.Label(row.transform, "Owner", 32, 0, 106, 30, 10, UiJournal.Style.Ivory),
                UiJournal.Label(row.transform, "Task", 139, 0, 74, 30, 10, UiJournal.Style.Gold, TextAnchor.MiddleRight));
        }
        prevFarm = new UiJournal.Tab(farmRoster, "Previous", 1, 123, 42, 21, UiIcons.Previous, () => TurnFarm(-1));
        nextFarm = new UiJournal.Tab(farmRoster, "Next", 177, 123, 42, 21, UiIcons.Next, () => TurnFarm(1));
        farmPageText = UiJournal.Label(farmRoster, "Pages", 46, 123, 128, 21, 10, UiJournal.Style.Muted, TextAnchor.MiddleCenter);
        farmDetail = UiJournal.Label(farmRoster, "Detail", 4, 146, 214, 39, 10, UiJournal.Style.Ivory);
        locateFarm = new UiJournal.Tab(farmRoster, "Locate", 0, 186, 107, 23, UiIcons.Select, LocateSelected);
        viewFamily = new UiJournal.Tab(farmRoster, "Family", 112, 186, 108, 23, "ui/icons/iconFamily", () =>
        {
            if (World.world.families.get(selectedFarm) is { } family) InspectFamily(family);
        });
        manageFarm = CivicArt.Panel(host, "Sizes", 221, 182);
        UiJournal.Place(manageFarm, 300, 28, 221, 182);
        string[] keys = { "Farm.Width", "Farm.Height", "Farm.MaxArea" };
        for (int i = 0; i < keys.Length; i++)
        {
            var label = UiJournal.Label(manageFarm, keys[i], 3, i * 34, 99, 28, 10, UiJournal.Style.Ivory);
            translated.Add((label, keys[i]));
            var field = farmFields[i] = Input(manageFarm, "Count" + i, 70, keys[i], true);
            UiNumberStep.Attach(field, 111, 1, i == 2 ? 144 : 12);
            UiJournal.Place((RectTransform)field.transform.parent, 109, 34 * i, 111, 28);
        }
        farmRules = UiJournal.Label(manageFarm, "Rules", 3, 105, 214, 77, 9, UiJournal.Style.Muted);
        previewFarm = CivicArt.Panel(host, "FieldSize", 290, 168);
        UiJournal.Place(previewFarm, 0, 10, 290, 168);
        sizeTitle = UiJournal.Label(previewFarm, "Size", 0, 0, 290, 20, 11, UiJournal.Style.Gold, TextAnchor.MiddleCenter);
    }

    /// <summary>按当前草稿扩充田地和麦苗格子，缩小时复用已创建的图像。</summary>
    private void DrawFarmSize(int width, int height)
    {
        while (cells.Count < width * height)
        {
            var cell = UiJournal.Art(previewFarm, "Cell", 0, 0, 12, 12, "tiles/field/tile_0");
            var sprout = UiJournal.Art(cell.transform, "Wheat", 0, 0, 8, 8, "buildings/nature/wheat/main_2");
            sprout.rectTransform.anchorMin = new Vector2(.18f, .22f);
            sprout.rectTransform.anchorMax = new Vector2(.82f, .86f);
            sprout.rectTransform.offsetMin = sprout.rectTransform.offsetMax = Vector2.zero;
            sprout.preserveAspect = true;
            cells.Add(cell);
        }
        float step = Mathf.Min(30, 239f / width, 143f / height);
        sizeTitle.text = CivicArt.F("NewField", width, height, width * height);
        for (int i = 0; i < cells.Count; i++)
        {
            cells[i].gameObject.SetActive(i < width * height);
            if (i >= width * height) continue;
            // 田地图块四周是透明像素。还原平铺间距，用田垄区分格子。
            float extent = step * 1.4f;
            float x = 145 + (i % width + .5f - width * .5f) * step;
            float y = 94 + (i / width + .5f - height * .5f) * step;
            UiJournal.Place(cells[i].rectTransform, x - extent / 2, y - extent / 2, extent, extent);
        }
    }

    private void ChoosePlot(WorldTile tile)
    {
        if (City == null) return;
        var plot = FamilyFarmService.Get(City).Plots.FirstOrDefault(p => tile.x >= p.X && tile.x < p.X + p.Width &&
            tile.y >= p.Y && tile.y < p.Y + p.Height);
        if (plot == null) return;
        farmFamily = long.MinValue;
        ChooseFarm(plot.Owner);
        var crop = tile.building;
        if (crop?.asset.wheat == true && FamilyFarmService.Product(City, crop) != null)
        {
            selectedCrop = crop.id;
            Refresh();
        }
    }

    private long selectedCrop;

    private void ChooseFarm(long key)
    {
        selectedCrop = 0;
        selectedFarm = key;
        Refresh();
    }

    private void TurnFarm(int step)
    {
        farmPage += step;
        selectedFarm = long.MinValue;
        Refresh();
    }

    private void LocateSelected()
    {
        if (City == null) return;
        var target = FamilyFarmService.Get(City).Plots.FirstOrDefault(p => p.Owner == selectedFarm);
        if (target != null) LocateFarm(target);
    }

    private static void BindGrain(CivicFlow flow, City city)
    {
        int carried = FamilyFarmService.Reserve(city).InTransit;
        flow.Set(0, FamilyFarmContent.RawGrain.getSpriteIcon(), CivicArt.F("Raw", city.getResourcesAmount(FamilyFarmService.RawGrainId) + (long)Autonomy.PopulationRegister.StoredGrain(city)));
        flow.Set(1, "cart", CivicArt.F("Carried", carried));
        var mill = city.getBuildingOfType("type_windmill");
        flow.Set(2, mill?.getLastColoredSprite() ?? CivicArt.Icon("mill"), CivicArt.F("Milling", FamilyFarmService.MillingWorkers(city)));
        flow.Set(3, UiResources.GetSprite(CivicArt.Stores), CivicArt.F("Food", city.getTotalFood() + (long)Autonomy.PopulationRegister.AvailableFlour(city)));
    }

    /// <summary>输入校验只发生在玩家编辑边界，失败时不修改已有田块。</summary>
    /// <param name="width">解析后的起步宽度。</param>
    /// <param name="height">解析后的起步高度。</param>
    /// <param name="maxArea">解析后的每户面积上限。</param>
    private bool ReadFarmDraft(out int width, out int height, out int maxArea)
    {
        width = height = maxArea = 0;
        return int.TryParse(farmFields[0].text, out width) && int.TryParse(farmFields[1].text, out height) &&
            int.TryParse(farmFields[2].text, out maxArea) && FamilyFarmData.ValidSettings(width, height, maxArea);
    }

    /// <summary>按实际田块和参与者展示农户；不把家庭总人口当作农民数。</summary>
    /// <param name="city">窗口当前绑定的村庄。</param>
    private void RefreshFarms(City city)
    {
        var state = FamilyFarmService.State(city);
        var data = state.Data;
        BindGrain(grain, city);
        farmMap.gameObject.SetActive(!editFarm);
        previewFarm.gameObject.SetActive(editFarm);
        farmRoster.gameObject.SetActive(!editFarm);
        manageFarm.gameObject.SetActive(editFarm);
        settings.Text.text = CivicArt.T(editFarm ? "Back" : "FieldSettings");
        settings.Select(editFarm);
        all.Text.text = T("Farm.All");
        all.Select(farmFamily == long.MinValue && !editFarm);
        if (editFarm)
        {
            farmRules.text = T("Farm.Hint");
            UiTooltip.Set(settings.Button.gameObject, T("Farm.CalendarHint"), T("Farm.FertilizerHint"));
            return;
        }
        owners = data.Plots.Select(p => p.Owner).Concat(state.Farmers.Keys).Distinct()
            .Where(o => farmFamily == long.MinValue || o == farmFamily).OrderBy(o => o).ToArray();
        int pagesCount = Math.Max(1, (owners.Length + households.Length - 1) / households.Length);
        int at = Array.IndexOf(owners, selectedFarm);
        farmPage = at >= 0 ? at / households.Length : Mathf.Clamp(farmPage, 0, pagesCount - 1);
        if (at < 0) selectedFarm = owners.Length == 0 ? long.MinValue : owners[farmPage * households.Length];
        prevFarm.Select(false, farmPage > 0);
        nextFarm.Select(false, farmPage + 1 < pagesCount);
        farmPageText.text = F("Pages", farmPage + 1, pagesCount, owners.Length);
        farmDetail.text = T("Farm.Empty") + "\n" + T("Farm.EmptyHint");
        var target = data.Plots.FirstOrDefault(p => p.Owner == selectedFarm);
        var focus = target == null ? city.getTile() : World.world.GetTile(target.X + target.Width / 2, target.Y + target.Height / 2);
        farmMap.Bind(city, focus, target == null ? 34 : Math.Max(26, target.Height * 3), selectedFarm);
        for (int i = 0; i < households.Length; i++)
        {
            int index = farmPage * households.Length + i;
            var view = households[i];
            view.row.gameObject.SetActive(index < owners.Length);
            if (index >= owners.Length) continue;
            long ownerId = owners[index];
            var plots = data.Plots.Where(p => p.Owner == ownerId).ToArray();
            state.Farmers.TryGetValue(ownerId, out var farmers);
            var family = ownerId > 0 ? World.world.families.get(ownerId) : null;
            var actor = ownerId < 0 ? World.world.units.get(-ownerId) : farmers?.FirstOrDefault();
            string name = ownerId == 0 ? T("Farm.Unowned") : family?.name ?? actor?.getName() ?? T("Farm.Household");
            string reason = farmers == null || farmers.Count == 0 ? "NoFarmers" :
                !farmers.Any(a => VillageDutyService.CanTakeCivilianJob(a) || FamilyFarmService.CanSeasonalWork(a)) ? "Rest" :
                state.Reasons.TryGetValue(ownerId, out string waiting) ? waiting : "Working";
            var actions = farmers?.Select(a => FamilyFarmService.CurrentAction(a.id)).Where(a => a != "Idle")
                .GroupBy(a => a).OrderByDescending(g => g.Count()).Take(2).ToArray();
            int total = plots.Sum(p => p.Width * p.Height);
            view.title.text = CivicArt.F("PlotArea", name, total);
            view.task.text = actions?.Length > 0 ? T("Farm.Action." + actions[0].Key) : CivicArt.T("State" + reason);
            view.icon.sprite = (actor != null ? ActorPortraitStage.Frame(actor) : null) ?? CivicArt.Icon("field");
            view.row.color = selectedFarm == ownerId ? Color.white : Color.clear;
            var ink = selectedFarm == ownerId ? UiJournal.Style : UiTheme.Current.Ink;
            view.title.color = ink.Ivory;
            view.task.color = ink.Gold;
            if (selectedFarm != ownerId) continue;
            int usable = plots.SelectMany(p => p.Cells()).Count(c => FamilyFarmService.CanFarm(state, FamilyFarmService.Tile(c)));
            int cultivated = plots.SelectMany(p => p.Cells()).Count(c => FamilyFarmService.Tile(c).Type.farm_field);
            farmDetail.text = F("Farm.Row", farmers?.Count ?? 0, usable, cultivated) + "\n" +
                (actions?.Length > 0 ? string.Join(" · ", actions.Select(g => T("Farm.Action." + g.Key) + " " + g.Count())) : T("Farm.State." + reason));
        }
        if (selectedCrop > 0 && World.world.buildings.get(selectedCrop) is { } plant && plant.isUsable() &&
            plant.current_tile?.zone?.city == city && state.Land.TryGetValue(plant.current_tile.tile_id, out var field) &&
            field.Owner == selectedFarm && FamilyFarmService.Product(city, plant) is { } product)
            farmDetail.text = F("CropDetail", Railways.WindowRailwayInfo.ResourceName(product),
                FamilyFarmService.Yield(plant), T(FamilyCropCalendar.Ready(plant) ? "Ripe" : "Growing"));
        locateFarm.Text.text = T("Locate");
        locateFarm.Select(false, target != null);
        viewFamily.Text.text = T("Farm.Family");
        viewFamily.Select(false, selectedFarm > 0 && World.world.families.get(selectedFarm) != null);
        UiTooltip.Set(settings.Button.gameObject, CivicArt.T("FieldSettings"), F("Farm.Summary", state.Farmers.Count,
            state.Farmers.Sum(p => p.Value.Count), state.Land.Keys.Count(c => FamilyFarmService.CanFarm(state, FamilyFarmService.Tile(c))), data.Retiring.Count));
    }

    /// <summary>使用原版镜头定位田块中心。</summary>
    /// <param name="plot">当前田块。</param>
    private void LocateFarm(FamilyFarmPlot plot)
    {
        var tile = World.world.GetTile(plot.X + plot.Width / 2, plot.Y + plot.Height / 2);
        GetComponent<ScrollWindow>().clickHide(); WorldAtlas.YieldToMap(); MoveCamera.instance.focusOn(tile.posV3);
    }

    /// <summary>沿用原版家庭详情和返回历史。</summary>
    /// <param name="family">需要查看的真实家庭。</param>
    private static void InspectFamily(Family family)
    {
        SelectedMetas.selected_family = family;
        ScrollWindow.showWindow(AssetManager.meta_type_library.getAsset(MetaType.Family).window_name);
    }
}
