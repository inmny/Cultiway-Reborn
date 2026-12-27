using System;
using UnityEngine;
using Cultiway.Core.Libraries;
using Cultiway.Utils.Extension;

namespace Cultiway.Core.Combat;

/// <summary>同一类控制共同消耗连续受控额度。</summary>
internal enum ControlGroup { None, Balance, Motion, Body, Mind, Silence }

/// <summary>共用战斗控制判定，实际时长和位移仍由状态与运动执行者持有。</summary>
public static partial class CombatControl
{
    /// <summary>控制、韧性与战斗状态使用同一所属世界。</summary>
    internal static double LocalTime(Actor actor) => ModClass.I?.SubWorldManager?.TimeOf(actor) ?? World.world.getCurWorldTime();

    /// <summary>原生昏迷、模组身体控制和能力封锁分开。定身本身只影响步行。</summary>
    internal static bool Incapacitated(Actor actor) => CannotHoldOn(actor) || actor.stats.hasTag(ActorControlTags.Staggered);

    /// <summary>短暂踉跄仍能抓住支撑，但不能借此提前恢复出招。</summary>
    internal static bool CannotHoldOn(Actor actor) => actor.is_unconscious || actor.hasStatusStunned() ||
        actor.stats.hasTag(ActorControlTags.Disabled);

    /// <summary>所有待发入口共用失控和禁法检查。</summary>
    internal static bool BlocksCast(Actor actor) => Incapacitated(actor) || actor.stats.hasTag(ActorControlTags.Silenced);

    /// <summary>战术步行还要求自身没有被强制移动。</summary>
    internal static bool BlocksMovement(Actor actor) => Incapacitated(actor) || actor.under_forces || actor.isImmovable();

    /// <summary>实机诊断。参数依次为世界时间、来源、目标、作用和实际数值。</summary>
    public static event Action<double, long, long, string, float> Observed;

    /// <summary>仅订阅期间采样。</summary>
    internal static void Trace(Actor target, Actor source, string reason, float value) =>
        Observed?.Invoke(World.world.getCurWorldTime(), source?.data?.id ?? 0, target.data.id, reason, value);

    [ThreadStatic] private static Actor attacker;
    [ThreadStatic] private static Actor victim;
    [ThreadStatic] private static float? fixedPower;

    /// <summary>按目标隔离嵌套反击，离开调用立即还原。</summary>
    internal readonly struct SourceScope : IDisposable
    {
        private readonly Actor previousSource, previousTarget;
        private readonly float? previousPower;
        internal SourceScope(Actor source, Actor target, float? power = null)
        {
            previousPower = fixedPower;
            fixedPower = power;
            previousSource = attacker;
            previousTarget = victim;
            attacker = source;
            victim = target;
        }

        public void Dispose()
        {
            fixedPower = previousPower;
            attacker = previousSource;
            victim = previousTarget;
        }
    }

    /// <summary>作用已经离手时沿用固定战力。</summary>
    internal static float SourcePower(Actor source) => fixedPower ?? source.GetExtend().GetPowerLevel();

    internal static Actor SourceFor(Actor target) => target == victim ? attacker : null;

    /// <summary>按目标比来源高出的战力连续插值。强者的加成在两级封顶。</summary>
    internal static float Multiplier(float gap, ControlGroup group)
    {
        bool motion = group == ControlGroup.Motion;
        if (gap <= 0f)
            return 1f + Mathf.Min(2f, -gap) * (group == ControlGroup.Balance ? .5f : motion ? .25f : .125f);
        float half = motion ? .35f : .4f;
        if (gap <= .5f) return Mathf.Lerp(1f, half, 2f * gap);
        float one = motion ? .10f : .12f;
        return gap <= 1f ? Mathf.Lerp(half, one, 2f * gap - 1f) :
            one * Mathf.Pow(motion ? .10f : .125f, gap - 1f);
    }

    /// <summary>身体约束、失衡与沉默沿用实际状态标签。</summary>
    internal static ControlGroup Group(StatusEffectAsset effect)
    {
        var stats = effect.stats;
        if (stats == null) return ControlGroup.None;
        if (stats.hasTag(ActorControlTags.Staggered)) return ControlGroup.Balance;
        if (stats.hasTag("immovable") || stats.hasTag("frozen_ai")) return ControlGroup.Body;
        if (stats.hasTag(ActorControlTags.Silenced)) return ControlGroup.Silence;
        return ControlGroup.None;
    }

    /// <summary>原版的控制按实际状态标签归类。普通生活等待没有攻击来源。</summary>
    internal static ControlGroup Group(StatusAsset asset)
    {
        ControlGroup known = NativeGroup(asset.id);
        if (known != ControlGroup.None) return known;
        if (asset.base_stats.hasTag("immovable")) return ControlGroup.Body;
        return asset.affects_mind ? ControlGroup.Mind : ControlGroup.None;
    }

    /// <summary>只换算控制时长，伤害护盾的资源支付由原伤害入口负责。</summary>
    internal static float Duration(ActorExtend owner, ControlGroup group, float duration, float power)
    {
        double now = LocalTime(owner.Base);
        return Duration(owner.Balance, group, duration, owner.GetPowerLevel() - power, now, Stability(owner.Base));
    }

    /// <summary>演武场使用独立时钟和参演人物，复用战力、霸体和重复控制规则。</summary>
    internal static float Duration(CombatBalance balance, ControlGroup group, float seconds, float gap,
        double now, float stability = 0f)
    {
        if (group == ControlGroup.None) return seconds;
        float result = seconds * Multiplier(gap, group);
        if (group == ControlGroup.Balance && balance?.BrokenAt(now) != true && stability >= result * 95f) return 0f;
        if (group != ControlGroup.Silence) result = Mathf.Min(result, 1.35f);
        if (balance != null) result = balance.Limit(group, now, result);
        return result < .055f ? 0f : result;
    }

    /// <summary>确认实际生效。无来源事件和自用状态不消耗战斗控制额度。</summary>
    internal static bool Confirm(Actor target, Actor source, string id, ControlGroup group, float seconds)
    {
        if (group == ControlGroup.None || source == null || source == target) return false;
        var balance = target.GetExtend().Balance ??= new CombatBalance();
        balance.Confirm(group, LocalTime(target), seconds);
        if (group is ControlGroup.Balance or ControlGroup.Motion or ControlGroup.Body)
            Tactical.CombatWorldService.OfferOpening(source, target, group.ToString(), seconds);
        Trace(target, source, id, seconds);
        bool cancelled = group != ControlGroup.Silence && Visuals.ActorActions.ActorActionControl.Interrupt(target.id);
        if (cancelled) Trace(target, source, "Interrupted", seconds);
        return cancelled;
    }

    /// <summary>原版状态由原版托管，使用实际限制分组。</summary>
    internal static ControlGroup NativeGroup(string id) => id switch
    {
        "stunned" or "sleeping" or "confused" or "confusion" or "charmed" => ControlGroup.Mind,
        "stagger" => ControlGroup.Balance,
        "bound" or "petrified" => ControlGroup.Body,
        "frozen" => ControlGroup.Body,
        "spell_silence" => ControlGroup.Silence,
        _ => ControlGroup.None
    };
}
