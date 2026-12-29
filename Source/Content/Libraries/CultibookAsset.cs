using System;
using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Semantics;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Libraries;

public class CultibookAsset : Asset, IDeleteWhenUnknown
{
    /// <summary>功法稳定表达的流派、作用和主题语义。</summary>
    public SemanticDescriptor Semantics = new();

    /// <summary>
    /// 当掌握程度达到100%时的属性加成
    /// </summary>
    public BaseStats FinalStats;

    /// <summary>每层用一个字节保存来源和作用，不持有作者的实体。</summary>
    public byte[] Lines;
    /// <summary>仅由本版传授的分润约定，旧短码保持原义。</summary>
    [Newtonsoft.Json.JsonProperty(NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore)]
    public PracticeClause? Clause;
    /// <summary>增订时已验证的反例。末章必须亲自练成。</summary>
    [Newtonsoft.Json.JsonProperty(NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore)]
    public string Correction;
    /// <summary>自行从早期实践整理的口诀。</summary>
    public bool Primer;
    /// <summary>登记时解析，存档只保留分层短码。</summary>
    [Newtonsoft.Json.JsonIgnore] internal ManualPattern Pattern;
    public string Name;
    public ItemLevel Level;

    /// <summary>
    /// 本地化描述
    /// </summary>
    public string Description;

    /// <summary>
    /// 灵根需求
    /// </summary>
    public ElementRequirement ElementReq;

    /// <summary>
    /// 灵根契合阈值
    /// </summary>
    public float ElementAffinityThreshold = 0.3f;

    /// <summary>
    /// 最低/最高适配境界
    /// </summary>
    public int MinLevel = 0;
    public int MaxLevel = 20;

    /// <summary>
    /// 修炼方式 Asset ID
    /// </summary>
    public string CultivateMethodId = "Cultiway.Standard";

    /// <summary>
    /// 可领悟法术
    /// </summary>
    public List<SkillPoolEntry> SkillPool = new();

    /// <summary>
    /// 与其他内容组合时采用的语义冲突和协同条件。
    /// </summary>
    public SemanticQueryExpression[] ConflictConditions = Array.Empty<SemanticQueryExpression>();
    public SemanticQueryExpression[] SynergyConditions = Array.Empty<SemanticQueryExpression>();

    public int Current { get; set; } = 0;
    
    /// <summary>
    /// 获取对应的修炼方式Asset
    /// </summary>
    public CultivateMethodAsset GetCultivateMethod()
    {
        if (string.IsNullOrEmpty(CultivateMethodId))
        {
            CultivateMethodId = "Cultiway.Standard";
        }
        return Manager.CultivateMethodLibrary.get(CultivateMethodId);
    }

    public void OnDelete()
    {
        ModClass.LogInfo($"To delete Cultibook {id}");
        foreach (var entry in SkillPool)
        {
            if (entry?.SkillContainer.IsNull != false) continue;
            ModClass.LogInfo($"Delete owned skill {entry.SkillContainer.Id}");
            entry.SkillContainer.DeleteEntity();
        }
    }
}

/// <summary>
/// 灵根需求结构体
/// </summary>
public struct ElementRequirement
{
    public float MinIron;
    public float MinWood;
    public float MinWater;
    public float MinFire;
    public float MinEarth;
    public float MinNeg;
    public float MinPos;
    public float MinEntropy;

    /// <summary>
    /// 将元素组成转换为非负的元素需求权重。
    /// </summary>
    public static ElementRequirement FromComposition(ElementComposition composition)
    {
        return new ElementRequirement
        {
            MinIron = Mathf.Max(0f, composition.iron),
            MinWood = Mathf.Max(0f, composition.wood),
            MinWater = Mathf.Max(0f, composition.water),
            MinFire = Mathf.Max(0f, composition.fire),
            MinEarth = Mathf.Max(0f, composition.earth),
            MinNeg = Mathf.Max(0f, composition.neg),
            MinPos = Mathf.Max(0f, composition.pos),
            MinEntropy = Mathf.Max(0f, composition.entropy)
        };
    }

