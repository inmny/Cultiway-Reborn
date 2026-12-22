using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Abstract;
using Cultiway.Content.Artifacts.Baibao;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.UI.Components;
using NeoModLoader.api;
using static Cultiway.UI.UiJournal;

using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.UI;

/// <summary>百宝阁主目录，以紧凑目录和固定详情检查器管理蓝图与赠宝套装。</summary>
public sealed class WindowBaibaoPavilion : AbstractWideWindow<WindowBaibaoPavilion>
{
    private enum PavilionView
    {
        Catalog,
        GiftSet,
    }

    public const string Id = "Cultiway.UI.WindowBaibaoPavilion";
    public static readonly Vector2 WindowSize = UiInk.Size(UiVolume.Catalog);
    private static readonly string[] SortNamePaths =
    {
        "Cultiway.Baibao.UI.Sort.Manual",
        "Cultiway.Baibao.UI.Sort.Name",
        "Cultiway.Baibao.UI.Sort.Recent",
        "Cultiway.Baibao.UI.Sort.Quality",
    };

    private UiJournalCatalog<ArtifactBlueprint> catalog;
    private JournalInspection inspection;
    private UiOptionMenu _optionMenu;
    private Tab all, favorite, shapes, gift, forge, archive;
    private bool favoritesOnly;
    private static BaibaoPavilionService Service => BaibaoPavilionService.Instance;
    private static string TextOf(string key) => ("Cultiway.Baibao.UI." + key).Localize();
    private ArtifactShapeAsset[] _shapes = [];
    private int _shapeFilter;
    private int _sort;
    private PavilionView _view;

    protected override void Init()
    {
        var context = UiWindowContext.Bind(BackgroundTransform);
        UiWideWindowFit.Attach(BackgroundTransform);
        var journal = new UiJournal(context, UiVolume.Catalog, UiPresentations.Mountain);
        inspection = JournalInspection.Build(journal);
        _optionMenu = journal.Menu(context);
        catalog = new UiJournalCatalog<ArtifactBlueprint>(journal.Details, "Blueprint", plan => plan.Id,
            Describe, Refresh, plan => Show(plan, false), plan => Show(plan, true), inspection.Close);
        journal.Remember(() =>
        {
            var point = catalog.Capture();
            var settings = (_view, favoritesOnly, _sort);
            string shape = _shapeFilter > 0 ? _shapes[_shapeFilter - 1].id : null;
            return () =>
            {
                (_view, favoritesOnly, _sort) = settings;
                _shapeFilter = Array.FindIndex(_shapes, asset => asset.id == shape) + 1;
                catalog.Restore(point);
            };
        });
        all = journal.Link(0, "Catalog", BaibaoUiIcons.Pavilion, () =>
        {
            _view = PavilionView.Catalog;
            favoritesOnly = false;
            _shapeFilter = 0;
            catalog.Reset();
        });
        shapes = journal.Link(1, "Filter", BaibaoUiIcons.Shape, ShowFilters);
        favorite = journal.Link(2, "FavoriteOnly", UiIcons.Favorite, () =>
        {
            favoritesOnly = !favoritesOnly;
            catalog.Restart();
        });
        gift = journal.Link(3, "GiftSet", UiIcons.Gift, ShowGiftSet);
        forge = journal.Link(4, "Forge", BaibaoUiIcons.Forge, WindowBaibaoForge.Open);
        archive = journal.Link(5, "Archive", BaibaoUiIcons.Archive, BeginArchive);
        UiTooltip.Set(archive.Button.gameObject, "Cultiway.Baibao.UI.Action.Archive", "Cultiway.Baibao.UI.Tooltip.BeginArchive");
    }

    public override void OnNormalEnable()
    {
        Service.Changed += Refresh;
        RefreshShapes();
        all.Text.text = TextOf("View.Catalog");
        favorite.Text.text = TextOf("Label.FavoriteOnly");
        forge.Text.text = TextOf("Action.NewArtifact");
        archive.Text.text = TextOf("Action.Archive");
        Refresh();
    }

    public override void OnNormalDisable()
    {
        Service.Changed -= Refresh;
        _optionMenu.Clear();
        inspection.Close();
        catalog.Clear();
    }

    private void OnDestroy() => Service.Changed -= Refresh;

