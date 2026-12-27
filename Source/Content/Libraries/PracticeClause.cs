using System;
using Cultiway.Content.Components;

namespace Cultiway.Content.Libraries;

/// <summary>按真实入账分配的去向。添加同类功法只需给出附文。</summary>
public enum PracticeUse : byte
{
    /// <summary>随身慢炼，逐日变为护体。</summary>
    Guard = 1,
    /// <summary>送往附近能接收净灵的阵眼。</summary>
    Charge = 2,
    /// <summary>以完整遗留为原料，按天提纯，供脱险与重塑使用。</summary>
    Vitality = 3,
    /// <summary>一份躯壳或一窝未出世的幼体，实际独立时才取得身份。</summary>
    Incubate,
    /// <summary>从已取得的根基提炼一项差异。</summary>
    Digest
}

/// <summary>一篇附文允许的寄托来源。旧版没有此约定。</summary>
public enum PledgeRight : byte
{
    /// <summary>没有寄念篇。</summary>
    None,
    /// <summary>亲授有成后自愿护徒。</summary>
    Teach,
    /// <summary>只从结束回生保护的敌手取念。</summary>
    Capture,
    /// <summary>亲授者从后续实得中抽分，差额可以被识破。</summary>
    Tithe,
    /// <summary>亲授者担保受教者的正式转机支出。</summary>
    Assure
}

/// <summary>一版功法附于指定篇的完整收支约定。篇号从一开始，旧本没有附文。</summary>
public struct PracticeClause
{
    /// <summary>附文格式，读档不依赖当前生成表。</summary>
    public int Version;
    /// <summary>整具来源按独占权交割，不能从地表重复支取。</summary>
    public const string Whole = "intact_body";
    /// <summary>必须已学会且正在运转的篇。</summary>
    public int Chapter;
    /// <summary>这份实际收入含有的灵息性质。</summary>
    public string Source;
    /// <summary>实际交付的去向。</summary>
    public PracticeUse Use;
    /// <summary>同篇另外允许哪一种寄托。借术独立支付整招原价。</summary>
    public PledgeRight Pledge;
    /// <summary>养成后的原版生灵、同批幼体上限与共命比例。只用于养成篇。</summary>
    public string Species;
    /// <summary>同批最多可独立的个体数。</summary>
    public byte Brood;
    /// <summary>一次伤害可转交的最高比例。</summary>
    public float SharedHarm;
    /// <summary>最多分走实收的比例。</summary>
    public float Fraction;
    /// <summary>每份入账额外积留的杂质。</summary>
    public float Residue;

    /// <summary>登记时拒绝无法交付或丢失代价的版本。</summary>
    /// <param name="book">本次登记的完整版本。</param>
    internal readonly void Validate(CultibookAsset book)
    {
        var method = book.GetCultivateMethod();
        var source = method?.EnvironmentRule?.Resource ?? CultivationResources.WorldWakan;
        if (Version != 1 || Pledge > PledgeRight.Assure || Chapter < 1 || Chapter > book.Pattern.Lines.Length ||
            (Use == PracticeUse.Incubate
                ? string.IsNullOrEmpty(Species) || Brood is < 1 or > 8 || SharedHarm is not (>= 0 and <= .5f)
                : Species != null || Brood != 0 || SharedHarm != 0) ||
            (Use is PracticeUse.Vitality or PracticeUse.Incubate or PracticeUse.Digest
                ? Source != Whole || method?.Handles(CultivationTriggerKind.Kill) != true
                : method?.Handles(CultivationTriggerKind.ActiveTick) != true || Source != source.id ||
                  Use is not (PracticeUse.Guard or PracticeUse.Charge)) ||
            Fraction is not (> 0 and < 1) ||
            !float.IsFinite(Residue) || Residue < 0)
            throw new ArgumentException("功法分润附文无效");
    }

    /// <summary>只算愿意交出的上限。接收方拒绝的部分留给修士。</summary>
    /// <param name="income">去掉外援后的真实可分量。</param>
    /// <param name="reserve">已按本地时间推进的余额。</param>
    internal readonly float Offer(float income, in PracticeReserve reserve) =>
        Math.Min(income * Fraction, Residue > 0 ? (float)((100 - reserve.Burden) / Residue) : float.MaxValue);
}
