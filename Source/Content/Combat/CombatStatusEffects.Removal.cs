using System;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Components;
using Cultiway.Core.Libraries;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Combat;

public static partial class CombatStatusEffects
{
    /// <summary>净化最多指定层数，零表示不限。原版与模组状态参与同一次排序。</summary>
    public static int CleanseNegativeStatuses(Actor target, int maxCount = 0) => CleanseResult(target, maxCount).Removed;

    /// <summary>驱散最多指定层数已登记的增益，零表示不限。</summary>
    public static int DispelPositiveStatuses(Actor target, int maxCount = 0) => DispelResult(target, maxCount).Removed;

    /// <summary>解除一层最高优先级的负面状态。</summary>
    public static bool CleanseHighestPriorityNegativeStatus(Actor target) => CleanseResult(target, 1).Changed;

    /// <summary>估算净化价值时使用与实际施放一致的选取规则。</summary>
    public static int ResolveHighestNegativePriority(Actor target) => target == null || target.isRekt()
        ? 0 : SelectRemoval(target, target.GetExtend(), dispel: false).Priority;

    /// <summary>结算一次净化并返回真实结果。</summary>
    internal static StatusReceipt CleanseResult(Actor target, int maxCount = 0) => RemoveByPriority(target, maxCount, false);

    /// <summary>结算一次驱散并返回真实结果。</summary>
    internal static StatusReceipt DispelResult(Actor target, int maxCount = 0) => RemoveByPriority(target, maxCount, true);

    /// <summary>移除指定类型的状态，可按实际施加来源和层数限制。</summary>
    public static int RemoveStatus(Actor target, StatusEffectAsset effect, Actor source = null) =>
        RemoveStatusResult(target, effect, source).Removed;

    /// <summary>移除指定类型和来源的最多指定层数。</summary>
    public static int RemoveStatus(Actor target, StatusEffectAsset effect, Actor source, int maximum) =>
        RemoveStatusResult(target, effect, source, maximum).Removed;

    /// <summary>按状态现有顺序解除匹配层数，只计真正解除的有效状态。</summary>
    internal static StatusReceipt RemoveStatusResult(Actor target, StatusEffectAsset effect, Actor source = null,
        int maximum = int.MaxValue)
    {
        if (target == null || target.isRekt() || effect == null || maximum <= 0) return default;
        var owner = target.GetExtend();
        StatusReceipt removed = default;
        var reason = RemovalKind(effect.GetExtend<StatusAssetExtend>());
        foreach (Entity instance in owner.GetStatuses())
        {
            var state = instance.GetComponent<StatusComponent>();
            if (state.Type != effect || source != null && !StatusService.MatchesSource(state, source)) continue;
            removed = MergeRemovals(removed, StatusService.Remove(owner, instance, reason));
            if (removed.Removed >= maximum) break;
        }
        return removed;
    }

    /// <summary>精确解除已经找到的那一层状态。</summary>
    internal static StatusReceipt RemoveInstanceResult(Actor target, Entity status)
    {
        if (!StatusService.HeldBy(status, target)) return default;
        var effect = status.GetComponent<StatusComponent>().Type;
        return StatusService.Remove(target.GetExtend(), status, RemovalKind(effect.GetExtend<StatusAssetExtend>()));
    }

    /// <summary>指定解除沿用状态登记的性质，未登记的状态只报告解除。</summary>
    private static StatusChangeKind RemovalKind(StatusAssetExtend rules) => rules.negative
        ? StatusChangeKind.Cleansed : rules.DispelPriority > 0 ? StatusChangeKind.Dispelled : StatusChangeKind.Removed;

    /// <summary>保留只需判断是否解除成功的调用方式。</summary>
    internal static bool DetachSharedStatus(Actor target, Entity status) => RemoveInstanceResult(target, status).Changed;

    /// <summary>合计同一次作用对同一人物解除的层数。</summary>
    internal static StatusReceipt MergeRemovals(StatusReceipt first, StatusReceipt next) => next.Removed == 0 ? first :
        first.Removed == 0 ? next : new StatusReceipt(first.Target, default, null, 0f, first.Removed + next.Removed,
            first.Kind == next.Kind ? first.Kind : StatusChangeKind.Removed);

    /// <summary>排序后每次只解除一层，按已完成的解除扣减名额。</summary>
    private static StatusReceipt RemoveByPriority(Actor target, int maximum, bool dispel)
    {
        if (target == null || target.isRekt()) return default;
        if (maximum <= 0) maximum = int.MaxValue;
        var owner = target.GetExtend();
        StatusReceipt removed = default;
        var reason = dispel ? StatusChangeKind.Dispelled : StatusChangeKind.Cleansed;
        while (removed.Removed < maximum)
        {
            var pick = SelectRemoval(target, owner, dispel);
            if (pick.Priority <= 0) break;
            var current = pick.Vanilla == null
                ? StatusService.Remove(owner, pick.Shared, reason)
                : RemoveVanilla(target, pick.Vanilla, reason);
            if (!current.Changed) break;
            removed = MergeRemovals(removed, current);
        }
        return removed;
    }

