using System;
using Cultiway.Core.Components;
using Cultiway.Core.Libraries;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Core.Combat;

/// <summary>多次施加同一状态时，选择哪一份状态参与合并。</summary>
internal enum StatusMerge
{
    SameSource, AnySource, Independent, LimitedBySource, Strongest
}

/// <summary>已经发生的施加、刷新或解除。批量解除用同一份回执汇报总数。</summary>
/// <param name="Target">实际持有者。</param><param name="Instance">单次变更的模组实例。</param>
/// <param name="Id">单次变更的状态编号，批量时为空。</param><param name="Remaining">施加后的实际秒数。</param>
/// <param name="Removed">实际解除的层数。</param>
internal readonly struct StatusReceipt(Actor Target, Entity Instance, string Id, float Remaining, int Removed = 0)
{
    /// <summary>实际持有者。</summary>
    internal Actor Target { get; } = Target;
    /// <summary>单次变更的实例。</summary>
    internal Entity Instance { get; } = Instance;
    /// <summary>单次变更的编号。</summary>
    internal string Id { get; } = Id;
    /// <summary>生效后剩余的秒数。</summary>
    internal float Remaining { get; } = Remaining;
    /// <summary>实际解除的层数。</summary>
    internal int Removed { get; } = Removed;


    /// <summary>施加或解除确实发生。</summary>
    internal bool Changed => this.Target != null && (this.Remaining > 0f || this.Removed > 0);
}

/// <summary>画面可使用的已确认状态变化。</summary>
internal enum StatusVisualPhase { Applied, Pulse, Removed }

/// <summary>状态结算与绘制交换的资料。</summary>
/// <param name="Receipt">本次真实状态回执。</param><param name="Settings">登记画法。</param>
/// <param name="Phase">实际发生的变化。</param><param name="Amount">实际生效量。</param>
/// <param name="Native">由原版管理的状态实例。</param><param name="Early">是否提前解除。</param>
/// <param name="Scale">独立结果指定的大小倍率。</param>
internal readonly struct StatusVisualChange(StatusReceipt Receipt, StatusSpatialSettings Settings,
    StatusVisualPhase Phase, float Amount = 0f, Status Native = null, bool Early = false, float Scale = 1f)
{
    internal StatusReceipt Receipt { get; } = Receipt;
    internal StatusSpatialSettings Settings { get; } = Settings;
    internal StatusVisualPhase Phase { get; } = Phase;
    internal float Amount { get; } = Amount;
    internal Status Native { get; } = Native;
    internal bool Early { get; } = Early;
    internal float Scale { get; } = Scale;
}

/// <summary>施加、查询和解除角色身上的模组状态。</summary>
internal static class StatusService
{
    /// <summary>跟身画面和独立余势共用的变化通知。</summary>
    internal static event Action<StatusVisualChange> VisualChanged;

    /// <summary>共享状态和原版接入都只提交已经确认的变化。</summary>
    internal static void PublishVisual(in StatusVisualChange change)
    {
        if (change.Settings != null && change.Settings.Form != StatusSpatialForm.None &&
            (change.Receipt.Changed || change.Phase == StatusVisualPhase.Pulse &&
                change.Receipt.Target?.data != null && change.Amount > 0f))
            VisualChanged?.Invoke(change);
    }

    /// <summary>报告已经结算的过程结果，余势可独立于状态时限播放。</summary>
    internal static void RecordResult(Actor target, StatusEffectAsset effect, float amount) =>
        RecordResult(target, effect.id, effect.SpatialSettings, amount);

    /// <summary>按真实结算量绘制独立余势，调用方提供名称、画法和大小。</summary>
    internal static void RecordResult(Actor target, string id, StatusSpatialSettings settings, float amount, float scale = 1f) =>
        PublishVisual(new StatusVisualChange(new StatusReceipt(target, default, id, 0f),
            settings, StatusVisualPhase.Pulse, amount, Scale: scale));

    /// <summary>旧档里的已有状态按当前定义补齐画面资料，直接进入持续段。</summary>
    internal static void RestoreVisual(Entity status, StatusComponent data)
    {
        if (data.Type?.HasSpatialVisual == true && !status.HasComponent<StatusAnimationState>())
            status.AddComponent(new StatusAnimationState { ScaleMultiplier = 1f });
    }

    /// <summary>记录真正发生的状态作用。零伤害和零回复不推进画面。</summary>
    internal static void RecordPulse(Entity status, Actor target, float amount)
    {
        if (!(amount > 0f) || target?.data == null || !IsActive(status) ||
            !status.HasComponent<StatusAnimationState>() ||
            !target.GetExtend().E.TryGetRelation<StatusRelation, Entity>(status, out _)) return;
        status.GetComponent<StatusAnimationState>().PulseTime = World.world.getCurWorldTime();
        var effect = status.GetComponent<StatusComponent>().Type;
        PublishVisual(new StatusVisualChange(new StatusReceipt(target, status, effect.id, Remaining(status)),
            effect.SpatialSettings, StatusVisualPhase.Pulse, amount));
    }

