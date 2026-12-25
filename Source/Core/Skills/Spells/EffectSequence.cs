using System;

namespace Cultiway.Core.Skills.Spells;

/// <summary>一次有限释放的时机。受击使用已扣除的伤害，不在被盾挡住时反复出手。</summary>
public enum EffectMoment { Timed, Hurt, Attempt, Success, Failure, Lethal }

/// <summary>后继只查同一份能力中已结束的前项。</summary>
public enum EffectLink { Always, Changed, Unchanged }

/// <summary>只读数值配伍。输入可以在工作线程上分配，输出按原次序提交给所属世界。</summary>
internal static class EffectSequence
{
    /// <summary>按权重分配，最后一份取余量。禁止从零权重和非有限数产生作用。</summary>
    internal static float[] Divide(float budget, float[] weights)
    {
        double total = 0;
        foreach (float weight in weights)
        {
            if (!(weight > 0 && weight <= float.MaxValue)) throw new ArgumentOutOfRangeException(nameof(weights));
            total += weight;
        }
        if (!(budget >= 0 && budget <= float.MaxValue)) throw new ArgumentOutOfRangeException(nameof(budget));
        var result = new float[weights.Length];
        for (int i = 0; i < weights.Length; i++)
        {
            result[i] = i + 1 == weights.Length ? budget : Math.Min(budget, (float)(budget * (weights[i] / total)));
            total -= weights[i];
            budget -= result[i];
        }
        return result;
    }

    /// <summary>依赖前项时按真实收益放行，不从施放次数推测命中。</summary>
    internal static bool Allows(EffectLink link, float prior) =>
        link == EffectLink.Always || (link == EffectLink.Changed) == (prior > 0);
}
