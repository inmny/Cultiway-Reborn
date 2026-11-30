using System;
using System.Collections.Generic;
using Cultiway.Core.Semantics;
using Cultiway.Core.Skills.Shared.Utils;
using Cultiway.Core.Skills.Shared.Blueprints;

namespace Cultiway.Core.Skills.Shared.Editor;

public sealed class SkillEditContext
{
    public SkillBlueprint Blueprint { get; private set; }
    public SkillEntityAsset EntityAsset { get; private set; }
    public TrajectoryAsset TrajectoryAsset { get; private set; }
    public HashSet<SemanticAsset> Semantics { get; } = new();
    public HashSet<string> EditorCompatibilityKeys { get; } = new(StringComparer.Ordinal);
    public HashSet<string> SelectedModifierIds { get; } = new(StringComparer.Ordinal);

    public static SkillEditContext Create(SkillBlueprint blueprint)
    {
        var context = new SkillEditContext { Blueprint = blueprint };
        if (!string.IsNullOrEmpty(blueprint.EntityAssetId))
        {
            context.EntityAsset = ModClass.I.SkillServices.SkillLib.get(blueprint.EntityAssetId);
            if (context.EntityAsset != null)
            {
                SkillSemanticCollector.CollectAssetSemantics(context.EntityAsset, context.Semantics);
            }
        }

        if (!string.IsNullOrEmpty(blueprint.TrajectoryAssetId))
        {
            context.TrajectoryAsset = ModClass.I.SkillServices.TrajLib.get(blueprint.TrajectoryAssetId);
            if (context.TrajectoryAsset != null)
            {
                SkillSemanticCollector.CollectDescriptorSemantics(
                    context.TrajectoryAsset.Semantics, context.Semantics);
                context.EditorCompatibilityKeys.UnionWith(context.TrajectoryAsset.EditorCompatibilityKeys);
            }
        }

        foreach (var modifier in blueprint.Modifiers)
        {
            if (string.IsNullOrWhiteSpace(modifier.AssetId)) continue;
            context.SelectedModifierIds.Add(modifier.AssetId);
            var modifierAsset = ModClass.I.SkillServices.ModifierLib.get(modifier.AssetId);
            if (modifierAsset != null)
            {
                SkillSemanticCollector.CollectDescriptorSemantics(modifierAsset.Semantics, context.Semantics);
                context.EditorCompatibilityKeys.UnionWith(modifierAsset.EditorCompatibilityKeys);
            }
        }
        return context;
    }
}
