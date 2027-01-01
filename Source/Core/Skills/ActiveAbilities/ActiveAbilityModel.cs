using System;
using System.Collections.Generic;
using Cultiway.Core.Semantics;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Impacts;
using Cultiway.Core.Skills.Utils;
using Cultiway.Core.Skills.Usage;
using Friflo.Engine.ECS;
using UnityEngine;
using Cultiway.Core.Skills;

namespace Cultiway.Core.Skills.ActiveAbilities;

[Flags]
public enum ActiveAbilityChannel
{
    None = 0,
    Combat = 1 << 0,
    World = 1 << 1,
}

/// <summary>主动能力的目标方式；正式构造保存这些数字，新增值不得改变既有编号。</summary>
public enum ActiveAbilityTargetMode
{
    /// <summary>没有目标方式。</summary>
    None = 0,

    /// <summary>使用者本人。</summary>
    Self = 1,

    /// <summary>一个实际对象。</summary>
    Object = 2,

    /// <summary>一个地图位置。</summary>
    Point = 3,

    /// <summary>实际对象或地图位置。</summary>
    ObjectOrPoint = 4,

    /// <summary>显式选择区域，由具体来源判断是否支持。</summary>
    Area = 5,
}

public enum ActiveAbilityActivationMode
{
    Instant,
    Sustained,
    Toggle,
}

/// <summary>玩家操控界面需要区分的主动能力阻断原因。</summary>
public enum ActiveAbilityControlBlockReason
{
    None,
    Cooldown,
    InsufficientResource,
    Unavailable,
}

/// <summary>主动能力当前面向玩家的可用状态。</summary>
public readonly struct ActiveAbilityControlState
{
    public static ActiveAbilityControlState Ready => new();

    public readonly ActiveAbilityControlBlockReason BlockReason;
    public readonly float CooldownRemaining;
    public readonly bool IsActive;

    public bool CanUse => BlockReason == ActiveAbilityControlBlockReason.None;

    public ActiveAbilityControlState(
        ActiveAbilityControlBlockReason blockReason,
        float cooldownRemaining = 0f,
        bool isActive = false)
    {
        BlockReason = blockReason;
        CooldownRemaining = Mathf.Max(0f, cooldownRemaining);
        IsActive = isActive;
    }
}

/// <summary>
/// 主动能力在释放期间对施法者移动的约束。
/// </summary>
public enum ActiveAbilityCastMobility
{
    /// <summary>释放动作不阻断现有移动。</summary>
    Mobile,

    /// <summary>释放成功后短暂停止平滑位移，但不清除现有路径。</summary>
    BriefStop,

    /// <summary>从释放成功到公共攻击恢复结束期间冻结平滑位移。</summary>
    StationaryDuringRecovery,
}

public enum ActiveAbilityUseOrigin
{
    Autonomous,
    Player,
    Script,
    /// <summary>原训练任务中的一次已学动作操练，不计作自主战斗。</summary>
    Practice,
    /// <summary>由已发生的战斗结果触发，不再次向人物收取主动施放费用。</summary>
    Reaction,
}

/// <summary>
/// 指向某个 Provider 所暴露的具体主动能力实例。Source 是能力来源实体，EntryId 区分同一来源上的多个能力。
/// </summary>
public readonly struct ActiveAbilityHandle : IEquatable<ActiveAbilityHandle>
{
    public readonly string ProviderId;
    public readonly Entity Source;
    public readonly string EntryId;

    public ActiveAbilityHandle(string providerId, Entity source, string entryId = "")
    {
        ProviderId = providerId;
        Source = source;
        EntryId = entryId ?? string.Empty;
    }

    public bool Equals(ActiveAbilityHandle other)
    {
        return ProviderId == other.ProviderId && Source == other.Source && EntryId == other.EntryId;
    }

    public override bool Equals(object obj)
    {
        return obj is ActiveAbilityHandle other && Equals(other);
    }

    public override int GetHashCode()
    {
        unchecked
        {
            int hash = ProviderId?.GetHashCode() ?? 0;
            hash = hash * 397 ^ Source.GetHashCode();
            return hash * 397 ^ (EntryId?.GetHashCode() ?? 0);
        }
    }

    public static bool operator ==(ActiveAbilityHandle left, ActiveAbilityHandle right) => left.Equals(right);
    public static bool operator !=(ActiveAbilityHandle left, ActiveAbilityHandle right) => !left.Equals(right);
}

