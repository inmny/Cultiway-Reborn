using System;
using System.Linq;
using Cultiway.Abstract;
using Cultiway.Content.UI.Atlas;
using Cultiway.Content.FamilyFarming;
using Cultiway.Content.VillageDuties;
using Cultiway.Content.VillageMilitary;
using Cultiway.Content.KingdomPolicies;
using Cultiway.Content.UI.KingdomPolicies;
using Cultiway.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.Content.UI.VillageDuties;

/// <summary>月份、编制草稿、提交预览和重选指挥者交互。</summary>
public sealed partial class WindowVillageDuties
{
    /// <summary>建立总览，具体数值只在刷新时绑定。</summary>
    private void BuildOverview()
    {
        var host = pages[0].transform;
        villageMap = CivicMap.Create(host, 2, 2, 297, 184, tile =>
        {
            if (tile.building?.asset == Buildings.TrainStation)
                Railways.WindowRailwayInfo.OpenStation(tile.building);
            else if (tile.zone?.city == City) SelectPage(5);
        });
        UiJournal.Rule(host, 2, 193, 297);
        villageFlow = CivicFlow.Create(host, 2, 200, 297, 4);
        leader = UiJournal.Block(host, "Leader", 310, 1, 37, 37, Color.white);
        leader.preserveAspect = true;
        summary = UiJournal.Label(host, "Head", 351, 1, 167, 37, 12, UiJournal.Style.Gold);
        UiJournal.Rule(host, 309, 42, 209);
        string[] symbols = { CivicArt.Folder + "calendar", CivicArt.Army, CivicArt.People, CivicArt.Folder + "build", CivicArt.Grain };
        for (int i = 0; i < shortcuts.Length; i++)
        {
            int target = i + 1;
            shortcuts[i] = new UiJournal.Tab(host, "Visit" + target, 309, 47 + i * 30, 209, 29,
                symbols[i], () => SelectPage(target));
        }
        villageState = UiJournal.Label(host, "Activity", 311, 202, 207, 37, 10, UiJournal.Style.Ivory);
    }

    private readonly Text[] monthNames = new Text[12];
    private readonly Text[] seasons = new Text[12];
    private Text monthHeading;
    private CivicMap calendarMap;
    private readonly Image[] monthIcons = new Image[12];

    /// <summary>月份直接改草稿。播种和收获读取农业的月份规则。</summary>
    private void BuildCalendar()
    {
        var host = pages[1].transform;
        calendarMap = CivicMap.Create(host, 0, 0, 520, 78);
        UiJournal.Block(host, "Shade", 0, 54, 520, 24, UiJournal.Style.Dusk);
        monthHeading = UiJournal.Label(host, "Now", 10, 54, 500, 24, 11, UiJournal.Style.Gold);
        monthHeading.color = UiJournal.Style.Gold;
        for (int i = 0; i < 12; i++)
        {
            int index = i;
            var image = UiJournal.Art(host, "Month" + i, 1 + i * 43.3f, 85, 41, 72, UiResources.Key);
            image.raycastTarget = true;
            var toggle = months[i] = image.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = image;
            image.gameObject.AddComponent<MonthStrip>().Months = months;
            monthNames[i] = UiJournal.Label(image.transform, "Month", 2, 5, 37, 38, 10, UiJournal.Style.Ivory, TextAnchor.MiddleCenter);
            monthIcons[i] = UiJournal.Block(image.transform, "Mode", 11, 43, 19, 19, Color.white);
            monthIcons[i].preserveAspect = true;
            seasons[i] = UiJournal.Label(host, "Season" + i, i * 43.3f, 160, 43, 35, 9, UiJournal.Style.Jade, TextAnchor.MiddleCenter);
            toggle.onValueChanged.AddListener(value =>
            {
                if (binding || draft == null) return;
                if (value) draft.WorkMonths |= 1 << index;
                else draft.WorkMonths &= ~(1 << index);
                RefreshMonths();
                RefreshPreview();
            });
        }
        var actions = UiLayout.Create(host, "CalendarActions", true, 520, 26, 5);
        UiJournal.Place((RectTransform)actions.transform, 0, 210, 520, 26);
        Button(actions.transform, "AllWork", 170, () => SetMonths(4095));
        Button(actions.transform, "AllRest", 170, () => SetMonths(0));
        Button(actions.transform, "DefaultMonths", 170, () => SetMonths(VillageDutyPolicy.DefaultWorkMonths));
    }

