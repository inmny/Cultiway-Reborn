using System;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

/// <summary>按实际修炼回执推进个人修行。没有收益的空回调不增加熟练。</summary>
internal static partial class ManualTraining
{
    /// <summary>满灵者可精研，但优先为能够受理的自然突破让路。</summary>
    internal static bool CanStudy(ActorExtend person)
    {
        if (!GeneralSettings.EnableCultibookSystems || !person.TryGetComponent(out Xian xian) ||
            !person.Base.asset.civ || person.GetMainCultibookMastery() >= 100) return false;
        float cap = person.Base.stats[BaseStatses.MaxWakan.id];
        return cap > 0 && xian.wakan >= cap - .1f && !Cultisyses.Xian.QueryProgression(person).CanAttempt;
    }

    /// <summary>累计有效月数，跨过整段进度后再刷新面板、道统和属性。</summary>
    internal static void Practice(ActorExtend person, float months, CultivateMethodAsset method, CultibookAsset operated = null)
    {
        if (!float.IsFinite(months) || months <= 0 || !person.HasCultisys<Xian>()) return;
        Ways.Practised(person, Cultisyses.Xian, months, method, operated);
        if (!GeneralSettings.EnableCultibookSystems || !person.Base.asset.civ) return;
        var book = person.GetMainCultibook();
        if (book == null)
        {
            if (!person.TryGetComponent(out CultivationPracticeState history) || history.methods == null) return;
            float exposure = 0;
            // 有独立入门法时只认本法实收，旧吐纳或别的工序不能替它成篇。
            var opening = PracticeCourse.First(person);
            foreach (var entry in history.methods)
                if (opening == null || entry.method_id == opening.id) exposure += entry.effective_months;
            if (opening != null && (opening != method || !opening.Course.Proven(in history))) return;
            if ((opening != null || method == CultivateMethods.Standard) && SchoolPractice.Begin(person,opening,exposure,months)) return;
            if (exposure < 2 + person.Base.id % 5 || !person.HasElementRoot()) return;
            book = CultibookRuleComposer.Primer(person);
            if (Libraries.Manager.CultibookLibrary.get(book.id) == null) Libraries.Manager.CultibookLibrary.AddDynamic(book);
            person.Master(book, 5);
            person.SetMainCultibook(book);
            person.AddMainCultibookMastery(5);
            HistoryFacts.Teaching(person.Base, book.id, book.Name, null, null);
            Testing.SimulationLab.Active?.Session.Add("manual.first");
            return;
        }
        // 基础或兼修行功也有共同功底，主修的专长只按亲练计入。
        bool direct = method == book.GetCultivateMethod() && (operated == null || operated == book);

        ref var state = ref person.GetComponent<ActorCultibookState>();
        if (operated != null && operated != book && state.Notes is { } notes)
        {
            if (notes.Find(operated.id) == null)
                notes.Receive(operated.id, person.GetMaster(operated), false, operated.Pattern.Lines.Length, 1);
            var aid = notes.Find(operated.id);
            float old = aid.Months;
            aid.Months = Math.Min(100000, aid.Months + months);
            // 旁篇自己长进，不能借主篇的掌握度补未读到的后章。
            if ((int)old != (int)aid.Months)
            {
                float actual = Math.Min(100,person.GetMaster(operated)+(int)aid.Months-(int)old);
                aid.Reading=Math.Max(aid.Reading,actual);
                person.Master(operated,actual);
            }
        }
        if (!direct) months *= .55f;
        Progress(person, direct && method.Course != null ? method.Course.SourceEvent : PracticeEvent.Rest, months);
        if (direct && book.Clause != null) OpportunityWorld.Current.ContributeSchool(person, book);
        float before = state.AccumulatedTime;
        state.AccumulatedTime += months;
        int steps = (int)(state.AccumulatedTime * 2) - (int)(before * 2);
        Study(person, steps, direct ? 100 : 40);
        if (direct && method.Course != null) SchoolPractice.Practised(person,months);
    }

    /// <summary>共同进度、亲练和相符经历共用掌握与知识交接，不能从这里取得灵力。</summary>
    private static void Study(ActorExtend person, int steps, int ceiling)
    {
        ref var state = ref person.GetComponent<ActorCultibookState>();
        if (steps <= 0 || state.MainMastery >= ceiling) return;
        var book = state.MainCultibook;
        float next = Math.Min(ceiling, state.MainMastery + steps);
        var study = state.Notes?.Current;
        if (study != null) study.Reading = Math.Max(study.Reading, Math.Min(next, 10 + study.Months * .85f));
        if (person.GetMaster(book) < next) person.Master(book, next);
        person.AddMainCultibookMastery(next - state.MainMastery);
        person.MarkSemanticProfileDirty();
    }
}
