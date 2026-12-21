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

/// <summary>状态实际发生的变化。只有自然走完时限才算到期。</summary>
internal enum StatusChangeKind
{
    Applied, Refreshed, Damage, Healing, Removed, Cleansed, Dispelled, Expired, Death
}

/// <summary>一次实际变化。批量解除用同一份回执汇报总数。</summary>
/// <param name="Target">实际持有者。</param><param name="Instance">单次变更的模组实例。</param>
/// <param name="Id">单次变更的状态编号，批量时为空。</param><param name="Remaining">施加后的实际秒数。</param>
/// <param name="Removed">实际解除的层数。</param>
/// <param name="kind">实际变化或解除原因。</param><param name="Amount">周期实际扣血或恢复量。</param>
/// <param name="serial">周期确认时的序号，允许已入队的受击晚于实体回收。</param>
/// <param name="interrupted">本次控制是否已撤销执行者的可打断动作。</param>
internal readonly struct StatusReceipt(Actor Target, Entity Instance, string Id, float Remaining, int Removed = 0,
    StatusChangeKind? kind = null, float Amount = 0f, long? serial = null, bool interrupted = false)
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

    /// <summary>实际变化或解除原因。</summary>
    internal StatusChangeKind Kind { get; } = kind ?? (Removed > 0 ? StatusChangeKind.Removed : StatusChangeKind.Applied);
    /// <summary>周期实际扣血或恢复量。</summary>
    internal float Amount { get; } = Amount;
    /// <summary>变化发生时该实例已经确认的周期次数。</summary>
    internal long PulseSerial { get; } = serial ?? StatusService.PulseSerial(Instance);

    /// <summary>本次控制已经撤销执行中的正式动作。</summary>
    internal bool Interrupted { get; } = interrupted;
    /// <summary>状态确实发生变化。</summary>
    internal bool Changed => this.Target != null && (this.Remaining > 0f || this.Removed > 0 || this.Amount > 0f);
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
    /// <summary>按实际持有者逐份通知，批量解除只逐层通知一次，不依赖画面。</summary>
    internal static event Action<StatusReceipt> Changed;

    /// <summary>只发布已确认的结果，调用者沿用同一份回执。</summary>
    /// <param name="receipt">本次实际结算资料。</param>
    internal static StatusReceipt Confirm(StatusReceipt receipt)
    {
        if (receipt.Changed) Changed?.Invoke(receipt);
        return receipt;
    }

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

    /// <summary>读取原实例累计的真实周期次数，刷新不清零，已销毁的实例返回零。</summary>
    /// <param name="status">施加回执中的实例。</param>
    internal static long PulseSerial(Entity status) =>
        !status.IsNull && status.TryGetComponent(out StatusComponent data) ? data.Pulses?.Serial ?? 0L : 0L;

    /// <summary>核对原实例是否仍由该活人持有，不为查询新建人物资料。</summary>
    /// <param name="status">施加回执中的实例。</param><param name="actor">要核对的持有者。</param>
    internal static bool HeldBy(Entity status, Actor actor) =>
        actor?.data != null && !actor.isRekt() && actor.isAlive() && actor.hasHealth() && IsActive(status) &&
        actor.TryGetExtend(out ActorExtend owner) && !owner.E.IsNull &&
        owner.E.GetComponent<ActorBinder>().ID == actor.data.id &&
        owner.E.TryGetRelation<StatusRelation, Entity>(status, out _);

    /// <summary>先确认实扣或实回，再按需绘制。到期前已入队的最后一跳结算时可能已过时限。</summary>
    /// <param name="pulses">发起周期作用的原实例计数。</param><param name="target">实际受影响的人物。</param>
    /// <param name="kind">伤害或恢复。</param><param name="amount">结算后的实际数值。</param>
    internal static void RecordPulse(StatusPulseCounter pulses, Actor target, StatusChangeKind kind, float amount)
    {
        if (!(amount > 0f) || target?.data == null) return;
        Entity status = pulses.Instance;
        float remaining = status.IsNull ? 0f : Remaining(status);
        var receipt = Confirm(new StatusReceipt(target, status, pulses.Id, remaining,
            kind: kind, Amount: amount, serial: ++pulses.Serial));
        if (!HeldBy(status, target) || !status.HasComponent<StatusAnimationState>()) return;
        status.GetComponent<StatusAnimationState>().PulseTime = CombatControl.LocalTime(target);
        PublishVisual(new StatusVisualChange(receipt, status.GetComponent<StatusComponent>().Type.SpatialSettings,
            StatusVisualPhase.Pulse, amount));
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
        ControlGroup group = CombatControl.Group(effect);
        if (!created && group != ControlGroup.None && Remaining(status) >= duration) return default;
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
        bool interrupted = CombatControl.Confirm(target, source as Actor, effect.id, group, Remaining(status));
        return ConfirmApplication(target, status, effect, created, interrupted);
    }

    /// <summary>挂载和刷新都在持有关系生效后回报。</summary>
    /// <param name="target">实际持有者。</param><param name="status">已挂载的状态。</param>
    /// <param name="effect">状态定义。</param><param name="created">是否首次挂载。</param>
    private static StatusReceipt ConfirmApplication(Actor target, Entity status, StatusEffectAsset effect, bool created, bool interrupted = false)
    {
        var receipt = Confirm(new StatusReceipt(target, status, effect.id, Remaining(status),
            kind: created ? StatusChangeKind.Applied : StatusChangeKind.Refreshed, interrupted: interrupted));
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
        if (status.IsNull || !status.TryGetComponent(out StatusComponent data)) return false;
        if (status.TryGetComponent(out AliveTimeLimit timeLimit))
        {
            if (!StatusEffectSuppression.TryResolveDuration(
                    owner, data.Type, timeLimit.value, data.Source, data.SourcePowerLevel, out float duration))
                return false;
            status.GetComponent<AliveTimeLimit>().value = duration;
        }

        bool created = !owner.E.TryGetRelation<StatusRelation, Entity>(status, out _);
        Attach(owner, status);
        if (IsActive(status))
        {
            bool interrupted = CombatControl.Confirm(owner.Base, data.Source as Actor, data.Type.id,
                CombatControl.Group(data.Type), Remaining(status));
            ConfirmApplication(owner.Base, status, data.Type, created, interrupted);
        }
        return true;
    }

    /// <summary>把已经结算成功的状态接到真实持有者。</summary>
    private static void Attach(ActorExtend owner, Entity status)
    {
        owner.E.AddRelation(new StatusRelation { status = status });
        if (ModClass.I.SubWorldManager?.IsAway(owner.Base) == true && status.GetIncomingLinks<StatusRelation>().Count == 1)
            status.AddTag<Systems.Logic.TagResidentTime>();
        else if (status.Tags.Has<Systems.Logic.TagResidentTime>())
            status.RemoveTag<Systems.Logic.TagResidentTime>();
        if (status.HasComponent<StatusAnimationState>())
        {
            ref StatusAnimationState view = ref status.GetComponent<StatusAnimationState>();
            view.HasStart = true;
            view.StartTime = CombatControl.LocalTime(owner.Base);
        }
        owner.Base.setStatsDirty();
    }

    /// <summary>主动解除人物持有的状态。</summary>
    /// <param name="owner">原持有者。</param><param name="status">待解除的实例。</param>
    /// <param name="reason">主动解除的原因。</param>
    internal static StatusReceipt Remove(ActorExtend owner, Entity status, StatusChangeKind reason = StatusChangeKind.Removed)
        => Remove(owner.E, status, reason);

    /// <summary>先断开持有关系再通知结束。死亡优先于到期，只有主动解除才计入法术解除层数。</summary>
    /// <param name="owner">原持有者的实体。</param><param name="status">待解除或回收的实例。</param>
    /// <param name="reason">仍有余时的解除原因。</param>
    internal static StatusReceipt Remove(Entity owner, Entity status, StatusChangeKind reason = StatusChangeKind.Removed)
    {
        if (owner.IsNull || status.IsNull || !owner.TryGetComponent(out ActorBinder binder) ||
            !owner.TryGetRelation<StatusRelation, Entity>(status, out _)) return default;

        // 回收系统和主动解除共用这一步，先摘下以免回调重复处理同一层。
        bool active = IsActive(status);
        owner.RemoveRelation<StatusRelation>(status);
        if (!status.Tags.Has<TagRecycle>() && status.GetIncomingLinks<StatusRelation>().Count == 0)
            ModClass.I.CommandBuffer.AddTag<TagRecycle>(status.Id);

        Actor actor = binder.Actor;
        if (actor?.data == null || actor.data.id != binder.ID) return default;
        actor.setStatsDirty();
        if (!actor.isAlive() || !actor.hasHealth()) reason = StatusChangeKind.Death;
        else if (Remaining(status) <= 0f) reason = StatusChangeKind.Expired;
        var result = Confirm(new StatusReceipt(actor, status, status.GetComponent<StatusComponent>().id, 0f, 1, reason));

        // 自然结束由原画面自行收尾，不产生提前解除效果。
        if (!active || reason == StatusChangeKind.Death) return default;
        PublishVisual(new StatusVisualChange(result, status.GetComponent<StatusComponent>().Type.SpatialSettings,
            StatusVisualPhase.Removed, Early: true));
        return result;
    }

    /// <summary>解除一份持有关系，供一般生命周期清理使用。</summary>
    internal static void Detach(ActorExtend owner, Entity status) => Remove(owner, status);
}
