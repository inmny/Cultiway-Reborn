using System;
using System.Collections.Generic;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Impacts;
using UnityEngine;

namespace Cultiway.Core.Combat.Tactical;

/// <summary>
/// 角色当前希望通过战斗行为达成的目的。意图不直接等同于移动或攻击动作。
/// </summary>
public enum CombatIntent
{
    None,
    Engage,
    Hold,
    Reposition,
    Assist,
    Protect,
    Regroup,
    Disengage,
}

/// <summary>
/// 战术任务向角色信息界面公开的移动或站位状态。
/// </summary>
public enum CombatActivityMovement
{
    /// <summary>当前没有需要单独展示的移动或站位。</summary>
    None,
    /// <summary>暂时失去目标，仍在观察最近的交战区域。</summary>
    Observe,
    /// <summary>沿移动订单接近交战目标。</summary>
    Advance,
    /// <summary>改变站位或维持合适交战距离。</summary>
    Reposition,
    /// <summary>向分散的友军或队长所在位置集结。</summary>
    Regroup,
    /// <summary>脱离当前交战区域。</summary>
    Retreat,
    /// <summary>赶往正在受袭的友军处接敌。</summary>
    Assist,
    /// <summary>围绕受袭友军进行护卫或插入攻击路线。</summary>
    Protect,
    /// <summary>保持当前战斗阵地。</summary>
    Hold,
}

/// <summary>
/// 战术任务向角色信息界面公开的动作阶段。该状态可与移动状态同时存在。
/// </summary>
public enum CombatActivityAction
{
    /// <summary>当前没有需要单独展示的动作。</summary>
    None,
    /// <summary>动作正在公共攻击恢复中，等待下一次出手机会。</summary>
    Ready,
    /// <summary>当前计划准备执行普通攻击。</summary>
    PrepareAttack,
    /// <summary>当前计划准备执行防御动作。</summary>
    PrepareDefense,
    /// <summary>当前计划准备执行控制动作。</summary>
    PrepareControl,
    /// <summary>当前计划准备执行支援动作。</summary>
    PrepareSupport,
    /// <summary>攻击动作已经成功启动。</summary>
    Attack,
    /// <summary>防御或屏障动作已经成功启动。</summary>
    Defend,
    /// <summary>控制动作已经成功启动。</summary>
    Control,
    /// <summary>真实的友军支援动作已经成功启动。</summary>
    Support,
}

/// <summary>
/// 任务栏使用的战术活动快照。移动与动作互相独立，因此可组合展示。
/// </summary>
public readonly struct CombatActivityPresentation : IEquatable<CombatActivityPresentation>
{
    public readonly CombatActivityMovement Movement;
    public readonly CombatActivityAction Action;

    public CombatActivityPresentation(
        CombatActivityMovement movement,
        CombatActivityAction action)
    {
        Movement = movement;
        Action = action;
    }

    public bool Equals(CombatActivityPresentation other)
    {
        return Movement == other.Movement && Action == other.Action;
    }

    public override bool Equals(object obj)
    {
        return obj is CombatActivityPresentation other && Equals(other);
    }

    public override int GetHashCode()
    {
        return ((int)Movement * 397) ^ (int)Action;
    }

    public static bool operator ==(
        CombatActivityPresentation left,
        CombatActivityPresentation right) => left.Equals(right);

    public static bool operator !=(
        CombatActivityPresentation left,
        CombatActivityPresentation right) => !left.Equals(right);
}

/// <summary>
/// 军队或外部系统向战术层施加的约束。角色可以在约束内自行选择目标和站位。
/// </summary>
public enum CombatDirective
{
    Hold,
    Attack,
    Protect,
    Retreat,
}

/// <summary>
/// 根据角色当前可执行动作动态解析的战斗职责。
/// </summary>
public enum CombatRole
{
    Melee,
    Ranged,
    Skirmisher,
    Controller,
    Support,
}