    private void Refresh()
    {
        IEnumerable<ArtifactBlueprint> query = Service.Blueprints;
        bool gifts = _view == PavilionView.GiftSet;
        if (gifts) query = query.Where(plan => Service.IsSelected(plan.Id));
        if (favoritesOnly) query = query.Where(plan => plan.Favorite);
        if (_shapeFilter > 0) query = query.Where(plan => plan.ShapeId == _shapes[_shapeFilter - 1].id);
        if (catalog.Query.Length > 0) query = query.Where(plan => MatchesSearch(plan, catalog.Query));
        all.Select(!gifts && !favoritesOnly && _shapeFilter == 0);
        favorite.Select(favoritesOnly);
        shapes.Select(_shapeFilter != 0 || _sort != 0);
        shapes.Text.text = _shapeFilter == 0 ? JournalInspection.T("SortFilter") : BaibaoPresentation.GetShapeName(_shapes[_shapeFilter - 1]);
        gift.Select(gifts);
        gift.Text.text = TextOf("Action.Grant") + " " + Service.SelectedBlueprintCount;
        string empty = !Service.Blueprints.Any() ? "EmptyPlans" : gifts && Service.SelectedBlueprintCount == 0 ? "EmptyGift" : "NoPlans";
        catalog.Bind(Sort(query), TextOf("Placeholder.Search"), JournalInspection.T(empty));
    }

    private static UiJournalCatalog<ArtifactBlueprint>.Face Describe(ArtifactBlueprint plan) => new(
        Service.GetIcon(plan), plan.Name, $"{plan.Level.GetName()} · {plan.MaterialData.stability:0%}",
        Service.IsSelected(plan.Id) ? "+" : plan.Favorite ? "★" : null);

    private void Show(ArtifactBlueprint plan, bool docked)
    {
        inspection.SelectEntry(plan, docked, () => inspection.ShowBlueprint(plan, () => Manage(plan)));
    }

    private static UiOptionMenuOption Option(string key, string icon, Action action) =>
        new() { Label = TextOf(key), IconPath = icon, Select = action };

    private void ShowFilters()
    {
        if (inspection.gameObject.activeSelf) inspection.Browse();
        _optionMenu.Show(JournalInspection.T("SortFilter"), new[]
        {
            Option("Tooltip.ShapeFilter.Title", BaibaoUiIcons.Shape, ShowShapeMenu),
            Option("Tooltip.Sort.Title", UiIcons.Sort, ShowSortMenu)
        });
    }

    private void ShowGiftSet()
    {
        _view = PavilionView.GiftSet;
        favoritesOnly = false;
        _shapeFilter = 0;
        catalog.Reset();
        var actions = new List<UiOptionMenuOption> { Option("Action.TargetFilter", UiIcons.TargetFilter, ShowTargetFilter) };
        if (Service.SelectedBlueprintCount > 0)
        {
            actions.Add(Option("Action.Grant", UiIcons.Gift, BeginGrant));
            actions.Add(Option("Action.ClearGiftSet", UiIcons.Reset, Service.ClearSelected));
        }
        _optionMenu.Show(gift.Text.text, actions);
    }

    /// <summary>操作绑定到实际选中的蓝图。删除确认始终持有同一份编号。</summary>
    private void Manage(ArtifactBlueprint plan)
    {
        Show(plan, true);
        var actions = new List<UiOptionMenuOption>
        {
            Option("Action.Edit", UiIcons.Edit, () => WindowBaibaoForge.Open(plan)),
            Option("Action.SaveCopy", UiIcons.Copy, () => WindowBaibaoForge.OpenCopy(plan)),
            Option(plan.Favorite ? "Action.Unfavorite" : "Action.Favorite", UiIcons.Favorite,
                () => Service.SetFavorite(plan.Id, !plan.Favorite))
        };
        if (Service.Validate(plan) == null)
            actions.Add(Option(Service.IsSelected(plan.Id) ? "Action.RemoveFromGift" : "Action.AddToGift", UiIcons.Gift,
                () => Service.ToggleSelected(plan.Id)));
        if (_view == PavilionView.Catalog && _sort == 0 && catalog.Query.Length == 0 && _shapeFilter == 0 && !favoritesOnly)
        {
            actions.Add(Option("Action.MoveUp", UiIcons.MoveUp, () => Service.Move(plan.Id, -1)));
            actions.Add(Option("Action.MoveDown", UiIcons.MoveDown, () => Service.Move(plan.Id, 1)));
        }
        actions.Add(Option("Action.Delete", UiIcons.Delete, () =>
            _optionMenu.Show(string.Format(TextOf("Format.ConfirmDelete"), plan.Name), new[]
            {
                Option("Action.Cancel", UiIcons.Cancel, _optionMenu.Hide),
                Option("Action.ConfirmDelete", UiIcons.Delete, () => Service.Delete(plan.Id))
            })));
        _optionMenu.Show(plan.Name, actions);
    }

    private IEnumerable<ArtifactBlueprint> Sort(IEnumerable<ArtifactBlueprint> query)
    {
        return _sort switch
        {
            1 => query.OrderBy(blueprint => blueprint.Name, StringComparer.Ordinal),
            2 => query.OrderByDescending(blueprint => blueprint.UpdatedAtUtcTicks),
            3 => query.OrderByDescending(blueprint => (int)blueprint.Level),
            _ => query.OrderBy(blueprint => blueprint.SortOrder),
        };
    }

