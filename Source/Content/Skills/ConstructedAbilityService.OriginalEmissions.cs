using System;
using System.Collections.Generic;
using Cultiway.Content.WeaponControl;
using Cultiway.Content.Combat.BasicSpells.Fireball;
using Cultiway.Core.Skills.Shared;
using Cultiway.Core.Skills.Shared.Components;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Skills;

public sealed partial class ConstructedAbilityService
{
    /// <summary>内容登记完成后为每项原来源绑定唯一的正式发射。失败直接交还此发的费用。</summary>
    private static Func<SkillEmission, SkillEmissionResult> BindOriginalEmissions()
    {
        var handlers = new Dictionary<SkillEntityAsset, Func<SkillEmission, SkillEmissionResult>>
        {
            { WeaponControlSkills.WeaponControl, WeaponControlSkills.Emit },
            { FireballSeals.FireballSeal, FireballSeals.Emit },
            { SkillEntities.FoxfireBreath, FoxfireBreathConstruction.Emit }
        };

        foreach (Entity skill in CoreFormationSkills.RegisteredContainers)
        {
            SkillEntityAsset asset = skill.GetComponent<SkillContainer>().Asset;
            if (FormationSelfConstruction.Supports(skill)) handlers.Add(asset, FormationSelfConstruction.Emit);
            if (FormationAreaConstruction.Supports(skill)) handlers.Add(asset, FormationAreaConstruction.Emit);
            if (FormationCueConstruction.Supports(skill)) handlers.Add(asset, FormationCueConstruction.Emit);
            if (FormationTargetConstruction.Supports(skill)) handlers.Add(asset, FormationTargetConstruction.Emit);
        }

        return emission => handlers.TryGetValue(emission.SkillContainer.GetComponent<SkillContainer>().Asset,
            out var handler) ? handler(emission) : SkillEmissionResult.Rejected;
    }
}
