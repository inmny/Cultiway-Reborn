using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Crafting;
using Cultiway.Content.Knowledge;
using Cultiway.Content.Visuals;
using Cultiway.Content.Sects;
using Cultiway.Core;
using Cultiway.Core.ControlledTasks;
using Cultiway.Core.Knowledge;
using Cultiway.UI;
using Cultiway.UI.CreatureInfoPages;
using Cultiway.UI.Prefab;
using Cultiway.Utils.Extension;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;
using static Cultiway.Content.Knowledge.Scholarship;

namespace Cultiway.Content.UI.CreatureInfoPages;

/// <summary>人物卷中的书案。左页选题或查藏书，右页逐章读原理、缺项和实际用途。</summary>
internal sealed partial class BookPage : JournalSpread
{
    private enum Mode { Compose, Library, Learned, Studies }
    private sealed class Row(string title, Chapter[] chapters, Book book = null, Record record = null)
    {
        internal readonly string Title = title;
        internal readonly Chapter[] Chapters = chapters;
        internal readonly Book Book = book;
        internal readonly Record Study = record;
    }

    private Actor person;
    private Mode mode;
    private readonly List<string> draft = new();
    private readonly List<Row> visible = new();
    private readonly Tab[] modes = new Tab[4];
    private readonly Entry[] rows = new Entry[4];
    private int index, part;
    private string kind;
    private Tab filter, previous, next, left, right, primary, secondary;
    private Text pagination, title, byline, body, notice, folio;
    private InputField search, nameField, comment;
    private Tab revise, abandon, diagram;
    private bool mapVisible;
    private long parent;
    private Chapter[] originals = [];
    private UiOptionMenu menu;
    private RectTransform drawing, menuSlot;
    private Image cover;
    private readonly Image[] symbols = new Image[InscribedDevices.MaxNodes];
    private readonly Image[] strokes = new Image[InscribedDevices.MaxNodes * 2];
    private Row Current => index >= 0 && index < visible.Count ? visible[index] : null;
    private bool Controlled => person != null && !person.isRekt() && person.isAlive() &&
        WindowNewCreatureInfo.ViewedActor == person && ControllableUnit.count() == 1 &&
        ControllableUnit.getControllableUnit() == person && !ModClass.I.SubWorldManager.IsAway(person);

    internal static void Setup(CreatureInfoPage page) => page.gameObject.AddComponent<BookPage>().Build();

    internal static void Show(CreatureInfoPage page, Actor actor)
    {
        var view = page.GetComponent<BookPage>();
        view.ClearWorldBinding();
        view.person = actor;
        view.BindHeading(actor, "Books");
        view.Change(Mode.Library);
    }

