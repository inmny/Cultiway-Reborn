using System;

namespace Cultiway.Content.ExternalPotions;

/// <summary>存档记录最近一次实际增长的原因，追加新来源时保持原编号。</summary>
internal enum DigestionSource { None, Natural, Skill, Farm, Theft, Show, Tea, Fire, Antidote, Feed, Patrol }

internal sealed partial class Drinker
{
    /// <summary>世界日内有效扮演上限，自然消化另算。</summary>
    internal const int DailyLimit = 3;
    /// <summary>上一次结清自然消化的世界日，高阶保留未满四天的余数。</summary>
    public int AdaptedDay = -1;
    /// <summary>个人日期与所在世界历日的差，跨界时才变动。</summary>
    public double DayBias;
    /// <summary>最近一次自发副业完成日，每人每天最多安排一次。</summary>
    public int DutyDay = -1;
    /// <summary>最近一次消化的来源。</summary>
    public DigestionSource LastSource;
    /// <summary>本次实际增加的百分点。</summary>
    public int LastGain;
    /// <summary>自然消化每次增加的百分点。</summary>
    internal int NaturalGain => Rank >= 7 ? 3 : 1;
    /// <summary>累计多少世界日结算一次自然消化。</summary>
    internal int NaturalDays => Rank >= 4 ? 1 : 4;
    /// <summary>当前阶一次有效行动的收益。</summary>
    internal int ActionGain => Rank >= 7 ? 20 : Rank >= 4 ? 10 : 5;

    /// <summary>服用下一瓶时清除上一阶进度和在途活动。</summary>
    internal void BeginDigestion()
    {
        Digestion = Actions = LastGain = 0;
        Day = AdaptedDay = DutyDay = -1;
        LastSource = DigestionSource.None;
        Waiting = null;
        Duty = null;
        RetryAt = 0;
    }

    /// <summary>按经过的游戏日期补算，旧档和新成年者从首次检查日开始。</summary>
    internal void Adapt(int today)
    {
        if (Divine || Digestion >= 100) return;
        if (AdaptedDay < 0 || today < AdaptedDay) AdaptedDay = today;
        int periods = (today - AdaptedDay) / NaturalDays;
        if (periods < 1) return;
        AdaptedDay += periods * NaturalDays;
        Gain(DigestionSource.Natural, Math.Min(100, periods) * NaturalGain);
    }

    /// <summary>仅当前序列真实完成的行为计入当天次数。</summary>
    internal void Performed(int rank, int day, DigestionSource source = DigestionSource.Skill)
    {
        if (rank != Rank || Divine || Digestion >= 100) return;
        if (day != Day) { Actions = 0; Day = day; }
        if (Actions >= DailyLimit) return;
        Actions++;
        Gain(source, source == DigestionSource.Patrol ? Math.Max(1, ActionGain / 2) : ActionGain);
    }

    /// <summary>同一次结算同时保存结果和来源，展示被上限截断后的实际增量。</summary>
    private void Gain(DigestionSource source, int amount)
    {
        LastSource = source;
        LastGain = Math.Min(100 - Digestion, amount);
        Digestion += LastGain;
    }
}