    /// <summary>同分时先处理余时较长的一层，再按编号稳定决定。</summary>
    private static RemovalCandidate SelectRemoval(Actor target, ActorExtend owner, bool dispel)
    {
        RemovalCandidate best = default;
        foreach (StatusRelation relation in owner.E.GetRelations<StatusRelation>())
        {
            Entity instance = relation.status;
            if (!StatusService.IsActive(instance)) continue;
            var asset = instance.GetComponent<StatusComponent>().Type;
            var rules = asset.GetExtend<StatusAssetExtend>();
            int priority = dispel ? rules.DispelPriority : rules.negative ? CleansePriority(asset) : 0;
            var candidate = new RemovalCandidate(instance, null, asset.id, priority, StatusService.Remaining(instance));
            if (candidate.Precedes(best)) best = candidate;
        }
        foreach (Status status in target.getStatuses())
        {
            if (status.is_finished || status.asset == null || status.getRemainingTime() <= 0d) continue;
            var rules = status.asset.GetExtend<StatusAssetExtend>();
            int priority = dispel ? rules.DispelPriority : rules.negative ? CleansePriority(status.asset) : 0;
            var candidate = new RemovalCandidate(default, status, status.asset.id, priority, status.getRemainingTime());
            if (candidate.Precedes(best)) best = candidate;
        }
        return best;
    }

    /// <summary>从确已施加的原版状态读取实际剩余时间。</summary>
    internal static StatusReceipt NativeApplication(Actor target, string id)
    {
        if (!target.getStatusesDict().TryGetValue(id, out Status status) || status.sim_object != target || status.is_finished)
            return default;
        float remaining = (float)status.getRemainingTime();
        return remaining > 0f ? StatusService.Confirm(new StatusReceipt(target, default, id, remaining)) : default;
    }

    /// <summary>指定术能解除指定的原版状态，回执仍由真实结束结果产生。</summary>
    internal static StatusReceipt RemoveVanillaResult(Actor target, string id)
    {
        if (target == null || target.isRekt()) return default;
        foreach (Status status in target.getStatuses())
            if (status.asset?.id == id)
                return RemoveVanilla(target, status, RemovalKind(status.asset.GetExtend<StatusAssetExtend>()));
        return default;
    }

    /// <summary>原版负责结束自己的状态，确认完成后才计为解除。</summary>
    private static StatusReceipt RemoveVanilla(Actor target, Status status, StatusChangeKind reason)
    {
        if (status.is_finished || status.getRemainingTime() <= 0d) return default;
        string id = status.asset.id;
        target.finishStatusEffect(id);
        return status.is_finished ? StatusService.Confirm(new StatusReceipt(target, default, id, 0f, 1, reason)) : default;
    }

    /// <summary>两套状态参与统一排序时用到的资料。</summary>
    private readonly struct RemovalCandidate(Entity Shared, Status Vanilla, string Id, int Priority, double Remaining)
    {
        internal Entity Shared { get; } = Shared;
        internal Status Vanilla { get; } = Vanilla;
        internal string Id { get; } = Id;
        internal int Priority { get; } = Priority;
        internal double Remaining { get; } = Remaining;

        /// <summary>是否应当排在已找到的候选前面。</summary>
        internal bool Precedes(RemovalCandidate other) => this.Priority > 0 && (this.Priority > other.Priority ||
            this.Priority == other.Priority && (this.Remaining > other.Remaining || this.Remaining == other.Remaining &&
                string.CompareOrdinal(this.Id, other.Id) < 0));
    }

    /// <summary>模组的强控制、致命诅咒和普通减益使用统一净化顺序。</summary>
    private static int CleansePriority(StatusEffectAsset effect)
    {
        if (effect == StatusEffects.Imprisoned || effect == StatusEffects.Bound) return 100;
        if (effect == StatusEffects.Freeze || effect == StatusEffects.Daze) return 90;
        if (effect == StatusEffects.DeathSentence) return 85;
        if (effect == StatusEffects.Silence) return 80;
        if (effect == StatusEffects.EternalCurse) return 70;
        if (effect == StatusEffects.ArmorBreak || effect == StatusEffects.Weaken) return 60;
        if (effect == StatusEffects.Poison || effect == StatusEffects.Burn) return 50;
        if (effect == StatusEffects.Slow) return 40;
        return 10;
    }

    /// <summary>已登记的原版状态使用相同净化顺序。</summary>
    private static int CleansePriority(StatusAsset effect)
    {
        if (effect == WorldboxGame.StatusEffects.Frozen || effect == WorldboxGame.StatusEffects.Stunned) return 90;
        if (effect == WorldboxGame.StatusEffects.SpellSilence) return 80;
        if (effect == WorldboxGame.StatusEffects.Burning) return 50;
        return 10;
    }
}
