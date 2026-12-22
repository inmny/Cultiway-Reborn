using System;
using System.Collections.Generic;
using Cultiway.Abstract;
using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.UI;

internal sealed class UiOptionMenuOption
{
    public string Label;
    public string IconPath;
    public Func<Sprite> Preview;
    public string SearchText;
    /// <summary>可选的层级标题，使用已经翻译的显示名。</summary>
    public string[] Groups;
    public bool Selected;
    public Action Select;
}

internal sealed class UiOptionMenuConfig
{
    public int ColumnCount = 2;
    public int SearchThreshold = 10;
    public int MaxVisibleRows = 5;
    public float PanelWidth = 272f;
    public float CellHeight = 24f;
    public string SearchPlaceholder;
    public string EmptyText;
    public string CloseText;
    public string CloseTooltipTitle;
    public string CloseTooltipDescription;
    public string DefaultIconPath = UiIcons.Options;
    /// <summary>卷册内的选择菜单临时占用右栏，关闭时还原先前的检索结果。</summary>
    public RectTransform JournalDetails;
    /// <summary>前三个文本值为本地化键时，用原版文本组件跟随语言切换。</summary>
    public bool LocalizeLabels;
    /// <summary>可选的独立窗口关闭入口。</summary>
    public UnityEngine.Events.UnityAction CloseWindow;
}

/// <summary>可搜索、自动限高并使用原版滚动条的通用模态选项菜单。</summary>
internal sealed class UiOptionMenu
{
    /// <summary>完整文本放在可换行的提示正文，原版提示标题只有固定高度。</summary>
    private const string FullLabelKey = "Cultiway.UI.OptionMenu.FullLabel";
    private const float GridSpacing = 4f;
    private const float TitleHeight = 20f;
    private const float SearchHeight = 22f;
    private const float CloseHeight = 22f;
    private const float FooterHeight = 30f;
    private const float ViewportInset = 6f;
    private const float ContentPadding = 4f;
    private const float PanelPadding = 6f;
    private const float PanelSpacing = 4f;

    private readonly UiOptionMenuConfig _config;
    private readonly UiWindowFrame _frame;
    private readonly float _innerWidth;
    private readonly float _scrollWidth;
    private readonly float _cellWidth;
    private readonly Text _title;
    private readonly InputField _search;
    private readonly UiScrollPane _optionsPane;
    private readonly UiEmptyState _empty;
    /// <summary>按每次打开的用途指定空目录文字，语言切换仍使用原版组件。</summary>
    private readonly LocalizedText _emptyLocale;
    /// <summary>切换语言后重新显示当前关闭文字。</summary>
    private readonly Button _close;
    private readonly UiModal _modal;
    /// <summary>复用长目录的按钮，关闭菜单时清除旧点击与提示。</summary>
    private readonly MonoObjPool<Button> _buttonPool;
    private readonly UiOptionTree tree = new();
    private readonly UiVirtualRows<Button> rows;
    private int Columns => tree.Grouped ? 1 : _config.ColumnCount;
    private readonly List<UiOptionMenuOption> _options = new();
    private bool _searchVisible;
    internal bool IsVisible => _modal.Panel.activeSelf;

