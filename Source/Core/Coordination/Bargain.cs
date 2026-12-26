using System;
using System.Collections.Generic;

namespace Cultiway.Core.Coordination;

/// <summary>只读要价。不同世界可并行评价，承诺时由调用方复核身份和实物。</summary>
internal readonly struct Bargain(long person, double item, double study, double strength, double trust, bool ruthless)
{
    internal readonly long Person = person;
    internal readonly double Item = item, Study = study, Strength = strength, Trust = trust;
    internal readonly bool Ruthless = ruthless;

    internal double Gain(Bargain partner, bool receivesItem, double threat)
    {
        double solo = Math.Max(Item, Study) * Strength / (Strength + threat + 1);
        double success = (Strength + partner.Strength) / (Strength + partner.Strength + threat + 1);
        double joint = (receivesItem ? Item : Study) * success;
        return joint - solo + partner.Trust - .12;
    }

    /// <summary>双方的净收益均为正时才允许签约。比较两种分法，先提高较弱一方的收益。</summary>
    internal double Offer(Bargain other, double threat, out bool takeItem)
    {
        double first = Math.Min(Gain(other, true, threat), other.Gain(this, false, threat));
        double second = Math.Min(Gain(other, false, threat), other.Gain(this, true, threat));
        takeItem = first > second || first == second && Person < other.Person;
        return Math.Max(first, second);
    }

    internal double Raid(double defenders, double support, bool pledged)
    {
        double odds = (Strength + support) / (Strength + support + defenders);
        return Item * odds - (1 - odds) * .55 - (pledged ? .48 : .24) - (Ruthless ? 0 : .65);
    }
}