/// <summary>
/// 站位候选在战术上的来源。规划器据此区分普通交战点与撤退、集结目的地。
/// </summary>
public enum CombatPositionRole
{
    Tactical,
    Safe,
    AllyRally,
    CaptainRally,
    CityRetreat,
    AssistRally,
    Interpose,
}

/// <summary>
/// 本次规划选择动作时希望利用的主要用途。它与动作可具备的多用途标记分离。
/// </summary>
public enum CombatActionUse
{
    None,
    Offense,
    Defense,
    Support,
    Control,
    Mobility,
}

/// <summary>角色得知某个友军威胁的途径。</summary>
public enum CombatThreatSource
{
    None,
    Personal,
    Group,
    NearbyAlly,
}

/// <summary>
/// 战斗动作进入执行层后的确定性结果。
/// </summary>
public enum CombatExecutionStatus
{
    Started,
    TemporarilyBlocked,
    Invalid,
}

/// <summary>
/// 战斗动作成功启动后对角色路径推进的约束。
/// </summary>
public enum CombatActionMovementMode
{
    /// <summary>动作与移动可以同时进行。</summary>
    Mobile,
    /// <summary>短暂冻结平滑位移，但保留已经计算好的路径。</summary>
    BriefStop,
    /// <summary>公共攻击恢复结束前冻结平滑位移并保留路径。</summary>
    StationaryDuringRecovery,
}

/// <summary>
/// 动作成功启动后是否占用角色的公共攻击恢复。
/// </summary>
public enum CombatActionRecoveryMode
{
    /// <summary>动作只使用自身冷却，不推迟下一次普通攻击。</summary>
    Independent,
    /// <summary>动作与普通攻击共享角色的攻击恢复。</summary>
    SharedAttack,
}

/// <summary>规划器对现有战术移动订单作出的显式处理。</summary>
public enum CombatMovementCommand
{
    /// <summary>没有新的移动要求，保留仍然有效的现有订单。</summary>
    NoChange,
    /// <summary>向计划选出的战术位置移动。</summary>
    Move,
    /// <summary>已经处于可接受交战位置，应平滑结束现有订单。</summary>
    HoldPosition,
}

/// <summary>
/// 动作的主要战术用途。一个动作可以同时具备多种用途。
/// </summary>
[Flags]
public enum CombatActionPurpose
{
    None = 0,
    Offense = 1 << 0,
    Defense = 1 << 1,
    Support = 1 << 2,
    Control = 1 << 3,
    Mobility = 1 << 4,
    Barrier = 1 << 5,
    Field = 1 << 6,
    Advance = 1 << 7,
    Escape = 1 << 8,
    /// <summary>出手后有同伴可响应。只用于选择，不能当作贴身动作决定接敌距离。</summary>
    Cooperation = 1 << 9,
}

/// <summary>
/// 区分同一角色拥有的具体动作实例。来源实体使用 PID，避免普通实体 ID 复用造成冷却串联。
/// </summary>
public readonly struct CombatActionKey : IEquatable<CombatActionKey>
{
    public readonly string ProviderId;
    public readonly long SourcePid;
    public readonly string EntryId;

    public CombatActionKey(string providerId, long sourcePid, string entryId)
    {
        ProviderId = providerId ?? string.Empty;
        SourcePid = sourcePid;
        EntryId = entryId ?? string.Empty;
    }

    public bool Equals(CombatActionKey other)
    {
        return ProviderId == other.ProviderId &&
               SourcePid == other.SourcePid &&
               EntryId == other.EntryId;
    }

    public override bool Equals(object obj)
    {
        return obj is CombatActionKey other && Equals(other);
    }

    public override int GetHashCode()
    {
        unchecked
        {
            int hash = ProviderId?.GetHashCode() ?? 0;
            hash = hash * 397 ^ SourcePid.GetHashCode();
            return hash * 397 ^ (EntryId?.GetHashCode() ?? 0);
        }
    }

    public static bool operator ==(CombatActionKey left, CombatActionKey right) => left.Equals(right);
    public static bool operator !=(CombatActionKey left, CombatActionKey right) => !left.Equals(right);

    public override string ToString()
    {
        return $"{ProviderId}:{SourcePid}:{EntryId}";
    }
}

