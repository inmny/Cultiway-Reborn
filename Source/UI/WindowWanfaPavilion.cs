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
    public static readonly Vector2 WindowSize = UiInk.Size(UiVolume.Rehearsal);
    private UiOptionMenu _optionMenu;
    private bool listening;
    private SpellIndex index;
    /// <summary>从人物志跳转只传本次要看的编号，不携带人物或战斗对象。</summary>
    private static string pending;
    private static bool pendingTechnique;

    /// <summary>打开当前世界的基础术、战技或自创术所在页。</summary>
    internal static void Visit(string id, bool technique)
    {
        if (ScrollWindow.isAnimationActive()) return;
        pending = id;
        pendingTechnique = technique;
        ScrollWindow.showWindow(Id);
    }

    protected override void Init()
    {
        UiWindowContext context = UiWindowContext.Bind(BackgroundTransform);
        UiWideWindowFit.Attach(BackgroundTransform);
        var journal = new UiJournal(context, UiVolume.Rehearsal);
        index = new SpellIndex(journal, ShowCreationChoices, ShowConstructionLibrary, RecordPixelFx);
        _optionMenu = journal.Menu(context, () =>
        {
            _optionMenu.Hide();
            index.ShowSection(null);
        });
    }

    public override void OnNormalEnable()
    {
        if (!listening)
        {
            WanfaPavilionService.Instance.WorldStateClearing += ClearConstructionMenus;
            listening = true;
        }
        index.Open(pending, pendingTechnique);
        pending = null;
    }

    public override void OnNormalDisable()
    {
        _optionMenu.Clear();
        index.Clear();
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
                Groups = creator == null ? null : new[] { creator.getName() },
                IconPath = UiIcons.Edit,
                Select = () => WindowWanfaConstructionEditor.Open(item.Id,
                    ControllableUnit.isControllingUnit() ? ControllableUnit.getControllableUnit() : null)
            });
        }
        _optionMenu.Show(LocalizedTextManager.getText("Cultiway.Construction.WorldConstructions"), options, true);
    }
}