    private void Build()
    {
        BuildPaper();
        for (int i = 0; i < modes.Length; i++)
        {
            var value = (Mode)i;
            modes[i] = new Tab(Paper, value.ToString(), 264 + i * 80, 14, 76, 26, null, () => Change(value));
        }
        filter = new Tab(Paper, "Subjects", 23, 55, 77, 23, null, ChooseKind);
        search = UiSearchField.Create(Paper, "Search", "", Text("Search"), 152, 23).Input;
        Place((RectTransform)search.transform, 105, 55, 152, 23);
        StyleSearch(search);
        search.onValueChanged.AddListener(_ => Reload());
        for (int i = 0; i < rows.Length; i++)
        {
            var host = Block(Paper, "Record" + i, 21, 79 + i * 37, 236, 37, Color.clear);
            rows[i] = new Entry(host.transform, "Open", 44);
            host.transform.localScale = new Vector3(1, .83f, 1);
        }
        Block(Paper, "Fold", 262, 59, 1, 159, Ink.Divider);
        previous = new Tab(Paper, "Prev", 23, 239, 44, 26, null, () => Select((index / 4 - 1) * 4));
        next = new Tab(Paper, "Next", 213, 239, 44, 26, null, () => Select((index / 4 + 1) * 4));
        pagination = Label(Paper, "Page", 71, 239, 138, 26, 11, Style.Gold, TextAnchor.MiddleCenter);
        Art(Paper, "WashTitle", 272, 54, 306, 27, UiInk.Wash);
        title = Label(Paper, "BookTitle", 279, 54, 294, 27, 15, Style.Ivory, TextAnchor.MiddleCenter);
        title.color = Style.Ivory;
        nameField = UiElements.CreateInput(Paper, "VolumeName", "", Text("Name"), 290, 22);
        Place((RectTransform)nameField.transform, 279, 80, 290, 22);
        nameField.characterLimit = 28;
        StyleSearch(nameField);
        comment = UiElements.CreateInput(Paper, "Comment", "", Text("Note"), 300, 22);
        Place((RectTransform)comment.transform, 275, 199, 300, 22);
        comment.characterLimit = 60;
        StyleSearch(comment);
        byline = Label(Paper, "Origin", 275, 82, 300, 18, 10, Style.Gold, TextAnchor.MiddleCenter);
        menuSlot = Block(Paper, "MenuPlace", 272, 55, 304, 166, Color.clear).rectTransform;
        drawing = Block(Paper, "Figure", 273, 101, 104, 100, Color.clear).rectTransform;
        cover = Art(drawing, "Cover", 10, 0, 84, 84, "ui/icons/iconBooks");
        diagram = new Tab(Paper, "DiagramView", 276, 181, 99, 20, null, () =>
        {
            mapVisible = !mapVisible;
            Refresh();
        });
        cover.preserveAspect = true;
        for (int i = 0; i < strokes.Length; i++) strokes[i] = Block(drawing, "Line", 0, 0, 1, 1, Ink.Gold);
        for (int i = 0; i < symbols.Length; i++)
        {
            symbols[i] = Art(drawing, "Symbol", 0, 0, 17, 17, "ui/icons/iconBooks");
            symbols[i].preserveAspect = true;
        }
        body = Label(Paper, "Chapter", 387, 103, 186, 76, 11, Style.Ivory, TextAnchor.MiddleLeft);
        body.horizontalOverflow = HorizontalWrapMode.Wrap;
        foreach (var label in new[] { title, byline, body }) label.supportRichText = false;
        left = new Tab(Paper, "Earlier", 385, 179, 38, 21, null, () => Turn(-1));
        right = new Tab(Paper, "Later", 533, 179, 38, 21, null, () => Turn(1));
        previous.Text.text = left.Text.text = "<";
        next.Text.text = right.Text.text = ">";
        folio = Label(Paper, "Folio", 426, 179, 104, 21, 10, Style.Jade, TextAnchor.MiddleCenter);
        notice = Label(Paper, "Hint", 275, 202, 301, 24, 11, Style.Jade, TextAnchor.MiddleCenter);
        secondary = new Tab(Paper, "Secondary", 274, 238, 92, 28, null, Alternate);
        revise = new Tab(Paper, "Revise", 369, 238, 86, 28, null, Revise);
        revise.Button.gameObject.AddComponent<UiBoundPress>();
        abandon = new Tab(Paper, "Abandon", 276, 177, 100, 22, null, Abandon);
        abandon.Text.text = Text("Abandon");
        primary = new Tab(Paper, "Primary", 458, 238, 119, 28, null, Submit);
        BuildStudies();
        primary.Button.gameObject.AddComponent<UiBoundPress>();
        secondary.Button.gameObject.AddComponent<UiBoundPress>();
    }

    private void Change(Mode value)
    {
        mode = value;
        kind = null;
        search.SetTextWithoutNotify("");
        Reload();
    }

    private void ChooseKind()
    {
        menu ??= WindowNewCreatureInfo.PageMenu(menuSlot);
        var choices = new List<UiOptionMenuOption>();
        void Add(string key, string label, string icon) => choices.Add(new UiOptionMenuOption
            { Label = label, IconPath = icon, Selected = kind == key, Select = () => { kind = key; Reload(); } });
        Add(null, Text("All"), "ui/icons/iconBooks");
        foreach (var topic in Topics) Add(topic.Key, topic.Name, topic.Icon);
        menu.Show(Text("Subjects"), choices, true);
    }

