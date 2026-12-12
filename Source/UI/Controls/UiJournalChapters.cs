using System;
using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.UI;

/// <summary>卷册详情区的页签和内容槽。少量页签均分宽度，超出一排才启用翻页。</summary>
internal sealed class UiJournalChapters
{
    internal readonly RectTransform Content;
    private readonly RectTransform root;
    private readonly Button previous, next;
    private readonly UiJournal.Tab[] tabs = new UiJournal.Tab[UiJournalStyle.ChapterCount];
    private readonly Action<int> select;
    private int offset;

    internal UiJournalChapters(RectTransform host, Action<int> onSelect)
    {
        select = onSelect;
        var size = host.rect.size;
        root = UiJournal.Block(host, "Chapters", 0, 0, size.x, size.y, Color.clear).rectTransform;
        Content = UiJournal.Block(root, "Pages", 1, 34, size.x - 2, size.y - 36, Color.clear).rectTransform;
        Content.gameObject.AddComponent<HorizontalLayoutGroup>().padding = new RectOffset(6, 6, 5, 5);
        previous = Arrow(6, -1);
        next = Arrow(size.x - 28, 1);
        for (int i = 0; i < tabs.Length; i++)
        {
            int slot = i;
            tabs[i] = new UiJournal.Tab(root, "Chapter", 0, 6, 66, 24, null, () => select(offset + slot));
        }
    }

    private Button Arrow(float x, int step)
    {
        var image = UiJournal.Block(root, step < 0 ? "Previous" : "Next", x, 6, 22, 24, UiJournal.Style.Rail);
        UiJournal.Label(image.transform, "Arrow", 0, 0, 22, 24, 11, UiJournal.Style.Gold, TextAnchor.MiddleCenter)
            .text = step < 0 ? "<" : ">";
        return UiJournal.Action(image, () => select(offset + step * tabs.Length));
    }

    internal void Hide() => root.gameObject.SetActive(false);

    /// <summary>只解析可见页的动态标题。页码从零开始。</summary>
    internal void Show(int index, int count, Func<int, string> title)
    {
        root.gameObject.SetActive(true);
        offset = index / tabs.Length * tabs.Length;
        bool paged = count > tabs.Length;
        previous.gameObject.SetActive(paged);
        next.gameObject.SetActive(paged);
        previous.interactable = offset > 0;
        next.interactable = offset + tabs.Length < count;
        float inset = paged ? 30 : 7;
        float width = (root.rect.width - 2 * inset) / Mathf.Min(tabs.Length, count);
        for (int i = 0; i < tabs.Length; i++)
        {
            var tab = tabs[i];
            int position = offset + i;
            tab.Button.gameObject.SetActive(position < count);
            if (position >= count) continue;
            tab.Text.text = title(position);
            tab.Select(position == index);
            UiJournal.Place((RectTransform)tab.Button.transform, inset + width * i, 6, width - 2, 24);
            UiJournal.Place(tab.Text.rectTransform, 4, 0, width - 10, 24);
        }
    }
}
