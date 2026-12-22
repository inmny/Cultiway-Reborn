using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cultiway.Content.UI.Atlas;
using Cultiway.Core.Chronicles;
using Cultiway.UI;
using Cultiway.UI.CreatureInfoPages;
using Cultiway.UI.Prefab;
using Cultiway.Utils.Extension;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;
using static Cultiway.UI.CreatureInfoPages.ActorOverview;

namespace Cultiway.Content.UI.CreatureInfoPages;

/// <summary>年表与人物传记共读一份个人卷。左页按时点查事，右页按证据回到对应篇章。</summary>
internal sealed class LifeScroll : JournalSpread
{
    private static readonly Prose[] Styles = { Prose.Life, Prose.Biography, Prose.Brief, Prose.Annals };
    /// <summary>年表仅绑定当前四项。</summary>
    private readonly Entry[] rows = new Entry[4];
    private readonly Tab[] modes = new Tab[Styles.Length], references = new Tab[3];
    private Tab newer, older, previous, next, inspect, archive;
    private Text count, heading, body, position, date;
    private RectTransform article;
    private UiScrollPane scroll;
    /// <summary>按主图身份读取资料，后台只接收事实值。关窗、换人和换世界都撤销原请求。</summary>
    private Chronicle book;
    private Witness focus;
    private Actor actor;
    private CancellationTokenSource request;
    private Task<Passage[]> pending;
    private Fact[] facts = Array.Empty<Fact>();
    private Passage[] story = Array.Empty<Passage>();
    private Witness[] parties = Array.Empty<Witness>();
    private int selected, section;
    private Prose style;
    private Action view;

    internal static void Setup(CreatureInfoPage page) => Setup(page,WindowNewCreatureInfo.PageScrollbarTemplate);

    internal static void Setup(CreatureInfoPage page, Transform scrollbar) => page.gameObject.AddComponent<LifeScroll>().Build(scrollbar);
    private static string History(string key) => ("Cultiway.Chronicle." + key).Localize();

    private void Build(Transform scrollbar)
    {
        BuildPaper();
        for (int i = 0; i < modes.Length; i++)
        {
            int index = i;
            modes[i] = new Tab(Paper, "Prose" + Styles[i], 242 + 62 * i, 15, 60, 25, null, () => Read(Styles[index]));
        }
        archive = new Tab(Paper, "Biography", 497, 15, 81, 25, "cultiway/icons/cultilog/log_cat_book", () => WindowChronicle.Open(focus));
        Block(Paper, "Thread", 33, 57, 1, 164, Ink.Divider);
        for (int i = 0; i < rows.Length; i++)
        {
            var slot = Block(Paper, "Moment", 21, 51 + i * 44, 236, 44, Color.clear);
            rows[i] = new Entry(slot.transform, "JournalEntry", 44, true);
        }
        Block(Paper, "Fold", 259, 58, 1, 163, Ink.Divider);
        newer = new Tab(Paper, "Earlier", 25, 239, 50, 26, null, () => TurnYear(-1));
        older = new Tab(Paper, "Later", 198, 239, 50, 26, null, () => TurnYear(1));
        newer.Text.text = "<";
        older.Text.text = ">";
        count = Label(Paper, "DatePage", 77, 239, 119, 26, 12, Style.Gold, TextAnchor.MiddleCenter);
        article = Block(Paper, "Article", 270, 53, 308, 172, Color.clear).rectTransform;
        Art(article, "InkHeading", 1, 3, 303, 25, UiInk.Wash);
        heading = Label(article, "Topic", 10, 3, 284, 25, 14, Style.Ivory, TextAnchor.MiddleCenter);
        heading.color = Style.Ivory;
        heading.supportRichText = false;
        date = Label(article, "Date", 7, 29, 295, 17, 10, Style.Gold, TextAnchor.MiddleCenter);
        scroll = UiScrollPane.CreateVertical(article, "Reading", 304, 92);
        Place(scroll.Root, 1, 46, 304, 92);
        scroll.AttachOriginalScrollbar(scrollbar);
        body = Label(scroll.Content, "Passage", 0, 0, 280, 88, 12, Style.Ivory, TextAnchor.UpperLeft);
        body.supportRichText = false;
        body.resizeTextForBestFit = false;
        body.fontStyle = FontStyle.Normal;
        body.lineSpacing = 1.25f;
        body.horizontalOverflow = HorizontalWrapMode.Wrap;
        body.verticalOverflow = VerticalWrapMode.Overflow;
        for (int i = 0; i < references.Length; i++)
        {
            int index = i;
            references[i] = new Tab(article, "Witness" + i, 4 + i * 100, 145, 97, 25, null, () => Visit(parties[index]));
            references[i].Button.gameObject.AddComponent<UiBoundPress>();
            references[i].Text.supportRichText = false;
        }
        previous = new Tab(Paper, "PrevPassage", 275, 239, 39, 26, null, () => TurnPassage(-1));
        next = new Tab(Paper, "NextPassage", 412, 239, 39, 26, null, () => TurnPassage(1));
        previous.Text.text = "<";
        next.Text.text = ">";
        position = Label(Paper, "Part", 315, 239, 96, 26, 11, Style.Jade, TextAnchor.MiddleCenter);
        inspect = new Tab(Paper, "OpenMoment", 469, 239, 105, 26, null, () => view?.Invoke());
        inspect.Button.gameObject.AddComponent<UiBoundPress>();
    }

