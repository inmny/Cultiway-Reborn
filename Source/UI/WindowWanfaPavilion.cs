using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Abstract;
using Cultiway.UI.Components;
using Cultiway.Utils.Extension;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Wanfa;
using UnityEngine;
using NeoModLoader.api;

namespace Cultiway.UI;

/// <summary>万法阁提供世界构造查询、本机收藏和原版地图录像。</summary>
public sealed partial class WindowWanfaPavilion : AbstractWideWindow<WindowWanfaPavilion>
{
    public const string Id = "Cultiway.UI.WindowWanfaPavilion";
    public static readonly Vector2 WindowSize = new(600f, 280f);
    private UiOptionMenu _optionMenu;
    private bool listening;
    private SpellIndex index;

    protected override void Init()
    {
        UiWindowContext context = UiWindowContext.Bind(BackgroundTransform);
        UiWideWindowFit.Attach(BackgroundTransform);
        var journal = new UiJournal(context, UiResources.MoonValley);
        index = new SpellIndex(journal, ShowCreationChoices, ShowConstructionLibrary, RecordPixelFx);
        _optionMenu = new UiOptionMenu(BackgroundTransform, journal.Stage.parent.gameObject.AddComponent<CanvasGroup>(), context.ScrollbarTemplate,
            new UiOptionMenuConfig
            {
                JournalDetails = journal.Details,
                PanelWidth = journal.Details.rect.width,
                MaxVisibleRows = 4,
                CloseWindow = () =>
                {
                    _optionMenu.Hide();
                    index.ShowSection(null);
                },
                SearchPlaceholder = "Cultiway.Construction.Search",
                EmptyText = "Cultiway.Construction.Empty",
                CloseText = "Cultiway.Construction.Close",
                LocalizeLabels = true,
                CloseTooltipTitle = "Cultiway.UI.OptionMenu.Action.Close",
                CloseTooltipDescription = "Cultiway.UI.OptionMenu.Tooltip.Close",
            });
    }

    public override void OnNormalEnable()
    {
        if (!listening)
        {
            WanfaPavilionService.Instance.WorldStateClearing += ClearConstructionMenus;
            listening = true;
        }
        index.Open();
    }

    public override void OnNormalDisable()
    {
        ClearConstructionMenus();
        StopListening();
    }

    private void OnDestroy() => StopListening();

    private void StopListening()
    {
        if (!listening) return;
        listening = false;
        WanfaPavilionService.Instance.WorldStateClearing -= ClearConstructionMenus;
    }

    /// <summary>关闭目录，记录当前镜头下实际发生的斗法。</summary>
    private static void RecordPixelFx()
    {
        try
        {
            PixelFxExport.Begin(LocalizedTextManager.getText("Cultiway.PixelFx.Battle"), completed: (path, error) =>
            {
                WorldTip.showNow(error ?? path, false, "top", 5f);
            });
            ScrollWindow.hideAllEvent(false);
        }
        catch (Exception error)
        {
            WorldTip.showNow(error.Message, false, "top", 4f);
        }
    }

    /// <summary>搜索当前世界的构造，并打开所选构造的正式改造入口。</summary>
    private void ShowCreationChoices()
    {
        index.ShowSection("Designs");
        var options = new List<UiOptionMenuOption>
        {
            new() { Label = ShareText("ConstructionLibrary"), IconPath = UiIcons.Favorite, Select = ShowConstructionLibrary }
        };
        foreach (ConstructionEntry entry in ConstructionEditing.Access.List().OrderBy(e => e.Name, StringComparer.Ordinal))
        {
            ConstructionEntry item = entry;
            Actor creator = item.Creator == 0 ? null : World.world.units.get(item.Creator);
            string name = string.IsNullOrEmpty(item.Name) ? LocalizedTextManager.getText("Cultiway.Construction.Unnamed")
                : LMTools.GetOrKey(item.Name);
            string label = creator == null ? name : string.Format(LocalizedTextManager.getText("Cultiway.Construction.ByAuthor"), name, creator.getName());
            options.Add(new UiOptionMenuOption
            {
                Label = label,
                IconPath = UiIcons.Edit,
                Select = () => WindowWanfaConstructionEditor.Open(item.Id,
                    ControllableUnit.isControllingUnit() ? ControllableUnit.getControllableUnit() : null)
            });
        }
        _optionMenu.Show(LocalizedTextManager.getText("Cultiway.Construction.WorldConstructions"), options, true);
    }
}
