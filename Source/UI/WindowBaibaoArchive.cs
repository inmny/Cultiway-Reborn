using System.Collections.Generic;
using System.Linq;
using Cultiway.Abstract;
using Cultiway.Content.Artifacts.Baibao;
using Cultiway.UI.Components;
using Cultiway.Core.Components;
using static Cultiway.UI.UiJournal;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using NeoModLoader.api;
using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.UI;

/// <summary>按角色展示法宝库存，并通过检查器和显式多选批量收录。</summary>
public sealed class WindowBaibaoArchive : AbstractWideWindow<WindowBaibaoArchive>
{
    public const string Id = "Cultiway.UI.WindowBaibaoArchive";
    public static readonly Vector2 WindowSize = UiInk.Size(UiVolume.Catalog);
    private static Actor _pendingActor;
    private static WindowBaibaoArchive _instance;

    private readonly HashSet<int> _selectedArtifactIds = new();
    private Actor _actor;
    private UiJournalCatalog<Entity> catalog;
    private JournalInspection inspection;
    private Tab pavilion, batch, selectAll, clearSelection, archive;
    private bool selecting;
    private static BaibaoPavilionService Service => BaibaoPavilionService.Instance;
    private static string Caption(string id) => ("Cultiway.Baibao.UI.Action." + id).Localize();

    public static void Open(Actor actor)
    {
        _pendingActor = actor;
        PowerButtonSelector.instance.unselectAll();
        ScrollWindow.showWindow(Id);
    }

    protected override void Init()
    {
        _instance = this;
        var context = UiWindowContext.Bind(BackgroundTransform);
        UiWideWindowFit.Attach(BackgroundTransform);
        var journal = new UiJournal(context, UiVolume.Catalog, UiPresentations.Mountain);
        inspection = JournalInspection.Build(journal);
        catalog = new UiJournalCatalog<Entity>(journal.Details, "Artifact", item => item.Id.ToString(),
            Describe, Refresh, Pick, item => Show(item, true), inspection.Close);
        journal.Remember(() =>
        {
            long id = _actor?.id ?? 0;
            var point = catalog.Capture();
            bool batchMode = selecting;
            var ids = _selectedArtifactIds.ToArray();
            return () =>
            {
                if (_actor == null || _actor.id != id || !_actor.isAlive()) return;
                selecting = batchMode;
                _selectedArtifactIds.UnionWith(ids);
                catalog.Restore(point);
            };
        });
        pavilion = journal.Link(0, "Pavilion", BaibaoUiIcons.Pavilion, OpenPavilion);
        batch = journal.Link(1, "Batch", UiIcons.Select, () =>
        {
            selecting = !selecting;
            ClearSelection();
        });
        selectAll = journal.Link(2, "SelectAll", UiIcons.Confirm, SelectAll);
        clearSelection = journal.Link(3, "Clear", UiIcons.Reset, ClearSelection);
        archive = journal.Link(4, "Archive", BaibaoUiIcons.Archive, ArchiveSelected);
    }

    public override void OnNormalEnable()
    {
        _actor = _pendingActor;
        pavilion.Text.text = Caption("BackToPavilion");
        selectAll.Text.text = Caption("SelectAll");
        clearSelection.Text.text = Caption("ClearSelection");
        Refresh();
    }

    public override void OnNormalDisable() => ClearWorldBinding();

    internal static void ClearWorldState()
    {
        _pendingActor = null;
        _instance?.ClearWorldBinding();
    }

    private void ClearWorldBinding()
    {
        _actor = null;
        _selectedArtifactIds.Clear();
        selecting = false;
        catalog.Clear(true);
        inspection.Close();
    }