/// <summary>
/// 当次选招、瞄准和受理共用的执行规则。只在所属世界解析，工作线程使用提取后的战斗快照。
/// </summary>
public readonly struct ActiveAbilityExecution
{
    public readonly ActiveAbilityChannel Channels;
    public readonly ActiveAbilityTargetMode TargetMode;
    public readonly ActiveAbilityActivationMode ActivationMode;
    public readonly ActiveAbilityCastMobility CastMobility;
    public readonly SkillUseTargetRelation TargetRelation;

    /// <summary>能否独立启动而不占公共恢复；实际来源仍须检查部位、器物和自身活动状态。</summary>
    public readonly bool CanCastConcurrently;

    /// <summary>手动准备所见的正式执行版本。重新编译后的计划必须重新准备。</summary>
    internal readonly CompiledAbility Plan;

    /// <summary>须本人接近才能打实，瞄准距离与命中后的扩散距离分开。</summary>
    internal readonly bool CloseStrike;

    public ActiveAbilityExecution(
        ActiveAbilityChannel channels,
        ActiveAbilityTargetMode targetMode,
        ActiveAbilityActivationMode activationMode,
        ActiveAbilityCastMobility castMobility = ActiveAbilityCastMobility.Mobile,
        SkillUseTargetRelation? targetRelation = null,
        bool canCastConcurrently = false)
        : this(channels, targetMode, activationMode, castMobility, targetRelation, canCastConcurrently, null)
    {
    }

    internal ActiveAbilityExecution(ActiveAbilityChannel channels,
        ActiveAbilityTargetMode targetMode, ActiveAbilityActivationMode activationMode,
        ActiveAbilityCastMobility castMobility, SkillUseTargetRelation? targetRelation,
        bool canCastConcurrently, CompiledAbility plan, bool closeStrike = false)
    {
        CloseStrike = closeStrike;
        Plan = plan;
        CanCastConcurrently = canCastConcurrently;
        Channels = channels;
        TargetMode = targetMode;
        ActivationMode = activationMode;
        CastMobility = castMobility;
        TargetRelation = targetRelation ?? (targetMode == ActiveAbilityTargetMode.Self
            ? SkillUseTargetRelation.Self
            : SkillUseTargetRelation.Hostile);
    }
}

/// <summary>显式查看时才补齐名称和图像，目标与施放规则仍取自同一份执行资料。</summary>
public readonly struct ActiveAbilityDescriptor
{
    public readonly string Name;
    public readonly Sprite Icon;
    public readonly ActiveAbilityExecution Execution;
    public ActiveAbilityChannel Channels => Execution.Channels;
    public ActiveAbilityTargetMode TargetMode => Execution.TargetMode;
    public ActiveAbilityActivationMode ActivationMode => Execution.ActivationMode;
    public ActiveAbilityCastMobility CastMobility => Execution.CastMobility;
    public SkillUseTargetRelation TargetRelation => Execution.TargetRelation;
    public bool CanCastConcurrently => Execution.CanCastConcurrently;

    public ActiveAbilityDescriptor(string name, Sprite icon, in ActiveAbilityExecution execution)
    {
        Name = name ?? string.Empty;
        Icon = icon;
        Execution = execution;
    }
}