    public UiOptionMenu(Transform parent, CanvasGroup owner, Transform scrollbarTemplate,
        UiOptionMenuConfig config)
    {
        _config = config;
        _frame = UiWindowFrame.CreateOuterSize(parent, "OptionMenu", config.PanelWidth, 120f, PanelPadding);
        if (config.JournalDetails == null) _frame.Root.localPosition = new Vector3(0f, -4f);
        else
        {
            _frame.Root.position = config.JournalDetails.TransformPoint(config.JournalDetails.rect.center);
            _frame.Background.enabled = UiInk.OnPaper(parent);
            _frame.Root.gameObject.AddComponent<UiJournalScope>();
        }
        _innerWidth = config.PanelWidth - _frame.Insets.Horizontal;
        _scrollWidth = _innerWidth - ViewportInset * 2f;
        float scrollbarSlotWidth = UiTheme.Current.Metrics.ScrollbarSlotWidth;
        _cellWidth = (_scrollWidth - ViewportInset * 2f - scrollbarSlotWidth -
                      ContentPadding * 2f - GridSpacing * (config.ColumnCount - 1)) / config.ColumnCount;

        VerticalLayoutGroup panelLayout = _frame.Content.gameObject.AddComponent<VerticalLayoutGroup>();
        panelLayout.spacing = PanelSpacing;
        panelLayout.childAlignment = TextAnchor.UpperCenter;
        panelLayout.childControlWidth = true;
        panelLayout.childControlHeight = false;
        panelLayout.childForceExpandWidth = false;
        panelLayout.childForceExpandHeight = false;

        _title = UiElements.CreateText(_frame.Content, "Title", string.Empty, _innerWidth, TitleHeight, 8,
            TextAnchor.MiddleCenter, FontStyle.Bold);
        _title.resizeTextForBestFit = true;
        _title.resizeTextMinSize = 6;
        _title.resizeTextMaxSize = 8;
        _search = UiSearchField.Create(_frame.Content, "Search", string.Empty, config.SearchPlaceholder,
            _innerWidth, SearchHeight).Input;
        _search.onValueChanged.AddListener(FilterOptions);

        _optionsPane = UiScrollPane.CreateGrid(_frame.Content, "Options", _scrollWidth, 64f,
            config.ColumnCount, new Vector2(_cellWidth, config.CellHeight), new Vector2(GridSpacing, GridSpacing));
        GridLayoutGroup optionLayout = _optionsPane.Content.GetComponent<GridLayoutGroup>();
        optionLayout.childAlignment = TextAnchor.UpperCenter;
        optionLayout.padding = new RectOffset((int)ContentPadding, (int)ContentPadding,
            (int)ContentPadding, (int)ContentPadding);
        _optionsPane.AttachOriginalScrollbar(scrollbarTemplate);
        if (config.JournalDetails == null) _optionsPane.SetSurface(UiSurface.WindowInner, ViewportInset);
        _empty = new UiEmptyState(_optionsPane.Root, config.EmptyText, _scrollWidth - 8f, 24f);
        Button template = UiElements.CreateIconTextButton(_optionsPane.Content, "OptionTemplate", config.DefaultIconPath,
            string.Empty, _cellWidth, config.CellHeight, null);
        Text templateLabel = template.GetComponentInChildren<Text>();
        templateLabel.resizeTextForBestFit = true;
        templateLabel.resizeTextMinSize = 5;
        templateLabel.resizeTextMaxSize = 7;
        template.gameObject.SetActive(false);
        _buttonPool = new MonoObjPool<Button>(template, _optionsPane.Content);

        rows = new UiVirtualRows<Button>(_optionsPane, () => _buttonPool.GetNext(), BindRow,
            config.CellHeight, GridSpacing, ContentPadding);

        GameObject footer = UiLayout.Create(_frame.Content, "Footer", true, _innerWidth, FooterHeight, 0f,
            TextAnchor.MiddleCenter);
        footer.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(6, 6, 4, 4);
        _close = UiElements.CreateIconTextButton(footer.transform, "Close", UiIcons.Cancel,
            config.CloseText, _innerWidth - 12f, CloseHeight, config.CloseWindow ?? Hide);
        UiTooltip.Set(_close.gameObject, config.CloseTooltipTitle, config.CloseTooltipDescription);
        if (config.JournalDetails != null)
        {
            _title.color = UiJournal.Style.Gold;
            _close.transform.Find("Icon").gameObject.SetActive(false);
            UiLayout.Stretch(_close.GetComponentInChildren<Text>(true).rectTransform, 14, 14, 0, 0);
            _close.GetComponent<TipButton>().showOnClick = false;
        }
        if (UiInk.OnPaper(parent))
        {
            _title.color = UiTheme.Current.Ink.Gold;
            _empty.Text.color = UiTheme.Current.Ink.Muted;
        }
        if (config.JournalDetails != null || UiInk.OnPaper(parent))
        {
            UiJournal.StyleSearch(_search);
            UiJournal.SetTabSurface(_close.GetComponent<Image>(), true);
        }
        if (config.LocalizeLabels)
        {
            ((Text)_search.placeholder).gameObject.AddComponent<LocalizedText>().setKeyAndUpdate(config.SearchPlaceholder);
            _emptyLocale = _empty.Text.gameObject.AddComponent<LocalizedText>();
            _emptyLocale.setKeyAndUpdate(config.EmptyText);
            _close.GetComponentInChildren<Text>().gameObject.AddComponent<LocalizedText>().setKeyAndUpdate(config.CloseText);
        }
        _modal = new UiModal(_frame.Root.gameObject, owner);
    }

