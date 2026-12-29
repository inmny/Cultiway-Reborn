using System;
using System.Linq;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.UI;
using Cultiway.Utils.Extension;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.Content.UI.CreatureInfoPages;

/// <summary>画卷右页。只读同一版编排和本人的读书记录，切换仅通过正式修炼入口。</summary>
internal sealed class ManualLeaf
{
    private readonly Text heading, practice, burden, outcome, bookName, status;
    private readonly Text[] lines = new Text[5];
    private readonly Tab toggle, previous, next, auto, browse, more;
    private ActorExtend owner;
    private CultibookAsset[] books;
    private int index, start;
    /// <summary>本次画卷只读的随身实绩和器中约定。</summary>
    private string[] history = Array.Empty<string>();

    private static string T(string id, params object[] args) =>
        string.Format(("Cultiway.Manual." + id).Localize(), args);

    internal ManualLeaf(Transform host)
    {
        heading = Label(host,"Volume",279,10,219,25,16,Style.Gold);
        browse = new Tab(host,"Inspect",502,12,76,22,null,() => { index = 0; Update(); });
        browse.Text.text = T("Main");
        practice = Label(host,"Practice",279,37,303,19,11,Style.Ivory);
        burden = Label(host,"Capacity",279,56,301,18,11,Style.Jade);
        Rule(host,279,77,300);
        for (int i=0; i<lines.Length; i++)
            lines[i] = Label(host,"Layer"+i,279,81+i*19,298,19,11,Style.Ivory);
        outcome = Label(host,"Result",279,177,234,22,11,Style.Gold);
        more = new Tab(host,"MoreLayers",516,177,62,21,null,() =>
        {
            start += lines.Length;
            if (start >= LineCount(books[index])) start = 0;
            Draw();
        });
        Rule(host,279,202,300);
        previous = new Tab(host,"PreviousBook",279,208,25,24,null,() => Browse(-1));
        bookName = Label(host,"BookName",305,209,122,23,12,Style.Ivory,TextAnchor.MiddleCenter);
        next = new Tab(host,"NextBook",428,208,25,24,null,() => Browse(1));
        toggle = new Tab(host,"Companion",457,208,64,24,null,Toggle);
        auto = new Tab(host,"Auto",525,208,54,24,null,Automatic);
        previous.Text.text = "‹";
        next.Text.text = "›";
        auto.Text.text = T("Auto");
        status = Label(host,"Notice",279,236,300,25,11,Style.Jade);
    }

    internal void Clear()
    {
        history = Array.Empty<string>();
        owner = null;
        books = null;
    }

    internal void Show(ActorExtend person)
    {
        var main = person.GetMainCultibook();
        books = person.GetAllMaster<CultibookAsset>().Where(p=>p.Item2>0 && p.Item1!=main)
            .OrderByDescending(p=>p.Item2).Select(p=>p.Item1).Prepend(main)
            .Where(b=>b?.Pattern!=null).ToArray();
        if (owner != person || index >= books.Length) index = 0;
        owner = person;
        Update();
    }

    private void Browse(int delta)
    {
        index = (index + delta + books.Length) % books.Length;
        Update();
    }

    private void Update()
    {
        start = 0;
        Draw();
    }

    private void Automatic()
    {
        ManualTraining.Auto(owner);
        Draw();
    }

    private void Toggle()
    {
        var current = books[index];
        var ids = owner.GetComponent<ActorCultibookState>().Notes?.Aids ?? Array.Empty<string>();
        if (ManualTraining.SetAids(owner, ids.Contains(current.id)
            ? ids.Where(x=>x!=current.id).ToArray() : ids.Append(current.id).ToArray(), true)) Draw();
        else status.text = T("Refuse");
    }

    /// <summary>有附文时先列用途与代价，再接原来的所有篇章。</summary>
    private int LineCount(CultibookAsset book) => history.Length +
        (book?.Pattern?.Lines.Length ?? 0) + (book?.Clause == null ? 0 : 2);

    /// <summary>法器提示和功法页共读同一物件，原主离世也能认出旧术。</summary>
    internal static string Describe(SpellPledge pledge)
    {
        var state = pledge.Recoiled ? "Recoil" : pledge.Uses == 0 ? "Release" :
            !pledge.Allows(pledge.Holder) ? "Silent" : pledge.Right.ToString();
        var spell = Combat.SkillV4.SpellV4Catalog.TryGet(pledge.Spell, out var known)
            ? known.Label.Localize() : T("Lost");
        return T("Pledge", T("Echo" + state), pledge.Name, spell, pledge.Uses, pledge.Transfers);
    }