    private void ShowShapeMenu()
    {
        List<UiOptionMenuOption> options = new()
        {
            new UiOptionMenuOption
            {
                Label = "Cultiway.Baibao.UI.Filter.AllShapes".Localize(),
                IconPath = BaibaoUiIcons.Shape,
                Selected = _shapeFilter == 0,
                Select = () => SetShapeFilter(0),
            },
        };
        for (int i = 0; i < _shapes.Length; i++)
        {
            int index = i + 1;
            string label = BaibaoPresentation.GetShapeName(_shapes[i]);
            options.Add(new UiOptionMenuOption
            {
                Label = label,
                IconPath = BaibaoUiIcons.Shape,
                SearchText = $"{label} {_shapes[i].id} {_shapes[i].appearance_family}",
                Selected = _shapeFilter == index,
                Select = () => SetShapeFilter(index),
            });
        }
        _optionMenu.Show("Cultiway.Baibao.UI.Tooltip.ShapeFilter.Title".Localize(), options, true);
    }

    private void ShowSortMenu()
    {
        List<UiOptionMenuOption> options = new();
        for (int i = 0; i < SortNamePaths.Length; i++)
        {
            int index = i;
            options.Add(new UiOptionMenuOption
            {
                Label = SortNamePaths[i].Localize(),
                IconPath = UiIcons.Sort,
                Selected = _sort == i,
                Select = () => SetSort(index),
            });
        }
        _optionMenu.Show("Cultiway.Baibao.UI.Tooltip.Sort.Title".Localize(), options);
    }

    private void SetShapeFilter(int index)
    {
        _shapeFilter = index;
        catalog.Restart();
    }

    private void SetSort(int index)
    {
        _sort = index;
        Refresh();
    }

    private static void ShowTargetFilter()
    {
        WindowActorTargetFilter.Open(BaibaoPavilionService.Instance.GrantTargetFilter,
            "Cultiway.ActorTargetFilter.UI.Context.Baibao",
            "Cultiway.ActorTargetFilter.UI.Expression.Empty",
            "Cultiway.ActorTargetFilter.UI.Filter.Semantics");
    }

    private void RefreshShapes()
    {
        _shapes = ModClass.L.ItemShapeLibrary.list
            .OfType<ArtifactShapeAsset>()
            .OrderBy(shape => shape.id, StringComparer.Ordinal)
            .ToArray();
        if (_shapeFilter > _shapes.Length) _shapeFilter = 0;
    }

    private static bool MatchesSearch(ArtifactBlueprint blueprint, string search)
    {
        if (Contains(blueprint.Name, search) || Contains(blueprint.ShapeId, search) ||
            Contains(blueprint.SourceActorName, search) || Contains(BaibaoPresentation.GetShapeName(blueprint), search))
            return true;

        ArtifactAtomEntry[] atoms = blueprint.AtomData.entries ?? [];
        for (int i = 0; i < atoms.Length; i++)
        {
            ArtifactAtomAsset atom = Cultiway.Content.Libraries.Manager.ArtifactAtomLibrary.get(atoms[i].atom_id);
            if (Contains(atoms[i].atom_id, search) || atom != null &&
                (Contains(BaibaoPresentation.GetAtomName(atom), search) || atom.name_stems.Any(name => Contains(name, search))))
                return true;
        }
        return (blueprint.AbilitySet.abilities ?? []).Any(ability =>
            Contains(BaibaoPresentation.GetAbilityName(ability.ability_id), search));
    }

    private static bool Contains(string value, string search)
    {
        return !string.IsNullOrWhiteSpace(value) &&
               value.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    internal static void ShowSaveResult(BaibaoSaveResult result, string savedKey)
    {
        string text = result.Status switch
        {
            BaibaoSaveStatus.Saved => savedKey.Localize(),
            BaibaoSaveStatus.Duplicate => "Cultiway.Baibao.UI.Tip.Duplicate".Localize(),
            _ => string.Format("Cultiway.Baibao.UI.Format.Invalid".Localize(), result.Error),
        };
        WorldTip.showNow(text, false, "top", 3f);
    }

    private void BeginArchive()
    {
        SelectWorldTool(Content.UI.Manager.Instance.BaibaoArchiveButton);
    }

    private void BeginGrant()
    {
        if (BaibaoPavilionService.Instance.SelectedBlueprintCount == 0)
        {
            WorldTip.showNow("Cultiway.Baibao.UI.Tip.SelectBlueprint".Localize(), false, "top", 3f);
            return;
        }
        if (!BaibaoWorldToolSession.BeginGrantSession()) return;
        SelectWorldTool(Content.UI.Manager.Instance.BaibaoGrantButton);
    }

    private void SelectWorldTool(PowerButton button)
    {
        GetComponent<ScrollWindow>().clickHide();
        PowerButtonSelector.instance.unselectAll();
        PowerButtonSelector.instance.clickPowerButton(button);
    }
}
