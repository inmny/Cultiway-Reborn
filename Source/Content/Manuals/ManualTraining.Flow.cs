using System;
using System.Linq;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Utils.Extension;
using strings;

namespace Cultiway.Content;

/// <summary>根据本人已练成的层次和实际辅修计算收益与冲突。只读计算没有任何支付。</summary>
internal readonly struct ManualFlow
{
    internal readonly int Levels, Capacity, Load, Harmony, Clash, Mask;
    internal readonly float Intensity, Risk;

    /// <summary>被选中途径的附文确实随当前篇章运转。</summary>
    internal readonly bool IncludesClause;
    /// <summary>主、辅任一实际运转的护体篇都可支取已有余额。</summary>
    internal readonly bool CanGuard;
    /// <summary>随主篇和承载范围内的辅篇取得条款资格，不等同于已经与他人结约。</summary>
    private readonly int rights;
    internal bool Allows(PledgeRight right) => right!=PledgeRight.None && (rights & (1 << (int)right))!=0;
    /// <summary>有权整具取用的第一篇，主修优先，辅修遵从原有顺序与承载。</summary>
    internal readonly CultibookAsset WholeSource;
    /// <summary>可用的自愿与强取条款各选第一份，按原运转顺序。</summary>
    internal readonly CultibookAsset Teaching, Capture;

    internal ManualFlow(ActorExtend owner, CultibookAsset book, ActorCultibookState state)
        : this(owner, book, state, null) { }

    /// <summary>只有明确给出实际运转的版本，才判断该版的附文资格。</summary>
    internal ManualFlow(ActorExtend owner, CultibookAsset book, ActorCultibookState state,
        CultibookAsset operated)
    {
        var plan = book.Pattern;
        var notes = state.Notes;
        // 预演转修按正式 Switch 的规则，只恢复这本书自己的旧篇，不带走当前的辅修组合。
        bool switching = state.MainCultibookId != book.id;
        float mastery = switching ? ActorExtendTools.TransferMastery(owner.GetMaster(book)) : state.MainMastery;
        var study = switching ? notes?.Find(book.id) : notes?.Current;
        Levels = study?.Depth(plan, mastery) ?? 1;
        IncludesClause = book == operated && book.Clause is { } clause && Levels >= clause.Chapter;
        CanGuard = book.Clause is { Use: PracticeUse.Guard } guard && Levels >= guard.Chapter;
        if (book.Clause is { Source: PracticeClause.Whole } whole && Levels >= whole.Chapter) WholeSource = book;
        if (book.Clause is { } term && Levels >= term.Chapter)
        {
            rights |= 1 << (int)term.Pledge;
            if (term.Pledge == PledgeRight.Teach) Teaching = book;
            if (term.Pledge == PledgeRight.Capture) Capture = book;
        }
        Capacity = 14 + 7 * Math.Max(0, owner.GetCultisys<Xian>().CurrLevel) +
            (int)Math.Min(18, Math.Max(0, owner.Base.stats[S.intelligence]) * .3f) + (int)(mastery / 10);
        Load = (plan.Burden + 1) / 2;
        int mask = 0, shared = 0, collisions = 0;
        for (int i = 0; i < Levels; i++) mask |= 1 << (int)plan.Lines[i].Action;
        if (!switching && notes?.Aids != null)
            foreach (var id in notes.Aids)
            {
                var aid = Libraries.Manager.CultibookLibrary.get(id);
                if (aid?.Pattern == null || aid == book || owner.GetMaster(aid) <= 0) continue;
                int weight = aid.Pattern.Burden;
                int relation = plan.Relation(aid.Pattern);
                Load += weight - Math.Max(0, relation) * 2;
                if (relation > 0) shared++;
                if (relation < 0) collisions++;
                // 辅修只开放已知部分，重复作用不叠乘。
                if (Load > Capacity) continue;
                int pages = notes.Find(id)?.Pages ?? 0;
                float known = owner.GetMaster(aid);
                for (int part = 0; part < aid.Pattern.Lines.Length; part++)
                {
                    var line = aid.Pattern.Lines[part];
                    if (line.Threshold > known || pages != 0 && (pages & 1 << part) == 0) break;
                    mask |= 1 << (int)line.Action;
                    if (aid.Clause is { } extra && extra.Chapter == part + 1)
                    {
                        rights |= 1 << (int)extra.Pledge;
                        if (aid == operated) IncludesClause = true;
                        if (extra.Pledge == PledgeRight.Teach) Teaching ??= aid;
                        if (extra.Pledge == PledgeRight.Capture) Capture ??= aid;
                        if (extra.Use == PracticeUse.Guard) CanGuard = true;
                        if (extra.Source == PracticeClause.Whole) WholeSource ??= aid;
                    }
                }
            }
        if ((mask & (1 << (int)Discipline.Balance)) != 0 && collisions > 0) { collisions--; shared++; }
        Mask = mask;
        Harmony = shared;
        Clash = collisions;
        Risk = collisions * .24f + Math.Max(0, Load - Capacity) / (float)Capacity;
        Intensity = Math.Clamp(.9f + Levels * .045f + shared * .08f - Risk * .32f - (notes?.Strain ?? 0) * .003f, .35f, 1.55f);
    }

    internal bool Has(Discipline action) => (Mask & (1 << (int)action)) != 0;
}

