using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core;
using Cultiway.Core.Libraries;
using Cultiway.Core.Progression;
using Cultiway.UI.Prefab;
using Cultiway.Utils.Extension;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.UI.Components;

/// <summary>详情页把主体图像放到卷心。切换到进阶条件时仍可看到本人修炼成果。</summary>
internal sealed class RealmRecord : MonoBehaviour
{
    internal RectTransform Figure;
    internal Text Name;
}

internal sealed partial class JournalInspection
{
    private sealed class RealmPage
    {
        internal string Id, Icon;
        internal Func<ActorExtend, bool> Available;
        internal Action<CreatureInfoPage> Setup;
        internal Action<CreatureInfoPage, Actor> Show;
    }

    private static readonly Dictionary<(string Path, int Level), RealmPage> realmPages = new();
    private readonly Dictionary<RealmPage, CreatureInfoPage> records = new();
    private readonly List<BaseCultisysAsset> paths = new();
    private readonly List<(Button Button, Text Name, Image Node, Image Icon)> steps = new();
    private RectTransform route, recordHost;
    private Button previousPath, nextPath;
    private Text rank, recordName;
    private CreatureInfoPage record;
    private bool viewingChecks;
    private BaseCultisysAsset path;
    private ActorExtend practitioner;
    private int currentLevel, selectedLevel, firstLevel;

    /// <summary>内容侧声明某体系某阶段的本人记录。未登记或无记录时仍可读境界定义。</summary>
    internal static void RegisterRealm(string system, int level, string id, string icon,
        Func<ActorExtend, bool> available,
        Action<CreatureInfoPage> setup, Action<CreatureInfoPage, Actor> show)
    {
        realmPages.Add((system, level), new RealmPage { Id = id, Icon = icon, Available = available, Setup = setup, Show = show });
    }

    private void BuildRoute()
    {
        float width = stage.rect.width;
        route = Block(stage, "Route", 0, 0, width, 216, Color.clear).rectTransform;
        previousPath = Command(route, "PreviousPath", 0, 2, 39, () => ChangePath(-1));
        nextPath = Command(route, "NextPath", width - 39, 2, 39, () => ChangePath(1));
        if (journal.Volume.HasValue)
        {
            Art(route, "RealmLabel", 47, 131, width - 94, 42, UiInk.Wash);
            Art(route, "Steps", 0, 190, width, 29, UiInk.Wash);
        }
        rank = Label(route, "RealmName", 6, 131, width - 12, 22, UiJournalStyle.Title, Style.Gold, TextAnchor.MiddleCenter);
        recordName = Label(route, "RecordName", 5, 153, width - 10, 17, UiJournalStyle.Body, Style.Jade, TextAnchor.MiddleCenter);
        if (journal.Volume.HasValue)
        {
            rank.color = Style.Gold;
            recordName.color = Style.Ivory;
        }
        Rule(route, 16, 182, width - 32);
        recordHost = Block(details, "Record", 1, 1, details.rect.width - 2, 214, Color.clear).rectTransform;
        recordHost.gameObject.AddComponent<HorizontalLayoutGroup>().padding = new RectOffset(6, 6, 3, 3);
    }

    internal void ShowRoute(BaseCultisysAsset asset, ActorExtend owner, int? requested = null)
    {
        if (owner == null || owner.Base.isRekt() || !asset.IsOwnedBy(owner)) return;
        int level = asset.GetCurrentLevel(owner);
        if (level < 0 || level >= asset.LevelNumber) return;
        Close();
        if (route == null) BuildRoute();
        practitioner = owner;
        foreach (var candidate in ProgressionService.RegisteredCultisyses)
        {
            if (!candidate.IsOwnedBy(owner)) continue;
            int index = candidate.GetCurrentLevel(owner);
            if (index >= 0 && index < candidate.LevelNumber) paths.Add(candidate);
        }
        path = asset;
        Present(asset.GetLevelName(level), asset.GetName(), UiResources.GetSprite(asset.IconPath));
        route.gameObject.SetActive(true);
        Caption(previousPath, paths.Count > 1 ? "<" : null);
        Caption(nextPath, paths.Count > 1 ? ">" : null);
        SelectLevel(requested ?? level);
    }

    private void ChangePath(int direction)
    {
        if (paths.Count < 2) return;
        path = paths[(paths.IndexOf(path) + direction + paths.Count) % paths.Count];
        SelectLevel(null);
    }

