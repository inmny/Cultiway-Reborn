using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.UI;

/// <summary>滚动范围按完整目录计算，节点只保留可见行和上下各一行。创建仍由原来的对象池负责。</summary>
internal sealed class UiVirtualRows<T> where T : Component
{
    private readonly UiScrollPane pane;
    private readonly Func<T> create;
    private readonly Action<T, int> bind;
    private readonly List<T> cells = new();
    private readonly float height, spacing, padding;
    private int count, columns, first = -1, shown;
    private float width, viewportHeight;

    /// <summary>接管固定尺寸布局的排版，沿用原来的遮罩、滚动条和尺寸。</summary>
    internal UiVirtualRows(UiScrollPane pane, Func<T> create, Action<T, int> bind, float height, float spacing, float padding)
    {
        this.pane = pane;
        this.create = create;
        this.bind = bind;
        this.height = height;
        this.spacing = spacing;
        this.padding = padding;
        pane.Content.GetComponent<LayoutGroup>().enabled = false;
        pane.Content.GetComponent<ContentSizeFitter>().enabled = false;
        pane.ScrollRect.onValueChanged.AddListener(_ => Paint());
    }

    /// <summary>数据改变后重算滚动范围。折叠目录时限制旧偏移，避免底部空白。</summary>
    internal void Set(int length, int columnCount, float cellWidth, float visibleHeight, bool reset)
    {
        count = length;
        columns = columnCount;
        width = cellWidth;
        viewportHeight = visibleHeight;
        var rect = pane.ScrollRect.content;
        int rows = (count + columns - 1) / columns;
        float extent = padding * 2 + Mathf.Max(0, rows * (height + spacing) - spacing);
        rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, extent);
        pane.ScrollRect.StopMovement();
        float offset = reset ? 0 : Mathf.Clamp(rect.anchoredPosition.y, 0, Mathf.Max(0, extent - visibleHeight));
        rect.anchoredPosition = new Vector2(0, offset);
        first = -1;
        Paint();
    }

    /// <summary>在跨过行边界时才换绑按钮。滚动区隐藏时也能安全清空。</summary>
    private void Paint()
    {
        if (columns == 0) return;
        float step = height + spacing;
        int start = Mathf.Max(0, Mathf.FloorToInt((pane.ScrollRect.content.anchoredPosition.y - padding) / step) - 1) * columns;
        int length = Mathf.Clamp(count - start, 0, (Mathf.CeilToInt(viewportHeight / step) + 3) * columns);
        if (start == first && length == shown) return;
        first = start;
        shown = length;
        while (cells.Count < length) cells.Add(create());
        for (int i = 0; i < cells.Count; i++)
        {
            var cell = cells[i];
            cell.gameObject.SetActive(i < length);
            if (i >= length) continue;
            int index = start + i;
            var rect = (RectTransform)cell.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1);
            rect.pivot = new Vector2(.5f, 1);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2((index % columns - (columns - 1) * .5f) * (width + spacing),
                -padding - index / columns * step);
            bind(cell, index);
        }
    }

    /// <summary>宿主归还对象池前解除引用。</summary>
    internal void Clear()
    {
        columns = count = shown = 0;
        cells.Clear();
        first = -1;
    }
}