/// <summary>
/// 规划器使用的动作数值画像。字段只描述战术价值，不持有实时游戏对象。
/// </summary>
public readonly struct CombatActionProfile
{
    public readonly CombatActionPurpose Purpose;
    public readonly ActiveAbilityTargetMode TargetMode;
    public readonly SkillImpactKind? ImpactKind;
    public readonly float MinRange;
    public readonly float MaxRange;
    public readonly float PreferredRange;
    public readonly float EffectRadius;
    public readonly float ExpectedTargets;
    public readonly float Power;
    public readonly float Control;
    public readonly float Utility;
    public readonly float ResourceCost;
    public readonly float Cooldown;
    public readonly float Reliability;
    public readonly int BaseWeight;
    public readonly CombatActionMovementMode MovementMode;
    public readonly CombatActionRecoveryMode RecoveryMode;
    public readonly float? AvailableResourceRatio;
    public readonly bool IgnoreResourceReserveWhenCritical;
    /// <summary>当前动作已经明确允许瞬发法术并行施放。</summary>
    public readonly bool CanCastConcurrently;

    public CombatActionProfile(
        CombatActionPurpose purpose,
        ActiveAbilityTargetMode targetMode,
        SkillImpactKind? impactKind,
        float minRange,
        float maxRange,
        float preferredRange,
        float effectRadius,
        float expectedTargets,
        float power,
        float control,
        float utility,
        float resourceCost,
        float cooldown,
        float reliability,
        int baseWeight,
        CombatActionMovementMode movementMode,
        CombatActionRecoveryMode recoveryMode,
        float? availableResourceRatio = null,
        bool ignoreResourceReserveWhenCritical = false,
        bool canCastConcurrently = false)
    {
        CanCastConcurrently = canCastConcurrently;
        Purpose = purpose;
        TargetMode = targetMode;
        ImpactKind = impactKind;
        MinRange = Mathf.Max(0f, minRange);
        MaxRange = Mathf.Max(MinRange, maxRange);
        PreferredRange = Mathf.Clamp(preferredRange, MinRange, MaxRange);
        EffectRadius = Mathf.Max(0f, effectRadius);
        ExpectedTargets = Mathf.Max(1f, expectedTargets);
        Power = Mathf.Max(0f, power);
        Control = Mathf.Max(0f, control);
        Utility = Mathf.Max(0f, utility);
        ResourceCost = Mathf.Clamp01(resourceCost);
        Cooldown = Mathf.Max(0f, cooldown);
        Reliability = Mathf.Clamp01(reliability);
        BaseWeight = Math.Max(0, baseWeight);
        MovementMode = movementMode;
        RecoveryMode = recoveryMode;
        AvailableResourceRatio = availableResourceRatio.HasValue
            ? Mathf.Clamp01(availableResourceRatio.Value)
            : null;
        IgnoreResourceReserveWhenCritical = ignoreResourceReserveWhenCritical;
    }

    public bool HasPurpose(CombatActionPurpose purpose)
    {
        return (Purpose & purpose) != 0;
    }
}

/// <summary>记录近期已发动的武技或法术。相近距离先试新招，失败仍可使用原招或普攻。</summary>
internal struct CombatTechniqueHistory
{
    /// <summary>前两次决定换招优先级，较早两次只在评分相近时影响选择。</summary>
    private CombatActionKey last, previous, third, fourth;
    /// <summary>上一招真正发动后，先留一个换步接招的空当，再允许用普攻补手。</summary>
    internal double BasicAttackAfter { get; private set; }

    /// <summary>角色已经支付并发动了这一招。</summary>
    internal void Record(CombatActionKey key, double now)
    {
        BasicAttackAfter = now + 1.1d;
        fourth = third;
        third = previous;
        previous = last;
        last = key;
    }