    private void Draw()
    {
        owner.TryGetComponent(out ActorCultibookState state);
        var notes = state.Notes;
        bool usable = state.MainCultibook?.Pattern != null && owner.HasCultisys<Xian>();
        bool exists = books.Length != 0;
        var book = exists ? books[index] : null;
        bool main = usable && book == state.MainCultibook;
        bool active = exists && notes?.Aids?.Contains(book.id) == true;
        var plan = book?.Pattern;
        var study = exists ? notes?.Find(book.id) : null;
        float read = main ? state.MainMastery : exists ? owner.GetMaster(book) : 0;
        int depth = main ? study?.Depth(plan,read) ?? 1 : 0;
        var flow = usable ? new ManualFlow(owner,state.MainCultibook,state,book) : default;
        var marks = new System.Collections.Generic.List<string>();
        if (main)
        {
            if (book.GetCultivateMethod()?.Rhythm is { } rhythm &&
                owner.TryGetComponent(out CultivationPracticeState training) && training.rhythm is { } played &&
                played.Method == book.CultivateMethodId)
            {
                if (played.Blended) marks.Add(T("Both"));
                marks.Add(T("Rhythm", T("Tone" + played.Last), T("Phrase" + played.Section),
                    (int)(played.Played / rhythm.Period), played.Received));
                if (played.Shocks > 0) marks.Add(T("Retune", played.Shocks, played.Resumed, played.Recovery));
                marks.Add(T("Ensemble", T(played.Choice > 0 ? "Join" : played.Choice < 0 ? "Alone" : "Kin"),
                    played.Reserve, played.Borne, played.Relieved));
            }
            var world = OpportunityWorld.Current;
            if (world.Ties.TryGetValue(owner.Base.id, out var link) || world.Sponsors.TryGetValue(owner.Base.id, out link))
            {
                bool giver = link.Sponsor == owner.Base.id;
                marks.Add(T(!giver && link.Right == PledgeRight.Tithe && study?.Exposed != true
                    ? "Discrepancy" : "Tie" + link.Right, link.Insight, link.Luck));
            }
            if (study?.Exposed == true) marks.Add(T(study.Reversed ? "CleanEdition" : "FoundSeed"));
            if (owner.sect != null && world.Lineages.TryGetValue(owner.sect.id, out var lineOfSect) &&
                lineOfSect.Practice is { } school)
            {
                marks.Add(T(school.Established ? "Tradition" : "Supply", school.Support, school.Fund));
                if (school.Order is { } order)
                    marks.Add(T("Inquiry", order.Proof.Name, order.Reward, Math.Max(0, order.Until - FortuneWorld.Current.Month)));
            }
            foreach (var item in owner.GetItems())
                if (item.TryGetComponent(out SpellPledge pledge)) marks.Add(Describe(pledge));
            if (PracticeShares.Read(owner) is { } work)
                marks.Add(T("Imprint", work.Blood, work.Repose, work.Wards, work.Delivered, work.Unsettled));
        }
        if (book?.Clause is { Pledge: not PledgeRight.None } term) marks.Add(T("Right" + term.Pledge));
        history = marks.ToArray();
        if (start >= LineCount(book)) start = 0;
        heading.text = exists ? T(main ? "Root" : "Side",book.Name) : T("Empty");
        practice.text = T("Practice",read,study?.Months ?? 0,study?.Insight ?? 0);
        burden.text = T("Flow",notes?.Energy ?? 0,flow.Load,flow.Capacity,notes?.Strain ?? 0);
        for(int i=0; i<lines.Length; i++)
        {
            int n = i + start;
            Text row = lines[i];
            if (book?.Clause is { } clause)
            {
                n -= 2;
                if (n < 0)
                {
                    var reserve = PracticeShares.Read(owner) ?? default;
                    row.text = n == -2
                        ? T("Share" + clause.Use, clause.Chapter, clause.Fraction * 100,
                            T(flow.IncludesClause ? "Live" : "Known"))
                        : clause.Use == PracticeUse.Guard
                            ? T("Reserve", reserve.Pending, reserve.Guard, reserve.Burden)
                            : clause.Use == PracticeUse.Vitality
                                ? T("Vitality", reserve.Raw, reserve.Essence, reserve.Escapes, reserve.Returns)
                                : clause.Use is PracticeUse.Incubate or PracticeUse.Digest
                                    ? T("Lot", reserve.Lot.Count, reserve.Lot.Days, reserve.Burden, clause.SharedHarm * 100)
                                    : T("Supplied", reserve.Delivered);
                    row.color = n == -2 ? UiTheme.Current.Ink.Gold : UiTheme.Current.Ink.Jade;
                    Fit(row, 8);
                    continue;
                }
            }
            if (n < history.Length)
            {
                row.text = history[n];
                row.color = UiTheme.Current.Ink.Gold;
                Fit(row, 8);
                continue;
            }
            n -= history.Length;
            if (plan == null || n >= plan.Lines.Length) { row.text = ""; continue; }
            var line = plan.Lines[n];
            bool missing = study is { Pages: > 0 } && (study.Pages & 1 << n) == 0;
            bool ready = !missing && (main ? n < depth : read >= line.Threshold);
            row.text = T("Layer",n+1,T(line.Source.ToString()),T(line.Action.ToString()),
                missing ? T("Lost") : !ready ? read < line.Threshold ? T("Need",line.Threshold) :
                T("Study") : T(main || active && flow.Has(line.Action) ? "Live" : "Known"));
            row.color = ready ? UiTheme.Current.Ink.Ivory : UiTheme.Current.Ink.Muted;
        }
        outcome.text = T("Result",flow.Levels,flow.Harmony,flow.Clash);
        more.Button.gameObject.SetActive(LineCount(book) > lines.Length);
        more.Text.text = T(start + lines.Length < LineCount(book) ? "Later" : "Earlier");
        more.Select(false);
        previous.Select(false,books.Length>1);
        next.Select(false,books.Length>1);
        bookName.text = book?.Name ?? "—";
        browse.Select(main,usable);
        toggle.Text.text = T(main ? "Main" : active ? "Remove" : "Add");
        toggle.Select(active,!main && usable && exists);
        auto.Select(notes?.Chosen != true,usable);
        if (!usable) { status.text = T("Hint"); return; }
        var forecast = GrowthOutlook.Read(owner);
        var support = new PathSupport(owner);
        var use = notes?.Intake == null ? null : Libraries.Manager.CultivateMethodLibrary.get(notes.Intake);
        status.text = !main ? T(active ? "Together" : "Hint") : flow.Risk > .125f ? T("Warning") :
            T("Plan",use == null ? T("Await") : use.id.Localize(),
              forecast.Stalled ? T("Stall") : forecast.Years < 0 ? T("Await") : T("Time",forecast.Years),
              support.Missing > 0 ? T("Gap",support.Missing) : T("Stable"));
        Fit(status,8);
    }
}
