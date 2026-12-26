using System;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

/// <summary>从已交割的入账推算下一次蓄满，不能把预计时间当作成功承诺。</summary>
internal readonly struct GrowthOutlook
{
    /// <summary>预计蓄满所需的年数。负数表示缺少观测。</summary>
    internal readonly float Years;
    /// <summary>按最近实际收入重攒一整轮的年数，不含当下已持有的储备。</summary>
    internal readonly float CycleYears;
    /// <summary>直到可以正式尝试下一境界的预计年数，负值表示缺少资料。</summary>
    internal readonly float ToGate;
    /// <summary>实收长期不足，应该找其他途径。</summary>
    internal readonly bool Stalled;
    /// <summary>按照当前速度，寿命不足以完成剩余基础循环。</summary>
    internal readonly bool Urgent;
    /// <summary>先解决没有时间的问题，不能把缺勤归因于功法。</summary>
    internal readonly bool ShortOfTime;
    /// <summary>长期依靠基础或旁修维持，且其他途径也未带来显著收入。</summary>
    internal readonly bool Mismatch;
    /// <summary>是否应该重新评估主修。</summary>
    internal bool Reconsider => Mismatch || !ShortOfTime && (Stalled || Urgent);
    /// <summary>确实投入过时间且受供应限制。缺勤、刚满灵和空白历史不申领。</summary>
    internal bool NeedsSupply => !ShortOfTime && Years != 0 && (Stalled || Mismatch && Urgent);

    /// <summary>导师以已有经历说明本地能否维持这门功法。收入太少时保持中性。</summary>
    internal static float Evidence(ActorExtend teacher)
    {
        if (!teacher.TryGetComponent(out ActorCultibookState state) || state.Notes is not { } notes ||
            notes.Sitting < 30 || notes.Received <= 0 || Today - notes.LastReceipt > 720) return 0;
        float other = Math.Clamp(notes.External / notes.Received, 0, 1);
        return .4f * (1 - (1 - other) * Math.Clamp(notes.Substitute / notes.Sitting, 0, 1));
    }

    /// <summary>真实日历轴，跨日长不折算旧积累。</summary>
    internal static double Today => WorldCalendar.DayAt(World.world.getCurWorldTime()) + 1;

    /// <summary>一条有限记忆曲线，避免给每名人物保存逐日历史。</summary>
    internal static void Record(ActorExtend actor, CultivateMethodAsset used, float gained, float elapsedDays)
    {
        if (elapsedDays <= 0 && gained <= 0 || !actor.TryGetComponent(out ActorCultibookState state) || !state.HasMainCultibook) return;
        var notes = actor.GetComponent<ActorCultibookState>().Notes ??= new ManualNotes();
        notes.Open(state.MainCultibookId, state.MainMastery);
        double today = Today;
        if (notes.Since == 0 || today < notes.LastReceipt)
        {
            notes.LastReceipt = notes.Since = today - elapsedDays;
            notes.Days = notes.Received = notes.Sitting = notes.Substitute = notes.External = 0;
        }
        float interval = (float)Math.Max(0, today - notes.LastReceipt);
        float keep = (float)Math.Exp(-interval / 720);
        notes.Received = notes.Received * keep + Math.Max(0, gained);
        notes.Days = notes.Days * keep + Math.Min(720, interval);
        notes.External = notes.External * keep + (elapsedDays <= 0 ? gained : 0);
        notes.Sitting = notes.Sitting * keep + elapsedDays;
        notes.Substitute = notes.Substitute * keep +
            (used != state.MainCultibook?.GetCultivateMethod() ? elapsedDays : 0);
        notes.LastReceipt = today;
        if (gained > 0) notes.Intake = used.id;
    }

    /// <summary>只在决策与查看时按缺口和剩余寿命估算，不触碰资产生成。</summary>
    internal static GrowthOutlook Read(ActorExtend actor)
    {
        if (actor == null || ModClass.I.SubWorldManager?.IsAway(actor.Base) == true || !actor.TryGetComponent(out ActorCultibookState state) || state.Notes?.LastReceipt is not > 0 ||
            !actor.TryGetComponent(out Xian xian)) return new GrowthOutlook(-1, false, false);
        var notes = state.Notes;
        float cap = actor.Base.stats[BaseStatses.MaxWakan.id];
        float remaining = actor.Base.hasTrait(ActorTraits.Immortal.id) ? float.PositiveInfinity :
            actor.Base.stats[strings.S.lifespan] - actor.Base.getAge();
        return Predict(cap, xian.wakan, notes, Today, remaining, Cultisyses.RemainingPractice(actor, xian.level));
    }

    /// <summary>按实际日数折算，尚无足够观测时不建议换修。</summary>
    internal static GrowthOutlook Predict(float cap, float current, ManualNotes notes, double day, float remaining, int cycles)
    {
        if (day - notes.Since < 180 || cap <= 0) return new GrowthOutlook(-1, false, false);
        float days = notes.Days + (float)Math.Max(0, day - notes.LastReceipt);
        float rate = 360 * notes.Received / Math.Max(1, days);
        float gap = Math.Max(0, cap - current);
        if (gap <= .1f) gap = 0;
        float years = gap == 0 ? 0 : rate > 0 ? gap / rate : -1;
        float cycle = rate > 0 ? cap / rate : -1;
        float demand = gap + cap * cycles;
        float gate = demand == 0 ? 0 : rate > 0 ? demand / rate : -1;
        // 已满时比较加练后能否及时攒回整轮。不能在最需要判断的一刻清除警告。
        bool behind = day - notes.Since >= 720 && rate < cap / 8;
        bool urgent = !float.IsPositiveInfinity(remaining) &&
            (remaining <= 0 || rate * remaining < Math.Max(cap, demand));
        bool evidence = notes.Sitting > 0 || notes.External > 0;
        bool shortage = evidence && notes.Sitting < days / 24 && notes.External < notes.Received * .3f;
        bool mismatch = notes.Sitting >= 60 && notes.Substitute >= notes.Sitting * .7f &&
            notes.External <= notes.Received * .2f;
        return new GrowthOutlook(years, behind, urgent, shortage, mismatch, cycle, gate);
    }

    private GrowthOutlook(float years, bool stalled, bool urgent, bool shortage = false, bool mismatch = false,
        float cycle = -1, float gate = -1)
    {
        ShortOfTime = shortage;
        Mismatch = mismatch;
        CycleYears = cycle;
        ToGate = gate;
        Years = years;
        Stalled = stalled;
        Urgent = urgent;
    }

    /// <summary>用同一人物比较附近可用的候选，不把当前兼修算进候选。</summary>
    internal static float Fit(ActorExtend actor, CultibookAsset candidate)
    {
        if (actor?.Base?.current_tile == null || !actor.HasCultisys<Xian>() || candidate == null ||
            ModClass.I.SubWorldManager?.IsAway(actor.Base) == true) return 0;
        int radius = CultivationField.Radius(actor);
        var tile = actor.Base.current_tile;
        var basic = PracticeQuote.At(actor, tile, null, radius, false);
        float projected = CultivationEnvironmentService.Prospect(actor, candidate);
        var method = candidate.GetCultivateMethod();
        if (method?.CanCultivate?.Invoke(actor) == false) return -.5f;
        return Math.Clamp((projected - basic.Score) / Math.Max(1, basic.Score) +
            PracticeQuote.Opportunity(actor, method), -.5f, 1);
    }
}