    private void Refresh()
    {
        bool valid = _actor != null && _actor.isAlive();
        List<Entity> items = valid ? Service.GetArchivableArtifacts(_actor) : new();
        var present = new HashSet<int>(items.Select(item => item.Id));
        _selectedArtifactIds.IntersectWith(present);
        batch.Text.text = selecting ? Caption("Cancel") : JournalInspection.T("Batch");
        batch.Select(selecting, items.Count > 0 || selecting);
        foreach (var tab in new[] { selectAll, clearSelection, archive }) tab.Button.gameObject.SetActive(selecting);
        selectAll.Select(false, valid);
        clearSelection.Select(false, _selectedArtifactIds.Count > 0);
        archive.Select(true, _selectedArtifactIds.Count > 0);
        archive.Text.text = Caption("Archive") + " " + _selectedArtifactIds.Count;
        string hint = valid ? _actor.getName() + " · " + JournalInspection.T("SearchItem") : "";
        var filtered = items.Where(item => catalog.Matches(Name(item))).ToList();
        int hidden = _selectedArtifactIds.Count - filtered.Count(item => _selectedArtifactIds.Contains(item.Id));
        if (hidden > 0) archive.Text.text += string.Format("Cultiway.Baibao.UI.Hidden".Localize(), hidden);
        catalog.Bind(filtered, hint, !valid ? "Cultiway.Baibao.UI.State.TargetUnavailable".Localize() :
            items.Count == 0 ? JournalInspection.T("NoArtifacts") : JournalInspection.T("NoPlans"));
    }

    private static string Name(Entity item) => item.HasName ? item.Name.value : JournalInspection.T("Item");

    private UiJournalCatalog<Entity>.Face Describe(Entity item)
    {
        bool archived = Service.IsArchived(item, _actor);
        string grade = item.TryGetComponent(out ItemLevel level) ? level.GetName() : "";
        string mark = archived ? "✓" : selecting && _selectedArtifactIds.Contains(item.Id) ? "+" : null;
        return new(item.GetComponent<SpecialItem>().GetSprite(), Name(item),
            archived ? Caption("Archived") : grade, mark, archived ? UiTheme.Current.Ink.Muted : UiTheme.Current.Ink.Gold);
    }

    private void Pick(Entity item)
    {
        if (!selecting) Show(item, false);
        else if (!item.IsNull && !Service.IsArchived(item, _actor))
        {
            if (!_selectedArtifactIds.Add(item.Id)) _selectedArtifactIds.Remove(item.Id);
            Refresh();
        }
    }

    private void Show(Entity item, bool docked)
    {
        if (item.IsNull || _actor == null || !_actor.isAlive())
        {
            Refresh();
            return;
        }
        bool archived = Service.IsArchived(item, _actor);
        inspection.SelectEntry((item, archived), docked, () =>
        {
            if (archived) inspection.ShowItem(item, _actor);
            else inspection.ShowItem(item, _actor, Caption("Archive"), () => ArchiveOne(item));
        });
    }

    private void SelectAll()
    {
        BaibaoPavilionService service = BaibaoPavilionService.Instance;
        foreach (Entity artifact in service.GetArchivableArtifacts(_actor))
        {
            if (!service.IsArchived(artifact, _actor)) _selectedArtifactIds.Add(artifact.Id);
        }
        Refresh();
    }

    private void ClearSelection()
    {
        _selectedArtifactIds.Clear();
        Refresh();
    }

    private void ArchiveOne(Entity artifact)
    {
        if (_actor == null || !_actor.isAlive() || !Service.GetArchivableArtifacts(_actor).Contains(artifact))
        {
            Refresh();
            return;
        }
        BaibaoSaveResult result = Service.Archive(artifact, _actor);
        WindowBaibaoPavilion.ShowSaveResult(result, "Cultiway.Baibao.UI.Tip.Archived");
        _selectedArtifactIds.Remove(artifact.Id);
        Refresh();
    }

    private void ArchiveSelected()
    {
        List<Entity> artifacts = BaibaoPavilionService.Instance.GetArchivableArtifacts(_actor)
            .Where(artifact => _selectedArtifactIds.Contains(artifact.Id)).ToList();
        int saved = 0;
        int duplicate = 0;
        int invalid = 0;
        for (int i = 0; i < artifacts.Count; i++)
        {
            BaibaoSaveResult result = BaibaoPavilionService.Instance.Archive(artifacts[i], _actor);
            switch (result.Status)
            {
                case BaibaoSaveStatus.Saved:
                    saved++;
                    break;
                case BaibaoSaveStatus.Duplicate:
                    duplicate++;
                    break;
                default:
                    invalid++;
                    break;
            }
        }
        _selectedArtifactIds.Clear();
        WorldTip.showNow(string.Format("Cultiway.Baibao.UI.Format.ArchiveAllResult".Localize(), saved, duplicate,
            invalid), false, "top", 3f);
        Refresh();
    }

    private void OpenPavilion()
    {
        GetComponent<ScrollWindow>().clickHide();
        ScrollWindow.showWindow(WindowBaibaoPavilion.Id);
    }
}