    private void RefreshMonths()
    {
        calendarMap.Bind(City, City.getTile(), 48);
        bool seasonal = KingdomPolicyService.Has(City, KingdomPolicyCard.SeasonalFarming);
        monthHeading.text = CivicArt.F("Month", Date.getCurrentMonth(), Enumerable.Range(1, 12).Count(draft.IsWorkMonth));
        for (int i = 0; i < 12; i++)
        {
            int month = i + 1;
            bool work = draft.IsWorkMonth(month);
            var toggle = months[i];
            toggle.SetIsOnWithoutNotify(work);
            UiJournal.SetRowSurface(toggle.GetComponent<Image>(), work);
            var ink = work ? UiJournal.Style : UiTheme.Current.Ink;
            monthNames[i].color = month == Date.getCurrentMonth() ? ink.Gold : ink.Ivory;
            monthNames[i].text = LocalizedTextManager.getText(AssetManager.months.getMonth(month).getLocaleID()) +
                "\n" + T(work ? "Work" : "Rest");
            monthIcons[i].sprite = work ? CivicArt.Icon("build") : UiResources.GetSprite(CivicArt.Home);
            int sow = FarmSeasonRules.SowingSeason(month);
            string planting = sow == 0 ? "" : CivicArt.T(sow == FarmSeasonRules.Spring ? "SowSpring" : "SowWinter");
            string harvest = FarmSeasonRules.HarvestMonth(month) ? CivicArt.T(FarmSeasonRules.CanHarvest(
                FarmSeasonRules.Spring, 12, month) ? "CutSpring" : "CutWinter") : "";
            seasons[i].text = seasonal ? planting + "\n" + harvest : "";
            seasons[i].color = work ? UiTheme.Current.Ink.Jade : UiTheme.Current.Ink.Gold;
        }
    }

    /// <summary>快捷设置仅修改本地草稿。</summary>
    /// <param name="mask">十二个月各自是否工作的标记。</param>
    private void SetMonths(int mask) { draft.WorkMonths = mask; RefreshMonths(); RefreshPreview(); }

    /// <summary>编制首页保留演兵场和四个调节器。现役编队和称谓沿用同一份草稿。</summary>
    private void BuildOrganization()
    {
        var host = pages[2].transform;
        string[] icons = { CivicArt.Army, CivicArt.People, UiIcons.Edit };
        for (int i = 0; i < armyTabs.Length; i++)
        {
            int at = i;
            armyTabs[i] = new UiJournal.Tab(host, "ArmyPage" + i, 90 * i, 0, 87, 26, icons[i], () =>
            {
                if (at == 0) previewLevel = previewUnit = 0;
                ShowArmyPage(at);
            });
            translated.Add((armyTabs[i].Text, "ArmyPage." + i));
            armyPanels[i] = CivicArt.Panel(host, "ArmyPanel" + i, 520, 210);
            UiJournal.Place(armyPanels[i], 0, 33, 520, 210);
        }
        formationCaption = UiJournal.Label(host, "FormationCaption", 274, 0, 242, 26, 10,
            UiJournal.Style.Gold, TextAnchor.MiddleRight);
        UiJournal.Rule(host, 0, 29, 520);
        formation = VillageFormationPreview.Create(armyPanels[0]);
        int[] order = { 0, 3, 1, 2 };
        for (int row = 0; row < order.Length; row++)
        {
            int i = order[row];
            int y = 53 * row;
            var label = scaleLabels[i] = new UiJournal.Tab(armyPanels[0], "PreviewScale" + i, 386, y, 132, 20,
                null, () => SelectDraft(i));
            label.Text.fontSize = 10;
            UiJournal.Fit(label.Text, 8);
            var input = fields[i + 6] = Input(armyPanels[0], i == 3 ? "Columns" : "Count" + i, 90, "Quantity", true);
            UiNumberStep.Attach(input, 132, i == 3 ? 0 : 1);
            UiJournal.Place((RectTransform)input.transform.parent, 386, y + 21, 132, 28);
            input.onValueChanged.AddListener(_ => { if (!binding) SelectDraft(i); });
        }
        var roster = armyPanels[1];
        var appoint = Button(roster, "Reappoint", 255, PreviewAppointments);
        UiJournal.Place((RectTransform)appoint.transform, 0, 0, 255, 26);
        var whole = Button(roster, "ArmyFormation", 255, () => ShowUnit(2, 0));
        UiJournal.Place((RectTransform)whole.transform, 265, 0, 255, 26);
        armyList = UiLayout.Create(roster, "ArmyTree", false, 518, 0, 4).transform;
        armyRows = new MonoObjPool<VillageInfoRow>(VillageInfoRow.Prefab, armyList, deactive_action: r => r.Unbind());

        var names = armyPanels[2];
        string[] tiers = { "Squad", "Battalion", "Army" };
        for (int i = 0; i < 3; i++)
        {
            int y = i * 47;
            var label = UiJournal.Label(names, "Layer" + i, 6, y, 84, 32, 11, UiJournal.Style.Gold);
            translated.Add((label, tiers[i]));
            fields[i] = Input(names, "Name" + i, 204, "LayerName");
            fields[i + 3] = Input(names, "Leader" + i, 204, "LeaderTitle");
            UiJournal.Place((RectTransform)fields[i].transform, 95, y, 204, 30);
            UiJournal.Place((RectTransform)fields[i + 3].transform, 310, y, 204, 30);
        }
        UiJournal.Rule(names, 0, 138, 520);
        var nameLabel = UiJournal.Label(names, "Label", 6, 151, 146, 30, 11, UiJournal.Style.Ivory);
        translated.Add((nameLabel, "ArmyInstanceName"));
        armyName = Input(names, "Name", 350, "ArmyInstanceName");
        UiJournal.Place((RectTransform)armyName.transform, 164, 151, 350, 30);
        armyName.onValueChanged.AddListener(_ => { if (!binding) armyNameChanged = true; });
    }

