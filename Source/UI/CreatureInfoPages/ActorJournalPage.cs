using System.Collections.Generic;
using Cultiway.UI.Prefab;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.UI.CreatureInfoPages;

/// <summary>人物的往来、经历和能力目录共用四行。翻页只绑定当前四项的图像与操作。</summary>
internal sealed class ActorJournalPage : MonoBehaviour, IWorldBoundCreatureInfoPage
{
    private readonly List<(Sprite Icon, string Name, string Summary, System.Action Open)> items = new();
    private readonly Entry[] rows = new Entry[4];
    private Tab previous, next, biography;
    private Text count, empty;
    internal int Offset { get; private set; }

    internal static void Setup(CreatureInfoPage page) => Build(page, false);
    internal static void SetupTimeline(CreatureInfoPage page) => Build(page, true);

    private static void Build(CreatureInfoPage page, bool timeline)
    {
        var view = page.gameObject.AddComponent<ActorJournalPage>();
        if (timeline) Block(page.transform, "Thread", 17, 10, 1, 160, Style.Divider);
        for (int i = 0; i < view.rows.Length; i++)
        {
            var slot = Block(page.transform, "Slot", 5, i * 45, 236, 44, Color.clear);
            view.rows[i] = new Entry(slot.transform, "JournalEntry", 44, timeline);
        }
        view.previous = new Tab(page.transform, "Earlier", 6, 181, 62, 28, null, () => view.Render(view.Offset - 4));
        view.next = new Tab(page.transform, "Later", 178, 181, 62, 28, null, () => view.Render(view.Offset + 4));
        view.count = Label(page.transform, "Position", 70, 181, 106, 28, UiJournalStyle.Body, Style.Muted, TextAnchor.MiddleCenter);
        if (timeline)
        {
            Place(view.count.rectTransform, 68, 181, 39, 28);
            view.biography = new Tab(page.transform, "Biography", 108, 181, 68, 28, null, null);
        }
        view.empty = Label(page.transform, "Empty", 6, 68, 234, 68, UiJournalStyle.Body, Style.Muted, TextAnchor.MiddleCenter);
    }

    internal static ActorJournalPage Begin(CreatureInfoPage page, string emptyText)
    {
        var view = page.GetComponent<ActorJournalPage>();
        view.ClearWorldBinding();
        view.empty.text = emptyText;
        return view;
    }

    internal void Add(Sprite icon, string title, string summary, System.Action open = null) =>
        items.Add((icon, title, summary, open));

    internal void Biography(string text, UnityEngine.Events.UnityAction open)
    {
        biography.Text.text = text;
        biography.Button.onClick.AddListener(open);
    }

    internal void Render(int position = 0)
    {
        Offset = Mathf.Clamp(position, 0, Mathf.Max(0, (items.Count - 1) / rows.Length * rows.Length));
        for (int i = 0; i < rows.Length; i++)
        {
            if (Offset + i >= items.Count) { rows[i].Clear(); continue; }
            var entry = items[Offset + i];
            rows[i].Bind(entry.Icon, entry.Name, entry.Summary, entry.Open == null ? null : entry.Open.Invoke);
        }
        empty.gameObject.SetActive(items.Count == 0);
        bool paged = items.Count > rows.Length;
        previous.Button.gameObject.SetActive(paged);
        next.Button.gameObject.SetActive(paged);
        previous.Text.text = "<";
        next.Text.text = ">";
        previous.Select(false, Offset > 0);
        next.Select(false, Offset + rows.Length < items.Count);
        count.text = paged ? $"{Offset / rows.Length + 1} / {(items.Count + rows.Length - 1) / rows.Length}" : "";
    }

    public void ClearWorldBinding()
    {
        biography?.Button.onClick.RemoveAllListeners();
        foreach (var row in rows) row.Clear();
        items.Clear();
        Offset = 0;
    }
}