    /// <summary>打开菜单前同步当前语言，继续复用同一组控件。</summary>
    /// <param name="search">搜索框提示。</param>
    /// <param name="empty">没有选项时的文字。</param>
    /// <param name="close">关闭按钮文字。</param>
    public void SetLabels(string search, string empty, string close)
    {
        ((Text)_search.placeholder).text = search;
        _config.EmptyText = empty;
        _empty.Text.text = empty;
        _close.GetComponentInChildren<Text>().text = close;
    }

    /// <summary>使用同一搜索和滚动展示选项。</summary>
    /// <param name="title">已翻译的菜单标题。</param><param name="options">本次可选项。</param>
    /// <param name="searchable">候选达到门槛时显示搜索。</param>
    /// <param name="emptyText">目录本身为空时的专用文字，遵循配置的本地化方式；筛不到选项仍用默认文字。</param>
    public void Show(string title, IReadOnlyList<UiOptionMenuOption> options, bool searchable = false, string emptyText = null)
    {
        _title.text = title;
        if (_title.preferredWidth > _innerWidth) UiTooltip.Set(_title.gameObject, FullLabelKey, title);
        else UiTooltip.Clear(_title.gameObject);
        string empty = options.Count == 0 ? emptyText ?? _config.EmptyText : _config.EmptyText;
        if (_emptyLocale != null) _emptyLocale.setKeyAndUpdate(empty);
        else _empty.Text.text = empty;
        ClearOptions();
        _options.AddRange(options);
        tree.Build(_options);
        _searchVisible = searchable && options.Count > _config.SearchThreshold;
        _search.gameObject.SetActive(_searchVisible);
        _search.SetTextWithoutNotify(string.Empty);
        FilterOptions(string.Empty);
        if (_config.JournalDetails != null) _config.JournalDetails.gameObject.SetActive(false);
        _modal.Show();
    }

    private void FilterOptions(string value)
    {
        tree.Filter(value.Trim());
        _empty.SetVisible(tree.Rows.Count == 0);
        Resize(true);
    }

