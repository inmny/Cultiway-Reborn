using System;
using System.Runtime.CompilerServices;
using Cultiway.Core.Visuals.ActorActions;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Core.Combat.Tactical;

public static partial class CombatWorldService
{
    /// <summary>一次战果只给一位同伴接力，原目标及攻击者的身份均须仍然有效。</summary>
    internal sealed class Opening
    {
        /// <summary>引出战机的人物及当时的身份。</summary>
        internal Actor Source;
        /// <summary>阻止复用人物对象后沿用上次机会。</summary>
        internal long Id;
        /// <summary>战果发生、失效与可再次发起的时点。</summary>
        internal double At, Until, Next;
        /// <summary>原战果类型，强控制优先于普通擦伤。</summary>
        internal string Reason;

        /// <summary>两种场地均由已确认的结果开窗，同一次不能无限续期。</summary>
        internal bool Offer(Actor source, string reason, float duration, double now)
        {
            if (now < this.Next || now < this.Until && (this.Reason != "Hit" || reason == "Hit")) return false;
            this.Source = source;
            this.Id = source.id;
            this.At = now;
            this.Until = now + duration;
            this.Reason = reason;
            return true;
        }

        /// <summary>攻击者自己不能接力，另一人须能看到仍在场的原攻击者。</summary>
        internal bool Available(Actor actor, double now) => now < Until && now >= At + .055d &&
            actor != Source && Source?.data?.id == Id && Source.isAlive();

        /// <summary>同伴出手成功才消耗接力机会。</summary>
        internal void Consume(CombatActorRuntime runtime, Actor actor, Actor enemy, string ability, double now)
        {
            Next = now + 1.10d;
            Until = now;
            runtime.NextRelay = now + .65d;
            RelayStarted?.Invoke(Id, actor.id, enemy.id, Reason, ability, At, now);
        }
    }

    /// <summary>机会跟随受击者，人物回收和换图后自动失效。</summary>
    private static ConditionalWeakTable<ActorData, Opening> openings = new();

    /// <summary>同一所有者已经打开的战机。共用受击者上的资格和截止时间，绝不延长。</summary>
    private static ConditionalWeakTable<ActorData, ActorData> threatened = new();

    /// <summary>原执行者仍需检查视野、实际距离、归属和资源。这里只提供优先观察的目标。</summary>
    internal static Actor Opportunity(Actor owner)
    {
        if (owner?.data == null || !threatened.TryGetValue(owner.data, out var victim) ||
            !openings.TryGetValue(victim, out var slot) || slot.Source != owner || slot.Id != owner.id ||
            CurrentTime >= slot.Until || !owner.isAlive()) return null;
        Actor enemy = World.world.units.get(victim.id);
        return enemy?.data == victim && enemy.isAlive() && owner.kingdom != null && enemy.kingdom != null &&
            owner.kingdom.isEnemy(enemy.kingdom) ? enemy : null;
    }

    /// <summary>短时借用关系由玩法层提供，原有军队与同阵营关系仍然有效。</summary>
    internal static Func<Actor, Actor, bool> LinkedAlly;
    /// <summary>主线程接受有效敌情时通知随行者，沿用战术规划的刷新间隔。</summary>
    internal static Action<Actor> RallyCompanion;

    /// <summary>首攻者、接招者、目标、战果、动作与前后时点，供战斗实录核对。</summary>
    public static event Action<long, long, long, string, string, double, double> RelayStarted;

    /// <summary>只有真实战果能打开机会。接触回调里不立即施法。</summary>
    internal static void OfferOpening(Actor source, Actor target, string reason, float duration)
    {
        if (!TacticalCombatSettings.Enabled || target?.data == null || source?.data == null || target == source ||
            !target.isAlive() || !source.isAlive() || target.kingdom == null || source.kingdom == null || !source.kingdom.isEnemy(target.kingdom)) return;
        double now = CurrentTime;
        var slot = openings.GetOrCreateValue(target.data);
        if (!slot.Offer(source, reason, duration, now)) return;
        if (!threatened.TryGetValue(source.data, out var previous) || previous != target.data)
        {
            threatened.Remove(source.data);
            threatened.Add(source.data, target.data);
        }
    }

    /// <summary>从本人已经观察的局部敌情中选择破绽，沿用回手招式的时机、距离和正式受理。</summary>
    private static bool TryRelay(Actor actor, CombatActorRuntime runtime, double now)
    {
        if (now < runtime.NextRelay || runtime.ChoosingExchange || actor.attack_target is not Actor target ||
            actor.attack_timer > 0f || actor.under_forces || ActorActionControl.IsBusy(actor.id)) return false;
        runtime.NextRelay = now + .09d;
        if (target.data == null) return false;
        if (Attempt(target)) return true;
        int tested = 0;
        foreach (var observation in runtime.Observations.Values)
        {
            if (tested++ >= 8) break;
            if (observation.TargetObject is Actor seen && seen != target && seen.data?.id == observation.TargetId &&
                now - observation.LastObservedAt < .5d && Attempt(seen)) return true;
        }
        return false;

        bool Attempt(Actor enemy)
        {
            if (enemy.data == null || !openings.TryGetValue(enemy.data, out var slot) || !slot.Available(actor, now) ||
                actor.kingdom == null || actor.kingdom != slot.Source.kingdom && LinkedAlly?.Invoke(actor, slot.Source) != true ||
                !IsEligibleNearbyAlly(actor, slot.Source, 18f * 18f) || !slot.Source.isAlive() ||
                !CanObserveExchange(actor, enemy) || !PrefersTechniques(actor.GetExtend(), enemy) || !IsInsideSightChunks(actor, slot.Source)) return false;
            runtime.ChoosingExchange = true;
            try
            {
                if (!TryTimelyAction(actor, runtime, enemy, now, slot.Until, out var ability)) return false;
                slot.Consume(runtime, actor, enemy, ability, now);
                return true;
            }
            finally { runtime.ChoosingExchange = false; }
        }
    }
}