    /// <summary>
    /// 检查灵根是否满足最低需求
    /// </summary>
    public bool Check(ElementRoot root)
    {
        if (MinIron > 0 && root.Iron < MinIron) return false;
        if (MinWood > 0 && root.Wood < MinWood) return false;
        if (MinWater > 0 && root.Water < MinWater) return false;
        if (MinFire > 0 && root.Fire < MinFire) return false;
        if (MinEarth > 0 && root.Earth < MinEarth) return false;
        if (MinNeg > 0 && root.Neg < MinNeg) return false;
        if (MinPos > 0 && root.Pos < MinPos) return false;
        if (MinEntropy > 0 && root.Entropy < MinEntropy) return false;
        return true;
    }

    /// <summary>
    /// 返回与灵根的契合度（0-1）
    /// </summary>
    public float GetAffinity(ElementRoot root)
    {
        float totalRequirement = MinIron + MinWood + MinWater + MinFire + MinEarth + MinNeg + MinPos + MinEntropy;
        if (totalRequirement <= 0) return 1f;

        float matched = Match(root.Iron, MinIron)
                        + Match(root.Wood, MinWood)
                        + Match(root.Water, MinWater)
                        + Match(root.Fire, MinFire)
                        + Match(root.Earth, MinEarth)
                        + Match(root.Neg, MinNeg)
                        + Match(root.Pos, MinPos)
                        + Match(root.Entropy, MinEntropy);

        float ratio = matched / totalRequirement;
        if (ratio < 0f) ratio = 0f;
        if (ratio > 1f) ratio = 1f;
        return ratio;

        static float Match(float value, float requirement)
        {
            if (requirement <= 0) return 0f;
            return Math.Min(value, requirement);
        }
    }

    /// <summary>
    /// 按需求组成作为权重，对灵根各元素的指数饱和亲和度求加权平均。
    /// </summary>
    public float GetWeightedAffinity(ElementRoot root)
    {
        var totalRequirement = MinIron + MinWood + MinWater + MinFire + MinEarth + MinNeg + MinPos + MinEntropy;
        if (totalRequirement <= 0f) return 1f;

        var weightedAffinity = MinIron * GetElementAffinity(root.Iron)
                               + MinWood * GetElementAffinity(root.Wood)
                               + MinWater * GetElementAffinity(root.Water)
                               + MinFire * GetElementAffinity(root.Fire)
                               + MinEarth * GetElementAffinity(root.Earth)
                               + MinNeg * GetElementAffinity(root.Neg)
                               + MinPos * GetElementAffinity(root.Pos)
                               + MinEntropy * GetElementAffinity(root.Entropy);
        return Mathf.Clamp01(weightedAffinity / totalRequirement);
    }

    /// <summary>
    /// 将灵根和需求都视为八维方向并计算余弦契合；无元素需求时返回中性值 0.5。
    /// 该值不包含绝对强度，供修炼资质与元素语义契合组合使用。
    /// </summary>
    public float GetCompositionAffinity(ElementRoot root)
    {
        var dot = root.Iron * MinIron
                  + root.Wood * MinWood
                  + root.Water * MinWater
                  + root.Fire * MinFire
                  + root.Earth * MinEarth
                  + root.Neg * MinNeg
                  + root.Pos * MinPos
                  + root.Entropy * MinEntropy;
        var rootMagnitude = root.Iron * root.Iron
                            + root.Wood * root.Wood
                            + root.Water * root.Water
                            + root.Fire * root.Fire
                            + root.Earth * root.Earth
                            + root.Neg * root.Neg
                            + root.Pos * root.Pos
                            + root.Entropy * root.Entropy;
        var requirementMagnitude = MinIron * MinIron
                                   + MinWood * MinWood
                                   + MinWater * MinWater
                                   + MinFire * MinFire
                                   + MinEarth * MinEarth
                                   + MinNeg * MinNeg
                                   + MinPos * MinPos
                                   + MinEntropy * MinEntropy;
        var denominator = Mathf.Sqrt(rootMagnitude * requirementMagnitude);
        return denominator > 0f ? Mathf.Clamp01(dot / denominator) : 0.5f;
    }

    /// <summary>
    /// 将单项灵根强度转换为 0-1 的指数饱和亲和度。
    /// </summary>
    public static float GetElementAffinity(float elementStrength)
    {
        return 1f - Mathf.Exp(-Mathf.Max(0f, elementStrength));
    }
}

/// <summary>
/// 法术池配置
/// </summary>
public class SkillPoolEntry
{
    /// <summary>
    /// 技能容器实体（直接引用成品技能）
    /// </summary>
    public Entity SkillContainer;
    public float BaseChance;
    public float MasteryThreshold;
    public int LevelRequirement;
}