    /// <summary>标题和正文复用同一组行。折叠只改变当前目录，选择叶子才执行玩法操作。</summary>
    private void BindRow(Button button, int index)
    {
        var node = tree.Rows[index];
        var option = node.Group ? null : _options[node.Index];
        var press = button.GetComponent<UiBoundPress>() ?? button.gameObject.AddComponent<UiBoundPress>();
        press.Bind(node);
        button.name = node.Group ? $"Group{index}" : $"Option{node.Index}";
        Text label = button.GetComponentInChildren<Text>(true);
        bool filtering = _search.text.Trim().Length > 0;
        string prefix = UiInk.OnPaper(button.transform) ? "" : node.Folded && !filtering ? "+  " : "−  ";
        string title = node.Group ? $"{prefix}{node.Label}   {node.Total}" : option.Label;
        UiCommandFace.ResetRow(button);
        label.text = title;
        float indent = node.Depth * 9;
        label.rectTransform.offsetMin = new Vector2(18 + indent, 0);
        var icon = button.transform.Find("Icon").GetComponent<Image>();
        icon.rectTransform.anchoredPosition = new Vector2(10 + indent, 0);
        icon.preserveAspect = true;
        if (tree.Grouped) label.alignment = TextAnchor.MiddleLeft;
        else label.alignment = TextAnchor.MiddleCenter;
        UiTooltip.Clear(button.gameObject);
        if (label.preferredWidth > CellWidth - 18f - indent - (node.Group ? 20 : 0)) UiTooltip.Set(button.gameObject, FullLabelKey, title);
        button.onClick.RemoveAllListeners();
        button.interactable = !node.Group || !filtering;
        button.onClick.AddListener(() =>
        {
            if (node.Group)
            {
                node.Folded = !node.Folded;
                tree.Filter(string.Empty);
                Resize(false);
                return;
            }
            Hide();
            option.Select();
        });
        bool selected = node.Group || option.Selected;
        UiElements.SetButtonIcon(button, node.Group ? UiIcons.Favorite : selected ? UiIcons.Confirm : option.IconPath ?? _config.DefaultIconPath);
        if (option?.Preview?.Invoke() is Sprite sprite) icon.sprite = sprite;
        if (node.Group && UiInk.OnPaper(button.transform)) UiCommandFace.Fold(button, node.Folded && !filtering);
        else if (_config.JournalDetails == null) UiStateStyle.SetSelected(button, selected);
        else
        {
            UiJournal.SetKeySurface(button.GetComponent<Image>(), selected);
        }
    }

    private float CellWidth => tree.Grouped ? (_cellWidth + GridSpacing) * _config.ColumnCount - GridSpacing : _cellWidth;

    private void Resize(bool reset)
    {
        int contentRows = Mathf.CeilToInt(tree.Rows.Count / (float)Columns);
        int layoutRows = Mathf.Max(1, contentRows);
        int visibleRows = Mathf.Min(layoutRows, _config.MaxVisibleRows);
        float contentHeight = ContentPadding * 2f + visibleRows * _config.CellHeight +
                              Mathf.Max(0, visibleRows - 1) * GridSpacing;
        float scrollHeight = contentHeight + ViewportInset * 2f;
        bool scrollable = contentRows > _config.MaxVisibleRows;

        _optionsPane.Resize(_scrollWidth, scrollHeight);
        _optionsPane.SetScrollbarVisible(scrollable);
        rows.Set(tree.Rows.Count, Columns, CellWidth, contentHeight, reset);

        float frameContentHeight = TitleHeight + scrollHeight + FooterHeight + PanelSpacing * 2f;
        if (_searchVisible) frameContentHeight += SearchHeight + PanelSpacing;
        _frame.ResizeContent(_innerWidth, frameContentHeight);
        LayoutRebuilder.ForceRebuildLayoutImmediate(_frame.Content);
    }

    /// <summary>归还按钮之前解除旧资料及提示，供下一个目录使用。</summary>
    private void ClearOptions()
    {
        foreach (Button button in _optionsPane.Content.GetComponentsInChildren<Button>(true))
        {
            button.GetComponent<UiBoundPress>()?.Bind(null);
            button.onClick.RemoveAllListeners();
            UiTooltip.Clear(button.gameObject);
        }
        rows.Clear();
        tree.Clear();
        _buttonPool.Clear();
        _options.Clear();
    }

    /// <summary>保留窗口，关闭弹层并释放本次候选的回调。</summary>
    public void Hide()
    {
        if (_config.JournalDetails != null && _modal.Panel.activeSelf) _config.JournalDetails.gameObject.SetActive(true);
        _modal.Hide();
        UiTooltip.Clear(_title.gameObject);
        ClearOptions();
    }

    /// <summary>父窗口关闭或换世界时关闭弹层，释放当前候选。</summary>
    public void Clear() => Hide();
}
