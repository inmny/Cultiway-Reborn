using Cultiway.Abstract;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Shared;
using Cultiway.Core.Skills.Shared.Impacts;
using Cultiway.Core.Skills.Shared.Usage;
using Cultiway.Core.Skills.Shared.Utils;
using Cultiway.Core.Semantics;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells.Fireball;

/// <summary>纸符的标准保存载体。实际写出的火球使用独立的正式执行。</summary>
[Dependency(typeof(SkillTrajectories), typeof(SkillCastResources))]
internal sealed class FireballSeals : ExtendLibrary<SkillEntityAsset, FireballSeals>
{
    /// <summary>沿用已封存火球符的灵力本金。</summary>
    private const float CastCost = 4f;

    public static SkillEntityAsset FireballSeal { get; private set; }

    protected override bool AutoRegisterAssets() => true;

    protected override void OnInit()
    {
        FireballSeal.Type = SkillEntityType.Attack;
        FireballSeal.Element = ElementComposition.Static.Fire;
        FireballSeal.EditorSelectable = true;
        FireballSeal.SealedOnly = true;
        FireballSeal.EditorCategoryKey = "Cultiway.SkillEntity.Category.Attack";
        FireballSeal.AddSemantics(SkillSemantics.Element.Fire, SkillSemantics.Role.Offensive,
            SkillSemantics.Effect.Blast, SkillSemantics.Delivery.Projectile);
        FireballSeal.Icon = FireballDrawing.Icon;
        FireballSeal.SetupCommonPrefab(SkillEntityAnimation.CreateStill("cultiway/effect/fireball_seal/0/runtime", .04f), false);
        FireballSeal.SetupImpactProfile(SkillImpactProfileLibrary.Explosion, default)
            .SetupDefaultTraj(SkillTrajectories.TowardsDirection)
            .SetupUseProfile(SkillUseProfileLibrary.SingleEnemyObjectOrPoint)
            .AcceptTrajectoryDomains(SkillTrajectoryDomain.FlyingBody)
            .RequireCastResource(SkillCastResources.Wakan)
            .SetBaseCastDemand(CastCost)
            .AllowLearning();
    }

    /// <summary>封存同一基础火球的实际用途和费用资料。</summary>
    internal static Entity Create() => new SkillContainerBuilder(FireballSeal).Build(SkillContainerBuildMode.RuleOnly);

    /// <summary>纸张已由原版消耗入口核对，只在实际受理后交接预付资源。</summary>
    internal static SkillEmissionResult Emit(SkillEmission step)
    {
        if (step.Source?.a?.isAlive() != true) return SkillEmissionResult.Rejected;
        Vector2 direction = ((Vector2)(step.TargetPos - step.SourcePos)).normalized;
        Vector3 mouth = step.SourcePos + (Vector3)(direction * .55f) + Vector3.forward * .34f;
        var runtimeData = step.RuntimeData;
        runtimeData.EffectScale = Mathf.Clamp(step.Strength / CastCost, .4f, 1.7f);
        var target = new ActiveAbilityTarget(step.Target, step.TargetPos, attackKingdom: step.AttackKingdom,
            runtimeData: runtimeData, worldScope: runtimeData.WorldScope);
        var cast = SpellV4Content.ProjectFireball(step.Source.a, mouth, target, step.PowerLevel);
        if (cast == null) return SkillEmissionResult.Rejected;
        step.Payment?.Commit();
        step.ReportPreview?.Invoke(() => !cast.Finished);
        return SkillEmissionResult.Accepted;
    }
}
