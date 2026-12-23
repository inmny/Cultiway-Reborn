using System;
using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.UI;

/// <summary>一次解析代码构建窗口依赖的原版节点，后续控件只使用有类型引用。</summary>
internal sealed class UiWindowContext
{
    private static readonly Vector2 EmptyWindowSize = new(240f, 320f);

    public Transform Background { get; }
    public Transform OriginalScrollView { get; }
    public Transform ScrollbarTemplate { get; }

    private UiWindowContext(Transform background, Transform originalScrollView, Transform scrollbarTemplate)
    {
        Background = background;
        OriginalScrollView = originalScrollView;
        ScrollbarTemplate = scrollbarTemplate;
    }

    public static UiWindowContext Bind(Transform background, bool hideOriginalScrollView = true)
    {
        PositionBackButton(background);
        Transform originalScrollView = background.Find("Scroll View") ??
                                       throw new InvalidOperationException($"窗口 {background.name} 缺少 Scroll View");
        Transform scrollbarTemplate = originalScrollView.Find("Scrollbar Vertical Mask") ??
                                      throw new InvalidOperationException(
                                          $"窗口 {background.name} 的 Scroll View 缺少 Scrollbar Vertical Mask");
        if (hideOriginalScrollView) originalScrollView.gameObject.SetActive(false);
        return new UiWindowContext(background, originalScrollView, scrollbarTemplate);
    }

    /// <summary>第一次装帧前捕获本实例的原版美术，保留点击与原版历史逻辑。</summary>
    private Action restoreFrame;

    /// <summary>读取已打开的游戏窗口。保留滚动区、标题和返回键原始位置。</summary>
    internal static UiWindowContext Inspect(RectTransform frame)
    {
        var scroll = frame.Find("Scroll View");
        var root = frame.parent;
        if (!scroll || !frame.GetComponent<Image>() || !frame.Find("Title")?.GetComponent<Text>() ||
            !root.Find("CloseBackground")?.GetComponent<Image>() ||
            !root.Find("CloseBackground/Close Button/Icon")?.GetComponent<Image>() ||
            !root.Find("BackButtonContainer/BackButtonBackground")?.GetComponent<Image>() ||
            !root.Find("BackButtonContainer/BackButtonBackground/Button/Icon")?.GetComponent<Image>() ||
            !root.Find("BackButtonContainer/PreviousWindowIcon")?.GetComponent<Image>() ||
            !root.Find("BackButtonContainer/PreviousWindowIcon/Button")?.GetComponent<Image>()) return null;
        return new UiWindowContext(frame, scroll, scroll.Find("Scrollbar Vertical Mask"));
    }

    private void Remember(Image image)
    {
        var color = image.color;
        var sprite = image.sprite;
        var type = image.type;
        var position = image.rectTransform.anchoredPosition;
        restoreFrame += () =>
        {
            image.color = color;
            image.sprite = sprite;
            image.type = type;
            image.rectTransform.anchoredPosition = position;
        };
    }

