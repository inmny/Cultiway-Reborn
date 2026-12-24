using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Utils.Extension;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.UI;

/// <summary>目录只保留当页的图文和点击入口，翻页、搜索和对照视图共用同一份选择。</summary>
internal sealed class UiJournalCatalog<T>
{
    /// <summary>仅在条目可见时读取图像和说明。标志可用于装备、收藏或批选。</summary>
    internal readonly struct Face(Sprite icon, string name, string summary, string mark = null, Color? tint = null, Action<GameObject> hover = null)
    {
        internal readonly Sprite Icon = icon;
        internal readonly string Name = name, Summary = summary, Mark = mark;
        internal readonly Color? Tint = tint;
        internal readonly Action<GameObject> Hover = hover;
    }

    /// <summary>只保留查询和稳定标识，不延长物品或人物的寿命。</summary>
    internal readonly struct Position(string search, string key, int offset, bool comparing)
    {
        internal readonly string Search = search;
        internal readonly string Key = key;
        internal readonly int Offset = offset;
        internal readonly bool Comparing = comparing;
    }
    internal Position Capture() => new(search.text, selection, offset, comparing);

    internal void Restore(Position point)
    {
        search.SetTextWithoutNotify(point.Search);
        selection = point.Key;
        offset = point.Offset;
        comparing = point.Comparing;
        refresh();
    }

    private readonly List<T> items = new();
    private readonly Func<T, string> key;
    private readonly Func<T, Face> describe;
    private readonly Action<T> inspect;
    private readonly Action<T> preview;
    private readonly Action emptyPreview;
    private readonly Action refresh;
    private readonly InputField search;
    private readonly Tab mode, previous, next;
    private readonly Text count;
    private readonly UiEmptyState empty;
    private readonly Cell[] cells;
    /// <summary>人物志在分类签下容纳五列四行，宽卷保留图标题名。</summary>
    private readonly bool learned;
    private const float Width = 240;
    private readonly float inset, top, space;
    private string selection;
    private int offset;
    private readonly bool canCompare;
    private bool comparing;
    /// <summary>绘卷目录每行一术，物品格和原有目录沿用原先容量。</summary>
    private readonly bool ledger;
    private int Capacity => comparing ? (learned ? 6 : ledger ? 8 : 4) : cells.Length;
    /// <summary>当前显示模式下留给内容图像的像素数，供动态画稿选择就近档位。</summary>
    internal int IconSize { get; private set; } = 32;
    private static int Socket(float height, bool row, bool icons) =>
        Mathf.FloorToInt(Mathf.Min(37,height-(row || icons ? 4 : 17)));

    internal string Query => search.text.Trim();
    internal string Selected => selection;
    internal bool Matches(string value) => value?.IndexOf(Query, StringComparison.OrdinalIgnoreCase) >= 0;

    /// <summary>紧凑模式嵌入人物志的章节，顶部给物品分类留出一行。</summary>
    internal UiJournalCatalog(RectTransform host, string cellName, Func<T, string> key, Func<T, Face> describe,
        Action refresh, Action<T> inspect, Action<T> preview = null, Action emptyPreview = null, bool compact = false, Action cancel = null,
        Func<T, UiItemDrag.Offer?> drag = null, bool ledger = false, bool learned = false)
    {
        this.learned = learned;
        cells = new Cell[learned ? 20 : 12];
        this.ledger = comparing = ledger;
        this.key = key;
        this.describe = describe;
        this.refresh = refresh;
        this.inspect = inspect;
        this.preview = preview;
        this.emptyPreview = emptyPreview;
        inset = compact ? 2 : 10;
        float x = inset;
        float y = learned ? 32 : compact ? 25 : 8;
        float bottom = learned ? 227 : compact ? 180 : 218;
        top = y + 32;
        space = bottom - top - 2;
        search = UiSearchField.Create(host, "Search", "", "", Width - 64, 24).Input;
        StyleSearch(search);
        Place((RectTransform)search.transform, x, y, Width - 64, 24);
        search.onValueChanged.AddListener(_ => Restart());
        mode = new Tab(host, cancel == null ? "Compare" : "Cancel", x + Width - 62, y, 62, 24, null,
            () => { if (cancel == null) Toggle(); else cancel(); });
        canCompare = cancel == null;
        Rule(host, x, y + 28, Width);
        empty = new UiEmptyState(host, "", Width, 40);
        Place(empty.Root, x, top + (space - 40) / 2, Width, 40);
        empty.SetVisible(false);
        for (int i = 0; i < cells.Length; i++)
        {
            int slot = i;
            cells[i] = new Cell(host, cellName + i, () => Pick(slot));
            if (drag != null) cells[i].EnableDrag(() => offset + slot < items.Count ? drag(items[offset + slot]) : null);
        }
        previous = new Tab(host, "Previous", x, bottom, 55, 26, null, () => Move(-1));
        next = new Tab(host, "Next", x + Width - 55, bottom, 55, 26, null, () => Move(1));
        previous.Text.text = "<";
        next.Text.text = ">";
        count = Label(host, "Page", x + 55, bottom, Width - 110, 26, UiJournalStyle.Body, Style.Gold, TextAnchor.MiddleCenter);
    }

