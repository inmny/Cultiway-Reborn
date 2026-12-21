using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cultiway.Core;
using Cultiway.Core.Chronicles;
using Cultiway.UI;
using Cultiway.Utils.Extension;
using NeoModLoader.api;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.Content.UI.Atlas;

/// <summary>按事实查证据，点击参与者换一册读，同一窗口保留上一页。</summary>
public sealed class WindowChronicle : AbstractWideWindow<WindowChronicle>
{
    public const string Id = "Cultiway.UI.Chronicle";
    private const int PageSize = 6;
    private static Witness next;
    private readonly Tab[] rows = new Tab[PageSize], links = new Tab[6];
    private readonly Stack<long> cursors = new();
    private Tab memorial, storage;
    private UiModal limits;
    private Tab prev, older, watch, locate, world, periods, follows, style;
    private Text heading, body, caption, page;
    private InputField search;
    private Witness focus;
    private bool byCentury, onlyWatched;
    private static readonly int StyleCount = Enum.GetValues(typeof(Prose)).Length;
    private Prose prose;
    private Chronicle book;
    private Fact selected;
    private Passage[] reading;
    private Passage[] chapters;
    private bool InVolume => !string.IsNullOrEmpty(focus.Key);
    private CancellationTokenSource request;
    private Task<Passage[]> pending;
    private float queryAt;
    private int chunk;
    /// <summary>人物卷和天下史册共用段落的相关人物、地点及作品，按身份去重。</summary>
    internal static Witness[] References(Passage passage, string subject, int limit)
    {
        var witnesses = passage.Evidence.Reverse().SelectMany(f => f.Parties);
        if (passage.Origin is { } origin) witnesses = new[] { origin.Lead }.Concat(witnesses);
        return witnesses.Where(p => p.Key != subject && !string.IsNullOrWhiteSpace(p.Name) &&
                !p.Key.StartsWith("batch:", StringComparison.Ordinal))
            .GroupBy(p => p.Key).Select(g => g.First()).Take(limit).ToArray();
    }

    /// <summary>对参与者使用其所在视角的事件题名。</summary>
    internal static string EventTitle(Fact fact, string person)
    {
        if (fact.Kind == "Born" && person != null && fact.Parties.Any(p => p.Role == "parent" && p.Key == person)) return T("Child");
        string verb = T(fact.Kind).Split('|')[0];
        return fact.Lead.Key != person && fact.Lead.Name.Length > 0 ? fact.Lead.Name + " · " + verb : verb;
    }

    private static string T(string key) => ("Cultiway.Chronicle." + key).Localize();

    internal static void Open(Witness who = default)
    {
        next = who;
        ScrollWindow.showWindow(Id);
    }

