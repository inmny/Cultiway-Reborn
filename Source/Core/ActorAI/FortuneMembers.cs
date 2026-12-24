using System;
using Cultiway.Core.Components;

namespace Cultiway.Core.ActorAI;

/// <summary>四组交错的永久编号。每组沿用等距区间抽样，统计和实际领名额共用同一次抽样。</summary>
public readonly struct FortuneMembers
{
    private readonly MemberSample a, b, c, d;

    /// <summary>每次只生成四个周期，人数、分页和线程数量均不改变抽样。</summary>
    public FortuneMembers(int period, long species, long month, int channel, long seed, double environment)
    {
        MemberSample Group(int group)
        {
            var roll = new FortuneSample(seed, species, group, month, channel,
                environment + (Qiyun.Band(seed, group) - 1.5) * .036);
            double adjusted = 1 / roll.Probability(1d / period);
            int n = Math.Max(1, (int)adjusted);
            // 在两个相邻周期间按概率插值，保留长期期望。
            if (roll.Unit(4) < (adjusted - n) * (n + 1) / adjusted) n++;
            return new MemberSample(n, FortuneSample.Mix(species, month, (long)channel * 4 + group));
        }
        a = Group(0); b = Group(1); c = Group(2); d = Group(3);
    }

    private MemberSample Group(int index) => index switch { 0 => a, 1 => b, 2 => c, _ => d };

    /// <summary>合并四组的下一位候选。</summary>
    public int Offset(long first)
    {
        int min = int.MaxValue;
        for (int i = 0; i < 4; i++)
        {
            int skip = (i - (int)(first & 3) + 4) & 3;
            min = Math.Min(min, skip + 4 * Group(i).Offset((first + skip) >> 2));
        }
        return min;
    }

    /// <summary>分别求交，不展开完整区间。</summary>
    public int Count(long first, int length)
    {
        int count = 0;
        for (int i = 0; i < 4; i++)
        {
            int skip = (i - (int)(first & 3) + 4) & 3;
            if (skip < length) count += Group(i).Count((first + skip) >> 2, 1 + (length - skip - 1) / 4);
        }
        return count;
    }
}
