using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Core.Knowledge;
using Cultiway.Core.Libraries;
using Cultiway.Core.Progression;
using Cultiway.UI;
using Cultiway.UI.CreatureInfoPages;
using Cultiway.UI.Prefab;
using Cultiway.Utils.Extension;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.Content.UI.CreatureInfoPages;

/// <summary>一人一卷，左侧列实有的修为，右侧查每对功法的来历。翻阅不分配修行记录。</summary>
internal sealed class WayPage : JournalSpread
{
    private Actor person;
    private long personId;
    private int section, index;
    private readonly Entry[] rows = new Entry[4];
    private readonly Tab[] tabs = new Tab[3], orders = new Tab[4];
    private Tab before, after;
    private Text header, state, passage, tip, pager;
    private RectTransform slot;
    private UiOptionMenu menu;

    private bool Viewed => person?.data?.id == personId && !person.isRekt() && person.isAlive() &&
                           WindowNewCreatureInfo.ViewedActor == person;

    private bool Controlled => Viewed && ControllableUnit.count() == 1 &&
                               ControllableUnit.getControllableUnit() == person &&
                               !ModClass.I.SubWorldManager.IsAway(person);

    private static string Say(string key, params object[] args) =>
        string.Format(("Cultiway.Ways." + key).Localize(), args);

    internal static void Setup(CreatureInfoPage page) => page.gameObject.AddComponent<WayPage>().Build();

    internal static void Show(CreatureInfoPage page, Actor actor)
    {
        var view = page.GetComponent<WayPage>();
        view.ClearWorldBinding();
        view.person = actor;
        view.personId = actor.id;
        view.BindHeading(actor, "Ways");
        view.Draw(0);
    }

    private void Build()
    {
        BuildPaper();
        for (int i = 0; i < 3; i++)
        {
            int part = i;
            tabs[i] = new Tab(Paper, "Section" + i, 273 + 103 * i, 14, 98, 26, null, () => Draw(part));
            tabs[i].Text.text = Say("Section" + i);
        }

        for (int i = 0; i < 4; i++)
        {
            int action = i;
            var host = Block(Paper, "Path" + i, 21, 54 + 43 * i, 236, 43, Color.clear);
            rows[i] = new Entry(host.transform, "Route", 43);
            orders[i] = new Tab(Paper, "Decide" + i, 22 + 141 * i, 238, 134, 28, null, () => Prepare(action));
        }

        Block(Paper, "Fold", 263, 57, 1, 164, Ink.Divider);
        Art(Paper, "TitleWash", 273, 54, 304, 28, UiInk.Wash);
        header = Label(Paper, "HeadingRight", 307, 54, 236, 28, 14, Style.Ivory, TextAnchor.MiddleCenter);
        header.color = Style.Ivory;
        before = new Tab(Paper, "Previous", 274, 55, 33, 26, null, () => Draw(section, index - 1));
        after = new Tab(Paper, "Next", 543, 55, 33, 26, null, () => Draw(section, index + 1));
        before.Text.text = "<";
        after.Text.text = ">";
        state = Label(Paper, "State", 276, 85, 300, 21, 11, Style.Gold, TextAnchor.MiddleCenter);
        passage = Label(Paper, "Passage", 281, 107, 289, 85, 11, Style.Ivory, TextAnchor.UpperLeft);
        passage.horizontalOverflow = HorizontalWrapMode.Wrap;
        tip = Label(Paper, "Hint", 275, 193, 302, 31, 10, Style.Jade, TextAnchor.MiddleCenter);
        tip.horizontalOverflow = HorizontalWrapMode.Wrap;
        pager = Label(Paper, "ReadOnly", 26, 238, 548, 28, 11, Style.Muted, TextAnchor.MiddleCenter);
        foreach (var label in new[] { header, state, passage, tip }) label.supportRichText = false;
        slot = Block(Paper, "Choices", 271, 52, 309, 174, Color.clear).rectTransform;
    }