    /// <summary>状态已经启用，且仍处于有效时限内。</summary>
    internal static bool IsActive(Entity status) => IsPresent(status) &&
        (!status.TryGetComponent(out AliveTimeLimit limit) || status.GetComponent<AliveTimer>().value < limit.value);

    /// <summary>排除尚未启用和正在回收的状态。</summary>
    internal static bool IsPresent(Entity status) => !status.IsNull &&
        !status.Tags.HasAny(Tags.Get<TagPrefab, TagInactive, TagRecycle, TagReadyRecycle>());

    /// <summary>返回此刻到期前的世界秒数。</summary>
    internal static float Remaining(Entity status) => status.TryGetComponent(out AliveTimeLimit limit)
        ? Mathf.Max(0f, limit.value - status.GetComponent<AliveTimer>().value)
        : float.PositiveInfinity;

    /// <summary>保存真实触点，供跟随该持有者的成形画面使用。</summary>
    internal static void RecordContact(Entity status, Actor owner, Vector3 point, Vector2 direction)
    {
        ref StatusAnimationState view = ref status.GetComponent<StatusAnimationState>();
        view.ContactDirection = direction;
        view.ContactOffset = point - new Vector3(owner.current_position.x, owner.current_position.y, owner.position_height);
    }

    /// <summary>查找仍有效的实例。传入人物时按稳定编号匹配来源。</summary>
    internal static Entity Find(Actor target, StatusEffectAsset effect, Actor source = null)
    {
        if (target == null || target.isRekt() || effect == null) return default;
        foreach (StatusRelation relation in target.GetExtend().E.GetRelations<StatusRelation>())
        {
            Entity status = relation.status;
            if (!IsActive(status)) continue;
            StatusComponent data = status.GetComponent<StatusComponent>();
            if (data.Type == effect && (source == null || MatchesSource(data, source))) return status;
        }
        return default;
    }

    /// <summary>人物按施加时的编号匹配，其他来源按实际对象匹配。</summary>
    internal static bool MatchesSource(StatusComponent data, BaseSimObject source) =>
        source is Actor actor ? data.SourceActorId != 0 && actor.data?.id == data.SourceActorId :
        data.SourceActorId == 0 && data.Source == source;

    /// <summary>找出有效状态中强度最高的一份。</summary>
    internal static Entity Strongest(Actor target, StatusEffectAsset effect, out float strength)
    {
        strength = float.MinValue;
        if (target == null || target.isRekt() || effect == null) return default;
        Entity found = default;
        foreach (StatusRelation relation in target.GetExtend().E.GetRelations<StatusRelation>())
        {
            Entity status = relation.status;
            if (!IsActive(status) || status.GetComponent<StatusComponent>().Type != effect) continue;
            float candidate = status.TryGetComponent(out StatusPotency potency) ? potency.Value : 0f;
            if (!found.IsNull && candidate <= strength) continue;
            found = status;
            strength = candidate;
        }
        return found;
    }

    /// <summary>结算压制、选出需要更新的实例，再一次性写入并生效。</summary>
    internal static StatusReceipt Apply(Actor target, StatusEffectAsset effect, float duration, BaseSimObject source,
        Action<Entity> configure = null, StatusMerge merge = StatusMerge.SameSource, float? sourcePower = null,
        bool keepLonger = false, int limit = 0, float strength = 0f, BaseStats refreshStats = null,
        bool keepExistingSource = false)
    {
        if (target == null || target.isRekt() || effect == null) return default;
        if (source != null && source.isRekt())
        {
            if (!sourcePower.HasValue) return default;
            source = null;
        }
        sourcePower ??= (source as Actor)?.GetExtend().GetPowerLevel();
        ActorExtend owner = target.GetExtend();
        if (!StatusEffectSuppression.TryResolveDuration(owner, effect, duration, source, sourcePower, out duration))
            return default;

        Entity status;
        if (merge == StatusMerge.Strongest)
        {
            status = Strongest(target, effect, out float current);
            if (!status.IsNull && current > strength + .0001f) return default;
        }
        else status = FindMergeTarget(owner, effect, source, merge, limit);

        bool created = status.IsNull;
        if (created) status = effect.NewEntity();
        else if (keepLonger) duration = Mathf.Max(duration, Remaining(status));
        if (float.IsPositiveInfinity(duration)) status.RemoveComponent<AliveTimeLimit>();
        else if (status.HasComponent<AliveTimeLimit>()) status.GetComponent<AliveTimeLimit>().value = duration;
        else status.AddComponent(new AliveTimeLimit { value = duration });
        status.GetComponent<AliveTimer>().value = 0f;
        ref StatusComponent data = ref status.GetComponent<StatusComponent>();
        if (created || !keepExistingSource)
        {
            data.SetSource(source);
            data.SourcePowerLevel = sourcePower;
        }
        data.ApplicationRevision++;
        configure?.Invoke(status);
        if (merge == StatusMerge.Strongest) status.AddComponent(new StatusPotency { Value = strength });
        if (!created && refreshStats != null && status.HasComponent<StatusOverwriteStats>())
        {
            ref StatusOverwriteStats stats = ref status.GetComponent<StatusOverwriteStats>();
            stats.stats ??= new BaseStats();
            stats.stats.clear();
            stats.stats.mergeStats(refreshStats);
        }
        if (created) Attach(owner, status);
        else target.setStatsDirty();
        var receipt = new StatusReceipt(target, status, effect.id, Remaining(status));
        PublishVisual(new StatusVisualChange(receipt, effect.SpatialSettings, StatusVisualPhase.Applied));
        return receipt;
    }

