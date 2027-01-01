using System;

namespace Cultiway.Content.ExternalPotions;

/// <summary>按主途径和当前阶位计算成长。只读已有记录，不往存档里再存一份加成。</summary>
internal sealed partial class Drinker
{
    /// <summary>从未入门到序列九至一、真神、支柱，各阶段完全消化后的额外生命。</summary>
    private static readonly int[] healthByStage = { 0, 20, 40, 65, 100, 150, 225, 350, 550, 850, 1600, 2800 };

    /// <summary>从未入门到序列一的额外年数。登神后保留原增寿，老死由神位单独豁免。</summary>
    private static readonly int[] yearsByStage = { 0, 10, 20, 40, 80, 150, 500, 1500, 5000, 15000 };

    /// <summary>成长阶段随晋升递增。支柱与真神的序列号相同，成长阶段不同。</summary>
    private int Stage => Pillar ? 11 : AuthorityOnly ? 9 : 10 - Rank;

    /// <summary>晋升立即获得本阶增量的一半。吞噬者和神位直接获得完整增量。</summary>
    private float Fraction => Wild || Divine ? 1f : (100 + Digestion) / 200f;

    /// <summary>护甲和各途径专长沿用同一进度。</summary>
    private float Strength => Stage - 1 + Fraction;

    /// <summary>寿命一次给足，生命途径额外延长一半。</summary>
    internal int ExtraYears
    {
        get
        {
            int years = yearsByStage[Math.Min(Stage, 9)];
            return Path == Pathway.Life ? years + years / 2 : years;
        }
    }

    /// <summary>灵性上限不因消化清零而降低，奇迹途径每阶另增十点。</summary>
    internal int ExtraSpirit => Path == Pathway.Miracle ? Stage * 10 : 0;

    /// <summary>奇迹途径只闪避有攻击者的武器伤害。</summary>
    internal float Evasion => Path == Pathway.Miracle ? Strength * .02f : 0f;

    /// <summary>选招与实际施法使用同一威力。灾祸途径的专长只增强灾祸能力。</summary>
    /// <param name="origin">实际使用的能力所属途径。</param>
    /// <param name="rank">该能力的序列。</param>
    internal int Power(Pathway origin, int rank)
    {
        int power = 18 + Mastery(rank) / 10 + Math.Max(0, 7 - rank) * 7 + (Pillar ? 50 : 0) +
            (Path == Pathway.Calamity && origin == Pathway.Calamity ? (int)(Strength * 3) : 0);
        return rank == 0 && !Divine ? power / 2 : power;
    }

    /// <summary>先算通用成长，再按途径追加专长和仪式所得。只对本轮重建的属性应用一次。</summary>
    /// <param name="id">人物编号，固定混沌异变的类型。</param>
    /// <param name="stats">原版已结算倍率、尚未计算最终抗性的属性。</param>
    internal void ApplyGrowth(long id, BaseStats stats)
    {
        int stage = Stage;
        int previous = healthByStage[stage - 1];
        int health = previous + (int)((healthByStage[stage] - previous) * Fraction);
        float strength = Strength;
        stats["health"] += health;
        stats["damage"] += health / 10f;
        stats["armor"] += strength;
        stats["stamina"] += (int)(10 * strength);
        if (stats["lifespan"] > 0) stats["lifespan"] += ExtraYears;

        switch (Path)
        {
            case Pathway.Life:
                stats["health"] += health / 2;
                stats[WorldboxGame.BaseStats.HealthRegen.id] += Math.Max(1, health / 20);
                break;
            case Pathway.Beast:
                stats["health"] += health / 3;
                stats["armor"] += strength;
                stats["speed"] += 2 * strength;
                break;
            case Pathway.Calamity:
                stats["mana"] += (int)(20 * strength);
                break;
            case Pathway.Demon:
                stats["damage"] += health / 20f;
                for (int i = 0; i < PotionRites.Stats.Length; i++) stats[PotionRites.Stats[i]] += Spoils[i];
                break;
            case Pathway.Chaos:
                // 同一人物始终保持一种异变，重算和读档不会重新抽取。
                switch (id % 3)
                {
                    case 0: stats["health"] += health / 2; break;
                    case 1: stats["damage"] += health / 20f; break;
                    default: stats["speed"] += 3 * strength; break;
                }
                break;
        }
    }
}
