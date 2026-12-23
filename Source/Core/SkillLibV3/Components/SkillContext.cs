using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Core.SkillLibV3.Components;

public struct SkillContext : IComponent
{
    /// <summary>未额外指定强度时，一次标准技能释放使用的基础强度。</summary>
    public const float DefaultStrength = 100f;

    public float Strength;
    public float PowerLevel;
    public BaseSimObject SourceObj;
    /// <summary>技能实际出现、移动和处理自身效果的空间载体。</summary>
    public BaseSimObject SpatialSourceObj;
    /// <summary>技能创建时记录的来源对象 ID，不受来源对象后续销毁影响。</summary>
    public long SourceId;
    /// <summary>技能创建时记录的来源阵营，不受来源对象后续销毁或转属影响。</summary>
    public Kingdom SourceKingdom;
    public BaseSimObject TargetObj;
    public Kingdom AttackKingdom;
    public Vector3 TargetPos;
    public Vector3 TargetDir;
    public SkillCastRuntimeData RuntimeData;

    /// <summary>返回本次释放规范化后的效果倍率。</summary>
    public readonly float EffectScale => RuntimeData.ResolveEffectScale();

    /// <summary>解析本次释放实际采用的元素构成。</summary>
    public readonly ElementComposition ResolveElement(ElementComposition fallback)
    {
        return RuntimeData.ResolveElement(fallback);
    }

    /// <summary>
    /// 绑定技能归属和空间载体；未指定空间载体时沿用归属对象。
    /// </summary>
    public void BindSource(BaseSimObject source, BaseSimObject spatialSource = null)
    {
        SourceObj = source;
        SpatialSourceObj = spatialSource ?? source;
        if (source == null)
        {
            SourceId = -1L;
            SourceKingdom = null;
            return;
        }

        SourceId = source.getID();
        SourceKingdom = source.kingdom;
    }

    /// <summary>返回本次技能实际使用的位置和自身效果的空间载体。</summary>
    public readonly BaseSimObject ResolveSpatialSource()
    {
        return SpatialSourceObj ?? SourceObj;
    }

    /// <summary>返回仍有效的攻击阵营。已解散的国家不能再参与敌我判断。</summary>
    public readonly Kingdom ResolveAttackKingdom()
    {
        TryResolveAttackKingdom(out var kingdom);
        return kingdom;
    }

    /// <summary>保留有效的施法归属。阵营失效后先核实施法者身份，再尝试当前阵营和原始来源阵营。</summary>
    /// <param name="kingdom">可用阵营，原本就没有阵营的技能允许为空。</param>
    /// <returns>原本有阵营却已无法恢复归属时返回假。</returns>
    public readonly bool TryResolveAttackKingdom(out Kingdom kingdom)
    {
        kingdom = AttackKingdom ?? SourceKingdom;
        if (kingdom == null || kingdom.asset != null) return true;

        kingdom = null;
        if (!SourceObj.isRekt() && SourceObj.getData()?.id == SourceId && SourceObj.kingdom?.asset != null)
            kingdom = SourceObj.kingdom;
        else if (SourceKingdom?.asset != null)
            kingdom = SourceKingdom;
        return kingdom != null;
    }
}
