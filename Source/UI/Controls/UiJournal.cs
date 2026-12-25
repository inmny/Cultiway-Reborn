using System.Linq;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static Cultiway.UI.UiJournalStyle;

namespace Cultiway.UI;

/// <summary>让池化列表在首次创建时辨认所属窗口的样式。</summary>
internal sealed class UiJournalScope : MonoBehaviour
{
    internal System.Func<System.Action> Capture;
}

/// <summary>参数区的实时输入框和弹出的编辑选项沿用卷册外观。</summary>
internal sealed class UiJournalEditScope : MonoBehaviour { }

/// <summary>卷册布局和可独立使用的图文控件。</summary>
internal sealed class UiJournal
{
    /// <summary>当前主题统一管理所有窗口色彩。</summary>
    internal static UiJournalStyle Style => UiTheme.Current.Journal;
    /// <summary>左侧导航、中央展示与详情插槽，坐标从各栏左上角起算。</summary>
    public readonly RectTransform Navigation, Stage, Details;

    /// <summary>全幅页面与目录共用画心，保留卷轴和底签。</summary>
    internal readonly RectTransform Spread;
    /// <summary>全幅时收起左右栏，避免隐藏的按钮接收输入。</summary>
    internal void ShowSpread(bool open)
    {
        Spread.gameObject.SetActive(open);
        Stage.gameObject.SetActive(!open);
        Details.gameObject.SetActive(!open);
    }

    /// <summary>窗口的内容模式供演武和目录选择交互方式，外观可以单独替换。</summary>
    internal UiVolume? Volume { get; }
    internal readonly UiInkVolume Document;
    private readonly UiPresentation defaults;

    internal UiJournal(UiWindowContext context, UiVolume volume, UiPresentation style = default, UiFamily? family = null)
        : this(context, style.Over(UiPresentations.Default(volume)), false, family ?? (volume == UiVolume.Portrait ? UiFamily.Portrait : UiFamily.Catalog)) => Volume = volume;

    internal UiJournal(UiWindowContext context, float editorWidth, UiPresentation style)
        : this(context, new UiPresentation(UiPageLayout.Editor(((RectTransform)context.Background).rect.size,
            editorWidth)).Over(style).Over(UiPresentations.Valley), true, UiFamily.Workshop) { }

    internal UiJournal(UiWindowContext context, UiPresentation presentation, bool title, UiFamily family)
    {
        defaults = presentation;
        Document = UiInkVolume.Open(context, presentation, title, family);
        var paper = Document.Paper;
        var layout = Document.Current.Layout;
        if (layout.Navigation.HasValue)
            Navigation = layout.Spread.HasValue
                ? Art(paper, "Navigation", 0, 0, 0, 0, UiInk.Folder + "silk").rectTransform
                : Block(paper, "Navigation", 0, 0, 0, 0, Color.clear).rectTransform;
        if (layout.Spread.HasValue)
        {
            Spread = Block(paper, "Spread", 0, 0, 0, 0, Color.clear).rectTransform;
            Spread.gameObject.AddComponent<RectMask2D>();
            Art(Spread, "Paper", 0, 0, paper.rect.width, paper.rect.height, UiInk.Folder + "actor_paper").raycastTarget = true;
            Spread.gameObject.SetActive(false);
        }
        Stage = Block(paper, "Stage", 0, 0, 0, 0, Color.clear).rectTransform;
        Details = Block(paper, "Details", 0, 0, 0, 0, Color.clear).rectTransform;
        Document.Arrange += Arrange;
        Arrange(layout);
    }

    internal void Apply(UiPresentation style) => Document.Apply(style.Over(defaults));

    private void Arrange(UiPageLayout layout)
    {
        Set(Navigation, layout.Navigation);
        Set(Spread, layout.Spread);
        Set(Stage, layout.Stage);
        Set(Details, layout.Details);

        static void Set(RectTransform target, Rect? slot)
        {
            if (target != null && slot is Rect r) Place(target, r.x, r.y, r.width, r.height);
        }
    }

    /// <summary>窗口仅提供阅读位置，跨窗时机交给原版历史。</summary>
    internal void Remember(System.Func<System.Action> capture) => Stage.parent.GetComponent<UiJournalScope>().Capture = capture;

    internal CanvasGroup Canvas => Stage.parent.TryGetComponent<CanvasGroup>(out var group)
        ? group : Stage.parent.gameObject.AddComponent<CanvasGroup>();

    /// <summary>六枚主签避开原版返回按钮。</summary>
    internal Tab Link(int index, string id, string icon, UnityAction select)
    {
        if (index < 4) return new Tab(Navigation, id, 2 + index * 63, 4, 61, 25, null, select);
        return new Tab(Navigation, id, 2 + (index - 4) * 84, 300, 81, 25, icon, select);
    }