    /// <summary>切换军制的子页，将当前内容带回首行。</summary>
    private void ShowArmyPage(int index)
    {
        armyPage = index;
        Refresh();
        scroll.verticalNormalizedPosition = 1;
    }

    /// <summary>预览用户选中的现役单位。</summary>
    private void ShowUnit(int level, int id)
    {
        previewLevel = level;
        previewUnit = id;
        ShowArmyPage(0);
    }

    /// <summary>编辑对应层级立即切换预览。负编号表示尚未提交的上级编制。</summary>
    private void SelectDraft(int field)
    {
        previewLevel = field == 3 ? 0 : field;
        previewUnit = previewLevel == 0 ? 0 : -1;
        RefreshPreview();
    }

    /// <summary>创建输入框并只在编辑后刷新预览。</summary>
    /// <param name="parent">所属编辑行。</param>
    /// <param name="name">本行内的控件名称。</param>
    /// <param name="width">输入框宽度。</param>
    /// <param name="placeholder">空输入框的提示文字编号。</param>
    /// <param name="numeric">是否只接受整数。</param>
    private InputField Input(Transform parent, string name, float width, string placeholder, bool numeric = false)
    {
        var input = UiElements.CreateInput(parent, name, "", T(placeholder), width, 28);
        input.lineType = InputField.LineType.SingleLine; input.characterLimit = numeric ? 10 : 40;
        input.textComponent.supportRichText = false;
        if (numeric) input.characterValidation = InputField.CharacterValidation.Integer;
        input.onValueChanged.AddListener(_ =>
        {
            if (binding) return;
            if (page == 2 && numeric) return;
            RefreshPreview();
        });
        return input;
    }

    /// <summary>解析草稿属于用户输入边界，失败时保留输入并显示明确说明。</summary>
    /// <param name="policy">成功解析的独立配置。</param>
    private bool ReadDraft(out VillageDutyPolicy policy)
    {
        policy = draft?.Copy(); if (policy == null) return false;
        policy.SquadName = fields[0].text.Trim(); policy.BattalionName = fields[1].text.Trim(); policy.ArmyName = fields[2].text.Trim();
        policy.SquadLeaderTitle = fields[3].text.Trim(); policy.BattalionLeaderTitle = fields[4].text.Trim(); policy.ArmyLeaderTitle = fields[5].text.Trim();
        if (!int.TryParse(fields[6].text, out policy.SquadSize) || !int.TryParse(fields[7].text, out policy.SquadsPerBattalion) ||
            !int.TryParse(fields[8].text, out policy.BattalionsPerArmy) || !int.TryParse(fields[9].text, out policy.FormationColumns)) return false;
        policy.OccupationTargets.Clear();
        foreach (var pair in occupationFields)
        {
            if (string.IsNullOrWhiteSpace(pair.Value.text)) continue;
            if (!int.TryParse(pair.Value.text, out int target) || target < 0) return false;
            policy.OccupationTargets.Add(pair.Key, target);
        }
        return ReadAdministration(policy.Administration) && policy.IsValid();
    }

