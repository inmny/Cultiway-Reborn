using System;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using UnityEngine;

namespace Cultiway.Core.Skills.Components;

/// <summary>
/// 一次施法序列向所有执行体传递的类型化运行参数。
/// 它只描述本次释放，不写入可持久化的技能容器。
/// </summary>
public struct SkillCastRuntimeData
{
    /// <summary>由上层行动设置的可选关联 ID，用于把完成事件精确对应到发起请求。</summary>
    public long CorrelationId;

    /// <summary>本次主动施法的准备时间差，单位为秒。不要传给后续触发的招式。</summary>
    internal float PreparationDelta;

    /// <summary>受理本次施放的真实供力通道，不改变封存功力的解释。</summary>
    internal string FundingResource;

    /// <summary>从预付载体读到的功力，基础术和组合配方沿用同一入口。</summary>
    internal float? StoredPower;

    /// <summary>本次法体的附加供力。后招不重复申请。</summary>
    internal Spells.SpellFlightArchive.Support Extra;

    /// <summary>真正受理时的调用方式，不把脚本和玩家施放标成自主行为。</summary>
    public ActiveAbilityUseOrigin Origin;

    /// <summary>本次实际世界任务边界，不进入长期资料或工作线程。</summary>
    public ConstructionWorldScope WorldScope;

    /// <summary>实际发射时绑定的原载体，只在主线程读取，失效时返回空。</summary>
    internal Func<Vector3?> TrackSource;

    /// <summary>以已经核过地形的另一侧完成同一次局部步法。</summary>
    internal bool MirrorFootwork;

    /// <summary>本次起势前段随实际碰撞推进的额外平面踏步。</summary>
    internal Vector2 FootworkLead;

    /// <summary>伤害、状态强度和击退共同使用的效果倍率；非正数按 1 处理。</summary>
    public float EffectScale;

    /// <summary>是否以 <see cref="ElementOverride"/> 覆盖技能资产的固定元素。</summary>
    public bool HasElementOverride;

    /// <summary>五相轮转、混沌回响等技能本次释放采用的动态元素。</summary>
    public ElementComposition ElementOverride;

    /// <summary>该执行体造成的伤害在后续结算中采用的来源语义。</summary>
    public DamageOrigin DamageOrigin;

    /// <summary>返回规范化后的效果倍率。</summary>
    public readonly float ResolveEffectScale()
    {
        return EffectScale > 0f ? EffectScale : 1f;
    }

    /// <summary>存在动态覆盖时返回覆盖元素，否则返回技能资产的默认元素。</summary>
    public readonly ElementComposition ResolveElement(ElementComposition fallback)
    {
        return HasElementOverride ? ElementOverride : fallback;
    }

    /// <summary>构造一份带效果倍率和伤害来源的运行参数。</summary>
    public static SkillCastRuntimeData Create(float effectScale, DamageOrigin damageOrigin)
    {
        return new SkillCastRuntimeData
        {
            EffectScale = effectScale,
            DamageOrigin = damageOrigin,
        };
    }

    /// <summary>构造一份同时覆盖元素的运行参数。</summary>
    public static SkillCastRuntimeData Create(
        float effectScale,
        DamageOrigin damageOrigin,
        ElementComposition element)
    {
        return new SkillCastRuntimeData
        {
            EffectScale = effectScale,
            DamageOrigin = damageOrigin,
            HasElementOverride = true,
            ElementOverride = element,
        };
    }
}
