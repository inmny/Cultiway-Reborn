using System;
using System.Collections.Generic;

namespace Cultiway.Core;

/// <summary>一次同时择取。快照只含永久编号、实际资格权重和已核定的气运影响。</summary>
public readonly struct FortuneBid(long person, double weight, double influence)
{
    public readonly long Person = person;
    public readonly double Weight = weight, Influence = influence;

    /// <summary>每人固定一条指数等待时间。中性和偏转使用同一分位，重排、增删他人不重掷。</summary>
    public static (long Neutral, long Selected) Rank(IReadOnlyList<FortuneBid> bids, long world, long space, long occasion, int purpose)
    {
        long first = 0, chosen = 0;
        double plain = double.PositiveInfinity, best = plain;
        for (int i = 0; i < bids.Count; i++)
        {
            var bid = bids[i];
            if (bid.Person <= 0 || !(bid.Weight > 0) || double.IsInfinity(bid.Weight)) continue;
            var sample = new FortuneSample(world, space, bid.Person, occasion, purpose, bid.Influence);
            double t = -Math.Log(sample.Unit()) / bid.Weight;
            if (t < plain || t == plain && bid.Person < first) { plain = t; first = bid.Person; }
            double biased = t / (1 + .8 * sample.Influence);
            if (biased < best || biased == best && bid.Person < chosen) { best = biased; chosen = bid.Person; }
        }
        return (first, chosen);
    }
}