    /// <summary>由统一人物查询补齐旧档、名册与本世界的纪事。</summary>
    internal static void Show(CreatureInfoPage page, Actor actor)
    {
        var self = page.GetComponent<LifeScroll>();
        self.ClearWorldBinding();
        self.BindHeading(actor, "Life");
        self.actor = actor;
        self.Begin(WorldChronicle.ActorRef(actor),Autonomy.People.Biography(actor.id, actor.getName()));
    }

    /// <summary>故人生平和身后影响沿用相同的年表、文体与异步排版。</summary>
    internal void Past(Witness subject, Fact[] rows, bool legacy)
    {
        ClearWorldBinding();
        BindHeading(subject.Name, legacy ? "Afterlife" : "Life", false);
        Begin(subject,rows);
    }

    private void Begin(Witness subject, Fact[] records)
    {
        focus = subject;
        book = WorldChronicle.Book;
        facts = records;
        archive.Text.text = History("Title");
        selected = 0;
        BindDates();
        Read(Prose.Life);
    }

    /// <summary>切换文体沿用选中的事实，叙事任务与史册共用缓存和撤销机制。</summary>
    private void Read(Prose mode)
    {
        Cancel();
        style = mode;
        for (int i = 0; i < modes.Length; i++)
        {
            modes[i].Text.text = History(Styles[i].ToString());
            modes[i].Select(Styles[i] == style);
        }
        story = Array.Empty<Passage>();
        heading.text = T("Reading");
        date.text = body.text = position.text = "";
        previous.Select(false, false);
        next.Select(false, false);
        foreach (var link in references) link.Button.gameObject.SetActive(false);
        request = new CancellationTokenSource();
        pending = Narrator.Current.WriteAsync(facts, focus.Key, style, request.Token, book);
    }

    private void LateUpdate()
    {
        if (pending?.IsCompleted != true) return;
        var completed = pending;
        pending = null;
        if (book != WorldChronicle.Book || actor != null && actor.isRekt() || completed.IsCanceled) return;
        story = completed.GetAwaiter().GetResult();
        ShowSelected();
    }

    /// <summary>同年内沿用史册的事件顺序。选中第二次可直接打开具体对象。</summary>
    private void BindDates()
    {
        int page = selected / rows.Length;
        int pages = (facts.Length + rows.Length - 1) / rows.Length;
        count.text = pages > 0 ? $"{T("Timeline")}  {page + 1} / {pages}" : "";
        newer.Select(false, page > 0);
        older.Select(false, page + 1 < pages);
        view = null;
        for (int i = 0; i < rows.Length; i++)
        {
            int index = page * rows.Length + i;
            if (index >= facts.Length) { rows[i].Clear(); continue; }
            var fact = facts[index];
            var link = actor == null ? WindowMemorial.Link(fact, focus) : ActorJournal.Link(actor, fact);
            string label = ActorJournal.Describe(fact, focus.Key);
            rows[i].Bind(link.Icon, label, Date.getDate(fact.At.Time), () => Select(index));
            rows[i].Highlight(index == selected);
            if (index != selected) continue;
            view = link.Open;
            inspect.Text.text = link.Action;
            inspect.Button.GetComponent<UiBoundPress>().Bind(fact);
        }
        inspect.Button.gameObject.SetActive(view != null);
    }

    private void Select(int index)
    {
        if (selected == index && view != null) { view(); return; }
        selected = index;
        BindDates();
        if (pending == null) ShowSelected();
    }

    private void TurnYear(int direction)
    {
        int target = (selected / rows.Length + direction) * rows.Length;
        if (target >= 0 && target < facts.Length) Select(target);
    }

    private void ShowSelected()
    {
        if (facts.Length == 0) { heading.text = History("Empty"); return; }
        var fact = facts[selected];
        section = Array.FindIndex(story, p => p.Evidence.Contains(fact));
        // 简明篇可能略去此事。此时提供它本身的编年原文，避免把邻近篇章误标成出处。
        if (section < 0)
        {
            var annal = Narrator.Current.Write(new[] { fact }, focus.Key, Prose.Annals)[0];
            Render(annal);
        }
        else Render(story[section]);
    }

