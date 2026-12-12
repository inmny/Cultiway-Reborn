using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static Cultiway.UI.UiJournalStyle;

namespace Cultiway.UI;

/// <summary>让池化列表在首次创建时辨认所属窗口的样式。</summary>
internal sealed class UiJournalScope : MonoBehaviour { }

/// <summary>卷册布局和可独立使用的图文控件。</summary>
internal sealed class UiJournal
{
    /// <summary>当前主题统一管理所有窗口色彩。</summary>
    internal static UiJournalStyle Style => UiTheme.Current.Journal;
    /// <summary>左侧导航、中央展示与详情插槽，坐标从各栏左上角起算。</summary>
    public readonly RectTransform Navigation, Stage, Details;

    /// <summary>按实际窗口尺寸分配中间的展示宽度。</summary>
    /// <param name="background">原版宽窗口背景。</param>
    public UiJournal(Transform background)
    {
        var size = ((RectTransform)background).rect.size;
        float w = size.x, h = size.y;
        var shell = Block(background, "Journal", 2, 2, w - 4, h - 4, Style.Ink).rectTransform;
        shell.gameObject.AddComponent<UiJournalScope>();
        Trim(shell, w - 4, h - 4, Style.Bronze);
        float inner = h - 2 * Margin;
        Navigation = Block(shell, "Navigation", Margin - 2, Margin - 2, RailWidth, inner, Style.Rail).rectTransform;
        float stageWidth = w - 2 * (Margin + Gap) - RailWidth - DetailWidth;
        Stage = Block(shell, "Stage", Margin - 2 + RailWidth + Gap, Margin - 2, stageWidth, inner, Style.Rail).rectTransform;
        Details = Block(shell, "Details", w - 2 - Margin - DetailWidth, Margin - 2, DetailWidth, inner, Style.Paper).rectTransform;
        Trim(Navigation, RailWidth, inner, Style.Divider);
        Trim(Details, DetailWidth, inner, Style.Divider);
    }

    /// <summary>统一使用左上角坐标，避免随父节点锚点漂移。</summary>
    internal static void Place(RectTransform target, float x, float y, float width, float height)
    {
        target.anchorMin = target.anchorMax = new Vector2(0, 1);
        target.pivot = new Vector2(.5f, .5f);
        target.sizeDelta = new Vector2(width, height);
        target.anchoredPosition = new Vector2(x + width / 2, -y - height / 2);
    }

    /// <summary>面板、分隔线、图像使用相同的布局基准。装饰不接收输入。</summary>
    internal static Image Block(Transform host, string name, float x, float y, float w, float h, Color color)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(host, false);
        Place(image.rectTransform, x, y, w, h);
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    /// <summary>单行标题会为长名字留出缩放余量。</summary>
    internal static Text Label(Transform host, string name, float x, float y, float w, float h,
        int size, Color color, TextAnchor align = TextAnchor.MiddleLeft)
    {
        var text = UiElements.CreateText(host, name, "", w, h, size, align, size >= Body ? FontStyle.Bold : FontStyle.Normal);
        Place(text.rectTransform, x, y, w, h);
        text.color = color;
        text.raycastTarget = false;
        Fit(text, 7);
        return text;
    }

    /// <summary>长文字在给定区间内缩放，保留布局分配的宽度。</summary>
    internal static void Fit(Text text, int minimum)
    {
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = Mathf.Min(minimum, text.fontSize);
        text.resizeTextMaxSize = text.fontSize;
    }

    /// <summary>四边细铜线与错落的像素包角。</summary>
    internal static void Trim(RectTransform host, float w, float h, Color color)
    {
        foreach (bool far in new[] { false, true })
        {
            float x = far ? w - 2 : 1, y = far ? h - 2 : 1;
            Block(host, "Edge", 4, y, w - 8, 1, color);
            Block(host, "Edge", x, 4, 1, h - 8, color);
            foreach (bool bottom in new[] { false, true })
            {
                float cy = bottom ? h - 4 : 2;
                Block(host, "Corner", far ? w - 10 : 2, cy, 8, 2, Style.Bronze);
                Block(host, "Corner", far ? w - 4 : 2, bottom ? h - 10 : 2, 2, 8, Style.Bronze);
                Block(host, "Stud", far ? w - 7 : 5, bottom ? h - 7 : 5, 2, 2, Style.Gold);
            }
        }
    }

    /// <summary>带中央金菱的章节分隔线。</summary>
    internal static void Rule(Transform parent, float x, float y, float width)
    {
        Block(parent, "Rule", x, y, width, 1, Style.Divider);
        Block(parent, "Seal", x + width / 2 - 2, y - 1.5f, 4, 4, Style.Bronze).transform.localRotation =
            Quaternion.Euler(0, 0, 45);
    }

    /// <summary>导航、标签与概览快捷入口共用点击和焦点反馈。</summary>
    internal static Button Action(Image image, UnityAction onClick)
    {
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.highlightedColor = new Color(1.32f, 1.32f, 1.32f);
        colors.pressedColor = Style.Muted;
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color(.65f, .65f, .65f);
        colors.fadeDuration = .08f;
        button.colors = colors;
        button.onClick.AddListener(onClick);
        return button;
    }

    /// <summary>共用主导航与页签，选中时同时改变文字、底色和金边。</summary>
    internal sealed class Tab
    {
        internal readonly Button Button;
        internal readonly Text Text;
        private readonly Image surface, marker, symbol;

        public Tab(Transform host, string name, float x, float y, float w, float h, string icon, UnityAction click)
        {
            surface = Block(host, name, x, y, w, h, Style.Rail);
            Button = Action(surface, click);
            marker = Block(surface.transform, "Focus", 0, 2, 2, h - 4, Style.Gold);
            if (icon != null)
            {
                symbol = Block(surface.transform, "Symbol", 7, (h - 17) / 2, 17, 17, Color.white);
                symbol.sprite = UiResources.GetSprite(icon);
                symbol.preserveAspect = true;
                symbol.enabled = symbol.sprite != null;
            }
            float inset = symbol == null ? 4 : 29;
            Text = Label(surface.transform, "Label", inset, 0, w - inset - 4, h, symbol == null ? Caption : Body,
                Style.Ivory, symbol == null ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft);
        }

        /// <summary>空分组保留位置，但不允许打开空白内容。</summary>
        internal void Select(bool selected, bool available = true)
        {
            marker.enabled = selected;
            surface.color = selected ? Style.Selected : Style.Rail;
            Text.color = selected ? Style.Gold : available ? Style.Ivory : Style.Divider;
            Button.interactable = available;
            if (symbol != null) symbol.color = available ? Color.white : new Color(1, 1, 1, .3f);
        }
    }
}
