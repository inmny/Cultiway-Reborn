using System;
using Cultiway.Core.Skills.Shared.Components;
using Cultiway.Core.Skills.Shared.Modifiers;
using Friflo.Engine.ECS;

namespace Cultiway.Core.Skills.Shared;

/// <summary>
/// 构建法术容器时汇总具体词条贡献的通用施法参数。
/// </summary>
public static class SkillCastParametersResolver
{
    public static SkillCastParameters Refresh(Entity skill)
    {
        var parameters = SkillCastParameters.Default;
        var impactProfile = skill.GetComponent<SkillContainer>().Asset.ImpactProfile;
        parameters.CostMultiplier *= impactProfile.CostMultiplier;
        foreach (var componentType in skill.GetComponentTypes())
        {
            if (!typeof(IModifier).IsAssignableFrom(componentType)) continue;
            var modifier = (IModifier)skill.GetComponent(componentType);
            modifier.ModifierAsset.ApplyCastParameters?.Invoke(skill, ref parameters);
        }

        parameters.CostMultiplier = Math.Max(0.1f, parameters.CostMultiplier);
        parameters.SalvoIntervalMultiplier = Math.Max(0.25f, parameters.SalvoIntervalMultiplier);
        if (skill.HasComponent<SkillCastParameters>())
        {
            skill.GetComponent<SkillCastParameters>() = parameters;
        }
        else
        {
            skill.AddComponent(parameters);
        }
        return parameters;
    }
}