/// <summary>
/// 主动能力向通用战斗规划器公开的用途和强度，不包含具体体系类型。
/// </summary>
public readonly struct ActiveAbilityTacticalProfile
{
    public readonly float Offensive;
    public readonly float Defensive;
    public readonly float Support;
    public readonly float Control;
    public readonly float Power;
    public readonly float ResourceDemand;
    public readonly float ExpectedTargets;
    public readonly SkillImpactKind? ImpactKind;

    /// <summary>不带用途含义的通用效用评级。</summary>
    public readonly float Utility;

    /// <summary>本次动作总资源需求占对应资源上限的比例；未提供时由战斗层采用旧算法。</summary>
    public readonly float? NormalizedResourceCost;

    /// <summary>施法者当前对应资源占上限的比例；未提供时由战斗层采用体力或法力。</summary>
    public readonly float? AvailableResourceRatio;

    /// <summary>生命危急时是否可以跳过通用资源保留。</summary>
    public readonly bool IgnoreResourceReserveWhenCritical;

    /// <summary>实到同伴可能接手的收益。主线程按这一拍的在场者估算，绝不参与命中和实扣。</summary>
    internal readonly float Assistance;

    public ActiveAbilityTacticalProfile(
        float offensive,
        float defensive,
        float support,
        float control,
        float power,
        float resourceDemand,
        float expectedTargets,
        SkillImpactKind? impactKind = null,
        float utility = 0f,
        float? normalizedResourceCost = null,
        float? availableResourceRatio = null,
        bool ignoreResourceReserveWhenCritical = false,
        float assistance = 0f)
    {
        Assistance = Mathf.Max(0f, assistance);
        Offensive = Mathf.Max(0f, offensive);
        Defensive = Mathf.Max(0f, defensive);
        Support = Mathf.Max(0f, support);
        Control = Mathf.Max(0f, control);
        Power = Mathf.Max(0f, power);
        ResourceDemand = Mathf.Max(0f, resourceDemand);
        ExpectedTargets = Mathf.Max(1f, expectedTargets);
        ImpactKind = impactKind;
        Utility = Mathf.Max(0f, utility);
        NormalizedResourceCost = normalizedResourceCost.HasValue
            ? Mathf.Clamp01(normalizedResourceCost.Value)
            : null;
        AvailableResourceRatio = availableResourceRatio.HasValue
            ? Mathf.Clamp01(availableResourceRatio.Value)
            : null;
        IgnoreResourceReserveWhenCritical = ignoreResourceReserveWhenCritical;
    }

    internal ActiveAbilityTacticalProfile WithAssistance(float power) =>
        new(Offensive, Defensive, Support, Control, Power, ResourceDemand, ExpectedTargets,
            ImpactKind, Utility, NormalizedResourceCost, AvailableResourceRatio, IgnoreResourceReserveWhenCritical, power);

    public ActiveAbilityTacticalProfile WithResourceState(
        float normalizedResourceCost,
        float availableResourceRatio)
    {
        return new ActiveAbilityTacticalProfile(
            Offensive,
            Defensive,
            Support,
            Control,
            Power,
            ResourceDemand,
            ExpectedTargets,
            ImpactKind,
            Utility,
            normalizedResourceCost,
            availableResourceRatio,
            IgnoreResourceReserveWhenCritical,
            Assistance);
    }

    /// <summary>
    /// 将技能容器的通用评级与命中形态转换为战术画像，供不同来源的主动能力共享同一口径。
    /// </summary>
    public static ActiveAbilityTacticalProfile FromSkill(
        Entity skill,
        float potency = 1f,
        bool forceDefensive = false)
    {
        if (skill.IsNull || !skill.HasComponent<SkillContainer>()) return default;

        SkillEntityAsset asset = skill.GetComponent<SkillContainer>().Asset;
        SkillImpactProfileAsset impact = asset.ImpactProfile;
        bool evaluated = SkillContainerEvaluator.TryEvaluate(
            skill,
            out SkillEvaluationResult evaluation);
        float fallbackPower = Mathf.Max(0.1f, impact.DamageMultiplier);
        float power = (evaluated
            ? Mathf.Max(0.1f, evaluation.PowerScore)
            : fallbackPower) * Mathf.Max(0f, potency);
        float directPower = (evaluated
            ? Mathf.Max(0.1f, evaluation.DirectPower)
            : fallbackPower) * Mathf.Max(0f, potency);
        bool defensive = forceDefensive ||
                         asset.Type == SkillEntityType.Defense ||
                         impact.Kind is SkillImpactKind.Wall or SkillImpactKind.Shield;
        float utility = evaluated ? evaluation.Utility : 0f;
        var semantics = new HashSet<SemanticAsset>();
        SkillSemanticCollector.CollectAssetSemantics(asset, semantics);
        SkillSemanticCollector.CollectModifierSemantics(skill, semantics);
        SkillSemanticCollector.CollectTrajectorySemantics(asset, skill, semantics);
        bool explicitSupport = semantics.Contains(SkillSemantics.Role.Support);
        bool explicitDefense = semantics.Contains(SkillSemantics.Role.Defensive);
        bool explicitOffense = semantics.Contains(SkillSemantics.Role.Offensive);
        bool utilityOnly = asset.Type == SkillEntityType.Utility ||
                           semantics.Contains(SkillSemantics.Role.Utility);
        defensive |= explicitDefense;
        float support = explicitSupport
            ? Mathf.Max(0.25f, Mathf.Max(utility, power * 0.5f))
            : 0f;
        float offense = explicitOffense || (!defensive && !explicitSupport && !utilityOnly)
            ? directPower
            : 0f;

        return new ActiveAbilityTacticalProfile(
            offense,
            defensive ? power : 0f,
            support,
            evaluated ? evaluation.Control : 0f,
            power,
            evaluated ? evaluation.ResourceDemandPerStep : 0f,
            evaluated && evaluation.ExpectedTargets > 0f
                ? evaluation.ExpectedTargets
                : impact.ExpectedTargets,
            impact.Kind,
            utility);
    }
}