    private void TurnPassage(int step)
    {
        int target = section + step;
        if (target < 0 || target >= story.Length) return;
        section = target;
        var passage = story[section];
        int index = Array.IndexOf(facts, passage.Evidence.LastOrDefault());
        if (index >= 0) selected = index;
        BindDates();
        Render(passage);
    }

    /// <summary>段落下方的链接仅来自本段证据，年表选项和相邻证据保持同步。</summary>
    private void Render(Passage passage)
    {
        var first = passage.Evidence[0];
        var last = passage.Evidence[passage.Evidence.Count - 1];
        heading.text = passage.Heading ?? ActorJournal.Describe(facts[selected], focus.Key);
        string years = first.At.Year == last.At.Year ? Date.getDate(first.At.Time) : first.At.Year + " — " + last.At.Year;
        date.text = years + "    ·    " + string.Format(T("Evidence"), passage.Evidence.Count);
        if (passage.Origin != null) date.text += "    ·    " + History("Origin") + " #" + passage.Origin.Id;
        body.text = "　" + passage.Text;
        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)scroll.Content);
        body.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Ceil(body.preferredHeight) + 3);
        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)scroll.Content);
        scroll.SetScrollbarVisible(body.rectTransform.rect.height + 4 > scroll.Viewport.rect.height);
        scroll.ResetToTop();
        previous.Select(false, section > 0);
        next.Select(false, section + 1 < story.Length);
        position.text = section < 0 ? History("Annals") : $"{T("Passages")}  {section + 1} / {story.Length}";
        parties = WindowChronicle.References(passage, focus.Key, references.Length);
        for (int i = 0; i < references.Length; i++)
        {
            bool show = i < parties.Length;
            references[i].Button.gameObject.SetActive(show);
            if (!show) continue;
            references[i].Text.text = parties[i].Name;
            references[i].Button.GetComponent<UiBoundPress>().Bind(parties[i].Key);
        }
        UiInkVolume.Turn(article);
    }

    private void Visit(Witness person)
    {
        if (book != WorldChronicle.Book) return;
        if (actor == null)
        {
            if (Chronicle.PersonId(person) is long other && other > 0 && Autonomy.People.Departure(other) != null)
                WindowMemorial.Open(other);
            else WindowChronicle.Open(person);
            return;
        }
        foreach (var fact in story.ElementAtOrDefault(section)?.Evidence ?? new[] { facts[selected] })
        {
            if (fact.Role("level").Key != person.Key && fact.Role("work").Key != person.Key) continue;
            var link = actor == null ? WindowMemorial.Link(fact, focus) : ActorJournal.Link(actor, fact);
            if (link.Open == null) continue;
            selected = Array.IndexOf(facts, fact);
            BindDates();
            link.Open();
            return;
        }
        if (person.Key.StartsWith("actor:", StringComparison.Ordinal) && long.TryParse(person.Key.Substring(6), out long id) &&
            World.world.units.get(id) is { } target && !target.isRekt()) WindowNewCreatureInfo.Visit(target);
        else if (Chronicle.PersonId(person) > 0 && Autonomy.People.Departure(Chronicle.PersonId(person)) != null)
            WindowMemorial.Open(Chronicle.PersonId(person));
        else WindowChronicle.Open(person);
    }

    /// <summary>返回时按稳定事实号定位，旧存档无号条目按时点与种类定位。</summary>
    public override Action Remember()
    {
        if (facts.Length == 0) return null;
        var mode = style;
        long id = facts[selected].Id;
        double time = facts[selected].At.Time;
        string kind = facts[selected].Kind;
        return () =>
        {
            if (!isActiveAndEnabled) return;
            int index = Array.FindIndex(facts, f => id > 0 ? f.Id == id : f.Kind == kind && f.At.Time == time);
            if (index >= 0) selected = index;
            BindDates();
            Read(mode);
        };
    }

    private void Cancel()
    {
        request?.Cancel();
        request?.Dispose();
        request = null;
        pending = null;
    }

    private void OnDisable() => Cancel();
    private void OnEnable()
    {
        if (book != null && book == WorldChronicle.Book && story.Length == 0) Read(style);
    }

    public override void ClearWorldBinding()
    {
        Cancel();
        view = null;
        actor = null;
        book = null;
        focus = default;
        selected = section = 0;
        facts = Array.Empty<Fact>();
        story = Array.Empty<Passage>();
        parties = Array.Empty<Witness>();
        foreach (var row in rows) row.Clear();
        inspect.Button.GetComponent<UiBoundPress>().Bind(null);
    }
}
