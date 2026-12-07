using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Effects;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.KnightCombat;

/// <summary>在最终伤害阶段处理格挡和壁垒。</summary>
internal static class KnightTechniqueStatusBridge
{
    /// <summary>接入原版武器伤害的最终调整。</summary>
    public static void Init() => ActorExtend.RegisterActionOnFinalDamage(FinalDamageStage.Adaptation, ApplyAdaptation);

    private static void ApplyAdaptation(
        ActorExtend target,
        BaseSimObject attacker,
        ElementComposition composition,
        AttackType attackType,
        ref float damage)
    {
        if (damage <= 0f || attacker == null || attacker.isRekt() ||
            DamageResolutionContext.IsReaction ||
            !SkillTargetRelationResolver.HasHostileRelation(attacker, target.Base)) return;

        if (KnightTechniqueStatuses.Has(target.Base, KnightTechniqueStatuses.GuardianBulwark))
            damage *= 0.75f;
        if (attackType != AttackType.Weapon) return;
        ConstructedAbilityService.AbsorbNativeGuardedHit(target.Base, attacker, ref damage);
        if (damage <= 0f) return;

        if (KnightTechniqueStatuses.TryGetBound(
                target.Base,
                KnightTechniqueStatuses.GuardStance,
                out _,
                out KnightBoundWeaponStatus guard) &&
            KnightTechniqueStatuses.IsStanceCurrent(target, guard))
        {
            damage *= 0.55f;
            KnightTechniqueStatuses.Remove(target.Base, KnightTechniqueStatuses.GuardStance);
            EndPreparation(target.Base, guard);
            PlayGuardResponse(target, attacker, guard);
        }
    }

    /// <summary>本次受击消耗架势时，只撤回该架势自己的起势动作。</summary>
    /// <param name="actor">目前实际受击人物。</param><param name="bound">本次被消耗的状态。</param>
    private static void EndPreparation(Actor actor, KnightBoundWeaponStatus bound)
    {
        if (ConstructedAbilityService.IsBodyControlledBy(actor.id, bound.PreparationCastId))
            ConstructedAbilityService.Cancel(bound.PreparationCastId);
    }

    /// <summary>真正减伤才用原持物做出承力动作。</summary>
    /// <param name="target">已经成功格挡的人物。</param><param name="attacker">本次来袭来源。</param>
    /// <param name="bound">已经核对身份的实际武器。</param>
    private static void PlayGuardResponse(
        ActorExtend target,
        BaseSimObject attacker,
        KnightBoundWeaponStatus bound)
    {
        var self = new ActiveAbilityTarget(target.Base, target.Base.GetSimPos(), runtimeData: ReactionData());
        ConstructedAbilityService.StartPrepaid(target, BodyActionCatalog.KnightGuardResponseFor(bound.Weapon.getAsset().group_id),
            self, null, direction: KnightTechniqueRuntimeService.ResolveDirection(target.Base, attacker));
    }

    /// <summary>反应伤害沿原结算，不能触发另一轮架势反击。</summary>
    private static SkillCastRuntimeData ReactionData() => new()
    {
        Origin = ActiveAbilityUseOrigin.Reaction,
        DamageOrigin = DamageOrigin.Reaction,
    };
}
