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

    /// <summary>按当前卷面布置展示区。物品详情和演武仍与普通卷册共用插槽。</summary>
    internal UiJournal(UiWindowContext context, UiVolume volume)
    {
        var paper = UiInkVolume.Open(context, volume).Paper;
        if (volume == UiVolume.Portrait)
        {
            Navigation = Art(paper, "Navigation", 10, 277, 580, 40, UiInk.Folder + "silk").rectTransform;
            Navigation.GetComponent<Image>().type = Image.Type.Tiled;
            Spread = Block(paper, "Spread", 0, 0, 600, 277, Color.clear).rectTransform;
            Spread.gameObject.AddComponent<RectMask2D>();
            Art(Spread, "Paper", 0, 0, 600, 324, UiInk.Folder + "actor_paper").raycastTarget = true;
            Spread.gameObject.SetActive(false);
            Stage = Block(paper, "Stage", 18, 8, 246, 268, Color.clear).rectTransform;
            Details = Block(paper, "Details", 312, 16, DetailWidth, 256, Color.clear).rectTransform;
        }
        else
        {
            Navigation = Block(paper, "Navigation", 19, 10, 254, 330, Color.clear).rectTransform;
            Stage = Block(paper, "Stage", 281, 8, 358, 330, Color.clear).rectTransform;
            Details = Block(paper, "Details", 16, 45, DetailWidth, 256, Color.clear).rectTransform;
        }
        Volume = volume;
    }

    /// <summary>演武与详情据此分配可用的留白。</summary>
    internal UiVolume? Volume { get; }

    /// <summary>按实际窗口尺寸分配中间的展示宽度。</summary>
    /// <param name="context">属于当前窗口的原版节点。</param>
    /// <param name="landscape">整幅底画，按内容选择。</param>
    /// <param name="editorWidth">编辑器把导航移到参数上方，给固定预览和宽参数行让出空间。</param>
    public UiJournal(UiWindowContext context, string landscape, float editorWidth = 0)
    {
        var background = (RectTransform)context.Background;
        float w = background.rect.width, h = background.rect.height;
        var shell = Art(background, "Journal", 0, 0, w, h, landscape).rectTransform;
        shell.gameObject.AddComponent<UiJournalScope>();
        float inner = h - 2 * Margin;
        float right = editorWidth > 0 ? editorWidth : DetailWidth;
        float left = Margin;
        if (editorWidth == 0)
        {
            Art(shell, "Shade", 0, 0, RailWidth + 42, h, UiResources.Shade);
            Navigation = Block(shell, "Navigation", Margin, Margin, RailWidth, inner, Color.clear).rectTransform;
            left += RailWidth + Gap;
        }
        else Art(shell, "Ink", w - Margin - right - 42, 1, right + 53, h - 2, UiResources.Wash);
        Stage = Block(shell, "Stage", left, Margin, w - left - Gap - right - Margin, inner, Color.clear).rectTransform;
        Details = Block(shell, "Details", w - Margin - right, Margin, right, inner, Color.clear).rectTransform;
        Art(shell, "Binding", 0, 0, w, h, UiResources.Binding);
        context.ApplyJournalFrame();
    }

    /// <summary>窗口仅提供阅读位置，跨窗时机交给原版历史。</summary>
    internal void Remember(System.Func<System.Action> capture) => Stage.parent.GetComponent<UiJournalScope>().Capture = capture;

    internal CanvasGroup Canvas => Stage.parent.TryGetComponent<CanvasGroup>(out var group)
        ? group : Stage.parent.gameObject.AddComponent<CanvasGroup>();

    /// <summary>六枚主签避开原版返回按钮。</summary>
    internal Tab Link(int index, string id, string icon, UnityAction select)
    {
        if (Volume != UiVolume.Rehearsal)
            return new Tab(Navigation, id, 4, 39 + index * NavigationStep, 86, 30, icon, select);
        if (index < 4) return new Tab(Navigation, id, 2 + index * 63, 4, 61, 25, null, select);
        return new Tab(Navigation, id, 2 + (index - 4) * 84, 300, 81, 25, icon, select);
    }

    /// <summary>用同一套题签和右栏位置展示分类、排序与物品命令。</summary>
    internal UiOptionMenu Menu(UiWindowContext context, UnityAction close = null, int searchThreshold = 10) =>
        new(context.Background, Canvas, context.ScrollbarTemplate,
            new UiOptionMenuConfig
            {
                SearchThreshold = searchThreshold, JournalDetails = Details, PanelWidth = Details.rect.width, MaxVisibleRows = 4,
                SearchPlaceholder = "Cultiway.Construction.Search", EmptyText = "Cultiway.Construction.Empty",
                CloseText = "Cultiway.Construction.Close", LocalizeLabels = true, CloseWindow = close,
                CloseTooltipTitle = "Cultiway.UI.OptionMenu.Action.Close",
                CloseTooltipDescription = "Cultiway.UI.OptionMenu.Tooltip.Close"
            });

    /// <summary>题材插画和界面配件共用定位，图像不接管鼠标。</summary>
    internal static Image Art(Transform host, string name, float x, float y, float w, float h, string path)
    {
        var art = Block(host, name, x, y, w, h, Color.white);
        art.sprite = UiResources.GetSprite(UiInk.OnPaper(host) ? UiInk.Surface(path) : path);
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
        colors.disabledColor = new Color(.65f, .65f, .65f);
        colors.fadeDuration = .08f;
        button.colors = colors;
        if (onClick != null) button.onClick.AddListener(onClick);
        return button;
    }

    internal static void SetTabSurface(Image image, bool selected) =>
        Slice(image, selected ? UiResources.Chosen : UiResources.Rest);

    internal static void SetRowSurface(Image image, bool selected) =>
        Slice(image, selected ? UiResources.LitLeaf : UiResources.Leaf);

    internal static void SetKeySurface(Image image, bool selected) =>
        Slice(image, selected ? UiResources.Chosen : UiResources.Key);

    /// <summary>原版模板可能持有覆盖图。改用卷册图件时一并归还，端饰由图件边界保护。</summary>
    internal static void Slice(Image image, string path)
    {
        image.overrideSprite = null;
        image.sprite = UiResources.GetSprite(UiInk.OnPaper(image.transform) ? UiInk.Surface(path) : path);
        image.type = Image.Type.Sliced;
        image.color = Color.white;
    }

    internal static void StyleSearch(InputField search)
    {
        Slice(search.GetComponent<Image>(), UiResources.Inkwell);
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
        private readonly Sprite chosen, rest;
        /// <summary>选中态朱底白字，普通态浅底墨字。</summary>
        private readonly bool paper;

        public Tab(Transform host, string name, float x, float y, float w, float h, string icon, UnityAction click)
        {
            surface = Art(host, name, x, y, w, h, UiResources.Rest);
            rest = surface.sprite;
            paper = UiInk.OnPaper(host);
            chosen = UiResources.GetSprite(paper ? UiInk.Red : UiResources.Chosen);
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
            surface.sprite = selected ? chosen : rest;
            Text.color = selected ? Style.Gold : available ? Style.Ivory : Style.Divider;
            if (paper) Text.color = selected ? Style.Ivory : available ? UiTheme.Current.Ink.Ivory : UiTheme.Current.Ink.Muted;
            Button.interactable = available;
            if (symbol != null) symbol.color = available ? Color.white : new Color(1, 1, 1, .3f);
        }
    }
}
