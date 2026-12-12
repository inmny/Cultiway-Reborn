using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core.Components;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Components;
using UnityEngine;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Artifacts.ActiveAbilities;

/// <summary>符箓与卷轴锁定制作时的法术版次，由成品持有自己的封存容器。</summary>
internal static class ConsumableSpellSnapshot
{
    /// <summary>制作与释放使用同一项兼容检查，实际配方由技能编号和原出资方式确定。</summary>
    internal static bool Supports(Entity skill, bool mana) =>
        !skill.IsNull && skill.TryGetComponent(out SkillContainer container) &&
        (!container.Asset.SpecializedExecution.HasValue || Recipe(skill, mana) != null);

    /// <summary>读取这张纸保存的准确四代术式。</summary>
    internal static BasicSpellDefinition Recipe(Entity skill, bool mana) =>
        LearnedSpellV4Abilities.PrepaidRecipe(skill, mana);

    /// <summary>制卷与榜单使用相同的法力折算和向上取整规则。</summary>
    /// <param name="skill">制作时封存的术式。</param>
    internal static int ResolveManaCost(Entity skill)
    {
        float demand = Recipe(skill, mana: true)?.Cost ?? SkillCastCost.CalculateStepDemand(skill);
        return Mathf.Max(1, Mathf.CeilToInt(demand));
    }

    /// <summary>保留轨迹、词条及效果，复制可独立编辑的资源需求。</summary>
    /// <param name="learned">制作者已经掌握的原法术。</param>
    internal static Entity Capture(Entity learned)
    {
        Entity sealedSpell = learned.Store.CloneEntity(learned);
        ref var container = ref sealedSpell.GetComponent<SkillContainer>();
        container.CastResourceRequirement = container.CastResourceRequirement?.DeepClone();
        if (sealedSpell.Tags.Has<TagOccupied>()) sealedSpell.RemoveTag<TagOccupied>();
        return sealedSpell;
    }
}
