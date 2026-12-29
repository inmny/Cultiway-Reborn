using System;
using Cultiway.Abstract;
using Cultiway.Core;
using Cultiway.Core.Semantics;

namespace Cultiway.Content.Libraries;

/// <summary>修炼方式可以同时响应的触发阶段。</summary>
[Flags]
public enum CultivationTriggerKind
{
    /// <summary>不响应任何触发。</summary>
    None = 0,

    /// <summary>角色执行明确的修炼行为时触发。</summary>
    ActiveTick = 1 << 0,

    /// <summary>无需占用角色工作的定时修炼结算。</summary>
    TimedTick = 1 << 1,

    /// <summary>角色对其他单位造成最终有效伤害后触发。</summary>
    DamageDealt = 1 << 2,

    /// <summary>角色承受其他单位造成的最终有效伤害后触发。</summary>
    DamageTaken = 1 << 3,

    /// <summary>角色完成一次击杀后触发。</summary>
    Kill = 1 << 4,

    /// <summary>角色完成由内容系统认定的善行后触发。</summary>
    GoodDeed = 1 << 5,

    /// <summary>角色在主动雷霆淬体期间承受无来源天雷的实际伤害后触发。</summary>
    HeavenlyLightningDamage = 1 << 6
}

/// <summary>主动修炼触发时所处的具体活动环境。</summary>
public enum CultivationActivityKind
{
    /// <summary>不是主动修炼行为。</summary>
    None,

    /// <summary>普通闭关或室内吐纳。</summary>
    Meditation,

    /// <summary>在功法指定的自然环境中吐纳修炼。</summary>
    EnvironmentalMeditation,

    /// <summary>植物式野外修炼，以净化浊气为能量来源。</summary>
    PlantPurification
}

/// <summary>一次修炼触发的只读上下文。</summary>
public readonly struct CultivationTriggerContext
{
    /// <summary>创建一条不允许调用方后续修改的修炼触发记录。</summary>
    public CultivationTriggerContext(
        ActorExtend practitioner,
        CultivationTriggerKind trigger,
        CultivationActivityKind activity = CultivationActivityKind.None,
        float elapsedSeconds = 0f,
        float actualDamage = 0f,
        float practitionerPower = 0f,
        float opponentPower = 0f,
        float referenceMaxHealth = 0f,
        int tileX = -1,
        int tileY = -1,
        float remainingActivitySeconds = 0f)
    {
        RemainingActivitySeconds = remainingActivitySeconds;
        Practitioner = practitioner;
        Trigger = trigger;
        Activity = activity;
        ElapsedSeconds = elapsedSeconds;
        ActualDamage = actualDamage;
        PractitionerPower = practitionerPower;
        OpponentPower = opponentPower;
        ReferenceMaxHealth = referenceMaxHealth;
        TileX = tileX;
        TileY = tileY;
    }

    /// <summary>主动运转时冻结本次选择，不改调用方的原始记录。</summary>
    internal PracticeQuote Plan { get; }

    /// <summary>复制实际触发条件和场地方案。</summary>
    internal CultivationTriggerContext(in CultivationTriggerContext input, PracticeQuote quote, float seconds)
    {
        this = input;
        ElapsedSeconds = seconds;
        Plan = quote;
    }

    /// <summary>获得本次修炼收益的角色。</summary>
    public ActorExtend Practitioner { get; }

    /// <summary>本次进入规则的触发阶段。</summary>
    public CultivationTriggerKind Trigger { get; }

    /// <summary>主动修炼时的环境类型。</summary>
    public CultivationActivityKind Activity { get; }

    /// <summary>本次定时或主动结算覆盖的秒数。</summary>
    public float ElapsedSeconds { get; }

    /// <summary>本次结算之后，原持续修炼任务计划继续的秒数。</summary>
    internal float RemainingActivitySeconds { get; }

    /// <summary>伤害触发中已经通过最终伤害层的实际伤害。</summary>
    public float ActualDamage { get; }

    /// <summary>事件发生时修炼者的战力层级。</summary>
    public float PractitionerPower { get; }

    /// <summary>事件发生时对手的战力层级。</summary>
    public float OpponentPower { get; }

    /// <summary>伤害占比计算所使用的受击者生命上限。</summary>
    public float ReferenceMaxHealth { get; }

    /// <summary>事件发生地块的横坐标；不涉及地块时为 -1。</summary>
    public int TileX { get; }

    /// <summary>事件发生地块的纵坐标；不涉及地块时为 -1。</summary>
    public int TileY { get; }
}

/// <summary>处理一种修炼方式在指定触发下的完整规则。</summary>
public delegate void CultivationMethodRule(in CultivationTriggerContext context);

/// <summary>修炼方式资产。</summary>
public class CultivateMethodAsset : Asset
{
    /// <summary>以本门功课起步的行功方式。普通法门仍按原有途径比较。</summary>
    internal PracticeCourse Course;
    /// <summary>有分段应和的功课才可接受合奏请求。</summary>
    internal PracticeRhythm Rhythm => Course as PracticeRhythm;
    /// <summary>修炼方式本身表达的路径语义。</summary>
    public SemanticDescriptor Semantics = new();

    /// <summary>检查角色是否满足使用该方式的身份与环境前置条件。</summary>
    public Func<ActorExtend, bool> CanCultivate;

    /// <summary>计算方式自身的环境倍率，不包含灵根资质。</summary>
    public Func<ActorExtend, float> GetMethodMultiplier;

    /// <summary>为自动生成功法提供该方式对角色的额外适合度。</summary>
    public Func<ActorExtend, float> GetSelectionScore;

    /// <summary>返回该方式需要占用角色执行的行为任务；为空表示不需要专门工作。</summary>
    public Func<ActorExtend, string> GetBehaviourJobId;

    /// <summary>非空时表示该方式由统一环境选址与修炼行为驱动。</summary>
    public CultivationEnvironmentRule EnvironmentRule;
    /// <summary>可由本法实修总结的附文及其书名、说明键。</summary>
    internal (PracticeClause Clause, string Text)? Teaching;
    /// <summary>其余三种入门版可分别带一份完整附文，空位仍用常规入门法。</summary>
    internal (PracticeClause Clause, string Text)[] Variants;

    /// <summary>沿用原版序。既有定义一经登记，不随表更新而改变。</summary>
    internal (PracticeClause Clause, string Text)? Lesson(int index) =>
        index == 0 ? Teaching : index > 0 && Variants != null && index <= Variants.Length ? Variants[index - 1] : null;

    /// <summary>该方式在全部触发阶段中可能实际消耗的修炼资源。</summary>
    public CultivationResourceAsset[] ResourceInputs = Array.Empty<CultivationResourceAsset>();

    /// <summary>按角色当前活动条件收窄需要展示的输入资源；为空时使用完整输入列表。</summary>
    public Func<ActorExtend, CultivationResourceAsset[]> GetContextualResourceInputs;

    /// <summary>该方式可以同时响应的全部触发阶段。</summary>
    public CultivationTriggerKind TriggerKinds;

    /// <summary>执行该方式的资源结算、实践累计及副作用。</summary>
    public CultivationMethodRule Execute;

    /// <summary>判断该方式是否响应指定触发阶段。</summary>
    public bool Handles(CultivationTriggerKind trigger)
    {
        return (TriggerKinds & trigger) != 0;
    }

    /// <summary>返回角色当前实际可能使用的输入资源。</summary>
    public CultivationResourceAsset[] ResolveResourceInputs(ActorExtend actor)
    {
        return GetContextualResourceInputs?.Invoke(actor) ?? ResourceInputs;
    }
}
