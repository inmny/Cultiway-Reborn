using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Utils.Extension;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.UI;

/// <summary>人物资料的两列明细。标题独立排序，分组只负责折叠，正文只创建可见行。</summary>
internal sealed class UiGroupedTable
{
    /// <summary>分组键、排序值和可见内容分开，避免按带单位的文字排序。</summary>
    internal sealed class Item
    {
        internal string Group, Title, Value;
        internal bool Header;
        internal float Rank;
        internal Sprite Icon;
        internal Action Inspect;
    }

    private readonly UiScrollPane pane;
    private readonly UiVirtualRows<RectTransform> rows;
    private readonly List<Item> source = new(), shown = new();
    private readonly HashSet<string> folded = new();
    private readonly Tab name, value;
    private readonly string entryName, titleKey, valueKey;
    private bool byName, ascending;
    private long owner;

    internal UiGroupedTable(Transform host, Transform scrollbar, string entryName, string titleKey, string valueKey)
    {
        this.entryName = entryName;
        this.titleKey = titleKey;
        this.valueKey = valueKey;
        name = new Tab(host, "SortTitle", 2, 0, 135, 23, null, () => Sort(true));
        value = new Tab(host, "SortValue", 140, 0, 101, 23, null, () => Sort(false));
        pane = UiScrollPane.CreateVertical(host, "Rows", 244, 181);
        Place(pane.Root, 0, 26, 244, 181);
        pane.AttachOriginalScrollbar(scrollbar);
        rows = new UiVirtualRows<RectTransform>(pane, Create, Bind, 31, 3, 2);
    }

    internal void Show(long actor, IEnumerable<Item> items)
    {
        if (owner != actor) Clear();
        owner = actor;
        source.Clear();
        source.AddRange(items);
        Refresh(true);
    }

    private void Sort(bool title)
    {
        ascending = title != byName || !ascending;
        byName = title;
        Refresh(true);
    }

    private void Refresh(bool reset)
    {
        string order = ascending ? " ▲" : " ▼";
        name.Text.text = titleKey.Localize() + (byName ? order : "");
        value.Text.text = valueKey.Localize() + (byName ? "" : order);
        name.Select(byName);
        value.Select(!byName);
        shown.Clear();
        foreach (var group in source.GroupBy(item => item.Group))
        {
            bool closed = folded.Contains(group.Key);
            shown.Add(new Item { Header = true, Group = group.Key, Title = (closed ? "+  " : "−  ") + group.Key,
                Value = group.Count().ToString(), Inspect = () =>
                {
                    if (!folded.Remove(group.Key)) folded.Add(group.Key);
                    Refresh(false);
                } });
            if (closed) continue;
            var items = byName ? group.OrderBy(item => item.Title, StringComparer.CurrentCulture) : group.OrderBy(item => item.Rank);
            shown.AddRange(ascending ? items : items.Reverse());
        }
        rows.Set(shown.Count, 1, 226, 181, reset);
    }

    private RectTransform Create()
    {
        var image = Block(pane.Content, entryName, 0, 0, 226, 31, Color.clear);
        Action(image, null);
        image.gameObject.AddComponent<UiBoundPress>();
        Block(image.transform, "Icon", 5, 3, 25, 25, Color.white).preserveAspect = true;
        Label(image.transform, "Name", 34, 0, 100, 31, UiJournalStyle.Body, Style.Ivory);
        Label(image.transform, "Value", 135, 0, 82, 31, UiJournalStyle.Caption, Style.Jade, TextAnchor.MiddleRight);
        return image.rectTransform;
    }

    private void Bind(RectTransform rect, int index)
    {
        var item = shown[index];
        bool header = item.Header;
        rect.name = header ? "FoldGroup" : entryName;
        var button = rect.GetComponent<Button>();
        rect.GetComponent<UiBoundPress>().Bind(item);
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(item.Inspect.Invoke);
        SetRowSurface(rect.GetComponent<Image>(), header);
        var icon = rect.Find("Icon").GetComponent<Image>();
        icon.sprite = item.Icon;
        icon.enabled = item.Icon != null;
        var title = rect.Find("Name").GetComponent<Text>();
        Place(title.rectTransform, header ? 11 : 34, 0, header ? 122 : 100, 31);
        var colors = !header && UiInk.OnPaper(rect) ? UiTheme.Current.Ink : Style;
        title.color = header ? colors.Gold : colors.Ivory;
        title.text = item.Title;
        var value = rect.Find("Value").GetComponent<Text>();
        value.color = colors.Jade;
        value.text = item.Value;
    }

    /// <summary>跨人物、跨窗口返回时恢复此人的排序、展开项和位置。</summary>
    internal Action Remember()
    {
        var sort = (byName, ascending);
        var groups = folded.ToArray();
        var position = pane.ScrollRect.content.anchoredPosition;
        long id = owner;
        return () =>
        {
            if (owner != id) return;
            (byName, ascending) = sort;
            folded.Clear();
            folded.UnionWith(groups);
            pane.ScrollRect.content.anchoredPosition = position;
            Refresh(false);
        };
    }

    internal void Clear()
    {
        owner = 0;
        source.Clear();
        shown.Clear();
        folded.Clear();
        byName = ascending = false;
        rows.Set(0, 1, 226, 181, true);
        foreach (var button in pane.Content.GetComponentsInChildren<Button>(true))
        {
            button.onClick.RemoveAllListeners();
            button.GetComponent<UiBoundPress>().Bind(null);
            button.transform.Find("Icon").GetComponent<Image>().sprite = null;
        }
    }
}
