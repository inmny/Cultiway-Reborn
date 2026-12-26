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
    internal static void Practice(ActorExtend person, float months, CultivateMethodAsset method)
    {
        if (!GeneralSettings.EnableCultibookSystems || !float.IsFinite(months) || months <= 0 ||
            !person.Base.asset.civ || !person.HasCultisys<Xian>()) return;
        var book = person.GetMainCultibook();
        if (book == null)
        {
            if (!person.TryGetComponent(out CultivationPracticeState history) || history.methods == null) return;
            float exposure = 0;
            foreach (var entry in history.methods) exposure += entry.effective_months;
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
        if (method != book.GetCultivateMethod()) months *= .7f;
        ref var state = ref person.GetComponent<ActorCultibookState>();
        Progress(person, PracticeEvent.Rest, months);
        float before = state.AccumulatedTime;
        state.AccumulatedTime += months;
        int steps = (int)(state.AccumulatedTime * 2) - (int)(before * 2);
        if (steps <= 0 || state.MainMastery >= 100) return;
        float next = Math.Min(100, state.MainMastery + steps);
        var study = state.Notes?.Current;
        if (study != null) study.Reading = Math.Max(study.Reading, Math.Min(next, 10 + study.Months * .85f));
        if (person.GetMaster(book) < next) person.Master(book, next);
        person.AddMainCultibookMastery(next - state.MainMastery);
        person.MarkSemanticProfileDirty();
    }
}
