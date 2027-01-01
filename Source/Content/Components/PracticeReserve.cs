using System;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Components;

/// <summary>只给发生过分润或借术的人记账。已付原料随身慢炼，和当前主修、临时演员分开。</summary>
public struct PracticeReserve : IComponent
{
    /// <summary>已确认到本人所在空间的日历日。</summary>
    public double Day;
    /// <summary>已经从收入中独立划出的待炼份额。</summary>
    public double Pending;
    /// <summary>已经炼成、可以实际抵挡的护体灵气。</summary>
    public double Guard;
    /// <summary>尚未散尽的杂质，积满时不能继续收取。</summary>
    public double Burden;
    /// <summary>已吞下尚未炼化的实际份额和性质，只跟随有收支的人。旧档均为空。</summary>
    public float Stomach;
    public byte Flavour;
    /// <summary>实际送达阵眼的累计量，不能再次支取。</summary>
    public double Delivered;
    /// <summary>已支付的异血和已提纯的本命真血。都归本人，不随功法复制。</summary>
    public double Raw, Essence;
    /// <summary>实际完成的收煞、炼血与安魂工日，已经支出的份额仍算实修。</summary>
    public double Wards, Blood, Repose;
    /// <summary>上次借术后还需多少当地日才能定神。</summary>
    public double Unsettled;
    /// <summary>独占工序。无主幼体以数量合批，首个活体出现后才由灵兽关系保管身份。</summary>
    public PracticeLot Lot;
    /// <summary>本命真血储存上限。</summary>
    public const int Capacity = 24;
    /// <summary>本次身体已经支付的遁逃次数与重塑次数。</summary>
    public int Escapes, Returns;

    /// <summary>只推进已付的原料。分段经过相同日数时得到相同结果，不读取世界。</summary>
    /// <param name="day">当地连续日数。</param>
    internal readonly PracticeReserve At(double day)
    {
        var next = this;
        if (day <= Day) return next;
        double elapsed = day - Day;
        double processed = Math.Min(Pending, elapsed);
        next.Pending -= processed;
        next.Guard += processed;
        next.Wards = Math.Min(1000, Wards + processed);
        double settled = Math.Min(Unsettled, elapsed);
        next.Unsettled -= settled;
        next.Repose = Math.Min(1000, Repose + settled);
        double refined = Math.Min(Raw, elapsed * .5);
        next.Raw -= refined;
        next.Essence += refined;
        next.Blood = Math.Min(1000, Blood + refined);
        next.Burden = Math.Max(0, Burden - elapsed * .25);
        next.Lot.Days = Math.Max(0, Lot.Days - elapsed);
        next.Stomach = (float)Math.Max(0, Stomach - elapsed * .5);
        if (next.Stomach==0) next.Flavour=0;
        next.Day = day;
        return next;
    }

    /// <summary>以预付真血作为一次重塑退路。已经使用的份额不会再进入遁法。</summary>
    internal bool TryRestore()
    {
        if (Essence < 12 || Burden > 80) return false;
        Essence -= 12;
        Burden += 20;
        Returns++;
        return true;
    }

    /// <summary>复核本次输入，避免每个到期人物都装箱比较。</summary>
    internal readonly bool Matches(in PracticeReserve other) => Day == other.Day && Stomach == other.Stomach && Flavour == other.Flavour && Lot.Matches(other.Lot) && Pending == other.Pending &&
        Guard == other.Guard && Burden == other.Burden && Delivered == other.Delivered &&
        Wards == other.Wards && Blood == other.Blood && Repose == other.Repose && Unsettled == other.Unsettled &&
        Raw == other.Raw && Essence == other.Essence && Escapes == other.Escapes && Returns == other.Returns;

    /// <summary>在场和托管都不得恢复负数、不有限的余额或超额负担。</summary>
    internal readonly bool Valid() => Lot.Valid() && Stomach is >= 0 and <= 24 && Flavour <= 15 && double.IsFinite(Day) && Pending >= 0 && Guard >= 0 &&
        Wards is >= 0 and <= 1000 && Blood is >= 0 and <= 1000 && Repose is >= 0 and <= 1000 &&
        Unsettled is >= 0 and <= 2 && Raw >= 0 && Essence >= 0 && Raw + Essence <= Capacity + .0001 && Escapes >= 0 && Returns >= 0 &&
        double.IsFinite(Pending + Guard) && Burden is >= 0 and <= 100 && Delivered >= 0 && double.IsFinite(Delivered);
}
