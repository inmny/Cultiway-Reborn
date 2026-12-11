using System;
using System.Collections.Generic;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Friflo.Engine.ECS;

namespace Cultiway.Content;

/// <summary>形成授予变动时，核对各被动进度仍有对应的效果。</summary>
internal static class CoreFormationPassiveLifecycle
{
    /// <summary>仅在需要恢复被动进度时查找人物的独立进度资料。</summary>
    internal static bool HasProgress(Entity actor) => actor.HasComponent<FormationDamageAdaptation>() ||
        actor.HasComponent<FormationVitalRecovery>() || actor.HasComponent<FormationSpiritReserve>() ||
        actor.HasComponent<FormationDragonMomentum>();

    /// <summary>撤回失去授权的进度。龙威只认积累层数的那一档。</summary>
    internal static void Reconcile(Entity actor, IList<CoreFormationResolvedEffect> grants)
    {
        if (actor.HasComponent<FormationDamageAdaptation>() && Find(grants, CoreFormationEffectFamilies.Balanced) == null)
            actor.RemoveComponent<FormationDamageAdaptation>();
        if (actor.HasComponent<FormationVitalRecovery>() && Find(grants, CoreFormationEffectFamilies.Vital) == null)
            actor.RemoveComponent<FormationVitalRecovery>();
        if (actor.HasComponent<FormationSpiritReserve>() && Find(grants, CoreFormationEffectFamilies.Reservoir) == null)
            actor.RemoveComponent<FormationSpiritReserve>();
        if (actor.TryGetComponent(out FormationDragonMomentum momentum) &&
            !string.Equals(Find(grants, CoreFormationEffectFamilies.Dragon)?.id, momentum.EffectId, StringComparison.Ordinal))
            actor.RemoveComponent<FormationDragonMomentum>();
    }

    /// <summary>每个效果族只有一项实际授予的定义。</summary>
    private static CoreFormationEffectDefinition Find(IList<CoreFormationResolvedEffect> grants, string family)
    {
        foreach (CoreFormationResolvedEffect grant in grants)
            if (string.Equals(grant.Definition.family_id, family, StringComparison.Ordinal)) return grant.Definition;
        return null;
    }
}
