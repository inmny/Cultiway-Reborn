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
    /// <summary>目前打开的人物。换人或退场即解除绑定。</summary>
    private Actor person;

    private long personId;

    /// <summary>右页当前栏与查看的位置。</summary>
    private int section, index;

    private readonly Entry[] rows = new Entry[4];

    /// <summary>上方翻页与下方接管操作。</summary>
    private readonly Tab[] tabs = new Tab[3], orders = new Tab[4];

    private Tab before, after;

    /// <summary>当前题签、概况、正文、提示和旁观说明。</summary>
    private Text header, state, passage, tip, pager;

    private RectTransform slot;

    /// <summary>共用的卷内选择菜单，换人时清理回调。</summary>
    private UiOptionMenu menu;

    /// <summary>当前窗口、存活人物和本人编号必须同时有效。</summary>
    private bool Viewed => person?.data?.id == personId && !person.isRekt() && person.isAlive() &&
                           WindowNewCreatureInfo.ViewedActor == person;

    /// <summary>只有主图单独接管的人物可以收到指令。</summary>
    private bool Controlled => Viewed && ControllableUnit.count() == 1 &&
                               ControllableUnit.getControllableUnit() == person &&
                               !ModClass.I.SubWorldManager.IsAway(person);

    /// <summary>用当前语言解释真实读数，名字不作为格式字符串。</summary>
    private static string Say(string key, params object[] args) =>
        string.Format(("Cultiway.Ways." + key).Localize(), args);

    /// <summary>首次打开时创建可复用纸面。</summary>
    internal static void Setup(CreatureInfoPage page) => page.gameObject.AddComponent<WayPage>().Build();

    /// <summary>先解除旧人物，再绑定本人并回到持身页。</summary>
    internal static void Show(CreatureInfoPage page, Actor actor)
    {
        var view = page.GetComponent<WayPage>();
        view.ClearWorldBinding();
        view.person = actor;
        view.personId = actor.id;
        view.BindHeading(actor, "Ways");
        view.Draw(0);
    }

    /// <summary>复用卷册的目录、纸面、翻页和操作条。</summary>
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

    /// <summary>先列本人各门境界与资源，再取当前印证，最后按接管权限开放操作。</summary>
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

    /// <summary>缺失的原书保留失传提示，不拿别人的版本顶替。</summary>
    private static string Name(string id) => ProgressionService.GetRegistered(id)?.GetName() ??
                                             Libraries.Manager.CultibookLibrary.get(id)?.Name ?? Say("Lost");

    /// <summary>以人物编号找旧人，离场后只显示旧编号。</summary>
    private static string Person(long id) => World.world.units.get(id)?.getName() ?? Say("Former", id);

    /// <summary>区分访师意愿与有真实来源的听讲。</summary>
    private static string Study(WayLedger book) => book.Lesson != null
        ? Say("Heard", Name(book.Lesson), Person(book.Guide), book.Heard)
        : book.Wish != null
            ? Say("Seeking", Name(book.Wish))
            : Say("Study");

    /// <summary>只查当前一对的实修、来路与缺失依托。</summary>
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

    /// <summary>从丹婴、已读先本翻到本人师承，原书不在时仍可查旧事。</summary>
    private void Heritage(ActorExtend owner, WayLedger book)
    {
        int number = index;
        if (book.Twin is { } twin && number-- == 0)
        {
            header.text = Say(twin.United ? "United" : twin.Share > 0 ? "Twin" : "Pair");
            state.text = Say("Visits", twin.Feed, twin.Replies, twin.Broken);
            passage.text = Say("Share", twin.Share) + "\n" +
                           Say(twin.United ? "Joined" : twin.Share > 0 ? "Whole" : "BeforeSoul");
            tip.text = twin.United ? Say("Already") :
                Ways.TwinReady(owner, twin) == null ? Say("Cracks") : Say("Rejoin");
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

    /// <summary>按卷内位置返回，不保存对人物实体的引用。</summary>
    public override Action Remember()
    {
        int part = section, position = index;
        return () => Draw(part, position);
    }

    /// <summary>关闭或换界时清理原先的动作和人物。</summary>
    public override void ClearWorldBinding()
    {
        menu?.Clear();
        foreach (var row in rows) row?.Clear();
        person = null;
        personId = 0;
    }
}