internal static partial class ManualTraining
{
    /// <summary>按容量选择实际掌握的辅助功法。手动指定后不覆盖玩家选择。</summary>
    internal static bool SetAids(ActorExtend person, string[] ids, bool chosen)
    {
        if (!person.TryGetComponent(out ActorCultibookState state) || state.MainCultibook?.Pattern == null ||
            !person.HasCultisys<Xian>() || ids == null ||
            ids.Distinct().Count() != ids.Length) return false;
        foreach (string id in ids)
            if (string.IsNullOrEmpty(id) || id == state.MainCultibookId ||
                Libraries.Manager.CultibookLibrary.get(id) is not { } aid || person.GetMaster(aid) <= 0) return false;
        var copy = new ManualNotes { Aids = ids, Current = state.Notes?.Current, Past = state.Notes?.Past,
            Active = state.MainCultibookId };
        var trial = state;
        trial.Notes = copy;
        var flow = new ManualFlow(person, state.MainCultibook, trial);
        if (flow.Load > flow.Capacity * (chosen ? 1.5f : 1f) || !chosen && flow.Risk > 0) return false;
        var notes = person.GetComponent<ActorCultibookState>().Notes ??= new ManualNotes();
        notes.Open(state.MainCultibookId, state.MainMastery);
        notes.Aids = ids.ToArray();
        notes.Chosen = chosen;
        person.MarkCultiwayStatsDirty();
        return true;
    }

    /// <summary>新学功法可在下一次有效练习时进入兼修，只有实际换装才重算属性。</summary>
    private static void Consider(ActorExtend owner, CultibookAsset main, ManualNotes notes)
    {
        if (notes.Chosen) return;
        notes.Aids ??= Array.Empty<string>();
        var ids = Array.Empty<string>();
        // 曾经合适的搭配可能在转修、失去知识后失效。按当前供给与互补重新排序。
        SetAids(owner,ids,false);
        using var survey = CultivationEnvironmentService.Survey.For(owner);
        var support = new PathSupport(owner);
        foreach (var pair in owner.GetAllMaster<CultibookAsset>().Where(x => x.Item1 != main && x.Item2 > 0 &&
                     x.Item1?.GetCultivateMethod()?.CanCultivate?.Invoke(owner) != false)
                     .OrderByDescending(x => (survey?.Fit(x.Item1) ?? 0) + x.Item2 * .01f +
                         main.Pattern.Relation(x.Item1.Pattern) * .5f + support.Supplement(owner, x.Item1)).ThenBy(x => x.Item1.id,StringComparer.Ordinal))
        {
            var next = ids.Append(pair.Item1.id).ToArray();
            if (SetAids(owner,next,false)) ids = next;
        }
    }

    /// <summary>撤销手选并立即从当前真实所学重算。</summary>
    internal static void Auto(ActorExtend owner)
    {
        if (SetAids(owner, Array.Empty<string>(), false))
            Consider(owner, owner.GetMainCultibook(), owner.GetComponent<ActorCultibookState>().Notes);
    }

    internal static float Efficiency(ActorExtend person) =>
        person.TryGetComponent(out ActorCultibookState state) &&
        state.MainCultibook?.Pattern != null && person.HasCultisys<Xian>()
            ? new ManualFlow(person,state.MainCultibook,state).Intensity : 1;

