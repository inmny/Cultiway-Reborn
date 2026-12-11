using System;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Components;
using Cultiway.Core.Skills;
using Friflo.Engine.ECS;

namespace Cultiway.Content;

/// <summary>管理形成能力实际授予的状态，以及暂由状态保存的形成进度。</summary>
internal static class CoreFormationStateService
{
    /// <summary>仍由状态保存的纯机制进度使用的持久秒数。</summary>
    internal const float PersistentDuration = 100000000f;

    /// <summary>查询由人物自身形成效果授予且仍在生效的状态。</summary>
    internal static Entity Find(ActorExtend owner, in CoreFormationResolvedEffect effect) =>
        StatusService.Find(owner?.Base, effect.Definition.StateStatus, owner?.Base);

    /// <summary>读取仍由状态保存的机制进度。</summary>
    internal static bool TryGet(
        ActorExtend owner,
        in CoreFormationResolvedEffect effect,
        out Entity status,
        out CoreFormationEffectState state)
    {
        status = Find(owner, effect);
        if (!status.IsNull && status.TryGetComponent(out state)) return true;
        state = default;
        return false;
    }

    /// <summary>取得或建立存放机制进度的状态。</summary>
    internal static Entity GetOrCreate(
        ActorExtend owner,
        in CoreFormationResolvedEffect effect,
        out CoreFormationEffectState state)
    {
        Entity status = Apply(owner, effect);
        state = status.IsNull ? default : status.GetComponent<CoreFormationEffectState>();
        return status;
    }

    /// <summary>正式出手后展开有时限的自身法相，并准备追击、回响或轮转。</summary>
    internal static void ActivateSelf(ActorExtend owner, in CoreFormationResolvedEffect effect)
    {
        string family = effect.Definition.family_id;
        Entity status = Apply(owner, effect, entity =>
        {
            if (family == CoreFormationEffectFamilies.Spiritual)
                entity.GetComponent<CoreFormationEchoes>() = new CoreFormationEchoes { Remaining = 4 };
            else if (family == CoreFormationEffectFamilies.FivePhase)
                entity.GetComponent<CoreFormationPhase>() = new CoreFormationPhase { UntilNextElement = 2f };
        });
        if (!status.IsNull && family == CoreFormationEffectFamilies.Sword)
            SkillCooldownService.Clear(owner, effect.Definition.CooldownSkill);
    }

    /// <summary>保存适应、回生、储备或层数的最新进度。</summary>
    internal static void Save(Entity status, in CoreFormationEffectState state) =>
        status.GetComponent<CoreFormationEffectState>() = state;

    /// <summary>解除实际存在的形成状态。</summary>
    internal static void Remove(ActorExtend owner, Entity status) => StatusService.Remove(owner, status);

    /// <summary>取得此刻仍在生效的剩余时间。</summary>
    internal static float GetRemaining(ActorExtend owner, in CoreFormationResolvedEffect effect)
    {
        Entity status = Find(owner, effect);
        return status.IsNull ? 0f : StatusService.Remaining(status);
    }

    /// <summary>撤回人物身上的形成状态。派生能力已经施加的中毒等仍按各自规则结算。</summary>
    internal static void ClearSelfStates(ActorExtend owner)
    {
        if (owner == null) return;
        foreach (Entity status in owner.GetStatuses())
            if (status.GetComponent<StatusComponent>().id.StartsWith(CoreFormationStatusFactory.IdPrefix, StringComparison.Ordinal))
                StatusService.Remove(owner, status);
    }

    /// <summary>按明确登记的寿命和外观准备自身状态，再交给共用状态结算。</summary>
    internal static Entity Apply(ActorExtend owner, in CoreFormationResolvedEffect effect, Action<Entity> configure = null)
    {
        var asset = effect.Definition.StateStatus;
        if (owner == null || asset == null) return default;
        float potency = effect.Potency;
        return CombatStatusEffects.ApplyStateStatus(owner.Base, asset, asset.DefaultDuration, owner.Base, entity =>
        {
            configure?.Invoke(entity);
            if (entity.HasComponent<StatusAnimationState>())
                entity.GetComponent<StatusAnimationState>().ScaleMultiplier = potency;
        });
    }
}