    /// <summary>避免三招按固定顺序循环，保留压制、收割或只剩一招时的选择。</summary>
    internal float Variety(CombatActionCandidate action) =>
        action.Key == third ? .69f : action.Key == fourth ? .84f : 1f;

    /// <summary>可用招式优先于普攻。相同条件下优先选最近两次没有用过的招式。</summary>
    internal int Priority(CombatActionCandidate action)
    {
        if (!action.IsTechnique || action.Profile.BaseWeight <= 0f) return 0;
        if (action.Key == last) return 1;
        if (action.Key == previous) return 2;
        return action.ContactTechnique || action.Profile.HasPurpose(CombatActionPurpose.Cooperation) ? 4 : 3;
    }
}

/// <summary>
/// 主线程收集出的可执行动作。Provider 负责在提交时重新验证来源、目标和资源。
/// </summary>
public sealed class CombatActionCandidate
{
    public readonly ICombatActionProvider Provider;
    public readonly CombatActionKey Key;
    public readonly CombatActionProfile Profile;
    public readonly object Payload;
    /// <summary>该动作在快照创建时是否已经结束独立冷却。</summary>
    public readonly bool IsReady;
    /// <summary>角色当前持有、能用来进攻或控制敌人的主动能力。</summary>
    internal bool IsTechnique => Provider is ActiveAbilityCombatActionProvider &&
        Profile.HasPurpose(CombatActionPurpose.Offense | CombatActionPurpose.Control);
    /// <summary>Provider 在主线程依据具体效果选出的友军 ID；零表示沿用通用目标规则。</summary>
    public readonly long PreferredTargetId;
    /// <summary>按敌人当前脚下的地块施放，不把敌人作为法术对象传入。</summary>
    internal readonly bool AimAtGround;
    /// <summary>靠人物的身体或手中武器实际接触才能生效的战技。</summary>
    internal readonly bool ContactTechnique;
    /// <summary>本次实际兵器或身体动作最早可以触敌的时刻。</summary>
    internal readonly float? ContactDelay;
    /// <summary>只让身体实际可触及的短招影响接敌距离。</summary>
    internal bool IsCloseAttack => ContactTechnique && IsTechnique && Profile.BaseWeight > 0 &&
                                   Profile.MaxRange is > 0f and <= 3.5f;

    public CombatActionCandidate(
        ICombatActionProvider provider,
        CombatActionKey key,
        CombatActionProfile profile,
        object payload,
        bool isReady = true,
        long preferredTargetId = 0, bool aimAtGround = false, bool contactTechnique = false, float? contactDelay = null)
    {
        AimAtGround = aimAtGround;
        ContactTechnique = contactTechnique;
        ContactDelay = contactDelay;
        Provider = provider ?? throw new ArgumentNullException(nameof(provider));
        Key = key;
        Profile = profile;
        Payload = payload;
        IsReady = isReady;
        PreferredTargetId = preferredTargetId;
    }

    /// <summary>复制动作候选并写入本轮冷却快照，不修改 Provider 创建的原对象。</summary>
    internal CombatActionCandidate WithReadiness(bool isReady)
    {
        return IsReady == isReady
            ? this
            : new CombatActionCandidate(Provider, Key, Profile, Payload, isReady, PreferredTargetId, AimAtGround, ContactTechnique, ContactDelay);
    }
}

/// <summary>
/// Provider 收集动作时可读取的主线程上下文。
/// </summary>
public readonly struct CombatActionCollectionContext
{
    public readonly ActorExtend Caster;
    public readonly BaseSimObject PrimaryEnemy;
    public readonly Actor PreferredAlly;
    public readonly float ThreatRatio;
    public readonly IReadOnlyList<Actor> NearbyAllies;

    public CombatActionCollectionContext(
        ActorExtend caster,
        BaseSimObject primaryEnemy,
        Actor preferredAlly,
        float threatRatio,
        IReadOnlyList<Actor> nearbyAllies)
    {
        Caster = caster;
        PrimaryEnemy = primaryEnemy;
        PreferredAlly = preferredAlly;
        ThreatRatio = threatRatio;
        NearbyAllies = nearbyAllies;
    }
}