    private void Draw(int part, int at = 0, string message = null)
    {
        if (!Viewed) return;
        menu?.Clear();
        section = part;
        var owner = person.GetExtend();
        var focus = Ways.Primary(owner);
        if (focus == null) return;
        var book = Ways.Read(owner) ?? new WayLedger();
        int n = 0;
        foreach (var path in ProgressionService.RegisteredCultisyses.OrderByDescending(s => s == focus))
        {
            int level = path.GetCurrentLevel(owner);
            if (level < 0 || n >= rows.Length) continue;
            var row = rows[n++];
            var source = Ways.Reservoir(path);
            var amount = source?.IsAvailable(owner) == true ? source.ReadAmount(owner) : 0;
            var known = book.Find(path.id);
            row.Bind(UiResources.GetSprite(path.IconPath),
                Say(path == focus ? "Main" : "Minor", path.GetName(), path.GetLevelName(level)),
                Say("Summary", known?.Months ?? 0, Say(path.id), amount),
                () => WindowNewCreatureInfo.Inspection.ShowRoute(path, owner, level));
            row.Highlight(path == focus);
        }

        for (; n < rows.Length; n++) rows[n].Clear();
        for (int i = 0; i < tabs.Length; i++) tabs[i].Select(i == section);
        int count = section == 1 ? book.Links.Count :
            section == 2 ? book.Links.Count(b => b.Generation > 0) + (book.Twin != null ? 1 : 0) + 1 : 1;
        index = Math.Clamp(at, 0, Math.Max(0, count - 1));
        before.Button.gameObject.SetActive(count > 1);
        after.Button.gameObject.SetActive(count > 1);
        before.Select(false, index > 0);
        after.Select(false, index + 1 < count);
        if (part == 0) Balance(owner, book, focus);
        else if (part == 1) Bonds(owner, book);
        else Heritage(owner, book);
        if (count > 1) state.text += (state.text.Length < 21 ? $"   ·   {index + 1}/{count}" : "");
        if (message != null) tip.text = message;
        bool control = Controlled;
        foreach (var button in orders) button.Button.gameObject.SetActive(control);
        pager.gameObject.SetActive(!control);
        pager.text = Say("Inspect");
        if (!control) return;
        orders[0].Text.text = Say("Choose");
        orders[1].Text.text = Say(book.Pace.ToString());
        orders[2].Text.text = Say("Seek");
        orders[3].Text.text = Say("Conclude");
        orders[0].Select(false);
        orders[1].Select(false, Ways.Mixed(owner) || Ways.Read(owner) != null);
        orders[2].Select(false, ProgressionService.RegisteredCultisyses.Any(p => !p.IsOwnedBy(owner)));
        orders[3].Select(false, Ways.WriteBook(owner, false) || Ways.Unite(owner, false));
    }

    /// <summary>读实际承载与伤势，当前没有冲突时不列出五个空部位。</summary>
    private void Balance(ActorExtend owner, WayLedger book, BaseCultisysAsset main)
    {
        var result = Ways.Burden(owner, book);
        var occupied = Enum.GetValues(typeof(WayLoad.Seat)).Cast<WayLoad.Seat>().Where(s => (result.Full & s) != 0);
        string conflict = result.Full == 0 ? Say("Calm") : string.Join(" · ", occupied.Select(s => Say(s.ToString())));
        header.text = Say("Leading", main.GetName(), Say(book.Pace.ToString()));
        state.text = Say("Burden", result.Peak, result.Limit, book.Stress, book.Scars);
        passage.text = Say("Places", conflict) + "\n" +
                       Say("Support", book.Ward, book.Assisted, book.Sheltered, book.Setbacks) +
                       "\n" + Say("Pace" + book.Pace);
        tip.text = book.Scars > 0 ? Say("Mend", book.Mending) :
            book.Stress >= 62 ? Say("Stop") :
            book.Wish != null || book.Heard > 0 ? Study(book) : Say("Route");
    }

    private static string Name(string id) => ProgressionService.GetRegistered(id)?.GetName() ??
                                             Libraries.Manager.CultibookLibrary.get(id)?.Name ?? Say("Lost");

    private static string Person(long id) => World.world.units.get(id)?.getName() ?? Say("Former", id);

    private static string Study(WayLedger book) => book.Lesson != null
        ? Say("Heard", Name(book.Lesson), Person(book.Guide), book.Heard)
        : book.Wish != null
            ? Say("Seeking", Name(book.Wish))
            : Say("Study");

    private void Bonds(ActorExtend owner, WayLedger book)
    {
        if (book.Links.Count == 0)
        {
            header.text = Say("Solo");
            state.text = Study(book);
            passage.text = Say("Begin");
            tip.text = Say("Entry");
            return;
        }

        var bond = book.Links[index];
        var first = WaySource.Resolve(owner, bond.First);
        var second = WaySource.Resolve(owner, bond.Second);
        bool found = first.Path != null && second.Path != null;
        header.text = found ? Ways.Name(first, second) : Say("Lost");
        state.text = Say("Proof", Say("Step" + bond.Depth), bond.Turns, bond.Worked, bond.Missed);
        string pair = Name(bond.First) + "  ·  " + Name(bond.Second);
        passage.text = pair + "\n" + (found
            ? Say("Gifts", Say("Gift" + first.Gift), Say("Gift" + second.Gift)) + "\n" +
              Say("Next" + bond.Depth)
            : Say("Absent"));
        tip.text = !found ? Say("Find") :
            book.Stress >= 62 || book.Scars > 0 || book.Pace == WayPace.Rest ? Say("Stop") :
            !first.Supported(owner) || !second.Supported(owner) ? Say("Short") :
            bond.Faults >= 3 ? Say("Relearn") :
            bond.Guide != null && bond.Depth < 2 ? Say("Clue") : Say("Cost");
    }