    private void SelectLevel(int? requested)
    {
        if (practitioner == null || practitioner.Base.isRekt() || !path.IsOwnedBy(practitioner))
        {
            Close();
            return;
        }
        currentLevel = path.GetCurrentLevel(practitioner);
        if (currentLevel < 0 || currentLevel >= path.LevelNumber)
        {
            Close();
            return;
        }
        int max = Mathf.Max(currentLevel, Mathf.Min(path.LevelNumber - 1, path.MaxUnlockedLevel));
        selectedLevel = Mathf.Clamp(requested ?? currentLevel, 0, max);
        viewingChecks = false;
        DrawSteps(max);
        note.text = path.GetName();
        title.text = path.GetLevelName(selectedLevel);
        rank.text = title.text;
        emblem.sprite = still.sprite = UiResources.GetSprite(path.IconPath) ?? UiResources.GetSprite("cultiway/icons/iconCultivation");
        subtitle.text = T(selectedLevel == currentLevel ? "Current" : selectedLevel < currentLevel ? "Lower" : "Higher");
        lines.Clear();
        if (selectedLevel == currentLevel)
        {
            var progress = path.QueryProgression(practitioner);
            Add(T("Progress"), CultisysPresentation.FormatProgression(progress));
            if (progress.Available) Add(T("Gate"), CultisysPresentation.ResolveProgressionReason(progress));
            var facts = new List<CultisysDisplayLine>();
            path.AppendDisplayDetails(practitioner, facts);
            foreach (var detail in facts)
                Add(detail.LabelKey.Localize(), detail.HasProgress
                    ? $"{detail.ProgressValue:0.##} / {detail.ProgressMax:0.##}" : detail.Value);
        }
        if (path.TryGetLevelDescription(selectedLevel, out string description)) Add(T("Realm"), description);
        Add(T("PowerLevel"), path.GetLevelPower(selectedLevel).ToString("0.##"));
        foreach (var bonus in CultisysPresentation.BuildStatBonuses(path.GetProvidedStats(selectedLevel)))
            Add(bonus.Name, bonus.Value);
        BindRecord();
        ShowRecord(record != null && selectedLevel != currentLevel);
        Caption(fourth, selectedLevel == currentLevel ? T("Checks") : null);
        Caption(left, selectedLevel > 0 ? "<" : null);
        Caption(middle, T("Current"));
        Caption(right, selectedLevel < max ? ">" : null);
    }

    /// <summary>逐项查询已登记门槛。资源、功法等资料单列，避免把相关资料误当成额外门槛。</summary>
    private void ToggleChecks()
    {
        if (viewingChecks) { SelectLevel(null); return; }
        if (practitioner.Base.isRekt() || !path.IsOwnedBy(practitioner)) { Close(); return; }
        var checks = new List<ProgressionCheck>();
        var progress = path.InspectProgression(practitioner, checks);
        viewingChecks = true;
        lines.Clear();
        subtitle.text = CultisysPresentation.FormatProgression(progress);
        foreach (var check in checks)
        {
            string label = check.Label?.Localize() ?? T("Gate");
            string reason = check.Result?.Reason;
            string value = check.Result?.State switch
            {
                null => T("Pending"),
                ProgressionGateState.Satisfied => T("Satisfied"),
                ProgressionGateState.InProgress => T("InProgress"),
                ProgressionGateState.NeedsStart => T("NeedsStart"),
                _ => T("Missing")
            };
            if (!string.IsNullOrEmpty(reason) && LMTools.Has(reason)) value = reason.Localize();
            Add(label, value, ChapterLink(check.Label));
        }
        if (checks.Count == 0) Add(T("Progress"), subtitle.text);
        foreach (var source in WindowNewCreatureInfo.PracticeSources)
        {
            if (checks.Exists(c => c.Label == source.Key)) continue;
            var jump = ChapterLink(source.Key);
            if (jump != null) Add(T("Related"), source.Value.Title.Localize() + "  >", jump);
        }
        ShowRecord(false);
        Caption(fourth, T("Realm"));
    }

    private Action ChapterLink(string key)
    {
        if (key == null || !WindowNewCreatureInfo.PracticeSources.TryGetValue(key, out var target) ||
            practitioner.Base != WindowNewCreatureInfo.ViewedActor || !WindowNewCreatureInfo.HasChapter(target.Id)) return null;
        var selectedPath = path;
        var owner = practitioner;
        return () =>
        {
            int offset = start;
            WindowNewCreatureInfo.VisitChapter(target.Id, () =>
            {
                ShowRoute(selectedPath, owner);
                if (path == null) return;
                ToggleChecks();
                if (offset > 0 && offset < lines.Count) ShowPage(offset);
            });
        };
    }

    /// <summary>生平事件和路线节点共用登记的境界图样。</summary>
    internal static Sprite RankIcon(BaseCultisysAsset system, int level) =>
        realmPages.TryGetValue((system.id, level), out var page)
            ? UiResources.GetSprite(page.Icon) : UiResources.GetSprite(system.IconPath);

