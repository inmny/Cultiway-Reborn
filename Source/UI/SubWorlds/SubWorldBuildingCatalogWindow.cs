using System;
using System.Linq;
using Cultiway.Utils.Extension;
using NeoModLoader.api;
using NeoModLoader.General.UI.Window;
using UnityEngine;

namespace Cultiway.UI.SubWorlds;

/// <summary>显示原版建筑资产列表，选中后由小世界地图接手放置。</summary>
public sealed class SubWorldBuildingCatalogWindow : AbstractWindow<SubWorldBuildingCatalogWindow>
{
    public const string Id = "Cultiway.UI.SubWorldBuildingCatalog";
    private static SubWorldBuildingCatalogWindow instance;
    private static Action<string> pendingSelection;
    private UiOptionMenu menu;

    /// <summary>每次打开重新读取原版总表，保留其它模组已登记的项目。</summary>
    internal static void Open(Action<string> select)
    {
        if (!ScrollWindow.windowLoaded(Id)) CreateAndInit(Id);
        pendingSelection = select;
        if (ScrollWindow.isCurrentWindow(Id))
        {
            instance.OnNormalEnable();
            return;
        }
        if (ScrollWindow.isAnimationActive()) ScrollWindow.finishAnimations();
        ScrollWindow.showWindow(Id);
    }

    /// <inheritdoc />
    public override void OnNormalEnable()
    {
        if (pendingSelection == null) return;
        Action<string> select = pendingSelection;
        pendingSelection = null;
        var options = AssetManager.buildings.list.OrderBy(asset => asset.id, StringComparer.Ordinal)
            .Select(asset => new UiOptionMenuOption
            {
                Label = asset.id,
                Groups = new[] { ("Cultiway.Atlas." + asset.building_type).Localize(),
                    string.IsNullOrEmpty(asset.group) ? null : LMTools.GetOrKey(asset.group) },
                Preview = () =>
                {
                    asset.checkSpritesAreLoaded();
                    return asset.building_sprites?.animation_data.FirstOrDefault(a => a?.main is { Length: > 0 })?.main[0];
                },
                SearchText = asset.id,
                Select = () =>
                {
                    Close();
                    select(asset.id);
                }
            }).ToArray();
        menu.Show("Cultiway.SubWorld.Tool.SelectBuilding".Localize(), options, searchable: true);
    }

    /// <summary>换地图时清除建筑选择回调。</summary>
    internal static void CloseIfOpen()
    {
        pendingSelection = null;
        if (instance != null && instance.gameObject.activeInHierarchy) instance.Close();
    }

    /// <inheritdoc />
    protected override void Init()
    {
        instance = this;
        var context = UiWindowContext.Bind(BackgroundTransform);
        UiMapSheet.Management(context, style: UiPresentations.Valley);
        var details = new GameObject("CatalogBody", typeof(RectTransform), typeof(CanvasGroup));
        details.transform.SetParent(BackgroundTransform, false);
        UiLayout.Stretch((RectTransform)details.transform);
        var owner = details.GetComponent<CanvasGroup>();
        menu = new UiOptionMenu(BackgroundTransform, owner, context.ScrollbarTemplate, new UiOptionMenuConfig
        {
            JournalDetails = (RectTransform)details.transform,
            PanelWidth = ((RectTransform)BackgroundTransform).rect.width - 16,
            SearchPlaceholder = "Cultiway.UI.OptionMenu.Placeholder.Search",
            EmptyText = "Cultiway.UI.OptionMenu.State.Empty",
            CloseText = "Cultiway.UI.OptionMenu.Action.Close",
            CloseTooltipTitle = "Cultiway.UI.OptionMenu.Action.Close",
            CloseTooltipDescription = "Cultiway.UI.OptionMenu.Tooltip.Close",
            LocalizeLabels = true,
            CloseWindow = Close
        });
    }

    /// <summary>关闭窗口和菜单。</summary>
    private void Close()
    {
        menu.Clear();
        GetComponent<ScrollWindow>().clickHide();
    }

    /// <summary>原版返回和换页也释放菜单的待选回调。</summary>
    private void OnDisable() => menu?.Clear();
}