    /// <summary>用同一套题签和右栏位置展示分类、排序与物品命令。</summary>
    internal UiOptionMenu Menu(UiWindowContext context, UnityAction close = null, int searchThreshold = 10, RectTransform slot = null) =>
        new(context.Background, Canvas, context.ScrollbarTemplate,
            new UiOptionMenuConfig
            {
                SearchThreshold = searchThreshold, JournalDetails = slot ?? Details, PanelWidth = Details.rect.width, MaxVisibleRows = 4,
                SearchPlaceholder = "Cultiway.Construction.Search", EmptyText = "Cultiway.Construction.Empty",
                CloseText = "Cultiway.Construction.Close", LocalizeLabels = true, CloseWindow = close,
                CloseTooltipTitle = "Cultiway.UI.OptionMenu.Action.Close",
                CloseTooltipDescription = "Cultiway.UI.OptionMenu.Tooltip.Close"
            });

    /// <summary>题材插画和界面配件共用定位，图像不接管鼠标。</summary>
    internal static Image Art(Transform host, string name, float x, float y, float w, float h, string path)
    {
        var art = Block(host, name, x, y, w, h, Color.white);
        UiPaperArt.Bind(art, path);
        art.enabled = art.sprite != null;
        if (art.hasBorder) art.type = Image.Type.Sliced;
        return art;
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
        text.color = UiInk.OnPaper(host) ? Style.OnPaper(color) : color;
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

    /// <summary>按真实字宽排短文。先尝试略收右边距，避开孤立的标点，再考虑缩小字号。</summary>
    internal static void FitParagraph(Text body, int width, int fontSize, bool paragraph)
    {
        var area = body.rectTransform;
        body.resizeTextForBestFit = !paragraph;
        body.fontSize = fontSize;
        area.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        if (!paragraph) return;
        // Unity 的整词缩放常把连续的中文压到最小字号。沿用原版折行，只检查折行处。
        int fallback = 0;
        for (int size = fontSize; size >= 7; size--)
        {
            body.fontSize = size;
            for (int inset = 0; inset <= 2 * size; inset += size)
            {
                area.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width - inset);
                if (body.preferredHeight > area.rect.height) break;
                if (!Core.Language.Words.Current.Chinese || !body.cachedTextGeneratorForLayout.lines.Any(line =>
                    line.startCharIdx > 0 && line.startCharIdx < body.text.Length &&
                    "，。；、：！？）》」』”’".Contains(body.text[line.startCharIdx]))) return;
                if (fallback == 0) fallback = size;
            }
            if (fallback > size) break;
        }
        area.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        body.fontSize = System.Math.Max(7, fallback);
    }

    /// <summary>玉钉居中，两端的金线渐隐。</summary>
    internal static void Rule(Transform parent, float x, float y, float width)
    {
        Art(parent, "Rule", x, y - 4, width, 9, UiResources.Rule);
        if (UiInk.OnPaper(parent)) Art(parent, "Stud", x + Mathf.Floor(width / 2) - 4, y - 4, 9, 9, UiInk.Gem);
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
        colors.disabledColor = UiInk.OnPaper(image.transform) ? new Color(.84f, .84f, .84f, .72f) : new Color(.65f, .65f, .65f);
        colors.fadeDuration = .08f;
        button.colors = colors;
        if (onClick != null) button.onClick.AddListener(onClick);
        return button;
    }

    internal static void SetTabSurface(Image image, bool selected) =>
        SetButton(image, selected, UiResources.Rest);

    internal static void SetRowSurface(Image image, bool selected) =>
        Slice(image, selected ? UiResources.LitLeaf : UiResources.Leaf);

    internal static void SetKeySurface(Image image, bool selected) =>
        SetButton(image, selected, UiResources.Key);

    /// <summary>复用按键时同步切换底色和题字，保留图标及内嵌的业务内容。</summary>
    private static void SetButton(Image image, bool selected, string normal)
    {
        Slice(image, selected ? UiResources.Chosen : normal);
        if (!UiInk.OnPaper(image.transform)) return;
        var caption = image.transform.Find("Text") ?? image.transform.Find("Label");
        if (caption != null && caption.TryGetComponent<Text>(out var label))
            label.color = selected ? Style.Ivory : UiTheme.Current.Ink.Ivory;
    }

    /// <summary>原版模板可能持有覆盖图。改用卷册图件时一并归还，端饰由图件边界保护。</summary>
    internal static void Slice(Image image, string path)
    {
        image.overrideSprite = null;
        UiPaperArt.Bind(image, path);
        image.type = Image.Type.Sliced;
        image.color = Color.white;
    }

    internal static void StyleSearch(InputField search)
    {
        Slice(search.GetComponent<Image>(), search.TryGetComponent<UiSearchFace>(out _) ? UiInk.Search : UiResources.Inkwell);
        search.targetGraphic = search.GetComponent<Image>();
        var colors = UiInk.OnPaper(search.transform) ? UiTheme.Current.Ink : Style;
        search.textComponent.color = colors.Ivory;
        search.placeholder.color = colors.Muted;
    }

    /// <summary>具有图标、名称和一行摘要的可复用卷册条目。</summary>
    internal sealed class Entry
    {
        private readonly Image icon;
        private readonly Text title, state;
        private readonly Button button;
        private readonly UiBoundPress press;

