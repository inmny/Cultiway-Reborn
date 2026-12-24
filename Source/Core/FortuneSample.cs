using System;
using System.Collections.Generic;

namespace Cultiway.Core;

/// <summary>以固定输入取样。每个子项有自己的序号，不依赖线程、渲染帧或其他调用次数。</summary>
public readonly struct FortuneSample
{
    private readonly uint key;
    /// <summary>归一后的运势，负值使结果偏向不利。</summary>
    public readonly double Influence;

    /// <summary>同一空间、人物与正式行动中，按用途和子项分流。</summary>
    public FortuneSample(long world, long space, long person, long action, int purpose, double influence, int part = 0)
    {
        key = Mix(person, action, Mix(world, space, ((long)purpose << 32) ^ (uint)part));
        Influence = double.IsNaN(influence) ? 0 : Math.Max(-1, Math.Min(1, influence));
    }

    /// <summary>沿用名册的稳定散列，旧名册抽样保持原序列。</summary>
    internal static uint Mix(long owner, long time, long index)
    {
        unchecked
        {
            ulong n = (ulong)owner * 0x9E3779B97F4A7C15UL + (ulong)time * 0xBF58476D1CE4E5B9UL + (ulong)index;
            n = (n ^ (n >> 30)) * 0xBF58476D1CE4E5B9UL;
            n = (n ^ (n >> 27)) * 0x94D049BB133111EBUL;
            return (uint)(n ^ (n >> 31));
        }
    }

    /// <summary>开区间样本，用于分布变换，避免对零取对数。</summary>
    public double Unit(int lane = 0) => (Mix(key, lane, 17) + .5) / 4294967296d;

    /// <summary>两项分布的精确偏转概率，保留原有的绝对门槛。</summary>
    public double Probability(double p, bool preferSuccess = true)
    {
        if (!(p > 0)) return 0;
        if (p >= 1) return 1;
        return p + (preferSuccess ? Influence : -Influence) * p * (1 - p);
    }

    /// <summary>以同一个分位比较，只有跨过门槛才是一次转机。</summary>
    public bool Chance(double probability, out bool changed, bool preferSuccess = true)
    {
        double value = Unit();
        bool result = value < Probability(probability, preferSuccess);
        changed = result != (value < probability);
        return result;
    }

    /// <summary>判断是否需要生成第二份纯数据候选。</summary>
    public bool NeedsAlternative => Influence != 0 && Unit(1) < Math.Abs(Influence);

    /// <summary>两项评分同为零至一，收益相同的候选不会替换。</summary>
    public bool Prefers(double first, double other) =>
        NeedsAlternative && Unit(2) < (Influence > 0 ? other - first : first - other);

    /// <summary>取高、取低、接近一个值或区间。区间内各点等价。</summary>
    public double Range(double min, double max, double low, double high, out bool changed)
    {
        changed = false;
        if (max <= min) return min;
        double a = min + Unit() * (max - min);
        if (!NeedsAlternative) return a;
        double b = min + Unit(3) * (max - min);
        double span = Math.Max(high - min, max - low);
        if (span <= 0) return a;
        double Score(double x) => 1 - Math.Max(0, Math.Max(low - x, x - high)) / span;
        changed = Prefers(Score(a), Score(b));
        return changed ? b : a;
    }

    /// <summary>正态样本。对绝对值门槛和单侧门槛均保留原分布。</summary>
    public double Normal(double mean, double deviation, int lane = 0) =>
        mean + deviation * Math.Sqrt(-2 * Math.Log(Unit(4 + lane * 2))) *
        Math.Cos(2 * Math.PI * Unit(5 + lane * 2));

    /// <summary>多方共用一次抽签。基础权重为零者无资格，评分越高越有利。</summary>
    public int Choose(IReadOnlyList<double> weights, IReadOnlyList<double> scores, out bool changed)
    {
        if (weights.Count != scores.Count) throw new ArgumentException("候选与权重不一致");
        double total = 0;
        for (int i = 0; i < weights.Count; i++)
        {
            if (!(weights[i] >= 0) || double.IsInfinity(weights[i]) || !(scores[i] >= 0 && scores[i] <= 1))
                throw new ArgumentOutOfRangeException(nameof(weights));
            total += weights[i];
        }
        if (double.IsInfinity(total)) throw new ArgumentOutOfRangeException(nameof(weights));
        int Sample(double fraction)
        {
            double point = fraction * total;
            for (int i = 0; i < weights.Count; i++)
                if ((point -= weights[i]) < 0) return i;
            return -1;
        }
        int first = Sample(Unit());
        int other = NeedsAlternative ? Sample(Unit(3)) : first;
        changed = first != other && Prefers(scores[first], scores[other]);
        return changed ? other : first;
    }
}

/// <summary>有限储备。世界、地域和组织都以实际收付额为准。</summary>
public struct FortuneBalance
{
    /// <summary>剩余额度。</summary>
    public double Value;
    /// <summary>当前承载上限。</summary>
    public double Capacity;

    /// <summary>根据余额兑现请求。</summary>
    public double Take(double request)
    {
        double paid = request > 0 && Value > 0 ? Math.Min(request, Value) : 0;
        Value -= paid;
        return paid;
    }

    /// <summary>不超出接收方的容量。</summary>
    public double Give(ref FortuneBalance target, double requested)
    {
        double paid = Take(Math.Min(requested, target.Capacity - target.Value));
        target.Value += paid;
        return paid;
    }

    /// <summary>回流时只接收实际空余容量。</summary>
    public double RefillAndMeasure(double amount)
    {
        double received = Math.Max(0, Math.Min(amount, Capacity - Value));
        Value += received;
        return received;
    }

    /// <summary>月初按新容量和本月实际产出更新。返回超出容量的逸散量。</summary>
    public double Refill(double capacity, double amount)
    {
        Capacity = Math.Max(0, capacity);
        double next = Value + Math.Max(0, amount);
        Value = Math.Min(Capacity, next);
        return next - Value;
    }
}
