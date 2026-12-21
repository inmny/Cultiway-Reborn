using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.VillageDuties;
using Cultiway.Content.VillageMilitary;
using Cultiway.Content.KingdomPolicies;
using Cultiway.UI;
using Cultiway.Content.UI.Atlas;
using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.Content.UI.VillageDuties;

/// <summary>按村庄配置职业人数，自动目标按真实劳动力和物资缺口分配。</summary>
public sealed partial class WindowVillageDuties
{
    /// <summary>各职业人数的本地输入草稿。</summary>
    private readonly Dictionary<string, InputField> occupationFields = new();
    /// <summary>各职业当前计划、固定归属和实际在岗人数。</summary>
    private readonly Dictionary<string, (Image icon, Text name, Text count, Image fill, Button auto, Button manual, Button stop)> occupationRows = new();
    /// <summary>本村可劳动的普通居民与固定归属总数。</summary>
    private Text occupationSummary;
    /// <summary>实际生效的童工政策及年龄门槛。</summary>
    private Text childLaborSummary;

    /// <summary>职业名使用本功能的中文和英文文本，额外职业保留其原版编号。</summary>
    /// <param name="id">原版普通职业编号。</param>
    internal static string OccupationName(string id)
    {
        if (id == CitizenJobs.HerbCollector.id) return T("Occupation.HerbCollector");
        string text = T("Occupation." + id);
        return text == "Cultiway.Village.Occupation." + id ? id : text;
    }

    /// <summary>职业设置置于独立滚动页，不挤占原有名册和军制页面。</summary>
    private void BuildOccupations()
    {
        var parent = pages[4].transform;
        var actions = UiLayout.Create(parent, "Staffing", true, 520, 25, 4);
        occupationSummary = UiElements.CreateText(actions.transform, "Workforce", "", 381, 25, 10, TextAnchor.MiddleLeft);
        occupationSummary.color = UiTheme.Current.Ink.Gold;
        var reset = Button(actions.transform, "AutomaticOccupations", 130, () =>
        {
            foreach (var input in occupationFields.Values) input.SetTextWithoutNotify("");
            Refresh();
        });
        UiTooltip.Set(reset.gameObject, T("Occupations"), T("OccupationHint"));
        childLaborSummary = UiElements.CreateText(parent, "ChildLabor", "", 510, 16, 9, TextAnchor.MiddleLeft);
        foreach (var job in VillageOccupationService.Jobs)
        {
            var line = UiLayout.Create(parent, "Occupation_" + job.id, true, 520, 35, 4);
            UiListRowChrome.Attach(line, false);
            line.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(9, 6, 0, 0);
            var portrait = UiJournal.Block(line.transform, "Profession", 0, 0, 25, 25, Color.white);
            portrait.sprite = (string.IsNullOrEmpty(job.path_icon) ? null : UiResources.GetSprite(job.path_icon)) ?? UiResources.GetSprite(CivicArt.People);
            portrait.preserveAspect = true;
            UiLayout.SetSize(portrait.transform, 25, 25);
            portrait.raycastTarget = true;
            var name = UiElements.CreateText(line.transform, "Name", OccupationName(job.id), 83, 28, 10, TextAnchor.MiddleLeft);
            UiJournal.Fit(name, 7);
            var measure = CivicArt.Panel(line.transform, "Measure", 132, 30);
            var count = UiJournal.Label(measure, "Count", 0, 0, 132, 17, 9, UiJournal.Style.Ivory);
            UiJournal.Art(measure, "Rail", 0, 19, 129, 7, UiResources.Channel);
            var fill = UiJournal.Art(measure, "Progress", 2, 20, 125, 5, UiResources.Liquid);
            fill.color = UiJournal.Style.Jade;
            var automatic = UiElements.CreateButton(line.transform, "Auto", "", 42, 23, null);
            var manual = UiElements.CreateButton(line.transform, "Fixed", "", 42, 23, null);
            var stop = UiElements.CreateButton(line.transform, "Stop", "", 42, 23, null);
            var input = Input(line.transform, "Count", 62, "Automatic", true);
            UiNumberStep.Attach(input, 103);
            occupationFields.Add(job.id, input);
            occupationRows.Add(job.id, (portrait, name, count, fill, automatic, manual, stop));
            automatic.onClick.AddListener(() => input.text = "");
            stop.onClick.AddListener(() => input.text = "0");
            manual.onClick.AddListener(() =>
            {
                if (string.IsNullOrEmpty(input.text) || input.text == "0")
                    input.text = System.Math.Max(1, VillageOccupationService.PlannedWorkers(City, job)).ToString();
                input.ActivateInputField();
            });
            input.onValueChanged.AddListener(_ => { if (!binding && City != null) RefreshOccupations(City, VillageMilitaryService.Get(City)); });
        }
        UiLayout.SetSize(parent, 520, 50 + occupationFields.Count * 39);
    }