    /// <summary>按来源和层数选择刷新对象。有限叠层保持原先的选择顺序。</summary>
    private static Entity FindMergeTarget(ActorExtend owner, StatusEffectAsset effect, BaseSimObject source,
        StatusMerge merge, int limit)
    {
        if (merge == StatusMerge.Independent) return default;
        Entity youngest = default;
        float youngestAge = float.MaxValue;
        int count = 0;
        foreach (StatusRelation relation in owner.E.GetRelations<StatusRelation>())
        {
            Entity status = relation.status;
            if (!IsActive(status)) continue;
            StatusComponent data = status.GetComponent<StatusComponent>();
            if (data.Type != effect || merge != StatusMerge.AnySource && !MatchesSource(data, source)) continue;
            if (merge != StatusMerge.LimitedBySource) return status;
            count++;
            float age = status.GetComponent<AliveTimer>().value;
            if (age >= youngestAge) continue;
            youngest = status;
            youngestAge = age;
        }
        return count >= limit ? youngest : default;
    }

    /// <summary>对外保留已经配置好、尚待挂到角色身上的状态入口。</summary>
    internal static bool AttachPrepared(ActorExtend owner, Entity status)
    {
        if (status.TryGetComponent(out StatusComponent data) && status.TryGetComponent(out AliveTimeLimit timeLimit))
        {
            if (!StatusEffectSuppression.TryResolveDuration(
                    owner, data.Type, timeLimit.value, data.Source, data.SourcePowerLevel, out float duration))
                return false;
            status.GetComponent<AliveTimeLimit>().value = duration;
        }

        Attach(owner, status);
        if (status.HasComponent<StatusAnimationState>())
        {
            StatusEffectAsset effect = status.GetComponent<StatusComponent>().Type;
            PublishVisual(new StatusVisualChange(new StatusReceipt(owner.Base, status, effect.id, Remaining(status)),
                effect.SpatialSettings, StatusVisualPhase.Applied));
        }
        return true;
    }

    /// <summary>把已经结算成功的状态接到真实持有者。</summary>
    private static void Attach(ActorExtend owner, Entity status)
    {
        owner.E.AddRelation(new StatusRelation { status = status });
        if (status.HasComponent<StatusAnimationState>())
        {
            ref StatusAnimationState view = ref status.GetComponent<StatusAnimationState>();
            view.HasStart = true;
            view.StartTime = World.world.getCurWorldTime();
        }
        owner.Base.setStatsDirty();
    }

    /// <summary>解除持有关系，结算完成后将同一份回执交给画面和调用者。</summary>
    internal static StatusReceipt Remove(ActorExtend owner, Entity status)
    {
        if (status.IsNull || !owner.E.TryGetRelation<StatusRelation, Entity>(status, out _)) return default;
        Actor actor = owner.Base;
        bool active = actor?.data != null && IsActive(status);
        var result = active ? new StatusReceipt(actor, status, status.GetComponent<StatusComponent>().id, 0f, 1) : default;
        owner.E.RemoveRelation<StatusRelation>(status);
        actor?.setStatsDirty();
        if (status.GetIncomingLinks<StatusRelation>().Count == 0)
            ModClass.I.CommandBuffer.AddTag<TagRecycle>(status.Id);
        if (active)
            PublishVisual(new StatusVisualChange(result, status.GetComponent<StatusComponent>().Type.SpatialSettings,
                StatusVisualPhase.Removed, Early: true));
        return result;
    }

    /// <summary>解除一份持有关系，供一般生命周期清理使用。</summary>
    internal static void Detach(ActorExtend owner, Entity status) => Remove(owner, status);
}
