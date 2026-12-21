using System;
using Cultiway.Core.Combat;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Combat;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Libraries;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Skills;

/// <summary>把这次接触已发生的状态、资源变化和实际方向交给共用画法。</summary>
internal readonly struct ArtifactResultWriter(ArtifactAreaDrawing.Beat beat, Vector3 point, long target,
    Vector2 direction, Action<SpellEvent, Vector2> submit, SubWorldCombat.Fighter body,
    SubWorldCombat scene, SubWorldCombat.Fighter holder)
{
    /// <summary>把同一份实际状态结果交给画面和接续。</summary>
    internal void Status(StatusReceipt receipt, ArtifactResultMark mark)
    {
        if (!receipt.Changed) return;
        var result = receipt.ToSpellResult(point, direction, body: body);
        beat?.Report(result, mark);
        submit?.Invoke(result, direction);
    }

    /// <summary>结算状态后直接交接，返回实际结果供同一作用继续使用。</summary>
    internal void Status(Actor source, Actor recipient, StatusEffectAsset state, float seconds, ArtifactResultMark mark,
        string stat = null, float value = 0f) =>
        Status(Apply(recipient, state, seconds, source, stat, value), mark);

    /// <summary>成品只声明一次施加的状态。真实人物交还本人，替身在自身所在场地记录同一效果。</summary>
    internal StatusReceipt Apply(Actor actor, StatusEffectAsset state, float seconds, Actor source,
        string stat = null, float value = 0f)
    {
        if (actor != null) return CombatStatusEffects.ApplyStatusResult(actor, state, seconds, source, stat, value);
        string key = state == StatusEffects.Slow ? "slow" : state == StatusEffects.Daze ? "stagger" :
            state == StatusEffects.Imprisoned ? "bound" : state == StatusEffects.Weaken ? "weakness" : state.id;
        return ApplyLocal(key, seconds, 0);
    }

    internal StatusReceipt Pulse(Actor actor, StatusEffectAsset state, float seconds, float damage,
        Core.ElementComposition element, Actor source) => actor != null
        ? CombatStatusEffects.ApplyTickingStatusResult(actor, state, seconds, damage, element, source)
        : ApplyLocal(state == StatusEffects.Burn ? "burn" : "poison", seconds, damage);

    private StatusReceipt ApplyLocal(string key, float seconds, float damage)
    {
        if (body == null || !body.Alive || seconds <= 0 || body.Status(key)?.Until >= scene.Time + seconds) return default;
        body.Apply(key, scene.Time, seconds, damage);
        submit(SpellOperations.Applied(body, key, seconds), direction);
        return default;
    }

    internal float Drain(Actor actor, float requested)
    {
        if (actor != null) return CombatResourceEffects.DrainWakan(actor, requested);
        float amount = Mathf.Min(requested, body.Resource);
        body.Resource -= amount;
        return amount;
    }

    internal void ReturnWakan(Actor actor, float requested)
    {
        if (requested <= 0) return;
        float amount = requested;
        if (actor != null) amount = CombatResourceEffects.RestoreWakan(actor, requested);
        else holder.Resource += amount;
        if (holder != null)
        {
            if (amount > 0) submit(new SpellEvent(SpellEventKind.ResourceRestored, holder.Foot, holder.Id, amount,
                direction, from: point, recipientFoot: holder.Foot), direction);
        }
        else Report(SpellEventKind.ResourceRestored, amount, ArtifactResultMark.Return, Body(actor), recipient: actor.id);
    }

    internal void Reveal(Actor source, Actor recipient, int limit)
    {
        bool friendly = body?.Allied(holder) ?? CombatTargeting.MatchesDisposition(source, recipient,
            CombatTargeting.TargetDisposition.Friendly);
        if (!friendly && body != null && body.Clear("concealed", scene.Time))
            Report(SpellEventKind.StatusCleared, 1, ArtifactResultMark.Reveal);
        if (recipient == null)
        {
            if (limit > 0 && body.Clear(friendly ? "poison" : "boost", scene.Time))
                Report(SpellEventKind.StatusCleared, 1);
            return;
        }
        if (friendly) Status(CombatStatusEffects.CleanseResult(recipient, limit), ArtifactResultMark.Cleanse);
        else
        {
            Status(CombatStatusEffects.RemoveStatusResult(recipient, StatusEffects.Concealed), ArtifactResultMark.Reveal);
            Status(CombatStatusEffects.DispelResult(recipient, limit), ArtifactResultMark.Dispel);
        }
    }

    /// <summary>记录这次接触的实际数值。可指定被改变的人物、实际终点和转移起点。</summary>
    internal void Report(SpellEventKind kind, float value, ArtifactResultMark mark = ArtifactResultMark.Ordinary,
        Vector3? at = null, Vector3? from = null, long? recipient = null)
    {
        if (value <= 0f) return;
        if (body != null)
        {
            var receiver = recipient.HasValue && holder.Person?.id == recipient ? holder : body;
            submit?.Invoke(new SpellEvent(kind, receiver.Foot, receiver.Id, value, direction,
                from: from, recipientFoot: receiver.Foot), direction);
        }
        else beat?.Report(new SpellEvent(kind, at ?? point, recipient ?? target, value, direction, from: from), mark);
    }

    /// <summary>人物当前脉络中心，给离地资源和状态表现取点。</summary>
    internal static Vector3 Body(Actor actor) => SpatialActorPose.Foot(actor) + Vector3.forward * (SpatialActorPose.Height(actor) * .47f);
}