    /// <summary>以一次人数统计刷新本页，实际人数不足时显示空缺，不制造虚拟人员。</summary>
    /// <param name="city">设置独立保存的村庄。</param>
    /// <param name="data">本村的已应用设置和职业人员归属。</param>
    private void RefreshOccupations(City city, VillageMilitaryData data)
    {
        var workers = city.units.Where(a => VillageDutyService.IsResident(a) && a.canWork() &&
            VillageDutyService.Classify(a) == VillageResidentKind.Worker).ToList();
        var active = workers.Where(a => a.citizen_job != null).GroupBy(a => a.citizen_job.id).ToDictionary(g => g.Key, g => g.Count());
        var autonomousPeople = city.units.Where(a => VillageDutyService.IsResident(a) && a.citizen_job != null &&
            VillageDutyService.Classify(a) is VillageResidentKind.Special or VillageResidentKind.Manager).ToArray();
        var autonomous = autonomousPeople.GroupBy(a => a.citizen_job.id).ToDictionary(g => g.Key, g => g.Count());
        var assignedPeople = workers.Where(a => data.Occupations.ContainsKey(a.id)).ToArray();
        var assigned = assignedPeople.GroupBy(a => data.Occupations[a.id]).ToDictionary(g => g.Key, g => g.Count());
        var children = workers.Where(a => !a.isAdult()).ToArray();
        var childAssigned = assignedPeople.Where(a => !a.isAdult()).GroupBy(a => data.Occupations[a.id]).ToDictionary(g => g.Key, g => g.Count());
        var childActive = children.Where(a => a.citizen_job != null).GroupBy(a => a.citizen_job.id).ToDictionary(g => g.Key, g => g.Count());
        var childAutonomous = autonomousPeople.Where(a => !a.isAdult() && a.canWork()).GroupBy(a => a.citizen_job.id).ToDictionary(g => g.Key, g => g.Count());
        occupationSummary.text = CivicArt.F("Level", workers.Count, assignedPeople.Length, children.Length);
        childLaborSummary.text = KingdomPolicyService.Has(city, KingdomPolicyCard.ChildLabor)
            ? F("ChildLaborEnabled", SimGlobals.m.child_work_age, children.Length) : T("ChildLaborDisabled");
        foreach (var job in VillageOccupationService.Jobs)
        {
            active.TryGetValue(job.id, out int working); assigned.TryGetValue(job.id, out int staff);
            autonomous.TryGetValue(job.id, out int extra);
            var view = occupationRows[job.id];
            var value = occupationFields[job.id].text;
            int planned = int.TryParse(value, out int requested) ? requested : VillageOccupationService.PlannedWorkers(city, job);
            view.name.text = OccupationName(job.id);
            view.count.text = CivicArt.F("Staffed", staff, planned, working);
            float ratio = planned > 0 ? Mathf.Clamp01((float)staff / planned) : 0;
            view.fill.enabled = ratio > 0;
            UiJournal.Place(view.fill.rectTransform, 2, 20, 125 * ratio, 5);
            Mode(view.auto, "Automatic", string.IsNullOrWhiteSpace(value));
            Mode(view.manual, "Staff", !string.IsNullOrWhiteSpace(value) && requested > 0);
            Mode(view.stop, "Off", !string.IsNullOrWhiteSpace(value) && requested == 0);
            string detail = data.Policy.OccupationTargets.TryGetValue(job.id, out int target)
                ? F("FixedOccupation", target, staff, working, extra, VillageOccupationService.TemporaryWorkers(city, job))
                : F("AutomaticOccupation", VillageOccupationService.PlannedWorkers(city, job), staff, working, extra, VillageOccupationService.TemporaryWorkers(city, job));
            childAssigned.TryGetValue(job.id, out int childrenAssigned); childActive.TryGetValue(job.id, out int childrenWorking);
            childAutonomous.TryGetValue(job.id, out int childrenExtra);
            int helpers = children.Count(a => a.citizen_job == job && VillageOccupationService.TemporaryJob(a.id) == job.id);
            detail += "\n" + F("OccupationChildren", childrenAssigned, childrenWorking, childrenExtra, helpers);
            UiTooltip.Set(view.icon.gameObject, view.name.text, detail);
        }
        static void Mode(Button button, string key, bool selected)
        {
            UiElements.SetButtonLabel(button, CivicArt.T(key));
            UiJournal.SetKeySurface(button.GetComponent<Image>(), selected);
        }
    }
}
