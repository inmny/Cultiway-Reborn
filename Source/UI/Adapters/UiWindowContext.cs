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

    /// <summary>替换本窗口的装饰。原生按钮、动画、提示与历史回调继续工作。</summary>
    internal void ApplyJournalFrame(bool ink = false)
    {
        var window = Background.parent;
        var frame = (RectTransform)Background;
        float center = frame.rect.width / 2;
        frame.GetComponent<Image>().color = Color.clear;
        if (ink)
        {
            // 卷内主标题随内容变化。原版标题继续由本地化与窗口历史持有。
            if (frame.Find("TitleBackground") is Transform header) header.GetComponent<Image>().color = Color.clear;
            Find<Text>(frame, "Title").enabled = false;
        }
        else
        {
            // 原版窄窗只有标题文字，宽窗另有可直接复用的题签底板。
            Image plate = frame.Find("TitleBackground")?.GetComponent<Image>() ??
                          UiJournal.Art(frame, "TitleBackground", 0, 0, 248, 42, UiResources.Plaque);
            Text title = Find<Text>(frame, "Title");
            Replace(plate, UiResources.Plaque);
            UiJournal.Place(plate.rectTransform, center - 124, -28, 248, 42);
            UiJournal.Place(title.rectTransform, center - 52, -18, 104, 23);
            title.alignment = TextAnchor.MiddleCenter;
            title.color = UiTheme.Current.Journal.Gold;
            title.fontSize = UiJournalStyle.Title;
            UiJournal.Fit(title, UiJournalStyle.Caption);
            plate.transform.SetAsLastSibling();
            title.transform.SetAsLastSibling();
        }
        var close = Find<Image>(window, "CloseBackground");
        close.color = Color.clear;
        Replace(Find<Image>(close.transform, "Close Button/Icon"), ink ? UiInk.Folder + "close" : UiResources.Dismiss);
        var back = Find<RectTransform>(window, "BackButtonContainer");
        var arrow = Find<Image>(back, "BackButtonBackground");
        arrow.color = Color.clear;
        Replace(Find<Image>(arrow.transform, "Button/Icon"), ink ? UiInk.Folder + "back" : UiResources.Back);
        var previous = Find<Image>(back, "PreviousWindowIcon");
        Replace(previous, ink ? UiInk.Socket : UiResources.Socket);
        Find<Image>(previous.transform, "Button").color = Color.clear;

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