    /// <summary>重新应用条件，保留当前关键字。</summary>
    internal void Restart()
    {
        offset = 0;
        selection = null;
        refresh();
    }

    internal void Reset()
    {
        search.SetTextWithoutNotify("");
        Restart();
    }

    /// <summary>排序、物品变化和从详情返回时按稳定标识找回选中对象。</summary>
    internal void Bind(IEnumerable<T> results, string hint, string emptyMessage)
    {
        ((Text)search.placeholder).text = hint;
        items.Clear();
        items.AddRange(results);
        int index = selection == null ? -1 : items.FindIndex(item => key(item) == selection);
        if (index < 0) selection = null;
        else offset = index / Capacity * Capacity;
        empty.Text.text = emptyMessage;
        empty.SetVisible(items.Count == 0);
        Render();
    }

    private void Toggle()
    {
        comparing = !comparing;
        int current = items.FindIndex(item => key(item) == selection);
        offset = Math.Max(offset, current) / Capacity * Capacity;
        Render();
    }

    private void Move(int direction)
    {
        selection = null;
        offset += direction * Capacity;
        Render();
    }

    private void Pick(int slot)
    {
        if (offset + slot >= items.Count) return;
        T item = items[offset + slot];
        selection = key(item);
        Paint();
        inspect(item);
    }

    private void Render()
    {
        offset = Mathf.Clamp(offset, 0, Math.Max(0, items.Count - 1) / Capacity * Capacity);
        if (selection == null && items.Count > 0 && preview != null) selection = key(items[offset]);
        Paint();
        if (items.Count == 0) emptyPreview?.Invoke();
        else if (preview != null) preview(items.First(item => key(item) == selection));
    }

    private void Paint()
    {
        mode.Text.text = (!canCompare ? "Cultiway.Catalog.Back" : comparing ? "Cultiway.Catalog.Grid" : learned || ledger ? "Cultiway.Inspect.Rows" : "Cultiway.Catalog.Compare").Localize();
        mode.Select(comparing);
        if (learned)
        {
            previous.Button.gameObject.SetActive(items.Count > Capacity);
            next.Button.gameObject.SetActive(items.Count > Capacity);
        }
        previous.Select(false, offset > 0);
        next.Select(false, offset + Capacity < items.Count);
        count.text = items.Count == 0 ? "" : learned && items.Count <= Capacity ? string.Format("Cultiway.Catalog.MatchCount".Localize(), items.Count) : $"{offset / Capacity + 1} / {(items.Count + Capacity - 1) / Capacity}  ·  {items.Count}";
        int columns = learned ? 5 : 4;
        float height = space / (comparing ? Capacity : cells.Length / columns);
        IconSize = Socket(height,comparing,learned && !comparing) - (comparing ? 0 : 8);
        for (int i = 0; i < cells.Length; i++)
        {
            if (i >= Capacity || offset + i >= items.Count)
            {
                cells[i].Clear();
                continue;
            }
            T item = items[offset + i];
            float x = inset + (comparing ? 0 : i % columns * Width / columns);
            cells[i].Show(key(item), describe(item), selection == key(item), comparing, x,
                top + (comparing ? i : i / columns) * height, comparing ? Width : Width / columns, height, learned && !comparing);
        }
    }

    internal void Clear(bool forget = false)
    {
        items.Clear();
        foreach (var cell in cells) cell.Clear();
        empty.SetVisible(false);
        if (!forget) return;
        search.SetTextWithoutNotify("");
        selection = null;
        offset = 0;
    }

