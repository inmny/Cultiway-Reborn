using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Cultiway.Utils.Extension;

namespace Cultiway.UI;

/// <summary>管理 HUD 与地图工具等非独立窗口界面的全局画风。</summary>
public sealed class WindowGlobalUiSettings : TabbedWindow
{
    public const string WindowId = "Cultiway.UI.WindowGlobalUiSettings";
    private const float ContentWidth = 214f;
    private const float InnerWidth = ContentWidth - 14f;

    private static readonly IUiTabbedPage[] Pages = [new SurfacePage()];

    internal static void Init()
    {
        UiTabbedWindowAdapter.Create<WindowGlobalUiSettings>(new UiTabbedWindowOptions(
            WindowId,
            "Cultiway.UI.WindowGlobalUiSettings Title",
            "../../cultiway/icons/iconTab",
            "全局界面配置窗口")
        {
            ContentWidth = ContentWidth,
            HideHeader = true,
        }, Pages);
    }

    private sealed class SurfacePage : IUiTabbedPage
    {
        private Button hud, map;

        public string Id => "surfaces";
        public string TitleKey => "Cultiway.UI.WindowGlobalUiSettings.Tab.Surfaces";
        public string DescriptionKey => "Cultiway.UI.WindowGlobalUiSettings.Tab.Surfaces Description";
        public string IconPath => "cultiway/icons/iconTab";

        public Transform CreateContent(Transform parent, Transform titleTemplate, float width)
        {
            GameObject root = new("content_global_ui_surfaces", typeof(RectTransform), typeof(VerticalLayoutGroup),
                typeof(LayoutElement), typeof(ContentSizeFitter));
            root.transform.SetParent(parent, false);
            UiLayout.SetWidth(root.transform, width);
            var layout = root.GetComponent<VerticalLayoutGroup>();
            layout.spacing = UiTheme.Current.Metrics.SpacingSm;
            layout.padding = new RectOffset(7, 7, 6, 6);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            root.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            Transform title = Object.Instantiate(titleTemplate.gameObject, root.transform, false).transform;
            title.name = "GlobalUiTitle";
            title.GetComponentInChildren<LocalizedText>(true)?.setKeyAndUpdate(TitleKey);
            UiLayout.SetWidth(title, InnerWidth, false);

            Text description = UiElements.CreateText(root.transform, "Description",
                DescriptionKey.Localize(), InnerWidth, 32f, 6, TextAnchor.UpperLeft);
            description.color = UiTheme.Current.Ink.Muted;

            hud = AddRow(root.transform, "Hud", "Cultiway.UI.WindowGlobalUiSettings.Hud");
            map = AddRow(root.transform, "MapTool", "Cultiway.UI.WindowGlobalUiSettings.MapTool");
            Button reset = UiElements.CreateButton(root.transform, "Reset", "Cultiway.Style.Reset".Localize(),
                InnerWidth, 24f, () =>
                {
                    UiGlobalSurfaceSettings.Set(UiGlobalSurface.Hud, -1);
                    UiGlobalSurfaceSettings.Set(UiGlobalSurface.MapTool, -1);
                    Refresh();
                });
            reset.GetComponentInChildren<Text>().resizeTextForBestFit = true;
            Refresh();
            root.SetActive(false);
            return root.transform;
        }

        private Button AddRow(Transform parent, string name, string labelKey)
        {
            GameObject row = UiLayout.Create(parent, name, true, InnerWidth, 25f,
                UiTheme.Current.Metrics.SpacingSm, TextAnchor.MiddleLeft);
            Text label = UiElements.CreateText(row.transform, "Label", labelKey.Localize(), 74f, 24f, 6,
                TextAnchor.MiddleLeft, FontStyle.Bold);
            label.color = UiTheme.Current.Ink.Gold;
            Button button = UiElements.CreateButton(row.transform, "Value", string.Empty, InnerWidth - 78f, 24f,
                () =>
                {
                    UiGlobalSurfaceSettings.Cycle(name == "Hud" ? UiGlobalSurface.Hud : UiGlobalSurface.MapTool);
                    Refresh();
                });
            return button;
        }

        private void Refresh()
        {
            if (hud == null || map == null) return;
            UiElements.SetButtonLabel(hud, UiGlobalSurfaceSettings.Describe(UiGlobalSurfaceSettings.HudIndex));
            UiElements.SetButtonLabel(map, UiGlobalSurfaceSettings.Describe(UiGlobalSurfaceSettings.MapToolIndex));
        }
    }
}
