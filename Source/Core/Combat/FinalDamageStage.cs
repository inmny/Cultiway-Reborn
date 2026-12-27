namespace Cultiway.Core.Combat;

/// <summary>最终伤害修正规则的稳定执行阶段。</summary>
public enum FinalDamageStage : byte
{
    /// <summary>把整次命中改写为未命中或无效命中。</summary>
    Avoidance,

    /// <summary>按已建立的适应、元素防护等规则继续降低伤害。</summary>
    Adaptation,

    /// <summary>使用可消耗的护盾池吸收剩余伤害。</summary>
    Shield,

    /// <summary>对单次伤害施加固定上限。</summary>
    Cap,

    /// <summary>在确定会致命时执行保命与重生规则。</summary>
    Survival,

    /// <summary>在全部常规保命规则失败后执行最后手段。</summary>
    LastResort,

    /// <summary>只有先前全部保命和离体机会均未接手，才可消耗预存材料重塑。</summary>
    Reconstitution,

    /// <summary>在护盾和单次上限之后、保命之前扣除实际由他人承担的份额。</summary>
    Transfer,
}
