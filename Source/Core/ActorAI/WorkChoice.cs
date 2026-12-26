namespace Cultiway.Core.ActorAI;

/// <summary>普通活动、发展目标、已承诺工作。外部强制控制先于此轮选择。</summary>
internal enum WorkTier : byte { Routine, Goal, Commitment }

/// <summary>一轮选择的最高分。只读候选编号和分数，参与比较不会占用资源。</summary>
internal struct WorkChoice(long actor, int turn, string recent = null, int repetitionCost = 0)
{
    /// <summary>以同一单位比较目的地。赶不上截止时间或没有实际收益的路线不参与评选。</summary>
    internal static int NetValue(int benefit, int effort, int risk, long remaining)
    {
        if (benefit <= 0 || effort < 0 || risk < 0 || remaining <= effort) return int.MinValue;
        return (int)System.Math.Max(int.MinValue + 1L, (long)benefit - effort - risk);
    }

    /// <summary>选中项在所属领域的编号。</summary>
    internal string Selected { get; private set; }
    /// <summary>获选层级。</summary>
    internal WorkTier Tier { get; private set; }
    /// <summary>层内效用，同一人物同一轮重算可以复现。</summary>
    internal int Score { get; private set; }
    /// <summary>候选数量。</summary>
    internal int Count { get; private set; }

    /// <summary>按优先层比较，同层允许相近的收益因人物和时机而变化。</summary>
    internal void Offer(string job, int value, WorkTier tier = WorkTier.Routine)
    {
        if (string.IsNullOrEmpty(job)) return;
        Count++;
        uint mix = unchecked((uint)(actor * 2654435761L + turn * 104729));
        foreach (char c in job) mix = unchecked((mix ^ c) * 16777619);
        mix ^= mix >> 16;
        int score = value + (int)(mix % 31);
        if (tier == WorkTier.Routine && job == recent) score -= repetitionCost;
        if (Selected != null && (tier < Tier || tier == Tier && score <= Score)) return;
        Tier = tier;
        Selected = job;
        Score = score;
    }
}