/// <summary>
/// 动作执行时使用的实时上下文。执行前必须由 Provider 再次检查所有可变条件。
/// </summary>
public readonly struct CombatActionExecutionContext
{
    public readonly ActorExtend Caster;
    public readonly BaseSimObject PrimaryEnemy;
    public readonly BaseSimObject ActionTarget;
    public readonly CombatActionUse Use;
    public readonly Vector3 TargetPosition;
    public readonly Action KillAction;
    public readonly float BonusAreaEffect;

    public CombatActionExecutionContext(
        ActorExtend caster,
        BaseSimObject primaryEnemy,
        BaseSimObject actionTarget,
        CombatActionUse use,
        Vector3 targetPosition,
        Action killAction = null,
        float bonusAreaEffect = 0f)
    {
        Caster = caster;
        PrimaryEnemy = primaryEnemy;
        ActionTarget = actionTarget;
        Use = use;
        TargetPosition = targetPosition;
        KillAction = killAction;
        BonusAreaEffect = bonusAreaEffect;
    }
}

/// <summary>
/// 将某一类战斗能力接入统一规划和执行流程的适配器。
/// </summary>
public interface ICombatActionProvider
{
    string Id { get; }

    void Collect(in CombatActionCollectionContext context, IList<CombatActionCandidate> output);

    CombatExecutionStatus TryExecute(
        CombatActionCandidate candidate,
        in CombatActionExecutionContext context);
}

/// <summary>
/// 主线程为规划器冻结的单位信息。工作线程不得再解引用 Object。
/// </summary>
public readonly struct CombatantSnapshot
{
    public readonly BaseSimObject Object;
    public readonly int SnapshotIndex;
    public readonly long Id;
    public readonly Vector2 Position;
    public readonly float HealthRatio;
    public readonly float EstimatedPower;
    public readonly float Confidence;
    public readonly float Size;
    public readonly bool IsActor;
    public readonly bool IsAirborne;
    public readonly bool IsRecentAttacker;
    public readonly bool IsAttackingPlanner;
    public readonly bool HasLineOfFire;
    /// <summary>该目标最近正在威胁的友军；零表示没有援助关系。</summary>
    public readonly long ThreatenedAllyId;
    /// <summary>受威胁友军最后被确认的位置。</summary>
    public readonly Vector2 ThreatenedAllyPosition;
    /// <summary>最近威胁的归一化严重度。</summary>
    public readonly float ThreatSeverity;
    /// <summary>规划者通过何种协作关系得知该威胁。</summary>
    public readonly CombatThreatSource ThreatSource;

    public CombatantSnapshot(
        BaseSimObject obj,
        int snapshotIndex,
        long id,
        Vector2 position,
        float healthRatio,
        float estimatedPower,
        float confidence,
        float size,
        bool isActor,
        bool isAirborne,
        bool isRecentAttacker,
        bool isAttackingPlanner,
        bool hasLineOfFire,
        long threatenedAllyId = 0,
        Vector2 threatenedAllyPosition = default,
        float threatSeverity = 0f,
        CombatThreatSource threatSource = CombatThreatSource.None)
    {
        Object = obj;
        SnapshotIndex = snapshotIndex;
        Id = id;
        Position = position;
        HealthRatio = Mathf.Clamp01(healthRatio);
        EstimatedPower = Mathf.Max(0.01f, estimatedPower);
        Confidence = Mathf.Clamp01(confidence);
        Size = Mathf.Max(0f, size);
        IsActor = isActor;
        IsAirborne = isAirborne;
        IsRecentAttacker = isRecentAttacker;
        IsAttackingPlanner = isAttackingPlanner;
        HasLineOfFire = hasLineOfFire;
        ThreatenedAllyId = threatenedAllyId;
        ThreatenedAllyPosition = threatenedAllyPosition;
        ThreatSeverity = Mathf.Clamp01(threatSeverity);
        ThreatSource = threatSource;
    }
}