    /// <summary>在应用之前展示每村容量和全国预计转为后备人数。</summary>
    private void RefreshPreview()
    {
        if (apply == null || City == null || draft == null) return;
        if (!ReadFarmDraft(out int width, out int height, out int maxArea))
        {
            apply.interactable = false;
            feedback.color = UiTheme.Current.Ink.Health;
            feedback.text = T("Farm.InvalidSettings");
            if (page == 5 && editFarm)
            {
                sizeTitle.text = CivicArt.T("InvalidField");
                foreach (var cell in cells) cell.gameObject.SetActive(false);
            }
            return;
        }
        bool valid = ReadDraft(out var proposed);
        apply.interactable = valid;
        feedback.color = valid ? UiTheme.Current.Ink.Muted : UiTheme.Current.Ink.Health;
        if (!valid)
        {
            feedback.text = T(page == 6 ? "InvalidDistrict" : "InvalidPolicy");
            if (page == 2 && armyPage == 0) formationCaption.text = T("InvalidFormation");
            return;
        }
        var data = VillageMilitaryService.Get(City);
        long released = City.kingdom.cities.Sum(c => Math.Max(0L, c.status.warriors_current - proposed.Capacity));
        feedback.text = data.PendingPolicy != null ? T("PendingReorganization") :
            proposed.Capacity != data.Policy.Capacity ? F("CapacityPreview", data.Policy.Capacity, proposed.Capacity, released) :
            F("LocalCapacity", City.kingdom.cities.Count, proposed.Capacity);
        if (page != 2) feedback.text = CivicArt.F("VillageScope", City.name);
        if (page >= 6) feedback.text = gazetteMessage ?? T(page == 6 ? "DistrictScope" : page == 7 ? "SightScope" : "TransitScope");
        if (page == 1) feedback.text = CivicArt.T("Override");
        if (page == 5)
        {
            feedback.text = F("Farm.SettingsPreview", width, height, maxArea);
            if (editFarm) DrawFarmSize(width, height);
        }
        var required = page switch {
            1 => KingdomPolicyCard.WorkCalendar, 2 => KingdomPolicyCard.ArmyOrganization,
            4 => KingdomPolicyCard.OccupationPlanning, 5 => KingdomPolicyCard.PrivateFarms, _ => (KingdomPolicyCard)0 };
        if (required != 0 && !KingdomPolicyService.Has(City, required))
        { feedback.color = UiTheme.Current.Ink.Gold; feedback.text = WindowKingdomPolicies.T("InactiveSettings"); }
        if (page == 2 && armyPage == 0)
        {
            bool sample = previewUnit < 0 || previewUnit == 0 && previewLevel == 0;
            for (int i = 0; i < scaleLabels.Length; i++)
            {
                var label = scaleLabels[i];
                label.Text.text = i == 3 && proposed.FormationColumns == 0
                    ? F("AutoColumns", VillageRectangularFormationPlanner.Columns(proposed)) : T("Scale." + i);
                label.Select(sample && i == previewLevel);
                UiTooltip.Set(label.Button.gameObject, label.Text.text, T(i == 3 ? "Columns" : "Quantity." + i));
            }
            formationCaption.text = formation.Bind(City, data, proposed, previewUnit, previewLevel);
        }
    }

    /// <summary>提交给领域服务，不直接改写军队列表或人员数据。</summary>
    private void ApplyDraft()
    {
        var city = City;
        if (city == null || city.kingdom.id != draftKingdomId) { ReloadDraft(); return; }
        if (!ReadFarmDraft(out int width, out int height, out int maxArea) ||
            !ReadDraft(out var policy)) return;
        var current = VillageMilitaryService.GetKingdomPolicy(city.kingdom);
        if (!SameRules(current.Administration, policy.Administration))
        {
            string report = PlanDistricts(city, policy, out bool blocked);
            if (blocked) { feedback.text = report; return; }
            ConfirmChange(F("ReviewRule", city.kingdom.name, report), () =>
            {
                if (ReferenceEquals(current, VillageMilitaryService.GetKingdomPolicy(city.kingdom)) &&
                    !BlockedPlan(city, policy)) Commit(city, policy, width, height, maxArea);
                else gazetteMessage = T("Stale");
            });
            return;
        }
        Commit(city, policy, width, height, maxArea);
    }

