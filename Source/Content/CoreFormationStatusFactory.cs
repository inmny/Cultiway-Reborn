using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.Libraries;
using UnityEngine;

namespace Cultiway.Content;

/// <summary>按明确登记的形成效果创建其自身状态。</summary>
internal static class CoreFormationStatusFactory
{
    /// <summary>正式存档使用的形成状态编号前缀。</summary>
    internal const string IdPrefix = "CoreFormationState_";

    /// <summary>按效果定义建立状态，并绑定对应的寿命、运行时数据和画法。</summary>
    internal static StatusEffectAsset Build(
        string key,
        CoreFormationEffectDefinition definition,
        float visualScale = 0f)
    {
        StatusEffectAsset.Builder builder = StatusEffectAsset
            .StartBuild(IdPrefix + key)
            .SetName(definition.GetName())
            .SetDescription(definition.GetDescription())
            .SetIconPath(definition.active?.icon_path ?? StatusEffectAsset.DefaultIconPath)
            .SetDuration(definition.active?.duration ?? float.PositiveInfinity)
            .RestrictConstructionApplication();
        switch (definition.family_id)
        {
            case CoreFormationEffectFamilies.Earth:
                builder.AddComponent(new CoreFormationWard());
                break;
            case CoreFormationEffectFamilies.Spiritual:
                builder.AddComponent(new CoreFormationEchoes());
                break;
            case CoreFormationEffectFamilies.FivePhase:
                builder.AddComponent(new CoreFormationPhase());
                break;
        }
        if (definition.family_id == CoreFormationEffectFamilies.Body && definition.rank >= 2)
        {
            builder.SetStats(new BaseStats
            {
                [BaseStatses.KnockbackReduction.id] = 8f,
                [BaseStatses.Poise.id] = 60f,
                [BaseStatses.Stability.id] = 32f
            });
        }
        if (visualScale > 0f)
        {
            Color color = definition.family_id switch
            {
                CoreFormationEffectFamilies.Earth or CoreFormationEffectFamilies.Body => new Color(.74f, .55f, .3f, .28f),
                CoreFormationEffectFamilies.Sword => new Color(.76f, .85f, 1f, .3f),
                _ => new Color(.68f, .72f, 1f, .25f),
            };
            builder.SetSpatialVisual(new StatusSpatialSettings
            {
                Color = color,
                RadiusRatio = visualScale * 6f,
                Form = definition.active == null ? StatusSpatialForm.Guard : definition.family_id switch
                {
                    CoreFormationEffectFamilies.Body => StatusSpatialForm.BodyProjection,
                    CoreFormationEffectFamilies.Spiritual => StatusSpatialForm.SoulProjection,
                    CoreFormationEffectFamilies.Sword => StatusSpatialForm.BladeProjection,
                    CoreFormationEffectFamilies.FivePhase => StatusSpatialForm.PhaseProjection,
                    _ => StatusSpatialForm.Guard
                },
            });
        }
        else builder.SetSpatialVisual(StatusSpatialForm.None);
        return builder.Build();
    }
}