    protected override void Init()
    {
        UiMapSheet.Management(UiWindowContext.Bind(BackgroundTransform));
        var area = ((RectTransform)BackgroundTransform).rect;
        var host = Block(BackgroundTransform, "Book", 0, 0, area.width, area.height, Color.clear).rectTransform;
        var controls = host.gameObject.AddComponent<CanvasGroup>();
        string Profile(string key) => Cultiway.UI.CreatureInfoPages.ActorOverview.T(key);
        limits = UiJournalEditor.Confirm(BackgroundTransform, controls, Profile("ReduceHistory"),
            ("Light", "64 MiB", () => SetBudget(64)), ("Normal", "256 MiB", () => SetBudget(256)),
            ("Large", "1 GiB", () => SetBudget(1024)), ("Cancel", Profile("Back"), () => limits.Hide()));
        var mountains = Art(host, "Landscape", 223, 16, 323, 95, UiResources.MoonValley);
        mountains.color = new Color(1, 1, 1, .55f);
        Art(host, "Ink", 223, 49, 323, 78, UiResources.Wash);
        memorial = new Tab(host,"ReadPerson",461,31,78,26,null,()=>CreatureInfoPages.WindowMemorial.Open(Chronicle.PersonId(focus)));
        memorial.Text.text = Cultiway.UI.CreatureInfoPages.ActorOverview.T("AppearanceBook");
        storage = new Tab(host,"HistoryBudget",453,31,86,26,null,limits.Show);
        heading = Label(host, "Subject", 230, 25, 308, 40, 16, Style.Gold, TextAnchor.MiddleCenter);
        search = UiSearchField.Create(host, "Find", "", T("Search"), 193, 22).Input;
        StyleSearch(search);
        Place((RectTransform)search.transform, 20, 51, 193, 22);
        search.onValueChanged.AddListener(_ => { queryAt = Time.unscaledTime + .2f; });
        world = new Tab(host, "All", 20, 20, 61, 26, null, () => Browse(default));
        periods = new Tab(host, "Periods", 84, 20, 63, 26, null, () => Browse(default, true));
        follows = new Tab(host, "Following", 150, 20, 63, 26, null, () => Browse(default, false, true));
        for (int i = 0; i < rows.Length; i++)
        {
            int index = i;
            rows[i] = new Tab(host, "Record" + i, 20, 79 + i * 32, 193, 30, null, () => Select(index));
        }
        prev = new Tab(host, "Newer", 20, 277, 58, 25, null, () => Turn(true));
        older = new Tab(host, "Older", 155, 277, 58, 25, null, () => Turn(false));
        prev.Text.text = "<";
        older.Text.text = ">";
        page = Label(host, "Page", 79, 277, 74, 24, 10, Style.Ivory, TextAnchor.MiddleCenter);
        caption = Label(host, "Caption", 233, 74, 302, 20, 10, Style.Jade, TextAnchor.MiddleCenter);
        Rule(host, 230, 101, 310);
        body = Label(host, "Passage", 231, 109, 306, 92, 11, Style.Ivory, TextAnchor.UpperLeft);
        body.horizontalOverflow = HorizontalWrapMode.Wrap;
        body.supportRichText = false;
        body.verticalOverflow = VerticalWrapMode.Truncate;
        Fit(body, 9);
        for (int i = 0; i < links.Length; i++)
        {
            int index = i;
            links[i] = new Tab(host, "Follow" + i, 228 + i % 3 * 105, 205 + i / 3 * 29, 102, 27, null, () => Browse(references[index]));
        }
        Rule(host, 230, 268, 310);
        watch = new Tab(host, "Watch", 228, 277, 102, 25, null, () =>
        {
            bool enabled = !book.Watching(focus.Key);
            book.Watch(focus.Key, enabled);
            if (enabled && Chronicle.PersonId(focus) > 0 && World.world.units.get(Chronicle.PersonId(focus)) is { } actor && actor.isAlive())
                Autonomy.People.Remember(actor, null, true);
            ShowWatch();
        });
        style = new Tab(host, "Prose", 333, 277, 102, 25, null, () => { prose = (Prose)(((int)prose + 1) % StyleCount); Refresh(); });
        locate = new Tab(host, "Locate", 438, 277, 103, 25, null, Locate);
    }

    public override void OnNormalEnable()
    {
        book = WorldChronicle.Book;
        world.Text.text = T("All");
        periods.Text.text = T("Century");
        follows.Text.text = T("Watch");
        locate.Text.text = T("Focus");
        prose = Prose.Life;
        Browse(next);
        next = default;
    }

    private void Browse(Witness person, bool century = false, bool following = false)
    {
        focus = person;
        byCentury = century;
        onlyWatched = following;
        search.SetTextWithoutNotify("");
        search.gameObject.SetActive(!century);
        world.Select(person.Key == null && !century && !following);
        periods.Select(century);
        follows.Select(following);
        bool personal = Chronicle.PersonId(focus) > 0;
        memorial.Button.gameObject.SetActive(personal);
        storage.Button.gameObject.SetActive(!InVolume);
        ShowBudget();
        Place(heading.rectTransform,230,25,personal || !InVolume ? 217 : 308,40);
        heading.supportRichText = false;
        heading.text = person.Name ?? T(century ? "Century" : following ? "Watch" : "Title");
        ShowWatch();
        cursors.Clear();
        chunk = 0;
        Refresh();
    }

