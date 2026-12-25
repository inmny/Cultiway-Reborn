using System;
using System.Linq;
using Cultiway.Content.Knowledge;
using Cultiway.Content.Visuals;
using Cultiway.Core.Knowledge;
using Cultiway.UI;
using Cultiway.Utils.Extension;
using UnityEngine;
using static Cultiway.UI.UiJournal;
using static Cultiway.Content.Knowledge.Scholarship;

namespace Cultiway.Content.UI.CreatureInfoPages;

/// <summary>卷首是阅读位置，不是新篇。研读、追溯和修订继续指向真实目录。</summary>
internal sealed partial class BookPage
{
    /// <summary>卷首和写作预览互不改变原有的选篇位置。</summary>
    private bool opening, preview;
    /// <summary>当前书稿的短提要。</summary>
    private string draftLead;
    /// <summary>整册目录与成书预览。</summary>
    private Tab directory, proof;

    /// <summary>目录和书稿共用翻页区。预览不遮挡改订和退稿操作。</summary>
    private void BuildReading()
    {
        directory = new Tab(Paper, "Directory", 426, 179, 104, 21, null, ChoosePart);
        proof = new Tab(Paper, "Proof", 385, 178, 186, 21, null, () =>
        {
            preview = !preview;
            Refresh();
        });
        comment.onEndEdit.AddListener(_ =>
        {
            if (mode == Mode.Compose && person != null && !person.isRekt()) Refresh();
        });
    }

    /// <summary>从卷首溯源时选取书封上的主篇。</summary>
    private int MainPart() => Array.IndexOf(Current.Chapters, new BookOutline(Current.Chapters).Main);

    /// <summary>卷首位于第一篇之前。单篇书也可返回卷首。</summary>
    private void ReadPart(int number)
    {
        if (mode != Mode.Library || Current == null) return;
        mapVisible = false;
        opening = number < 0;
        part = opening ? MainPart() : Math.Min(number, Current.Chapters.Length - 1);
        Refresh();
    }

    /// <summary>保持原目录次序，允许直接跳到附篇。</summary>
    private void ChoosePart()
    {
        if (Current?.Book == null) return;
        menu ??= WindowNewCreatureInfo.PageMenu(menuSlot);
        var choices = Current.Chapters.Select((p, i) => new UiOptionMenuOption
        {
            Label = (i + 1) + " · " + p.Title, IconPath = Topic(p).Icon, Preview = () => BookArt.Page(p), Selected = !opening && i == part,
            Select = () => ReadPart(i)
        }).ToList();
        choices.Insert(0, new UiOptionMenuOption
        {
            Label = Say("Front", CountWord(Current.Chapters.Length)), Selected = opening,
            IconPath = "ui/icons/iconBooks", Preview = () => BookArt.Cover(Current.Book), Select = () => ReadPart(-1)
        });
        menu.Show(Say("Index"), choices, true);
    }

    /// <summary>预览按书稿顺序重取可用资料。沿用篇必须仍是底本原稿。</summary>
    private Chapter[] Manuscript()
    {
        var source = Sources(person.GetExtend()).ToDictionary(p => p.Key);
        if (draft.Any(key => !source.ContainsKey(key))) return [];
        return draft.Select((key, i) => i < originals.Length && originals[i].Key == key ?
            originals[i] : source[key]).ToArray();
    }