/// <summary>
/// 规划器可选的一个落脚点。Tile 只在主线程提交阶段使用。
/// </summary>
public readonly struct CombatPositionCandidate
{
    public readonly WorldTile Tile;
    public readonly CombatPositionRole Role;
    public readonly Vector2 Position;
    public readonly float EnemyPressure;
    public readonly float AllySupport;
    public readonly float Crowding;
    /// <summary>援助或保护站位对应的友军；普通站位为零。</summary>
    public readonly long RelatedAllyId;
    /// <summary>该候选是否代表规划快照中的角色当前格。</summary>
    public readonly bool IsCurrentPosition;
    private readonly ulong clearShotMask;
    /// <summary>准备快照时按真实法域计算，规划线程只读取数值。</summary>
    internal readonly float FieldCost;

    public CombatPositionCandidate(
        WorldTile tile,
        CombatPositionRole role,
        Vector2 position,
        float enemyPressure,
        float allySupport,
        float crowding,
        ulong clearShotMask,
        long relatedAllyId = 0,
        bool isCurrentPosition = false, float fieldCost = 0f)
    {
        Tile = tile;
        Role = role;
        Position = position;
        EnemyPressure = Mathf.Max(0f, enemyPressure);
        AllySupport = Mathf.Max(0f, allySupport);
        Crowding = Mathf.Max(0f, crowding);
        RelatedAllyId = relatedAllyId;
        IsCurrentPosition = isCurrentPosition;
        FieldCost = fieldCost;
        this.clearShotMask = clearShotMask;
    }

    /// <summary>判断从该站位到指定敌方快照之间是否没有敌对墙体或护盾遮挡。</summary>
    public bool HasLineOfFire(int enemySnapshotIndex)
    {
        return enemySnapshotIndex is >= 0 and < 64 &&
               (clearShotMask & (1UL << enemySnapshotIndex)) != 0;
    }
}

/// <summary>
/// 战场中会真实阻挡弹丸或地面移动的持久技能快照。
/// </summary>
public readonly struct CombatObstacleSnapshot
{
    public readonly long OwnerId;
    public readonly Kingdom Kingdom;
    public readonly SkillImpactKind Kind;
    public readonly Vector2 Position;
    public readonly Vector2 Direction;
    public readonly float Length;
    public readonly float Width;
    public readonly float Durability;
    public readonly bool IsHostile;

    public CombatObstacleSnapshot(
        long ownerId,
        Kingdom kingdom,
        SkillImpactKind kind,
        Vector2 position,
        Vector2 direction,
        float length,
        float width,
        float durability,
        bool isHostile)
    {
        OwnerId = ownerId;
        Kingdom = kingdom;
        Kind = kind;
        Position = position;
        Direction = direction;
        Length = Mathf.Max(0f, length);
        Width = Mathf.Max(0f, width);
        Durability = Mathf.Max(0f, durability);
        IsHostile = isHostile;
    }
}