    private void ShowBudget()
    {
        var stats = book.Storage();
        storage.Text.text = string.Format(Cultiway.UI.CreatureInfoPages.ActorOverview.T("HistoryBudget"), book.HistoryBudget >> 20);
        var text = string.Format(Cultiway.UI.CreatureInfoPages.ActorOverview.T("ArchiveSizes"),
            stats.Public / 1024d, stats.Personal / 1024d, stats.Pinned / 1024d, stats.Pending, book.Reduced);
        UiTooltip.Set(storage.Button.gameObject, storage.Text.text, text);
        storage.Button.GetComponent<TipButton>().showOnClick = false;
    }

    private void SetBudget(long mib)
    {
        limits.Hide();
        book.HistoryBudget = mib << 20;
        ShowBudget();
        Refresh();
    }

    private void ShowWatch()
    {
        bool following = focus.Key != null && book.Watching(focus.Key);
        watch.Text.text = T(following ? "Unwatch" : "Watch");
        watch.Select(following, focus.Key != null);
    }

    private void CancelRead()
    {
        request?.Cancel();
        request?.Dispose();
        request = null;
        pending = null;
    }

    /// <summary>读一批后在后台编排，输入变化和切图时丢弃过期结果。</summary>
    private void Refresh()
    {
        CancelRead();
        queryAt = 0;
        selected = null;
        caption.text = "";
        body.text = "";
        foreach (var link in links) link.Button.gameObject.SetActive(false);
        foreach (var row in rows) row.Button.gameObject.SetActive(false);
        locate.Select(false, false);
        prev.Select(false, false);
        older.Select(false, false);
        style.Text.text = T(prose.ToString());
        style.Select(false, !byCentury);
        var narrator = Narrator.Current;
        if (byCentury)
        {
            int year = WorldCalendar.Year(World.world.getCurWorldTime());
            reading = book.Periods().Skip(chunk * PageSize).Take(PageSize + 1).Select(p => narrator.Century(book, p, year)).ToArray();
            Render();
            return;
        }
        Fact[] facts;
        chapters = null;
        if (focus.Key?.StartsWith("actor:", StringComparison.Ordinal) == true && long.TryParse(focus.Key.Substring(6), out long id))
        {
            facts = Autonomy.People.Biography(id, focus.Name).Where(Match).ToArray();
        }
        else if (InVolume) facts = book.Read(focus.Key, 1024).Where(Match).ToArray();
        else
        {
            facts = book.Read(limit: PageSize + 1, before: cursors.Count == 0 ? long.MaxValue : cursors.Peek(), query: search.text, onlyWatched: onlyWatched, kinds: narrator.Matching(search.text));
            more = facts.Length > PageSize;
            if (more) Array.Resize(ref facts, PageSize);
        }
        if (facts.Length > 0) last = facts[facts.Length - 1].Id;
        request = new CancellationTokenSource();
        pending = narrator.WriteAsync(facts, focus.Key, prose, request.Token, book);
    }

    private bool Match(Fact f) => string.IsNullOrEmpty(search.text) || f.Subject.Contains(search.text) ||
        T(f.Kind).Contains(search.text) || f.Parties.Any(person => person.Name.Contains(search.text));

    private bool more;
    private long last;
    private void LateUpdate()
    {
        if (book != WorldChronicle.Book) { CancelRead(); GetComponent<ScrollWindow>().clickHide(); return; }
        if (queryAt > 0 && Time.unscaledTime >= queryAt) { cursors.Clear(); chunk = 0; Refresh(); }
        if (pending?.IsCompleted != true) return;
        var finished = pending;
        pending = null;
        var result = finished.GetAwaiter().GetResult();
        if (!InVolume || prose == Prose.Annals) Array.Reverse(result);
        if (InVolume)
        {
            chapters = result;
            ReadChapter();
            return;
        }
        reading = result;
        Render();
    }

