using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.UI;

/// <summary>将模组克隆的原版名册和详情嵌入线装册，保留原版的排序、收藏、统计与分页。</summary>
internal static class UiNativeBook
{
    /// <summary>原版动态统计以浅字、国色和旗色标识归属，统一在松墨内页展示。</summary>
    internal static void Bind(Transform window, bool list)
    {
        var context = UiWindowContext.Bind(window.Find("Background"), hideOriginalScrollView: false);
        UiMapSheet.Management(context, list);
        var frame = (RectTransform)context.Background;
        var inset = UiJournal.Art(frame, "Ledger", 11, 9, frame.rect.width - 18, frame.rect.height - 19, UiInk.Pine);
        inset.transform.SetSiblingIndex(1);
        if (!list && frame.Find("NameInputElement")?.GetComponent<Image>() is { } name)
            UiJournal.Slice(name, UiInk.Pine);
        if (list) Landscape(context.OriginalScrollView.Find("Viewport/Header/Illustration Background/Mask Illustration/Art Main"));
        Decorate(context, true);
    }

    /// <summary>图鉴的卷首截取现有山水的一角，保持原蒙版和图像层级。</summary>
    private static void Landscape(Transform art)
    {
        if (art == null) return;
        art.GetComponent<Image>().enabled = false;
        var crop = UiJournal.Block(art, "Landscape", 0, 0, 0, 0, Color.clear).rectTransform;
        UiLayout.Stretch(crop);
        crop.gameObject.AddComponent<RectMask2D>();
        UiJournal.Art(crop, "Sky", -74, -91, 428, 270, UiInk.Folder + "spells_sky");
    }

    /// <summary>书签和排序钮读原版的切换信号。只改变当前实例的显示图，原版静态资源由原版持有。</summary>
    internal static void Decorate(UiWindowContext context, bool dark)
    {
        var scroll = context.OriginalScrollView;
        if (scroll.Find("Viewport/Header")?.GetComponent<Image>() is { } header)
            UiJournal.Slice(header, dark ? UiInk.Pine : UiInk.Inset);
        if (context.Background.Find("Scrollgradient")?.GetComponent<Image>() is { } gradient)
            gradient.enabled = false;
        foreach (var image in context.Background.parent.GetComponentsInChildren<Image>(true))
        {
            switch (image.sprite?.name)
            {
                case "tab_button_vertical":
                case "tab_button_vertical_selected":
                case "tab_button_vertical_right":
                case "tab_button_sort":
                case "tab_button_sort_selected":
                    Track(image);
                    break;
                case "background_tab_content":
                    UiJournal.Slice(image, UiInk.Row);
                    break;
            }
        }
        if (context.ScrollbarTemplate.GetComponentInChildren<Scrollbar>(true) is { } bar)
        {
            var rail = (RectTransform)bar.transform.Find("Background");
            rail.anchorMin = new Vector2(.5f, 0);
            rail.anchorMax = new Vector2(.5f, 1);
            UiScrollPane.StyleJournalScrollbar(bar, rail);
        }
    }

    /// <summary>原按钮替换底图时同步朱签，避免逐帧扫描所有页签。</summary>
    private static void Track(Image image)
    {
        var normal = UiResources.GetSprite(UiInk.Button);
        var selected = UiResources.GetSprite(UiInk.Red);
        void Refresh()
        {
            bool active = image.sprite?.name is "tab_button_vertical_selected" or "tab_button_sort_selected";
            var next = active ? selected : normal;
            if (image.overrideSprite != next) image.overrideSprite = next;
        }
        image.type = Image.Type.Sliced;
        image.RegisterDirtyVerticesCallback(Refresh);
        Refresh();
    }
}