    private void DrawSteps(int max)
    {
        const int capacity = 5;
        firstLevel = Mathf.Clamp(selectedLevel - capacity / 2, 0, Mathf.Max(0, max - capacity + 1));
        int count = Mathf.Min(capacity, max + 1);
        float width = route.rect.width / count;
        for (int i = 0; i < count; i++)
        {
            if (i == steps.Count)
            {
                int slot = i;
                var area = Block(route, "RealmStep", 0, 0, 0, 0, Color.clear);
                var node = Art(area.transform, "Node", 0, 0, 0, 0, UiResources.Socket);
                var icon = Block(node.transform, "Icon", 0, 0, 0, 0, Color.white);
                icon.preserveAspect = true;
                var label = Label(area.transform, "Label", 0, 0, 0, 0, UiJournalStyle.Body, Style.Ivory, TextAnchor.MiddleCenter);
                steps.Add((Action(area, () => SelectLevel(firstLevel + slot)), label, node, icon));
            }
            int level = firstLevel + i;
            var step = steps[i];
            step.Button.gameObject.SetActive(true);
            Place((RectTransform)step.Button.transform, i * width, 170, width, 46);
            Place(step.Name.rectTransform, 1, 23, width - 2, 22);
            step.Name.text = path.GetLevelName(level);
            step.Name.color = level == selectedLevel ? Style.Gold : level <= currentLevel ? Style.Ivory : Style.Muted;
            float size = level == selectedLevel ? 24 : 20;
            Place(step.Node.rectTransform, (width - size) / 2, 12 - size / 2, size, size);
            step.Node.color = level == currentLevel ? Style.Jade : level < currentLevel ? Style.Gold : Style.Muted;
            Place(step.Icon.rectTransform, 2, 2, size - 4, size - 4);
            step.Icon.sprite = RankIcon(path, level);
            step.Icon.color = level <= currentLevel ? Color.white : new Color(.7f, .8f, .85f, .5f);
        }
        for (int i = count; i < steps.Count; i++) steps[i].Button.gameObject.SetActive(false);
    }

    private void BindRecord()
    {
        ReleaseRecord();
        recordName.text = T(selectedLevel == currentLevel ? "Current" : selectedLevel < currentLevel ? "NoArchive" : "Future");
        still.enabled = true;
        Place(still.rectTransform, (stage.rect.width - 76) / 2, 43, 76, 76);
        if (!realmPages.TryGetValue((path.id, selectedLevel), out var page) || !page.Available(practitioner)) return;
        if (!records.TryGetValue(page, out record))
        {
            record = CreatureInfoPage.Instantiate(recordHost, pName: page.Id);
            var slot = record.gameObject.AddComponent<RealmRecord>();
            slot.Figure = Block(route, page.Id, (route.rect.width - 100) / 2, 31, 100, 100, Color.clear).rectTransform;
            slot.Name = recordName;
            page.Setup(record);
            records.Add(page, record);
        }
        still.enabled = false;
        record.GetComponent<RealmRecord>().Figure.gameObject.SetActive(true);
        page.Show(record, practitioner.Base);
    }

    private void ShowRecord(bool visible)
    {
        Tooltip.hideTooltipNow();
        factsPane.gameObject.SetActive(!visible);
        recordHost.gameObject.SetActive(visible);
        if (record != null) record.gameObject.SetActive(visible);
        ShowPage(0);
        if (visible)
        {
            Caption(prior, null);
            Caption(next, null);
            pageNumber.text = "";
            LayoutRebuilder.ForceRebuildLayoutImmediate(recordHost);
        }
        string summary = selectedLevel == currentLevel ? "Progress" : "Realm";
        Caption(execute, record == null ? null : T(visible ? summary : "Outcome"));
    }

    /// <summary>代表术来自选中境界的定型记录。收起演武时恢复该记录，离开人物窗口则丢弃返回点。</summary>
    internal void ShowRealmSpell(string id, string name)
    {
        if (record == null || practitioner.Base.isRekt() || !SpellV4Catalog.TryGet(id, out var definition)) return;
        var routePath = path;
        var owner = practitioner;
        int level = selectedLevel;
        ShowSpell(definition, name, origin: recordName.text, performer: owner.Base);
        returnToRecord = () =>
        {
            ShowRoute(routePath, owner);
            if (path == null) return;
            if (selectedLevel != level) SelectLevel(level);
            if (record != null && !recordHost.gameObject.activeSelf) ShowRecord(true);
        };
    }

    private void ReleaseRecord()
    {
        if (record == null) return;
        record.GetComponent<RealmRecord>().Figure.gameObject.SetActive(false);
        record.gameObject.SetActive(false);
        record.GetComponent<IWorldBoundCreatureInfoPage>()?.ClearWorldBinding();
        record = null;
    }

    private void ClearRoute()
    {
        if (path == null) return;
        ReleaseRecord();
        paths.Clear();
        practitioner = null;
        path = null;
        route.gameObject.SetActive(false);
        recordHost.gameObject.SetActive(false);
        factsPane.gameObject.SetActive(true);
        Place(still.rectTransform, (stage.rect.width - 110) / 2, 70, 110, 110);
    }
}