    private void ReadChapter()
    {
        chunk = Math.Min(chunk, Math.Max(0, chapters.Length - 1) / PageSize);
        reading = chapters.Skip(PageSize * chunk).Take(PageSize).ToArray();
        more = (chunk + 1) * PageSize < chapters.Length;
        Render();
    }

    private void Turn(bool back)
    {
        if (back && chunk == 0 || pending != null) return;
        if (InVolume)
        {
            chunk += back ? -1 : 1;
            ReadChapter();
            return;
        }
        if (!byCentury)
        {
            if (back) cursors.Pop();
            else cursors.Push(last);
        }
        chunk += back ? -1 : 1;
        Refresh();
    }

    private void Render()
    {
        prev.Select(false, chunk > 0);
        older.Select(false, byCentury ? reading.Length > PageSize : more);
        page.text = (chunk + 1).ToString();
        for (int i = 0; i < Math.Min(PageSize, reading.Length); i++)
        {
            var passage = reading[i];
            var anchor = passage.Evidence.LastOrDefault();
            rows[i].Button.gameObject.SetActive(true);
            rows[i].Text.text = byCentury ? passage.Text.Split('·')[0] :
                anchor.At.Year + " · " + (anchor.Lead.Name.Length > 0 ? anchor.Lead.Name : T("Unnamed")) + " · " + T(anchor.Kind).Split('|')[0];
            if (!byCentury && anchor.Kind == "Born" && focus.Key != null && anchor.Parties.Any(p => p.Role == "parent" && p.Key == focus.Key))
                rows[i].Text.text = anchor.At.Year + " · " + EventTitle(anchor, focus.Key);
            if (!string.IsNullOrEmpty(passage.Heading))
                rows[i].Text.text = passage.Evidence[0].At.Year + " · " + passage.Heading;
            rows[i].Text.supportRichText = false;
        }
        if (reading.Length == 0) { body.text = T("Empty"); return; }
        Select(0);
    }

    private Witness[] references = Array.Empty<Witness>();
    private void Select(int index)
    {
        for (int i = 0; i < rows.Length; i++) rows[i].Select(i == index);
        var passage = reading[index];
        selected = passage.Evidence.LastOrDefault();
        var story = reading.Take(Math.Min(PageSize, reading.Length)).Select(p => p.Text);
        string full = string.Join("", story);
        body.text = InVolume && prose != Prose.Annals && full.Length < 165 && reading.Length <= 6 ? full : passage.Text;
        string evidence = string.Join("  ·  ", passage.Evidence.Take(4).Where(f => f.Id > 0).Select(f => "#" + f.Id));
        caption.text = book.Summarized > 0 ? T("Gap") : evidence;
        if (passage.Evidence.Count > 4) caption.text = passage.Evidence[0].At.Year + " — " + selected.At.Year + "  ·  " + passage.Evidence.Count + " " + T("Recent");
        if (selected?.At.Space > 0 && passage.Evidence.Count == 1) caption.text += "   ·   " + selected.At.Local.ToString("0.#") + " s";
        if (passage.Origin is { } origin) caption.text += "  ·  " + T("Origin") + " #" + origin.Id;
        references = References(passage, focus.Key, links.Length);
        for (int i = 0; i < links.Length; i++)
        {
            links[i].Button.gameObject.SetActive(i < references.Length);
            if (i < references.Length) { links[i].Text.supportRichText = false; links[i].Text.text = references[i].Name; }
        }
        locate.Select(false, selected != null && selected.At.X >= 0 && selected.At.Y >= 0 && !byCentury &&
            (selected.At.Space == 0 || ModClass.I.SubWorldManager.Worlds.Any(s => s.InstanceId == selected.At.Space)));
    }

    private void Locate()
    {
        if (book != WorldChronicle.Book || selected == null) return;
        var at = selected.At;
        GetComponent<ScrollWindow>().clickHide();
        ModClass.I.SubWorldManager.LocateHistory(at.Space, at.X, at.Y);
    }

    public override void OnNormalDisable()
    {
        limits.Hide();
        CancelRead();
        reading = null;
        chapters = null;
        book = null;
        selected = null;
    }
}
