using System;
using System.Linq;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Modifiers;
using Cultiway.Core.Semantics;
using Friflo.Engine.ECS;

namespace Cultiway.Core.Skills;

public class SkillModifierLibrary : AssetLibrary<SkillModifierAsset>
{
    public static SkillModifierAsset SetTrajectory { get; private set; }
    public static SkillModifierAsset SalvoCount { get; private set; }
    public static SkillModifierAsset BurstCount { get; private set; }

    public SkillModifierAsset GetByComponentType(Type type)
    {
        return list.FirstOrDefault(asset => asset.EditorComponentType == type);
    }
    public override void init()
    {
        base.init();
        SetTrajectory = add(new SkillModifierAsset()
        {
            id = "Cultiway."+nameof(SetTrajectory),
            EvaluateLevel = SkillEvaluationActions.None
        });
        SetTrajectory.AddSemantics(SkillSemantics.Effect.Trajectory, SkillSemantics.Effect.MotionChange);
        SetTrajectory.OnSetup = ApplyTrajectoryOnSetup;
        SetTrajectory.GetDescription = entity =>
        {
            if (entity.HasComponent<Trajectory>())
            {
                return $"{SetTrajectory.id.Localize()}: {entity.GetComponent<Trajectory>().Asset.id.Localize()}";
            }

            return null;
        };
        SalvoCount = add(new SkillModifierAsset()
        {
            id = "Cultiway."+nameof(SalvoCount),
            Rarity = SkillModifierRarity.Common,
            EditorDerived = true,
            EvaluateLevel = SkillEvaluationActions.None
        });
        SalvoCount.AddSemantics(SkillSemantics.Delivery.Projectile, SkillSemantics.Effect.Salvo);
        SalvoCount.GetDescription = entity =>
        {
            if (entity.HasComponent<SalvoCount>())
            {
                return $"{SalvoCount.id.Localize()}: {entity.GetComponent<SalvoCount>().Value}";
            }

            return null;
        };
        BurstCount = add(new SkillModifierAsset()
        {
            id = "Cultiway."+nameof(BurstCount),
            Rarity = SkillModifierRarity.Common,
            EditorDerived = true,
            EvaluateLevel = SkillEvaluationActions.None
        });
        BurstCount.AddSemantics(SkillSemantics.Delivery.Projectile, SkillSemantics.Effect.Burst);
        BurstCount.GetDescription = entity =>
        {
            if (entity.HasComponent<BurstCount>())
            {
                return $"{BurstCount.id.Localize()}: {entity.GetComponent<BurstCount>().Value}";
            }

            return null;
        };
    }

    private static void ApplyTrajectoryOnSetup(Entity skillEntity)
    {
        if (!skillEntity.TryGetComponent(out SkillEntity skill)) return;
        if (skill.SkillContainer.IsNull) return;
        if (!skill.SkillContainer.TryGetComponent(out Trajectory trajectory)) return;

        if (skillEntity.HasComponent<SkillHitMemory>())
        {
            skillEntity.RemoveComponent<SkillHitMemory>();
        }

        var entityTrajectory = new Trajectory()
        {
            ID = trajectory.ID
        };
        var trajectoryAsset = entityTrajectory.Asset;
        if (trajectoryAsset == null) return;

        if (skillEntity.HasComponent<Trajectory>())
        {
            ref var current = ref skillEntity.GetComponent<Trajectory>();
            current = entityTrajectory;
        }
        else
        {
            skillEntity.AddComponent(entityTrajectory);
        }

        trajectoryAsset.OnInit?.Invoke(skillEntity);
    }
}