        internal Entry(Transform host, string id, float height = 46, bool timeline = false)
        {
            var row = Block(host, id, 0, 0, 236, height, Color.clear);
            if (!timeline) SetRowSurface(row, false);
            button = Action(row, null);
            press = button.gameObject.AddComponent<UiBoundPress>();
            if (timeline)
            {
                var pin = Block(row.transform, "YearMark", 9, 19, 7, 7, Style.Gold);
                pin.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
                Block(pin.transform, "Jade", 1, 1, 5, 5, Style.Selected);
                icon = Block(row.transform, "Item", 28, 8, 28, 28, Color.white);
                icon.preserveAspect = true;
                title = Label(row.transform, "Name", 64, 2, 170, 21, Body, Style.Ivory);
                state = Label(row.transform, "State", 64, 23, 170, 17, Caption, Style.Gold);
                return;
            }
            Art(row.transform, "Socket", 6, 2, 42, 42, UiResources.Socket);
            icon = Block(row.transform, "Item", 11, 7, 32, 32, Color.white);
            icon.preserveAspect = true;
            title = Label(row.transform, "Name", 51, 3, 177, 20, Body, Style.Gold);
            state = Label(row.transform, "State", 51, 24, 177, 17, Caption, Style.Jade);
        }

        /// <summary>在原有年标旁用墨迹标出正在阅读的事实。</summary>
        internal void Highlight(bool selected)
        {
            var image = button.image;
            Slice(image, UiInk.Row);
            if (!selected) image.color = Color.clear;
            title.color = selected ? Style.Ivory : UiTheme.Current.Ink.Ivory;
            state.color = selected ? Style.Gold : UiTheme.Current.Ink.Muted;
        }

        internal void Bind(Sprite sprite, string name, string summary, UnityAction select)
        {
            press.Bind(select);
            button.gameObject.SetActive(true);
            icon.sprite = sprite;
            title.text = name;
            state.text = summary;
            button.onClick.RemoveAllListeners();
            button.interactable = select != null;
            if (select != null) button.onClick.AddListener(select);
        }

        internal void Clear()
        {
            press.Bind(null);
            button.onClick.RemoveAllListeners();
            icon.sprite = null;
            button.gameObject.SetActive(false);
        }
    }

    /// <summary>共用主导航与页签，选中时同时改变文字、底色和金边。</summary>
    internal sealed class Tab
    {
        internal readonly Button Button;
        internal readonly Text Text;
        private readonly Image surface, symbol;
        /// <summary>选中态朱底白字，普通态浅底墨字。</summary>
        private readonly bool paper;
        private UiTabFace face;
        private bool upright, active;

        internal void SetVertical(bool vertical)
        {
            upright = vertical;
            Select(active, Button.interactable);
        }

        public Tab(Transform host, string name, float x, float y, float w, float h, string icon, UnityAction click)
        {
            surface = Art(host, name, x, y, w, h, UiResources.Rest);
            var rest = UiResources.GetSprite(UiInk.OnPaper(host) ? UiInk.Button : UiResources.Rest);
            paper = UiInk.OnPaper(host);
            var chosen = UiResources.GetSprite(paper ? UiInk.Red : UiResources.Chosen);
            Button = Action(surface, click);
            // 按两种状态中较宽的端饰留白，切换选中项时文字位置稳定。
            float left = Mathf.Max(rest.border.x, chosen.border.x) / surface.pixelsPerUnit;
            float right = Mathf.Max(rest.border.z, chosen.border.z) / surface.pixelsPerUnit;
            if (icon != null)
            {
                symbol = Art(surface.transform, "Symbol", left, (h - 17) / 2, 17, 17, icon);
                symbol.preserveAspect = true;
                left += 19;
            }
            Text = Label(surface.transform, "Label", left, 0, w - left - right, h, icon == null ? Caption : Body,
                Style.Ivory, icon == null ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft);
            var label = Text.rectTransform;
            label.anchorMin = Vector2.zero;
            label.anchorMax = Vector2.one;
            label.offsetMin = new Vector2(left, 0);
            label.offsetMax = new Vector2(-right, 0);
            if (paper) Text.color = UiTheme.Current.Ink.Ivory;
        }

        /// <summary>复用同一处图标槽，避免换签改变文字起点。</summary>
        internal void SetIcon(string path, int size = 17)
        {
            symbol.sprite = UiResources.GetSprite(path);
            symbol.rectTransform.sizeDelta = new Vector2(size, size);
        }

        /// <summary>空分组保留位置，但不允许打开空白内容。</summary>
        internal void Select(bool selected, bool available = true)
        {
            active = selected;
            Slice(surface, selected ? UiResources.Chosen : UiResources.Rest);
            Text.color = selected ? Style.Gold : available ? Style.Ivory : Style.Divider;
            if (paper) Text.color = selected ? Style.Ivory : available ? UiTheme.Current.Ink.Ivory : UiTheme.Current.Ink.Muted;
            Button.interactable = available;
            if (symbol != null) symbol.color = available ? Color.white : new Color(1, 1, 1, .3f);
            if (!paper) return;
            face ??= surface.gameObject.AddComponent<UiTabFace>();
            face.Bind(surface, symbol, Text, selected, upright);
        }
    }
}
