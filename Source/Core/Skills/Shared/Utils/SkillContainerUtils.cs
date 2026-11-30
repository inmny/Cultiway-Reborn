using Cultiway.Core.Skills.Shared.Components;
using Cultiway.Core.Semantics;
using Friflo.Engine.ECS;

namespace Cultiway.Core.Skills.Shared.Utils;

public static class SkillContainerUtils
{
    /// <summary>
    /// 在容器构建或词条变更完成后解析并缓存视觉元素。
    /// </summary>
    public static void RefreshVfxElement(Entity skillContainer)
    {
        ref var container = ref skillContainer.GetComponent<SkillContainer>();
        container.VfxElement = skillContainer.TryGetComponent(out Settings.SkillSettings recipe) && recipe.NatureId != null
            ? Settings.SkillSettingsCompiler.Visual(recipe.NatureId)
            : ModClass.I.SkillServices.VfxElementLib.Resolve(container, skillContainer);
        var preferredSemantic = container.VfxElement.PreferVisualSemantic
            ? container.VfxElement.VisualSemantic
            : null;
        container.ColorPalette = SemanticColorResolver.Resolve(
            SkillSemanticCollector.BuildProfile(skillContainer), preferredSemantic);
    }

    /// <summary>
    /// 在容器构建或词条变更完成后解析并缓存运动配置。
    /// </summary>
    public static void RefreshMotionProfile(Entity skillContainer)
    {
        ref var container = ref skillContainer.GetComponent<SkillContainer>();
        container.MotionProfile = ModClass.I.SkillServices.MotionProfileLib.Resolve(container, skillContainer);
    }

    /// <summary>
    /// 判断两个法术容器是否相似, 要求必须有<see cref="SkillContainer"/>组件
    /// </summary>
    public static bool IsSimilar(Entity a, Entity b)
    {
        var a_skill_container = a.GetComponent<SkillContainer>();
        var b_skill_container = b.GetComponent<SkillContainer>();
        if (a_skill_container.Asset != b_skill_container.Asset)
        {
            return false;
        }

        if (a_skill_container.OnEffectObj != b_skill_container.OnEffectObj)
        {
            return false;
        }

        if (a_skill_container.OnTravel != b_skill_container.OnTravel)
        {
            return false;
        }

        if (a_skill_container.OnSetup != b_skill_container.OnSetup)
        {
            return false;
        }

        return SkillContainerSignature.Build(a) == SkillContainerSignature.Build(b);
    }
}