    private void Reload()
    {
        visible.Clear();
        if (person == null || person.isRekt()) return;
        var actor = person.GetExtend();
        string query = search.text.Trim();
        bool Match(string value) => value?.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0;
        bool Visible(Chapter page) => Topic(page) is { } topic && (kind == null || page.Kind == kind) &&
            (Match(page.Title) || Match(topic.Name));
        if (mode == Mode.Studies)
        {
            var sources = Sources(actor).ToDictionary(p => p.Key);
            foreach (var row in Records(actor))
                if ((kind == null || row.Kind == kind) && (Match(row.Name) || Match(row.Tag) || Match(row.Summary)))
                    visible.Add(new Row(row.Name, row.Key != null && sources.TryGetValue(row.Key, out var p) ? [p] : [], record: row));
        }
        else if (mode == Mode.Library)
        {
            if (actor.sect is { } sect && !sect.isRekt())
                foreach (var book in sect.Scriptures.Shelf(kind).Reverse())
                {
                    var pages = Volume.Contents(book).Where(p => Topic(p) != null).ToArray();
                    if (pages.Length > 0 && (Match(book.data.name) || Match(book.data.author_name) || pages.Any(Visible)))
                        visible.Add(new Row(book.data.name, pages, book));
                }
        }
        else
        {
            var source = mode == Mode.Compose ? Sources(actor) : StudyNotes.Read(actor).Reverse();
            foreach (var page in source.Where(Visible).OrderByDescending(p => Topic(p).Practice != null))
                visible.Add(new Row(page.Title, [page]));
        }
        filter.Text.text = Topics.FirstOrDefault(t => t.Key == kind)?.Name ?? Text("All");
        for (int i = 0; i < modes.Length; i++)
        {
            modes[i].Text.text = Text(((Mode)i).ToString());
            modes[i].Select((Mode)i == mode);
        }
        Select(0);
    }

    private void Select(int selected)
    {
        mapVisible = false;
        index = Mathf.Clamp(selected, 0, Mathf.Max(0, visible.Count - 1));
        part = Mathf.Max(0, Array.FindIndex(Current?.Chapters ?? [], p => p.Kind == kind));
        int first = index / rows.Length * rows.Length;
        for (int i = 0; i < rows.Length; i++)
        {
            int n = first + i;
            if (n >= visible.Count) { rows[i].Clear(); continue; }
            var row = visible[n];
            if (row.Study is { } entry)
            {
                var icon = Topics.FirstOrDefault(t => t.Key == entry.Kind)?.Icon ?? "ui/icons/iconBooks";
                rows[i].Bind(BookArt.Page(row.Chapters.FirstOrDefault()) ?? UiResources.GetSprite(icon),
                    entry.Name, entry.Tag, () => Select(n));
                rows[i].Highlight(n == index);
                continue;
            }
            var chapter = row.Chapters[0];
            var topic = Topic(chapter);
            int number = mode == Mode.Compose ? draft.IndexOf(chapter.Key) + 1 : 0;
            string state = number > 0 ? Format("InDraft", number) : topic.Name;
            if (mode == Mode.Compose && number == 0 && KnowledgeRegistry.Find(chapter.Key) is { Sources.Length: > 0 } revision)
                state = Format("Changed", revision.Author);
            if (row.Book != null) state = row.Book.data.author_name + " · " + Format("Count", row.Chapters.Length);
            var sprite = row.Book == null ? BookArt.Page(chapter) :
                BookArt.Cover(row.Book) ?? SpriteTextureLoader.getSprite("books/book_covers/" + row.Book.data.path_cover);
            rows[i].Bind(sprite, row.Title, state, () => Select(n));
            rows[i].Highlight(n == index);
        }
        previous.Button.interactable = first > 0;
        next.Button.interactable = first + 4 < visible.Count;
        pagination.text = visible.Count == 0 ? Text("Empty") : $"{first / 4 + 1} / {(visible.Count + 3) / 4}";
        Refresh();
    }

    private void Turn(int delta)
    {
        if (Current == null) return;
        mapVisible = false;
        part = Mathf.Clamp(part + delta, 0, Current.Chapters.Length - 1);
        Refresh();
    }

