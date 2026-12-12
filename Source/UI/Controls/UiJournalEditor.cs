using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.UI;

/// <summary>宽参数编辑共用的卷册。预览、草稿状态和确认区固定，只有参数页滚动。</summary>
internal sealed class UiJournalEditor
{
    internal readonly UiJournal Journal;
    internal readonly UiScrollPane Parameters;
    internal readonly InputField Name;
    internal readonly Text State;
    internal readonly RectTransform Footer;
    private readonly Tab[] pages;
    private readonly Tab compare;
    private int current = -1;
    internal bool Original { get; private set; }
    internal RectTransform Stage => Journal.Stage;

    internal UiJournalEditor(UiWindowContext context, float width, string name, string[] labels,
        Action<int> select, Action show, bool selection = false)
    {
        UiWideWindowFit.Attach(context.Background);
        Journal = new UiJournal(context, UiResources.MoonValley, width);
        var host = Journal.Details;
        float height = host.rect.height;
        float stageWidth = Stage.rect.width;
        var shade = Art(Stage, "Shade", -10, -3, stageWidth + 26, height + 6, UiResources.Shade);
        shade.color = Style.Dusk;
        Art(Stage, "Foot", -32, height - 126, stageWidth + 44, 136, UiResources.Wash);
        host.gameObject.AddComponent<UiJournalEditScope>();
        Name = UiElements.CreateInput(host, "Name", "", name, width - 116, 24);
        StyleSearch(Name);
        Place((RectTransform)Name.transform, 3, 8, width - 116, 24);
        pages = new Tab[labels.Length];
        float step = width / labels.Length;
        for (int i = 0; i < labels.Length; i++)
        {
            int index = i;
            pages[i] = new Tab(host, "Page" + index, step * i, 36, step - 1, 26, null, () => select(index));
            pages[i].Text.text = labels[i];
        }
        float top = selection ? 93 : 67;
        Rule(host, 4, top - 3, width - 8);
        Parameters = UiScrollPane.CreateVertical(host, "Parameters", width - 4, height - top - 41);
        Parameters.AttachOriginalScrollbar(context.ScrollbarTemplate);
        Place(Parameters.Root, 2, top, width - 4, height - top - 41);
        Rule(host, 4, height - 37, width - 8);
        Footer = Block(host, "Footer", 0, height - 34, width, 30, Color.clear).rectTransform;
        compare = new Tab(Stage, "Compare", (stageWidth - 122) / 2, 8, 122, 28, null, () =>
        {
            SetComparison(!Original);
            show();
        });
        State = Label(Stage, "State", 1, Stage.rect.height - 41, stageWidth - 2, 36, UiJournalStyle.Caption,
            Style.Jade, TextAnchor.MiddleCenter);
    }

    internal void SetComparison(bool original, bool enabled = true)
    {
        Original = enabled && original;
        compare.Text.text = TextOf(!enabled ? "Current" : Original ? "Original" : "Draft");
        compare.Select(Original, enabled);
        if (!enabled) compare.Text.color = Style.Gold;
    }

    internal void Select(int page)
    {
        if (current != page) Parameters.ResetToTop();
        current = page;
        for (int i = 0; i < pages.Length; i++) pages[i].Select(page == i);
    }

    internal static string TextOf(string key) => LocalizedTextManager.getText("Cultiway.Workshop." + key);

    /// <summary>按当前行宽均分撤销、保存等命令。</summary>
    internal static Button Command(RectTransform host, int index, int count, string id, string text, UnityAction choose,
        bool primary = false, float y = 0)
    {
        float width = host.rect.width / count;
        var tab = new Tab(host, id, index * width, y, width - 1, 28, null, choose);
        tab.Text.text = text;
        tab.Select(primary);
        return tab.Button;
    }

    /// <summary>确认层沿用卷册的木框和题签，由原窗口管理焦点。</summary>
    internal static UiModal Confirm(Transform parent, CanvasGroup canvas, string message,
        params (string Id, string Label, UnityAction Choose)[] choices)
    {
        var background = (RectTransform)parent;
        var shade = Block(parent, "Unsaved", 0, 0, background.rect.width, background.rect.height, Style.Dusk);
        shade.raycastTarget = true;
        float x = (background.rect.width - 324) / 2, y = (background.rect.height - 100) / 2;
        var panel = Block(shade.transform, "Confirm", x, y, 324, 100, Style.Row).rectTransform;
        Art(panel, "Binding", 0, 0, 324, 100, UiResources.Binding);
        Label(panel, "Message", 16, 13, 292, 36, UiJournalStyle.Body, Style.Gold, TextAnchor.MiddleCenter).text = message;
        var actions = Block(panel, "Actions", 12, 54, 300, 30, Color.clear).rectTransform;
        for (int i = 0; i < choices.Length; i++)
            Command(actions, i, choices.Length, choices[i].Id, choices[i].Label, choices[i].Choose, i == choices.Length - 1);
        return new UiModal(shade.gameObject, canvas);
    }
}