/// <summary>
/// 一次主动能力释放所使用的目标。不同 Provider 只读取自身 TargetMode 需要的字段。
/// </summary>
public readonly struct ActiveAbilityTarget
{
    public readonly BaseSimObject Object;
    public readonly Vector3 Position;
    public readonly SkillTargetSelectionArea SelectionArea;
    public readonly IReadOnlyList<BaseSimObject> ExplicitTargets;
    public readonly Kingdom AttackKingdom;
    public readonly SkillCastRuntimeData RuntimeData;

    /// <summary>发起任务对本次世界作用的动态边界，空值表示普通使用，不保存进法术。</summary>
    public readonly ConstructionWorldScope WorldScope;

    /// <summary>目标和载体来自独立格网时，携带本次入场的引用。原版对象只供身份和资源使用。</summary>
    internal readonly Content.Combat.BattleOrder Space;

    /// <summary>由当前在场者绑定目标，不能通过原版人物取停放位置。</summary>
    internal ActiveAbilityTarget(Content.Combat.BattleOrder space, SkillCastRuntimeData runtimeData)
        : this(space.Target.Person, space.Target.Foot, runtimeData: runtimeData) => Space = space;

    /// <summary>改变资源来源或强度时保留原有空间绑定。</summary>
    internal ActiveAbilityTarget WithRuntime(SkillCastRuntimeData runtime) => Space == null
        ? new ActiveAbilityTarget(Object, Position, SelectionArea, ExplicitTargets, AttackKingdom, runtime, WorldScope)
        : new ActiveAbilityTarget(Space, runtime);

    public ActiveAbilityTarget(
        BaseSimObject target,
        Vector3 position,
        SkillTargetSelectionArea selectionArea = default,
        IReadOnlyList<BaseSimObject> explicitTargets = null,
        Kingdom attackKingdom = null,
        SkillCastRuntimeData runtimeData = default,
        ConstructionWorldScope worldScope = null)
    {
        Object = target;
        Position = position;
        SelectionArea = selectionArea;
        ExplicitTargets = explicitTargets;
        AttackKingdom = attackKingdom;
        RuntimeData = runtimeData;
        WorldScope = worldScope;
    }
}

/// <summary>
/// 主动能力来源适配器。Core 只依赖这份协议，具体法器、消耗品或其他 Content 类型由各自 Provider 解释。
/// </summary>
public interface IActiveAbilityProvider
{
    string Id { get; }

    void Collect(ActorExtend caster, ICollection<ActiveAbilityHandle> output);

    ActiveAbilityChannel GetChannels(ActorExtend caster, ActiveAbilityHandle handle);

    /// <summary>只求本次执行规则，不取图、组句或访问展示缓存。</summary>
    ActiveAbilityExecution Execution(ActorExtend caster, ActiveAbilityHandle handle);

    /// <summary>仅人物志、附体栏等显式查看入口调用。</summary>
    ActiveAbilityDescriptor Describe(ActorExtend caster, ActiveAbilityHandle handle);

    ActiveAbilityControlState ResolveControlState(ActorExtend caster, ActiveAbilityHandle handle);

    bool CanPrepare(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target);

    bool CanUse(ActorExtend caster, ActiveAbilityHandle handle, in ActiveAbilityTarget target);

    int ResolveAiWeight(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target);

    ActiveAbilityTacticalProfile ResolveTacticalProfile(
        ActorExtend caster,
        ActiveAbilityHandle handle,
        BaseSimObject target);

    float ResolveRange(ActorExtend caster, ActiveAbilityHandle handle, BaseSimObject target);

    /// <summary>返回能力在落点处实际影响的半径；0 表示没有固定范围预览。</summary>
    float ResolveEffectRadius(ActorExtend caster, ActiveAbilityHandle handle);

    bool TryUse(
        ActorExtend caster,
        ActiveAbilityHandle handle,
        in ActiveAbilityTarget target,
        ActiveAbilityUseOrigin origin);
}

/// <summary>可选的主动能力目标顾问，用于在主线程按能力自身效果选择具体友军。</summary>
public interface IActiveAbilityTargetAdvisor
{
    bool TryResolvePreferredTarget(
        ActorExtend caster,
        ActiveAbilityHandle handle,
        IReadOnlyList<Actor> nearbyAllies,
        out BaseSimObject target);
}