    /// <summary>替换本窗口的装饰。原生按钮、动画、提示与历史回调继续工作。</summary>
    internal void ApplyJournalFrame(bool showTitle, UiSkin skin = null)
    {
        var window = Background.parent;
        var frame = (RectTransform)Background;
        var title = Find<Text>(frame, "Title");
        var plate = frame.Find("TitleBackground")?.GetComponent<Image>();
        var close = Find<Image>(window, "CloseBackground");
        var back = Find<RectTransform>(window, "BackButtonContainer");
        var arrow = Find<Image>(back, "BackButtonBackground");
        var previous = Find<Image>(back, "PreviousWindowIcon");
        var closeIcon = Find<Image>(close.transform, "Close Button/Icon");
        var backIcon = Find<Image>(arrow.transform, "Button/Icon");
        var button = Find<Image>(previous.transform, "Button");
        var backdrop = frame.GetComponent<Image>();
        if (restoreFrame == null)
        {
            foreach (var image in new[] { backdrop, close, closeIcon, arrow, backIcon, previous, button }) Remember(image);
            int originalOrder = back.GetSiblingIndex();
            int titleOrder = title.transform.GetSiblingIndex();
            var rect = title.rectTransform;
            var anchorMin = rect.anchorMin;
            var anchorMax = rect.anchorMax;
            var position = rect.anchoredPosition;
            var size = rect.sizeDelta;
            var color = title.color;
            var fontSize = title.fontSize;
            var alignment = title.alignment;
            var minSize = title.resizeTextMinSize;
            var maxSize = title.resizeTextMaxSize;
            var fit = title.resizeTextForBestFit;
            restoreFrame += () =>
            {
                back.SetSiblingIndex(originalOrder);
                title.transform.SetSiblingIndex(titleOrder);
                rect.anchorMin = anchorMin;
                rect.anchorMax = anchorMax;
                rect.sizeDelta = size;
                rect.anchoredPosition = position;
                title.color = color;
                title.fontSize = fontSize;
                title.alignment = alignment;
                title.resizeTextMinSize = minSize;
                title.resizeTextMaxSize = maxSize;
                title.resizeTextForBestFit = fit;
            };
        }
        if (skin?.Native == true)
        {
            restoreFrame();
            title.enabled = showTitle;
            if (plate != null) plate.enabled = false;
            return;
        }
        string Part(string path) => skin?.Surface(path) ?? path;
        float center = frame.rect.width / 2;
        backdrop.color = Color.clear;
        title.enabled = showTitle;
        if (plate != null) plate.enabled = showTitle;
        if (showTitle)
        {
            float width = Mathf.Min(190, frame.rect.width - 76);
            plate ??= UiJournal.Block(frame, "TitleBackground", 0, 0, width, 28, Color.white);
            UiJournal.Slice(plate, frame.GetComponent<UiInkVolume>() ? UiInk.Pine : Part(UiInk.Pine));
            UiJournal.Place(plate.rectTransform, center - width / 2, -16, width, 28);
            UiJournal.Place(title.rectTransform, center - width / 2 + 9, -14, width - 18, 23);
            title.alignment = TextAnchor.MiddleCenter;
            title.color = UiTheme.Current.Journal.Ivory;
            title.fontSize = UiJournalStyle.Title;
            UiJournal.Fit(title, UiJournalStyle.Caption);
            plate.transform.SetAsLastSibling();
            title.transform.SetAsLastSibling();
        }
        close.color = arrow.color = button.color = Color.clear;
        Replace(closeIcon, Part(UiInk.Folder + "close"));
        Replace(backIcon, Part(UiInk.Folder + "back"));
        Replace(previous, Part(UiInk.Socket));

        var point = frame.InverseTransformPoint(close.rectTransform.TransformPoint(close.rectTransform.rect.center));
        point.x = -point.x;
        MoveCenter(arrow.rectTransform, frame.TransformPoint(point));
        MoveCenter(previous.rectTransform, frame.TransformPoint(point + Vector3.right * 27));
        back.SetAsLastSibling();
    }

    /// <summary>定位缺失时指出原版节点，便于游戏更新后排查。</summary>
    private static T Find<T>(Transform root, string path) where T : Component =>
        root.Find(path)?.GetComponent<T>() ??
        throw new InvalidOperationException($"窗口 {root.name} 缺少 {path} 上的 {typeof(T).Name}");

    /// <summary>保留图像的交互设置，改用独立像素图。</summary>
    private static void Replace(Image image, string path)
    {
        image.type = Image.Type.Simple;
        image.sprite = UiResources.GetSprite(path);
        image.color = Color.white;
    }

    /// <summary>原版锚点各异，移动中心时保留原有轴心与尺寸。</summary>
    private static void MoveCenter(RectTransform target, Vector3 center) =>
        target.position += center - target.TransformPoint(target.rect.center);

    /// <summary>按原版 empty prefab 的基准尺寸，使宽窗口的返回按钮保持原有左上角边距。</summary>
    public static void PositionBackButton(Transform background)
    {
        RectTransform backgroundRect = (RectTransform)background;
        RectTransform backButton = background.parent.Find("BackButtonContainer") as RectTransform ??
                                   throw new InvalidOperationException(
                                       $"窗口 {background.parent.name} 缺少 BackButtonContainer");
        Vector2 position = backButton.anchoredPosition;
        position.x = (EmptyWindowSize.x - backgroundRect.sizeDelta.x) * 0.5f;
        position.y = (backgroundRect.sizeDelta.y - EmptyWindowSize.y) * 0.5f;
        backButton.anchoredPosition = position;
    }
}