    private void Refresh()
    {
        var row = Current;
        diagram.Button.gameObject.SetActive(false);
        if (ShowStudies(row?.Study)) return;
        var page = row?.Chapters[part];
        var topic = Topic(page);
        var actor = person.GetExtend();
        drawing.gameObject.SetActive(page != null);
        title.text = row?.Title ?? Text("Empty");
        nameField.gameObject.SetActive(mode == Mode.Compose && Controlled);
        byline.gameObject.SetActive(!nameField.gameObject.activeSelf);
        byline.text = mode == Mode.Library && row != null ? Format("Author", row.Book.data.author_name, actor.sect.name) :
            mode == Mode.Compose ? Format("Draft", draft.Count, Limit) : Text("StudyNotes");
        string description = topic?.Explain?.Invoke(actor, page);
        body.text = page == null ? Text(mode + "Help") : topic.Name + " · " + page.Title + "\n" +
            (description == page.Title || string.IsNullOrEmpty(description) ? Format("Depth", page.Depth) : description);
        var edition = Volume.Printing(row?.Book);
        if (edition != null)
        {
            byline.text = Format("EditedBy", edition.Author, row.Book.data.author_name, edition.Year);
            string change = part >= edition.Original.Length ? "Supplement" :
                edition.Original[part] == page.Key ? "Kept" : "Updated";
            body.text = Text(change) + " · " + body.text;
            if (!string.IsNullOrWhiteSpace(edition.Note)) body.text += "\n" + Text("Comment") + edition.Note;
        }
        var version = KnowledgeRegistry.Find(page?.Key);
        string origin = version == null ? "" : string.Join("、", version.Sources.Select(key => KnowledgeRegistry.Find(key)?.Title));
        if (!string.IsNullOrEmpty(origin))
        {
            if (mode == Mode.Learned) byline.text = Format("Derived", version.Author, version.Year, origin);
            body.text += "\n" + Format("Derived", version.Author, version.Year, origin);
        }
        if (edition != null) body.text += "\n" + Format("Based", edition.Title);
        UiTooltip.Set(body.gameObject, title.text, body.text);
        body.raycastTarget = true;
        left.Button.gameObject.SetActive(row?.Chapters.Length > 1);
        right.Button.gameObject.SetActive(row?.Chapters.Length > 1);
        left.Button.interactable = part > 0;
        right.Button.interactable = part + 1 < row?.Chapters.Length;
        folio.text = row == null ? "" : mode == Mode.Compose ?
            (draft.Contains(page.Key) ? Format("InDraft", draft.IndexOf(page.Key) + 1) : "") :
            Format("Part", part + 1, row.Chapters.Length);
        if (page != null) Figure(page, topic);
        bool writing = mode == Mode.Compose;
        trail.Button.gameObject.SetActive(!writing && version != null);
        trail.Button.GetComponent<UiBoundPress>().Bind(row);
        bool editing = writing && parent > 0;
        comment.gameObject.SetActive(editing && Controlled);
        abandon.Button.gameObject.SetActive(editing);
        Place(notice.rectTransform, 275, editing ? 220 : 202, 301, editing ? 17 : 24);
        if (editing) title.text = Format("Based", World.world.books.get(parent)?.data?.name);
        int position = page == null ? -1 : draft.IndexOf(page.Key);
        bool originalSlot = editing && position >= 0 && position < originals.Length;
        secondary.Button.gameObject.SetActive(writing || mode == Mode.Library && row != null);
        secondary.Text.text = Text(!writing ? "Edit" : originalSlot ? "Revert" : position >= 0 ? "Remove" : "Append");
        secondary.Select(false, page != null && Controlled && (!originalSlot || originals[position].Key != page.Key) &&
            (writing || Editions.Available(person, row.Book)));
        bool studying = actor.E.TryGetComponent(out ResearchProject project);
        revise.Button.gameObject.SetActive(writing && page != null && (editing || topic.Experiment || studying));
        revise.Text.text = Text(editing ? "Replace" : studying ? "StopStudy" : "Research");
        revise.Select(false, Controlled && page != null && (!editing ||
            position < 0 && originals.Any(old => old.Kind == page.Kind)));
        revise.Button.GetComponent<UiBoundPress>().Bind(row);
        primary.Text.text = writing ? Format("Publish", draft.Count) :
            Text(mode == Mode.Library ? "Read" : "Practice");
        if (editing) primary.Text.text = Format("Reprint", draft.Count);
        string missing = page == null ? null : topic.Requirement?.Invoke(actor, page);
        bool ready = page != null;
        if (writing) ready = draft.Count > 0;
        if (mode == Mode.Library && row != null) ready = StudySelection.CanStudy(person, row.Book);
        if (mode == Mode.Learned) ready = topic?.Practice != null && missing == null;
        primary.Select(ready && Controlled, ready && Controlled);
        primary.Button.GetComponent<UiBoundPress>().Bind(row);
        secondary.Button.GetComponent<UiBoundPress>().Bind(row);
        notice.text = !Controlled ? Text("Observe") : missing ?? "";
        if (Controlled && mode == Mode.Library && row != null)
            notice.text = ready ? Format("Price", SectScripturePolicy.GetReadCost(person, row.Book)) :
                !row.Book.isReadyToBeRead() ? Text("Busy") :
                SectScriptureStudyPlanner.GetStudyScore(person, actor, actor.sect, row.Book) <= 0 ? Text("Known") : Text("Restricted");
        if (Controlled && writing) notice.text = draft.Count == 0 ? Text("ComposeHelp") :
            string.Join(" · ", Sources(actor).Where(p => draft.Contains(p.Key)).OrderBy(p => draft.IndexOf(p.Key)).Select(p => p.Title));
        if (Controlled && edition != null && ready)
            notice.text = Format("Delta", Editions.Remaining(actor, row.Book).Count(), row.Chapters.Length,
                SectScripturePolicy.GetReadCost(person, row.Book));
        if (Controlled && writing && studying && !editing)
            notice.text = Format("Working", project.Title);
        if (editing) notice.text = Format("Summary", draft.Take(originals.Length).Where((key, i) => key != originals[i].Key).Count(),
            draft.Count - originals.Length);
        UiTooltip.Set(notice.gameObject, title.text, notice.text);
        notice.raycastTarget = true;
    }