    /// <summary>先恢复公共翻页区，再按卷首、逐篇或书稿绑定正文。正文可悬停读全文。</summary>
    private void DisplayText(Row row, Chapter page, BookEdition edition, KnowledgeRevision version)
    {
        bool bound = row?.Book != null;
        if (edition != null)
        {
            bool notes = edition.Original.SequenceEqual(row.Chapters.Select(p => p.Key));
            byline.text = Format(notes ? "Intro.Annotated" : "EditedBy", edition.Author, row.Book.data.author_name, edition.Year);
        }
        left.Button.gameObject.SetActive(bound);
        right.Button.gameObject.SetActive(bound);
        directory.Button.gameObject.SetActive(bound);
        folio.gameObject.SetActive(!bound);
        left.Button.interactable = !opening;
        right.Button.interactable = bound && (opening || part + 1 < row.Chapters.Length);
        if (bound) directory.Text.text = opening ? Say("Front", CountWord(row.Chapters.Length)) :
            Format("Part", part + 1, row.Chapters.Length);
        folio.text = mode == Mode.Compose && page != null && draft.Contains(page.Key)
            ? Format("InDraft", draft.IndexOf(page.Key) + 1) : "";

        BookIntroduction intro = bound && opening ? BookIntroduction.For(row.Book) : null;
        if (page != null) Figure(page, Topic(page));
        if (mode == Mode.Compose && draft.Count > 0 && Controlled)
        {
            var pages = Manuscript();
            var basis = parent > 0 ? World.world.books.get(parent) : null;
            if (pages.Length == 0 || parent > 0 && (basis == null || basis.isRekt()))
                draftLead = Text("LearnFirst");
            else
            {
                var change = basis == null ? null : Editions.Describe(basis, person.id, comment.text, originals, pages);
                var manuscript = new BookIntroduction(pages, change);
                draftLead = preview ? Format("Draft", pages.Length, Limit) : manuscript.Brief;
                proof.Button.gameObject.SetActive(true);
                proof.Text.text = Say(preview ? "Source" : "Preview");
                folio.gameObject.SetActive(false);
                if (preview)
                {
                    intro = manuscript;
                    title.text = Say("PreviewName");
                    drawing.gameObject.SetActive(true);
                    foreach (var image in strokes) image.enabled = false;
                    foreach (var symbol in symbols) symbol.enabled = false;
                    cover.enabled = true;
                    cover.sprite = BookArt.Render(pages, change);
                }
            }
        }
        body.text = intro?.Opening ?? (page == null ? Text(mode + "Help") : ChapterText(page, edition, version));
        FitReading(intro != null);
        UiTooltip.Set(body.gameObject, title.text, intro?.Full ?? body.text);
        body.raycastTarget = true;
    }

    /// <summary>按真实字宽排卷首。先尝试略收右边距，避开孤立的标点，再考虑缩小字号。</summary>
    private void FitReading(bool front)
    {
        const int width = 197;
        var area = body.rectTransform;
        body.resizeTextForBestFit = !front;
        body.fontSize = 11;
        area.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        if (!front) return;
        // Unity 的整词缩放常把连续的中文压到最小字号。沿用原版折行，只检查折行处。
        int fallback = 0;
        for (int size = 11; size >= 7; size--)
        {
            body.fontSize = size;
            for (int inset = 0; inset <= 2 * size; inset += size)
            {
                area.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width - inset);
                if (body.preferredHeight > area.rect.height) break;
                if (!Chinese || !body.cachedTextGeneratorForLayout.lines.Any(line =>
                    line.startCharIdx > 0 && line.startCharIdx < body.text.Length &&
                    "，。；、：！？）》".Contains(body.text[line.startCharIdx]))) return;
                if (fallback == 0) fallback = size;
            }
            if (fallback > size) break;
        }
        area.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        body.fontSize = Math.Max(7, fallback);
    }

    /// <summary>细目保留数值、来源和逐篇变化，编者注与自动说明分开。</summary>
    private string ChapterText(Chapter page, BookEdition edition, KnowledgeRevision version)
    {
        var facts = PageFacts.Of(page);
        string text = Topic(page).Name + " · " + page.Title;
        if (edition != null)
        {
            string change = part >= edition.Original.Length ? "Supplement" :
                edition.Original[part] == page.Key ? "Kept" : "Updated";
            text = Text(change) + " · " + text;
        }
        string content = facts.Account ?? facts.Lead;
        if (facts.Detail != null && !content.Contains(facts.Detail)) content += "\n" + facts.Detail;
        text += "\n" + content;
        if (edition != null)
        {
            if (BookIntroduction.Amendments(edition, part) is { Length: > 0 } updates) text += "\n" + updates;
            if (!string.IsNullOrWhiteSpace(edition.Note)) text += "\n" + Text("Comment") + edition.Note;
            text += "\n" + Format("Based", edition.Title);
        }
        if (version?.Sources.Length > 0)
        {
            string derived = Format("Derived", version.Author, version.Year,
                JoinNames(version.Sources.Select(key => KnowledgeRegistry.Find(key)?.Title)));
            if (mode == Mode.Learned) byline.text = derived;
            else text += "\n" + derived;
        }
        return text;
    }
}
