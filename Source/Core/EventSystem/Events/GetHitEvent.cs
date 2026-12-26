using Cultiway.Core;
using Cultiway.Core.Combat;
using UnityEngine;

namespace Cultiway.Core.EventSystem.Events;

public struct GetHitEvent
{
    /// <summary>同一实际出手的所有延迟命中共享。与伤害来源编号分开。</summary>
    internal FortuneAction Opportunity;
    public long TargetID;
    public float Damage;
    public ElementComposition Element;
    public long AttackerID;
    public bool AttackerIsActor;
    public bool HasAttacker;
    public float? AttackerPowerLevel;
    public bool IgnoreDamageReduction;

    /// <summary>已冻结的模组接触声，只在实际扣血后使用。</summary>
    internal string ContactSound;

    /// <summary>本次已确认的接触位置，采用地图坐标及相对地面高度。</summary>
    internal Vector3? ContactPoint;

    /// <summary>这次构造接触统一发布姿态和火星，通用扣血入口只交回实际结果。</summary>
    internal bool ContactOwnsFeedback;

    /// <summary>移动形体已在共同预测中检查实体护罩。</summary>
    internal bool UsesDefenseSurface;

    /// <summary>原版或模组明确写入的伤害类别；未指定时沿用枚举默认值。</summary>
    public AttackType AttackType;

    /// <summary>原版武器是否为金属；未提供时仍使用实际伤害元素。</summary>
    internal bool? MetallicWeapon;

    /// <summary>本次伤害是否属于不应再次触发同类被动的二次反应。</summary>
    public DamageOrigin DamageOrigin;

    /// <summary>伤害入队时所在的外部来源作用域；零表示没有需要跨事件保留的来源。</summary>
    public long SourceScopeId;

    /// <summary>本次受击结果的接收入口，沿原队列交付。</summary>
    internal DamageObservation Observation;

    /// <summary>在事件边界只保存攻击源身份，不持有可能被回收的世界对象。</summary>
    public void BindAttacker(BaseSimObject attacker, long? stableID = null)
    {
        if (attacker == null) return;
        BaseObjectData data = attacker.getData();
        long attackerID = stableID ?? data?.id ?? LongExtension.NULL;
        if (!attackerID.hasValue()) return;
        AttackerID = attackerID;
        AttackerIsActor = attacker.isActor();
        HasAttacker = true;
    }
}