    private void Commit(City city, VillageDutyPolicy policy, int width, int height, int maxArea)
    {
        if (!VillageMilitaryService.Apply(city, policy)) return;
        FamilyFarming.FamilyFarmService.Apply(city, width, height, maxArea);
        if (armyNameChanged) VillageMilitaryService.RenameArmy(city, armyName.text);
        ReloadDraft();
        feedback.text = T("Applied");
        feedback.color = UiTheme.Current.Ink.Jade;
    }

    private UiWindowFrame modalFrame;

    /// <summary>短确认、任命清单和名称输入沿用同一个弹层，正文按当前语言收放。</summary>
    private void OpenModal()
    {
        float height = Mathf.Clamp(modalText.preferredHeight + 10, 42, 132);
        float total = height + (modalInput.gameObject.activeSelf ? 68 : 34);
        UiLayout.SetSize(modalText.transform, 360, height);
        UiLayout.SetSize(modalText.transform.parent, 360, total);
        modalFrame.ResizeContent(360, total);
        modal.Show();
    }

    /// <summary>共用安全区内的名称编辑与任命预览，不改变原版窗口返回行为。</summary>
    private void BuildModal()
    {
        var frame = modalFrame = UiWindowFrame.CreateContentSize(BackgroundTransform, "VillageModal", 360, 194, UiTheme.Current.Metrics.SpacingLg);
        var body = UiLayout.Create(frame.Content, "Body", false, 360, 194, 6);
        modalText = UiElements.CreateText(body.transform, "Explanation", "", 360, 120, 11, TextAnchor.UpperLeft);
        modalText.horizontalOverflow = HorizontalWrapMode.Wrap;
        modalInput = UiElements.CreateInput(body.transform, "Name", "", T("UnitName"), 360, 28);
        modalInput.characterLimit = 40; modalInput.textComponent.supportRichText = false;
        var actions = UiLayout.Create(body.transform, "Actions", true, 360, 24, 6);
        Button(actions.transform, "Confirm", 176, () => { var action = modalAction; modalAction = null; modal.Hide(); action?.Invoke(); Refresh(); });
        Button(actions.transform, "Close", 176, () => modal.Hide());
        modal = new UiModal(frame.Root.gameObject, owner);
    }

    /// <summary>绑定打开时的具体单位，提交时再验证目标村庄。</summary>
    /// <param name="id">本村内的稳定单位编号。</param>
    /// <param name="name">打开弹窗时的实例名称。</param>
    private void RenameUnit(int id, string name)
    {
        long boundCity = cityId;
        modalText.text = T("RenameHint"); modalInput.gameObject.SetActive(true); modalInput.SetTextWithoutNotify(name);
        modalAction = () => { if (cityId == boundCity && City != null) VillageMilitaryService.Rename(City, id, modalInput.text); };
        OpenModal();
    }

    /// <summary>先展示同一排名规则计算的任命变化，再由玩家提交。</summary>
    private void PreviewAppointments()
    {
        var city = City; if (city == null) return;
        var changes = VillageMilitaryService.PreviewAppointments(city);
        modalInput.gameObject.SetActive(false);
        modalText.text = T("AppointmentRule") + "\n" + (changes.Count == 0 ? T("NoAppointmentChanges") :
            string.Join("\n", changes.Take(5).Select(c => F("AppointmentChange", T("Layer." + c.layer), ActorName(c.before), ActorName(c.after)))));
        long bound = city.id;
        modalAction = () =>
        {
            if (City == null || City.id != bound) return;
            if (City.units.Any(a => a.isWarrior() && !VillageDutyService.CanChangeAssignment(a)))
            { WorldTip.showNowTop(T("BusyAppointment"), false); return; }
            VillageMilitaryService.ElectCommanders(City, VillageMilitaryService.Get(City), true);
            VillageMilitaryService.Save(City);
        };
        OpenModal();
    }
}
