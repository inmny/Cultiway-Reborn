using System;
using Cultiway.Content;
using Cultiway.Content.Combat;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Core.Combat;

/// <summary>随人物的战斗记录。只在实际受击时创建，按世界时间惰性恢复。</summary>
[Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
internal sealed class CombatBalance
{
    /// <summary>重复控制只在真正延长时记一次。每类在最后一次结束两秒后复原。</summary>
    [Newtonsoft.Json.JsonObject(Newtonsoft.Json.MemberSerialization.Fields)]
    private struct Chain
    {
        internal int Hits;
        internal double Until;
        internal float Ratio(double now) => now >= Until + 2d ? 1f : Hits switch
        {
            0 => 1f, 1 => .55f, 2 => .25f, 3 => .10f, _ => 0f
        };
    }

    private Chain balanceChain, body, mind, silence;
    private double lockUntil, chainStart;
    private bool HasLock => balanceChain.Hits > 0 || body.Hits > 0 || mind.Hits > 0;
    /// <summary>只平移有实际记录的时点，避免零值在另一座世界变成刚受控。</summary>
    internal CombatBalance Shift(double delta)
    {
        var copy = (CombatBalance)MemberwiseClone();
        if (balanceChain.Hits > 0) copy.balanceChain.Until += delta;
        if (body.Hits > 0) copy.body.Until += delta;
        if (mind.Hits > 0) copy.mind.Until += delta;
        if (silence.Hits > 0) copy.silence.Until += delta;
        if (HasLock)
        {
            copy.lockUntil += delta;
            copy.chainStart += delta;
        }
        copy.last += delta;
        copy.lastBreak += delta;
        copy.window += delta;
        return copy;
    }

    private ref Chain For(ControlGroup group)
    {
        if (group == ControlGroup.Body) return ref body;
        if (group == ControlGroup.Mind) return ref mind;
        if (group == ControlGroup.Silence) return ref silence;
        return ref balanceChain;
    }

    /// <summary>同类递减。交替硬控共用一段连续受控预算，沉默独立。</summary>
    internal float Limit(ControlGroup group, double now, float seconds)
    {
        ref Chain chain = ref For(group);
        seconds *= chain.Ratio(now);
        if (group != ControlGroup.Silence && HasLock && now < lockUntil + .4d)
            seconds = Mathf.Min(seconds, (float)(chainStart + 2.4d - now));
        return seconds;
    }

    /// <summary>以实际成立的截止时点累计同组次数和跨组控制时长。</summary>
    internal void Confirm(ControlGroup group, double now, float seconds)
    {
        bool hadLock = HasLock;
        ref Chain chain = ref For(group);
        if (now + seconds <= chain.Until + .0001d) return;
        chain.Hits = now >= chain.Until + 2d ? 1 : chain.Hits + 1;
        chain.Until = now + seconds;
        if (group == ControlGroup.Silence) return;
        if (!hadLock || now >= lockUntil + .4d) chainStart = now;
        lockUntil = Math.Max(lockUntil, now + seconds);
    }

    /// <summary>未恢复的韧性损失。</summary>
    private float deficit;
    /// <summary>最近受力、破势保护和当前合并窗的世界时间。</summary>
    private double last = -10, lastBreak = -10, window = -10;
    /// <summary>窗内最强一次完整计入，其他来力按递减贡献。</summary>
    private float strongest, sum, counted;

    /// <summary>只在破势发生的这一刻允许穿过原动作保护。</summary>
    internal bool BrokenAt(double now) => Math.Abs(lastBreak - now) < .00001d;

    internal float Missing(double now, float recovery) =>
        Mathf.Max(0f, deficit - (float)Math.Max(0d, now - last - .48d) * recovery);

    /// <summary>只返回本次新增的损失，交换同一窗口中的抵达顺序不改变合计。</summary>
    internal float Receive(double now, float amount, float limit, float recovery, out bool broken)
    {
        broken = false;
        if (now < lastBreak + .62d || amount <= 0f) return 0f;
        if (now - window >= .10d)
        {
            window = now;
            strongest = sum = counted = 0f;
        }
        strongest = Mathf.Max(strongest, amount);
        sum += amount;
        float rest = sum - strongest;
        float combined = strongest + rest / (1f + rest / 26f);
        float added = Mathf.Max(0f, combined - counted);
        counted = combined;
        deficit = Missing(now, recovery) + added;
        last = now;
        if (deficit >= limit)
        {
            broken = true;
            deficit = 0;
            lastBreak = now;
        }
        return added;
    }
}

public static partial class CombatControl
{
    /// <summary>读取现有质量、装备和属性。体力不足会使架势脆弱。</summary>
    public static float Capacity(Actor target)
    {
        float mass = Mathf.Clamp(target.stats["mass"], .25f, 8f);
        return Mathf.Max(10f, 92f + 8f * mass + target.stats[BaseStatses.Poise.id]) *
            Mathf.Lerp(.8f, 1f, Mathf.Clamp01(target.data.stamina / 50f));
    }

    /// <summary>角色当前恢复速度，按实际经过的世界秒数折算。</summary>
    private static float Recovery(Actor actor) => Mathf.Max(1f, 34f + actor.stats[BaseStatses.PoiseRecovery.id]);

    /// <summary>读取时计算自然恢复，不登记常驻更新任务。</summary>
    public static float Remaining(Actor target) => Mathf.Max(0f, Capacity(target) -
        (target.GetExtend().Balance?.Missing(LocalTime(target), Recovery(target)) ?? 0f));

    /// <summary>持久加护由状态属性提供，短期发力由整人动作负责。</summary>
    public static float Stability(Actor target) => Mathf.Max(0f, target.stats[BaseStatses.Stability.id]) +
        Visuals.ActorActions.ActorActionControl.Stability(target.id);

    /// <summary>真实承力才调用。轻击由动作叠加反馈，破势共用原短硬直及其解除入口。</summary>
    internal static bool AcceptImpulse(Actor target, BaseSimObject source, float magnitude, float? power = null)
    {
        if (magnitude <= 0f || !target.isAlive()) return false;
        var actor = source as Actor;
        if (target == actor || actor == null && !power.HasValue) return true;
        var owner = target.GetExtend();
        float level = power ?? actor.GetExtend().GetPowerLevel();
        float strength = Mathf.Min(110f, 5f + magnitude * 4f) * Multiplier(owner.GetPowerLevel() - level, ControlGroup.Balance);
        var balance = owner.Balance ??= new CombatBalance();
        float loss = balance.Receive(LocalTime(target), strength, Capacity(target), Recovery(target), out bool broken);
        if (loss > 0f) Trace(target, actor, "Poise", loss);
        if (broken)
        {
            var result = CombatStatusEffects.ApplyConfirmedResult(target, StatusEffects.Stagger, .36f, actor, level);
            if (result.Changed) target.updateStats();
            Trace(target, actor, "Break", loss);
            return true;
        }
        float threshold = Stability(target);
        // 同级且没有保持架势的目标沿用原运动门槛，避免低阶单位挤在原地反复命中。
        if (strength >= 5f + threshold) return true;
        Trace(target, actor, "Resisted", strength);
        return false;
    }
}
