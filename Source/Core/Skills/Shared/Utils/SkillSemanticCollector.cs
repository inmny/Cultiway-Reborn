using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Const;
using Cultiway.Core.Semantics;
using Cultiway.Core.Skills.Shared.Components;
using Cultiway.Core.Skills.Shared.Modifiers;
using Friflo.Engine.ECS;

namespace Cultiway.Core.Skills.Shared.Utils;

/// <summary>
/// 收集法术资产、连续元素组成、实际词条和最终轨迹的规范语义。
/// </summary>
public static class SkillSemanticCollector
{
    private const string ProfileContributorId = "core.skill_container";

    public static HashSet<SemanticAsset> NewSet()
    {
        return new HashSet<SemanticAsset>();
    }

    /// <summary>根据技能资产、元素组成、实际词条与最终轨迹构建带权语义档案。</summary>
    public static SemanticProfile BuildProfile(Entity containerEntity)
    {
        var builder = new SemanticProfileBuilder(ModClass.L.SemanticLibrary);
        ContributeProfile(containerEntity, builder, 1f, SemanticScope.Intrinsic, ProfileContributorId);
        return builder.Build();
    }

    /// <summary>把技能本体、实际词条和最终轨迹合并为可冻结到业务档案中的直接语义描述。</summary>
    public static SemanticDescriptor BuildDescriptor(Entity containerEntity)
    {
        if (containerEntity.IsNull || !containerEntity.HasComponent<SkillContainer>())
            return new SemanticDescriptor();

        SkillContainer container = containerEntity.GetComponent<SkillContainer>();
        SkillEntityAsset asset = container.Asset;
        var builder = new SemanticDescriptorBuilder().Add(EffectiveDescriptor(containerEntity,asset));
        foreach (Type type in containerEntity.GetComponentTypes())
        {
            if (!typeof(IModifier).IsAssignableFrom(type)) continue;
            var modifier = (IModifier)containerEntity.GetComponent(type);
            builder.Add(modifier.ModifierAsset.Semantics);
        }
        TrajectoryAsset trajectory = containerEntity.HasComponent<Trajectory>()
            ? containerEntity.GetComponent<Trajectory>().Asset
            : asset.PrefabEntity.GetComponent<Trajectory>().Asset;
        builder.Add(trajectory.Semantics);
        return builder.Build();
    }

    /// <summary>将一个技能容器的完整语义按指定倍率和范围写入外部档案。</summary>
    public static void ContributeProfile(
        Entity containerEntity,
        SemanticProfileBuilder builder,
        float multiplier,
        SemanticScope scope,
        string contributorId)
    {
        if (containerEntity.IsNull || !containerEntity.HasComponent<SkillContainer>()) return;

        var container = containerEntity.GetComponent<SkillContainer>();
        var asset = container.Asset;
        var source = new SemanticSourceRef(contributorId, containerEntity, asset.id);
        builder.Add(EffectiveDescriptor(containerEntity,asset), multiplier, scope, source);
        ElementSemanticProfileService.Contribute(builder, EffectiveElement(containerEntity,asset), multiplier, scope, source);

        foreach (var type in containerEntity.GetComponentTypes())
        {
            if (!typeof(IModifier).IsAssignableFrom(type)) continue;
            var modifier = (IModifier)containerEntity.GetComponent(type);
            var modifierAsset = modifier.ModifierAsset;
            builder.Add(modifierAsset.Semantics, multiplier, scope,
                new SemanticSourceRef(contributorId, containerEntity, modifierAsset.id));
        }

        var trajectory = containerEntity.HasComponent<Trajectory>()
            ? containerEntity.GetComponent<Trajectory>().Asset
            : asset.PrefabEntity.GetComponent<Trajectory>().Asset;
        builder.Add(trajectory.Semantics, multiplier, scope,
            new SemanticSourceRef(contributorId, containerEntity, trajectory.id));
    }

    /// <summary>独立选择性质时保留形态语义，并用当前真实元素替换模板的固定元素。</summary>
    private static SemanticDescriptor EffectiveDescriptor(Entity container, SkillEntityAsset asset)
    {
        if(!container.TryGetComponent(out Settings.SkillSettings settings) || settings.NatureId==null)return asset.Semantics;
        var builder=new SemanticDescriptorBuilder();
        foreach(var contribution in asset.Semantics.contributions)
            if(!ModClass.L.SemanticLibrary.TryResolve(contribution.semantic_id,out var semantic) || semantic.Facet!=ModClass.L.SemanticFacetLibrary.Element)
                builder.Add(contribution);
        var element=Settings.SkillSettingsCompiler.Element(settings.NatureId);
        var visualSemantic=Settings.SkillSettingsCompiler.Visual(settings.NatureId).VisualSemantic;
        if(visualSemantic!=null)builder.Add(visualSemantic);
        for(int i=0;i<ElementIndex.Count;i++)if(element[i]>0f)builder.Add(ElementSemanticProfileService.GetIndexedSemantic(i),element[i]);
        return builder.Build();
    }

    /// <summary>语义、伤害和表现使用同一份局部性质。</summary>
    private static ElementComposition EffectiveElement(Entity container, SkillEntityAsset asset)=>
        container.TryGetComponent(out Settings.SkillSettings settings) && settings.NatureId!=null
            ? Settings.SkillSettingsCompiler.Element(settings.NatureId):asset.Element;

    public static void CollectAssetSemantics(SkillEntityAsset asset, HashSet<SemanticAsset> semantics)
    {
        CollectDescriptorSemantics(asset.Semantics, semantics);
        CollectElementSemantics(asset.Element, semantics);
    }

    public static void CollectModifierSemantics(Entity entity, HashSet<SemanticAsset> semantics)
    {
        foreach (var type in entity.GetComponentTypes())
        {
            if (!typeof(IModifier).IsAssignableFrom(type)) continue;
            var modifier = (IModifier)entity.GetComponent(type);
            CollectDescriptorSemantics(modifier.ModifierAsset.Semantics, semantics);
        }
    }

    public static void CollectTrajectorySemantics(
        SkillEntityAsset asset,
        Entity containerEntity,
        HashSet<SemanticAsset> semantics)
    {
        var trajectory = containerEntity.HasComponent<Trajectory>()
            ? containerEntity.GetComponent<Trajectory>().Asset
            : asset.PrefabEntity.GetComponent<Trajectory>().Asset;
        CollectDescriptorSemantics(trajectory.Semantics, semantics);
    }

    public static void CollectElementSemantics(ElementComposition element, HashSet<SemanticAsset> semantics)
    {
        var any = false;
        for (var i = 0; i < ElementIndex.Count; i++)
            any |= AddElement(semantics, element[i], ElementSemanticProfileService.GetIndexedSemantic(i));
        if (!any) AddExpanded(SkillSemantics.Element.Generic, semantics);
    }

    public static void CollectDescriptorSemantics(
        SemanticDescriptor descriptor,
        HashSet<SemanticAsset> semantics)
    {
        descriptor?.CollectExpanded(ModClass.L.SemanticLibrary, semantics);
    }

    private static bool AddElement(HashSet<SemanticAsset> semantics, float value, SemanticAsset semantic)
    {
        if (value <= 0f) return false;
        AddExpanded(semantic, semantics);
        return true;
    }

    private static void AddExpanded(SemanticAsset semantic, HashSet<SemanticAsset> semantics)
    {
        var expansion = ModClass.L.SemanticLibrary.Expand(semantic);
        for (var i = 0; i < expansion.Count; i++) semantics.Add(expansion[i].semantic);
    }
}