    /// <summary>读实际旗位与刻术画小图。画稿不参与阵法确认。</summary>
    private void Figure(Chapter page, Subject topic)
    {
        foreach (var image in strokes) image.enabled = false;
        foreach (var image in symbols) image.enabled = false;
        bool toggle = topic == Drawing && mode == Mode.Library;
        diagram.Button.gameObject.SetActive(toggle);
        diagram.Text.text = Text(mapVisible ? "Face" : "DiagramView");
        cover.enabled = topic != Drawing || toggle && !mapVisible;
        if (cover.enabled)
        {
            cover.sprite = mode == Mode.Library && part == 0 ? BookArt.Cover(Current.Book) : BookArt.Page(page);
            return;
        }
        var record = JsonConvert.DeserializeObject<ArrayDrawing>(page.Data);
        var plan = record.Plan;
        int count = record.Flags + 1;
        var points = record.Points();
        float extent = Mathf.Max(1, points.Max(p => p.magnitude));
        for (int i = 0; i < count; i++)
        {
            var offset = points[i] * ((toggle ? 30 : 39) / extent);
            points[i] = new Vector2(52 + offset.x, (toggle ? 39 : 50) - offset.y);
            var symbol = symbols[i];
            symbol.enabled = true;
            string ink = i == 0 || plan.Spells == null ? null : SpellV4Catalog.RecipeFor(plan.Spells[i - 1])?.Material;
            symbol.sprite = UiResources.GetSprite(ink == null ? "cultiway/icons/cultilog/log_cat_book" :
                "cultiway/icons/element_root/" + (ink == "metal" ? "iron" : ink)) ?? UiResources.GetSprite("ui/icons/iconBooks");
            Place(symbol.rectTransform, points[i].x - 9, points[i].y - 9, 18, 18);
        }
        int used = 0;
        void Edge(int a, int b)
        {
            var image = strokes[used++];
            image.enabled = true;
            var v = points[b] - points[a];
            var centre = (points[a] + points[b]) / 2;
            Place(image.rectTransform, centre.x - v.magnitude / 2, centre.y - .6f, v.magnitude, 1.2f);
            image.rectTransform.localRotation = Quaternion.Euler(0, 0, -Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg);
        }
        record.Lines(Edge);
    }

    private void Alternate()
    {
        if (!Controlled || Current == null) return;
        if (mode == Mode.Library)
        {
            if (!Editions.Available(person, Current.Book)) return;
            var known = new HashSet<string>(Sources(person.GetExtend()).Select(p => p.Key));
            if (Current.Chapters.Any(p => !known.Contains(p.Key))) { notice.text = Text("LearnFirst"); return; }
            parent = Current.Book.id;
            originals = Current.Chapters;
            draft.Clear();
            draft.AddRange(originals.Select(p => p.Key));
            nameField.SetTextWithoutNotify(Format("NewTitle", Current.Title));
            comment.SetTextWithoutNotify("");
            Change(Mode.Compose);
            int derived = visible.FindIndex(r => KnowledgeRegistry.Find(r.Chapters[0].Key)?.Sources.Any(draft.Contains) == true);
            if (derived >= 0) Select(derived);
            return;
        }
        if (mode != Mode.Compose) return;
        string key = Current.Chapters[0].Key;
        int slot = draft.IndexOf(key);
        if (slot >= 0 && slot < originals.Length) draft[slot] = originals[slot].Key;
        else if (!draft.Remove(key) && draft.Count < Limit && !originals.Any(o => o.Key == key)) draft.Add(key);
        Select(index);
    }