    /// <summary>修炼、交战、授业和生产都只接实际发生的回执。外部经历不会再次制造触发来源。</summary>
    internal static void Progress(ActorExtend person, PracticeEvent source, float credit)
    {
        if (!(credit > 0) || !float.IsFinite(credit) || !person.TryGetComponent(out ActorCultibookState state) ||
            state.MainCultibook?.Pattern is not { } pattern || !person.HasCultisys<Xian>()) return;
        var notes = person.GetComponent<ActorCultibookState>().Notes ??= new ManualNotes();
        var study = notes.Open(state.MainCultibookId,state.MainMastery);
        // 只参考发生前已持有的下一篇。事件修法已按实收计过掌握，不能再领一次。
        int ceiling = 0;
        if (study.Experience == null || study.Experience.Length <= (int)source)
            Array.Resize(ref study.Experience, (int)source + 1);
        float previous = study.Experience[(int)source];
        if (source is not (PracticeEvent.Rest or PracticeEvent.Respond or PracticeEvent.Reflect or PracticeEvent.Journey))
        {
            var goal = new PracticeGoal(state);
            var method = state.MainCultibook.GetCultivateMethod();
            bool channel = source switch
            {
                PracticeEvent.Strike => method.Handles(CultivationTriggerKind.DamageDealt),
                PracticeEvent.Hurt => method.Handles(CultivationTriggerKind.DamageTaken) ||
                    method.Handles(CultivationTriggerKind.HeavenlyLightningDamage),
                _ => false
            };
            if (!channel && !goal.Missing && goal.Source == source) ceiling = goal.Threshold;
        }
        // 按整月边界分段，批量结算和分次行功跨层时使用相同顺序。
        int segments = 0;
        while (credit > 0 && segments++ < 128)
        {
            float amount = Math.Min(credit, 1 + (float)Math.Floor(study.Months) - study.Months);
            if (!(amount > 0) || credit - amount >= credit) break;
            Advance(person, state, pattern, study, notes, source, amount);
            credit -= amount;
        }
        if (credit > 0) Advance(person, state, pattern, study, notes, source, credit);
        OpportunityWorld.Current.Investigate(person, study);
        if (study.Evidence != null) OpportunityWorld.Current.Report(person, study);
        if (ceiling > 0)
            Study(person, (int)(study.Experience[(int)source] * 2) - (int)(previous * 2), ceiling);
    }

    private static void Advance(ActorExtend person, ActorCultibookState state, ManualPattern pattern,
        ManualStudy study, ManualNotes notes, PracticeEvent source, float useful)
    {
        var flow = new ManualFlow(person, state.MainCultibook, state);
        float old = study.Months;
        study.Months = Math.Min(100000, old + useful);
        study.Experience[(int)source] += useful;
        notes.Roots.Add(source, useful, flow);
        float gain = useful * (source is PracticeEvent.Rest or PracticeEvent.Respond or PracticeEvent.Reflect or PracticeEvent.Journey ? .22f : .65f);
        for (int i=0; i<flow.Levels; i++)
            if (pattern.Lines[i].Source == source) gain += useful * .15f;
        if (flow.Has(Discipline.Insight)) gain *= 1.2f;
        float earned = Math.Min(gain, Math.Max(0, 100 - study.Insight));
        study.Insight += earned - OpportunityWorld.Current.Apportion(person, state, study, earned);
        notes.Strain = Math.Clamp(notes.Strain + useful * (flow.Risk * 12 - 1.5f), 0, 100);
        notes.Energy = Math.Min(8 + flow.Levels * 4, notes.Energy + gain * (flow.Has(Discipline.Gather) ? 3 : 2));
        if (notes.Strain >= 80)
        {
            // 经脉失调时中断兼修。保留知识与损伤，继续调息可恢复。
            notes.Aids = null;
            notes.Energy = 0;
            notes.Bursts++;
            notes.Strain = 65;
            ref var xian = ref person.GetCultisys<Xian>();
            WakanResourceService.Set(person, ref xian, xian.wakan * .7f);
            person.MarkCultiwayStatsDirty();
        }
        if ((int)old == (int)study.Months) return;
        if (study.Pages != 0 && flow.Levels < pattern.Lines.Length &&
            (study.Pages & 1 << flow.Levels) == 0)
        {
            // 同一路经历、合参和已知的相应章法有助于补缺。整月边界最多补一篇。
            var next = pattern.Lines[flow.Levels];
            int help = Math.Min(4, 2 * flow.Harmony) + (flow.Has(next.Action) ? 2 : 0) +
                (next.Source == source ? 2 : 0);
            if (study.Insight >= 8 + flow.Levels * 4 - help)
            {
                study.Pages |= 1 << flow.Levels;
                study.Insight -= 4;
                Testing.SimulationLab.Active?.Session.Add("training.recovered");
                person.MarkSemanticProfileDirty();
            }
        }
        if (notes.Strain < 30 && !notes.Chosen && ModClass.I.SubWorldManager?.IsAway(person.Base) != true && (notes.Aids == null || (int)old / 12 != (int)study.Months / 12))
            Consider(person, state.MainCultibook, notes);
    }
}
