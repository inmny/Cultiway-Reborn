using System;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>一次即时接触的场地、双方和实收回执。只在游戏线程分派期间使用。</summary>
/// <param name="effect">正在处理的触点或已确认结果。</param>
internal readonly struct SpellTouch(SpellEffectContext effect)
{
    /// <summary>所属施放。</summary>
    internal WorldSpellCast Cast => (WorldSpellCast)effect.World;
    /// <summary>本次接触。</summary>
    internal SpellEvent Result => effect.Result;
    /// <summary>实际持有者。</summary>
    internal Actor Owner => Cast.LocalCaster?.Person ?? Cast.Caster;
    /// <summary>本地身份只向本地场景查询。</summary>
    internal SpellOperations.Recipient Receiver => new(Cast, Result.Target);
    /// <summary>主图人物，仅供确实需要原版身体的动作。</summary>
    internal Actor Other => Receiver.Person;
    /// <summary>触点携带的投入，后招读取前一拍实收。</summary>
    internal int Amount => Mathf.RoundToInt(Result.Amount);
    /// <summary>首要受术者。</summary>
    internal bool First => Result.Target == effect.Part.Step.TargetId;
    /// <summary>首个触点对应的当场身体。</summary>
    internal SpellOperations.Recipient Primary => new(Cast, effect.Part.Step.TargetId);
    /// <summary>本人的场内身份。</summary>
    internal long Self => Cast.LocalCaster?.Id ?? Owner.id;

    /// <summary>回执携带真实落点，后续词条继续使用同一法体。</summary>
    /// <param name="kind">结果种类。</param>
    /// <param name="amount">实际改变。</param>
    /// <param name="self">结果是否落在施术者身上。</param>
    internal void Report(SpellEventKind kind, float amount = 1, bool self = false)
    {
        var point = self ? Cast.Foot : Result.Point;
        effect.Emit(new SpellEvent(kind, point, self ? Self : Result.Target, amount,
            Result.Direction, from: Result.From, recipientFoot: point));
    }

    /// <summary>只在当前场地查状态。</summary>
    /// <param name="status">状态编号。</param>
    internal bool Has(string status) => Receiver.Body?.Has(status, Cast.Now) ?? Other?.hasStatus(status) == true;

    /// <summary>由本场身体受击。盾吸收和实伤分别交付，不能以面板伤害回血。</summary>
    /// <param name="damage">本次投入。</param>
    /// <param name="element">本次伤害成分。</param>
    internal void Hurt(int damage, ElementComposition element)
    {
        var victim = Receiver;
        if (damage <= 0 || !victim.Alive || !Cast.Allows(Result.Point)) return;
        float lost;
        if (Cast.Local != null)
        {
            var hit = WorldSpellCast.ResolveLocal(Cast.Local, victim.Body, damage, element,
                Cast.LocalCaster.Power, victim.Foot, Cast.LocalCaster);
            if (hit.ShieldAbsorbed > 0) Report(Blocked, hit.ShieldAbsorbed);
            lost = hit.HealthLost;
        }
        else
        {
            int before = victim.Person.getHealth();
            using (DamageResolutionContext.Enter(DamageOrigin.Primary, immediateTarget: victim.Id))
                victim.Person.getHit(damage, true, AttackType.Other, Owner, false);
            lost = victim.Person.isRekt() ? before : before - Math.Max(0, victim.Person.getHealth());
        }
        if (lost > 0) Report(Damage, lost);
    }

    /// <summary>恢复交给场地已有的生命池。</summary>
    /// <param name="amount">最多可恢复的量。</param>
    /// <param name="self">是否回给施术者。</param>
    internal void Mend(int amount, bool self = false)
    {
        var person = self ? new SpellOperations.Recipient(Cast, Self) : Receiver;
        if (person.Alive) person.Restore(effect, amount, person.Foot);
    }

    /// <summary>持续状态由原版或本场身体持有，重复施加不算新的收益。</summary>
    /// <param name="key">原版状态编号。</param>
    /// <param name="seconds">持续时间。</param>
    /// <param name="self">是否施加给本人。</param>
    internal void Mark(string key, float seconds, bool self = false)
    {
        var recipient = self ? new SpellOperations.Recipient(Cast, Self) : Receiver;
        if (!recipient.Alive) return;
        if (recipient.Body != null)
        {
            if (recipient.Body.Has(key, Cast.Now)) return;
            var target = new SpellEvent(SpellEventKind.Actor, recipient.Foot, recipient.Id, direction: Result.Direction);
            SpellOperations.ApplyStatus(effect.WithResult(target), key, seconds);
        }
        else if (!recipient.Person.hasStatus(key) && recipient.Person.addStatusEffect(key, seconds))
        {
            var receipt = CombatStatusEffects.NativeApplication(recipient.Person, key);
            if (!receipt.Changed) return;
            if (recipient.Person.getStatusesDict().TryGetValue(key, out var status) && !status.is_finished)
                Persistence.NativeStatusTimers.Remember(recipient.Person, status);
            effect.Emit(new SpellEvent(StatusApplied, recipient.Foot, recipient.Id, receipt.Remaining, Result.Direction,
                from: Result.From, recipientFoot: recipient.Foot).WithStatus(receipt));
        }
    }

    /// <summary>移除真实状态，空解不交付结果。</summary>
    /// <param name="key">待解除的状态。</param>
    internal bool Clear(string key)
    {
        if (!Receiver.Alive || !Has(key)) return false;
        if (Cast.Local != null) return SpellOperations.Clear(effect, key, StatusCleared);
        var receipt = CombatStatusEffects.RemoveVanillaResult(Other, key);
        if (!receipt.Changed) return false;
        effect.EmitStatus(receipt, Receiver.Foot);
        return true;
    }

    /// <summary>按接触时的方向施力。</summary>
    /// <param name="force">水平推力。</param>
    /// <param name="height">离地高度。</param>
    internal void Push(float force, float height)
    {
        if (!Receiver.Alive) return;
        Vector2 v = Result.Direction * force;
        if (Receiver.Body != null) Receiver.Body.Push(Cast.Now, v, height, .35f);
        else Other.addForce(v.x, v.y, height);
    }
}

/// <summary>使用技能框架的事件、次数上限与词条编排即时动作。</summary>
internal static class ContactWords
{
    /// <summary>登记可组合的结果词条。结果来源由配方编译器核对。</summary>
    /// <param name="name">词条显示名。</param>
    /// <param name="on">触发条件。</param>
    /// <param name="emits">可能交付的结果。</param>
    /// <param name="run">本次动作。</param>
    /// <param name="repeat">默认每个实际命中的目标一次。</param>
    internal static SpellAffix Word(string name, SpellEventKind on, SpellEventKind emits,
        Action<SpellTouch> run, SpellRepeat repeat = SpellRepeat.OncePerTarget) =>
        new() { Traits = [name], AddEffects = [new EffectRule(on, e => run(new SpellTouch(e)), repeat, emits: emits)] };
}