    /// <summary>同门类多篇时明确选定替换位置。生产研究从书案指定所据做法。</summary>
    private void Revise()
    {
        if (!Controlled || Current == null || mode != Mode.Compose) return;
        var page = Current.Chapters[0];
        if (parent == 0)
        {
            var actor = person.GetExtend();
            if (actor.E.HasComponent<ResearchProject>()) actor.E.RemoveComponent<ResearchProject>();
            else ResearchService.Refer(actor, page);
            Refresh();
            return;
        }
        if (draft.Contains(page.Key)) return;
        var choices = Enumerable.Range(0, originals.Length).Where(i => originals[i].Kind == page.Kind &&
            (!originals.Any(p => p.Key == page.Key) || originals[i].Key == page.Key))
            .Select(i => new UiOptionMenuOption { Label = (i + 1) + " · " + originals[i].Title,
                IconPath = Topic(page).Icon, Select = () => { draft[i] = page.Key; Select(index); } }).ToArray();
        if (choices.Length == 1) choices[0].Select();
        else if (choices.Length > 1)
        {
            menu ??= WindowNewCreatureInfo.PageMenu(menuSlot);
            menu.Show(Text("Replace"), choices);
        }
    }

    private void Abandon()
    {
        parent = 0;
        originals = [];
        draft.Clear();
        comment.SetTextWithoutNotify("");
        nameField.SetTextWithoutNotify("");
        Reload();
    }

    private void Submit()
    {
        if (!Controlled) return;
        if (mode == Mode.Compose)
        {
            var sources = Sources(person.GetExtend()).ToDictionary(p => p.Key);
            if (draft.Any(key => !sources.ContainsKey(key))) { notice.text = Text("LearnFirst"); return; }
            var chosen = draft.Select(key => sources[key]).ToArray();
            var edition = parent == 0 ? null : Editions.Prepare(person, parent, comment.text, chosen);
            if (parent != 0 && edition == null) { notice.text = Text("Invalid"); return; }
            var options = SectScriptureContributionPlanner.Shelves(person)
                .Where(s => s.Accepts(chosen, edition))
                .Select(s => new UiOptionMenuOption { Label = s.Name, IconPath = "ui/icons/iconBooks",
                    Select = () => Publish(s.Id) }).ToArray();
            if (options.Length == 0) { notice.text = Text("Full"); return; }
            if (options.Length == 1) { options[0].Select(); return; }
            menu ??= WindowNewCreatureInfo.PageMenu(menuSlot);
            menu.Show(Text("Store"), options);
        }
        else if (mode == Mode.Library && Current?.Book is { } book && StudySelection.CanStudy(person, book))
            StartOrder(ControlledTaskCommands.StudySectScripture, new() { [StudySelection.Key] = [book.id.ToString()] });
        else if (mode == Mode.Learned && Current != null)
        {
            var page = Current.Chapters[0];
            if (!StudyNotes.Read(person.GetExtend()).Any(p => p.Key == page.Key)) return;
            bool used = Topic(page)?.Practice?.Invoke(person.GetExtend(), page) == true;
            if (used) ScrollWindow.hideAllEvent(false);
            else notice.text = Text("Unavailable");
        }
    }

    private void Publish(string destination)
    {
        if (!Controlled || mode != Mode.Compose) return;
        StartOrder(ControlledTaskCommands.WriteBook, new()
        {
            ["title"] = [nameField.text], ["parent"] = [parent.ToString()], ["note"] = [comment.text],
            [ScriptureCommandConfigurator.Source] = draft.ToArray(),
            [ScriptureCommandConfigurator.Destination] = [destination]
        });
    }

    private void StartOrder(ControlledTaskCommandAsset command, Dictionary<string, IReadOnlyList<string>> parameters)
    {
        var result = ControlledTaskOrderService.TryBegin(person.id, command.id, new ControlledTaskInvocation(ControlledTaskTarget.None, parameters));
        if (!result.Success) { notice.text = result.ReasonLocaleKey.Localize(); return; }
        ScrollWindow.hideAllEvent(false);
    }

    public override Action Remember()
    {
        int selected = index;
        var section = mode;
        return () => { Change(section); Select(selected); };
    }

    public override void ClearWorldBinding()
    {
        menu?.Clear();
        trail.Button.GetComponent<UiBoundPress>().Bind(null);
        section = Section.Observation;
        focus = null;
        person = null;
        parent = 0;
        originals = [];
        comment.SetTextWithoutNotify("");
        revise.Button.GetComponent<UiBoundPress>().Bind(null);
        visible.Clear();
        draft.Clear();
        nameField.SetTextWithoutNotify("");
        foreach (var row in rows) row.Clear();
        primary.Button.GetComponent<UiBoundPress>().Bind(null);
        secondary.Button.GetComponent<UiBoundPress>().Bind(null);
    }
}
