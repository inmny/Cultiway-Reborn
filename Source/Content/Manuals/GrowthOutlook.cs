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
    /// <summary>是否应该重新评估主修。</summary>
    internal bool Reconsider => Stalled || Urgent;
    /// <summary>真实日历轴，跨日长不折算旧积累。</summary>
    internal static double Today => WorldCalendar.DayAt(World.world.getCurWorldTime()) + 1;

    /// <summary>一条有限记忆曲线，避免给每名人物保存逐日历史。</summary>
    internal static void Record(ActorExtend actor, CultivateMethodAsset used, float gained, float elapsedDays)
    {
        if (elapsedDays <= 0 || !actor.TryGetComponent(out ActorCultibookState state) || !state.HasMainCultibook) return;
        var notes = actor.GetComponent<ActorCultibookState>().Notes ??= new ManualNotes();
        notes.Open(state.MainCultibookId, state.MainMastery);
        double today = Today;
        if (notes.Since == 0 || today < notes.LastReceipt)
        {
            notes.LastReceipt = notes.Since = today - elapsedDays;
            notes.Days = notes.Received = 0;
        }
        float interval = (float)Math.Max(0, today - notes.LastReceipt);
        float keep = (float)Math.Exp(-interval / 720);
        notes.Received = notes.Received * keep + Math.Max(0, gained);
        notes.Days = notes.Days * keep + Math.Min(720, interval);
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
        return new GrowthOutlook(years, behind, remaining > 0 && gap > .1f && rate * remaining < gap + cap * cycles);
    }

    private GrowthOutlook(float years, bool stalled, bool urgent)
    {
        Years = years;
        Stalled = stalled;
        Urgent = urgent;
    }

    /// <summary>用同一位置和人物比较候选，不把当前兼修算进候选。</summary>
    internal static float Fit(ActorExtend actor, CultibookAsset candidate)
    {
        if (actor?.Base?.current_tile == null || !actor.HasCultisys<Xian>() || candidate == null ||
            ModClass.I.SubWorldManager?.IsAway(actor.Base) == true) return 0;
        int radius = CultivationField.Radius(actor);
        var tile = actor.Base.current_tile;
        var basic = PracticeQuote.At(actor, tile, null, radius, false);
        var projected = PracticeQuote.At(actor, tile, candidate, radius, false);
        return Math.Clamp((projected.Yield - basic.Yield) / Math.Max(1, basic.Yield), -.5f, 1);
    }
}
