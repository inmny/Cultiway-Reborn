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
        return Predict(cap, xian.wakan, notes, Today, actor.Base.stats[strings.S.lifespan] - actor.Base.getAge(),
            xian.level == 0 && actor.TryGetComponent(out QiRefinementState qi)
                ? Math.Max(0, Cultisyses.MinimumFoundationQiLayers - qi.CompletedLayers) : 0);
    }

    /// <summary>按实际日数折算，尚无足够观测时不建议换修。</summary>
    internal static GrowthOutlook Predict(float cap, float current, ManualNotes notes, double day, float remaining, int cycles)
    {
        if (day - notes.Since < 180 || cap <= 0) return new GrowthOutlook(-1, false, false);
        float days = notes.Days + (float)Math.Max(0, day - notes.LastReceipt);
        float rate = 360 * notes.Received / Math.Max(1, days);
        float gap = Math.Max(0, cap - current);
        float years = rate > 0 ? gap / rate : -1;
        bool behind = day - notes.Since >= 720 && gap > .1f && rate < cap / 8;
        bool evidence = notes.Sitting > 0 || notes.External > 0;
        bool shortage = evidence && notes.Sitting < days / 24 && notes.External < notes.Received * .3f;
        bool mismatch = notes.Sitting >= 60 && notes.Substitute >= notes.Sitting * .7f &&
            notes.External <= notes.Received * .2f;
        return new GrowthOutlook(years, behind, remaining > 0 && gap > .1f && rate * remaining < gap + cap * cycles,
            shortage, mismatch);
    }

    private GrowthOutlook(float years, bool stalled, bool urgent, bool shortage = false, bool mismatch = false)
    {
        ShortOfTime = shortage;
        Mismatch = mismatch;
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