    private void Heritage(ActorExtend owner, WayLedger book)
    {
        int number = index;
        if (book.Twin is { } twin && number-- == 0)
        {
            header.text = Say(twin.United ? "United" : twin.Share > 0 ? "Twin" : "Pair");
            state.text = Say("Visits", twin.Feed, twin.Replies, twin.Broken);
            passage.text = Say("Soul", twin.Share) + "\n" + Say(twin.United ? "Joined" : "Whole");
            tip.text = Ways.TwinReady(owner, twin) == null ? Say("Cracks") : Say("Rejoin");
            return;
        }

        var entry = book.Links.Where(q => q.Generation > 0).Skip(number).FirstOrDefault();
        if (entry != null)
        {
            string key = entry.Written ?? entry.Guide;
            header.text = StudyNotes.Read(owner).FirstOrDefault(p => p.Key == key)?.Title ?? Say("Lost");
            state.text = Say("Generation", entry.Generation, Person(entry.Founder));
            passage.text = (entry.Teacher > 0 ? Say("Author", Person(entry.Teacher)) : Say("Founder")) + "\n" +
                           Say("Retested", entry.Worked - entry.AtReading) + "\n" +
                           (entry.Shelf >= 0
                               ? Say("Lodged", WorldboxGame.I.Sects.get(entry.Shelf)?.name ?? Say("Lost"))
                               : Say(entry.Written == null ? "Learned" : "Written"));
            tip.text = Say(entry.Written == null ? "Rewrite" : "NoCopy");
            return;
        }

        header.text = Say("Line");
        state.text = Study(book);
        var by = book.Studies.Where(s => s.Teacher > 0).Select(s => Say("From", Name(s.Id), Person(s.Teacher)));
        passage.text = string.Join("\n", by.DefaultIfEmpty(Say("Self"))) + "\n" + Say("Masters");
        tip.text = Say("Entry");
    }

    /// <summary>人物志沿用接管人的权限。点击前重查当前人物、本人余额和当前世界。</summary>
    private void Prepare(int action)
    {
        if (!Controlled) return;
        var owner = person.GetExtend();
        var book = Ways.Read(owner);
        var options = new List<UiOptionMenuOption>();
        long id = personId;

        void Add(string label, string icon, bool picked, Func<bool> apply) => options.Add(new UiOptionMenuOption
        {
            Label = label, IconPath = icon, Selected = picked, Select = () =>
            {
                if (!Controlled || personId != id || owner.Base != person) return;
                bool done = apply();
                if (done) WindowNewCreatureInfo.RefreshPortrait(person);
                Draw(action == 2 || action == 3 ? 2 : 0, 0, Say(done ? "Done" : "Unavailable"));
            }
        });

        if (action == 1)
            foreach (WayPace pace in Enum.GetValues(typeof(WayPace)))
                Add(Say(pace.ToString()), "ui/icons/iconBooks", (book?.Pace ?? WayPace.Natural) == pace,
                    () => Ways.SetPace(owner, pace));
        else if (action == 3)
        {
            if (Ways.WriteBook(owner, false))
                Add(Say("Write"), "ui/icons/iconBooks", false, () => Ways.WriteBook(owner, true));
            if (Ways.Unite(owner, false))
                Add(Say("Unite"), Cultisyses.Xian.IconPath, false, () => Ways.Unite(owner, true));
        }
        else
        {
            bool choose = action == 0;
            string current = choose ? book?.Main : book?.Wish;
            Add(Say("Auto"), "ui/icons/iconBooks", current == null,
                () => choose ? Ways.Choose(owner, null) : Ways.Seek(owner, null));
            foreach (var path in ProgressionService.RegisteredCultisyses)
                if (path.IsOwnedBy(owner) == choose)
                    Add(path.GetName(), path.IconPath, current == path.id,
                        () => choose ? Ways.Choose(owner, path) : Ways.Seek(owner, path));
        }

        if (options.Count == 0)
        {
            Draw(section, index, Say("Unavailable"));
            return;
        }

        menu ??= WindowNewCreatureInfo.PageMenu(slot);
        menu.Show(Say("Pick" + action), options);
    }

    public override Action Remember()
    {
        int part = section, position = index;
        return () => Draw(part, position);
    }

    public override void ClearWorldBinding()
    {
        menu?.Clear();
        foreach (var row in rows) row?.Clear();
        person = null;
        personId = 0;
    }
}