    /// <summary>同一格在网格与对照行间切换，图标只使用静态缩略图。</summary>
    private sealed class Cell
    {
        private readonly UiIconSeat seat;
        private readonly Image root, socket, icon;
        private readonly bool ink;
        private readonly UiBoundPress press;
        internal void EnableDrag(Func<UiItemDrag.Offer?> read)
        {
            var drag = root.gameObject.AddComponent<UiItemDrag>();
            drag.Read = read;
        }
        private readonly Text title, summary, mark;

        internal Cell(Transform host, string id, Action pick)
        {
            ink = UiInk.OnPaper(host);
            root = Block(host, id, 0, 0, 1, 1, Color.clear);
            Action(root, pick.Invoke);
            press = root.gameObject.AddComponent<UiBoundPress>();
            socket = Art(root.transform, "Socket", 0, 0, 36, 36, UiResources.Socket);
            icon = Block(root.transform, "Icon", 0, 0, 26, 26, Color.white);
            icon.preserveAspect = true;
            if (ink) seat = UiIconSeat.Attach(socket, icon, UiNativeParts.Part.Equipment);
            title = Label(root.transform, "Name", 0, 0, 1, 1, UiJournalStyle.Body, Style.Ivory);
            summary = Label(root.transform, "Summary", 0, 0, 1, 1, UiJournalStyle.Caption, Style.Muted, TextAnchor.MiddleRight);
            mark = Label(root.transform, "Mark", 0, 0, 16, 15, UiJournalStyle.Caption, Style.Gold, TextAnchor.MiddleCenter);
        }

        internal void Show(string id, Face face, bool selected, bool row, float x, float y, float w, float h, bool iconOnly)
        {
            press.Bind(id);
            root.gameObject.SetActive(true);
            if (row) SetRowSurface(root, selected);
            else
            {
                root.sprite = null;
                root.color = Color.clear;
            }
            if (ink)
            {
                socket.enabled = !row;
                Slice(socket, selected ? UiInk.Pine : UiInk.Inset);
                if (row && !selected) root.color = Color.clear;
            }
            else socket.color = selected ? Style.Jade : Color.white;
            Place(root.rectTransform, x + 1, y + 1, w - 2, h - 2);
            float size = Socket(h,row,iconOnly);
            title.enabled = !iconOnly;
            float left = row ? 6 : (w - size) / 2 - 1;
            Place(socket.rectTransform, left, 1, size, size);
            Place(icon.rectTransform, left + 4, 5, size - 8, size - 8);
            Place(mark.rectTransform, left + size - 9, 0, 16, 15);
            if (row && ink) Place(icon.rectTransform, left, 1, size, size);
            if (seat != null) seat.Set(face.Icon, selected, row);
            else
            {
                icon.sprite = face.Icon;
                icon.enabled = face.Icon != null;
            }
            mark.text = face.Mark;
            mark.color = ink && selected ? Style.Gold : face.Tint ?? (ink ? UiTheme.Current.Ink.Gold : Style.Gold);
            title.text = face.Name;
            var palette = ink && !(selected && row) ? UiTheme.Current.Ink : Style;
            title.color = selected ? palette.Jade : palette.Ivory;
            summary.color = palette.Muted;
            title.alignment = row ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            if (row && ink) Place(title.rectTransform, size + 9, 0, 112, h - 2);
            else if (row) Place(title.rectTransform, 50, 0, 85, h - 2);
            else if (!iconOnly) Place(title.rectTransform, 1, size, w - 4, h - size - 2);
            summary.enabled = row;
            if (row)
            {
                float right = ink ? size + 123 : 137;
                Place(summary.rectTransform, right, 0, w - right - 10, h - 2);
                summary.text = face.Summary;
            }
            if (face.Hover == null) UiTooltip.Set(root.gameObject, face.Name, face.Summary);
            else UiTooltip.Set(root.gameObject, () => face.Hover(root.gameObject));
            root.GetComponent<TipButton>().showOnClick = false;
        }

        internal void Clear()
        {
            press.Bind(null);
            if (seat != null) seat.Clear();
            else icon.sprite = null;
            UiTooltip.Clear(root.gameObject);
            root.gameObject.SetActive(false);
        }
    }
}
