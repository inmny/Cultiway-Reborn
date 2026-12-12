using System.Collections.Generic;
using Cultiway.Core;
using Cultiway.Core.Libraries;
using Cultiway.Utils.Extension;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.UI.Components;

internal sealed partial class JournalInspection
{
    private readonly List<Tab> steps = new();
    private BaseCultisysAsset path;
    private ActorExtend practitioner;
    private int currentLevel;
    private int firstLevel;

    /// <summary>境界顺序、开放上限和进阶条件均由所选体系提供。</summary>
    internal void ShowRoute(BaseCultisysAsset asset, ActorExtend owner)
    {
        if (!asset.IsOwnedBy(owner)) return;
        int level = asset.GetCurrentLevel(owner);
        if (level < 0 || level >= asset.LevelNumber) return;
        Close();
        path = asset;
        practitioner = owner;
        currentLevel = level;
        Present(asset.GetLevelName(level), asset.GetName(), UiResources.GetSprite(asset.IconPath));
        still.enabled = false;
        SelectLevel(level);
    }

    private void SelectLevel(int selected)
    {
        int max = Mathf.Max(currentLevel, Mathf.Min(path.LevelNumber - 1, path.MaxUnlockedLevel));
        const int capacity = 5;
        firstLevel = Mathf.Clamp(selected - capacity / 2, 0, Mathf.Max(0, max - capacity + 1));
        int count = Mathf.Min(capacity, max + 1);
        for (int i = 0; i < count; i++)
        {
            int index = i;
            if (i == steps.Count)
                steps.Add(new Tab(stage, "RealmStep", 35, 36 + 35 * i, 136, 30, null, () => SelectLevel(firstLevel + index)));
            int level = firstLevel + i;
            var step = steps[i];
            step.Button.gameObject.SetActive(true);
            step.Select(level == selected);
            step.Text.text = path.GetLevelName(level);
            if (level == currentLevel) step.Text.text = "·  " + step.Text.text + "  ·";
            if (level > currentLevel && level != selected) step.Text.color = Style.Muted;
        }
        note.text = path.GetName();
        title.text = path.GetLevelName(selected);
        subtitle.text = T(selected == currentLevel ? "Current" : selected < currentLevel ? "Lower" : "Higher");
        lines.Clear();
        if (selected == currentLevel)
        {
            var progress = path.QueryProgression(practitioner);
            Add(T("Progress"), CultisysPresentation.FormatProgression(progress));
            if (progress.Available) Add(T("Gate"), CultisysPresentation.ResolveProgressionReason(progress));
            var details = new List<CultisysDisplayLine>();
            path.AppendDisplayDetails(practitioner, details);
            foreach (var detail in details)
                Add(detail.LabelKey.Localize(), detail.HasProgress
                    ? $"{detail.ProgressValue:0.##} / {detail.ProgressMax:0.##}" : detail.Value);
        }
        if (path.TryGetLevelDescription(selected, out string description)) Add(T("Realm"), description);
        Add(T("PowerLevel"), path.GetLevelPower(selected).ToString("0.##"));
        foreach (var bonus in CultisysPresentation.BuildStatBonuses(path.GetProvidedStats(selected)))
            Add(bonus.Name, bonus.Value);
        ShowPage(0);
        Caption(left, selected > 0 ? "<" : null);
        Caption(middle, T("Current"));
        Caption(right, selected < max ? ">" : null);
        selectedLevel = selected;
    }

    private int selectedLevel;

    private void ClearRoute()
    {
        practitioner = null;
        path = null;
        foreach (var step in steps) step.Button.gameObject.SetActive(false);
    }
}