/// <summary>
/// 一次规划所需的完整不可变输入。
/// </summary>
public sealed class CombatPlanningSnapshot
{
    public long ActorId;
    public int Revision;
    public Vector2 Position;
    public float HealthRatio;
    public float StaminaRatio;
    public float ManaRatio;
    public float SelfPower;
    public float Morale;
    public float Aggression;
    public float Rationality;
    /// <summary>最近友军围绕自身形成有效相互支援的程度，零表示完全分散，一表示已经聚拢。</summary>
    public float FormationCohesion;
    public long CurrentTargetId;
    public CombatActionKey? CurrentActionKey;
    public CombatActionUse CurrentActionUse;
    public CombatActionKey? CurrentStanceKey;
    public CombatIntent CurrentIntent;
    public bool CanReachAirborneTarget;
    public bool CanRetreat;
    public bool HighFidelity;
    /// <summary>达到金丹同等战力且正在与人物交手，可按已学招式选位。</summary>
    internal bool PreferTechniques;
    /// <summary>已学兵器的常用作战距离，零表示由当前动作决定。</summary>
    internal float WeaponDistance;
    /// <summary>上次已经选择近招时，优先转向仍在身边的威胁。</summary>
    internal float PreviousStrikeRange;
    /// <summary>观察到的短时移动和上一次选边。只预测可见目标。</summary>
    internal Vector2 TargetLead;
    /// <summary>上次绕行方向，超时或更换目标时归零。</summary>
    internal float Flank;
    /// <summary>脱手或受击恢复期间保留的交战距离。</summary>
    internal float ManeuverRange;
    /// <summary>采样时该人物最近真正发动的招式。</summary>
    internal CombatTechniqueHistory Techniques;
    public bool GroupRouted;
    public CombatDirective Directive;
    public CombatantSnapshot[] Enemies = Array.Empty<CombatantSnapshot>();
    public CombatantSnapshot[] Allies = Array.Empty<CombatantSnapshot>();
    public CombatActionCandidate[] Actions = Array.Empty<CombatActionCandidate>();
    public CombatPositionCandidate[] Positions = Array.Empty<CombatPositionCandidate>();
    public CombatObstacleSnapshot[] Obstacles = Array.Empty<CombatObstacleSnapshot>();
    /// <summary>主线程已经确定、后续动作与站位共同绑定的目标。</summary>
    public long CommittedTargetId;
}

/// <summary>
/// 规划器对局部战场胜负的估计。
/// </summary>
public readonly struct CombatOutcomeEstimate
{
    public readonly float StrengthRatio;
    public readonly float Survival;
    public readonly float Confidence;

    public CombatOutcomeEstimate(float strengthRatio, float survival, float confidence)
    {
        StrengthRatio = Mathf.Max(0f, strengthRatio);
        Survival = Mathf.Clamp01(survival);
        Confidence = Mathf.Clamp01(confidence);
    }
}

/// <summary>
/// 工作线程生成、主线程提交的一次战术决定。
/// </summary>
public sealed class CombatPlan
{
    public int Revision;
    public CombatIntent Intent;
    public CombatRole Role;
    public CombatOutcomeEstimate Outcome;
    public CombatantSnapshot PrimaryEnemy;
    /// <summary>按即时执行优先级排列的全部动作选择。</summary>
    public CombatPlannedAction[] ActionSequence = Array.Empty<CombatPlannedAction>();
    public CombatActionCandidate PrimaryAction =>
        ActionSequence.Length > 0 ? ActionSequence[0].Candidate : null;
    public CombatActionUse PrimaryActionUse =>
        ActionSequence.Length > 0 ? ActionSequence[0].Use : CombatActionUse.None;
    /// <summary>本轮援助或保护的具体友军；零表示普通交战。</summary>
    public long AssistedAllyId;
    /// <summary>用于维持职责和距离的动作画像；动作冷却中也会保留。</summary>
    public CombatActionProfile? PositioningProfile;
    public CombatActionKey? PositioningActionKey;
    /// <summary>本次选位要把短招送入攻击距离。</summary>
    internal bool ClosingForStrike;
    public CombatPositionCandidate Position;
    public CombatMovementCommand MovementCommand;
    public bool HasEnemy;
}

/// <summary>
/// 低频规划器交给高频执行层的一项动作选择。动作、用途和目标在同一记录中提交。
/// </summary>
public readonly struct CombatPlannedAction
{
    public readonly CombatActionCandidate Candidate;
    public readonly CombatActionUse Use;
    public readonly CombatantSnapshot Target;

    public CombatPlannedAction(
        CombatActionCandidate candidate,
        CombatActionUse use,
        CombatantSnapshot target)
    {
        Candidate = candidate;
        Use = use;
        Target = target;
    }
}
