using System;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.SubWorlds.Runtime;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>指人操作声明要改变的状态或资源。布景读同一要求，接触时核对实际余量。</summary>
internal sealed class RecipientChange(string key, SpellEventKind kind, float amount, bool friendly)
{
    internal readonly bool Friendly = friendly;
    /// <summary>公开同一份操作参数给图鉴，保持战斗和说明使用同一个数值。</summary>
    internal (string Key, SpellEventKind Kind, float Amount, bool Friendly) Describe() => (key,kind,amount,Friendly);
    private Action<SpellEffectContext> native;

    internal static RecipientChange Clear(string status, SpellEventKind result = SpellEventKind.StatusCleared) =>
        new(status, result, 1f, true);
    internal static RecipientChange Apply(string status, float seconds, bool friend) =>
        new(status, SpellEventKind.StatusApplied, seconds, friend);
    internal static RecipientChange Restore(string resource, float value) =>
        new(resource, SpellEventKind.ResourceRestored, value, true);
    internal static RecipientChange Drain(string resource, float value) =>
        new(resource, SpellEventKind.ResourceDrained, value, false);

    internal EffectRule Rule(Action<SpellEffectContext> action)
    {
        native = action;
        return new EffectRule(SpellEventKind.Actor, Commit, SpellRepeat.OncePerPart, emits: kind);
    }

    internal static RecipientChange For(SpellRecipe recipe)
    {
        foreach (var effect in recipe.Effects)
            if (effect.Apply.Target is RecipientChange change) return change;
        return null;
    }

    internal void Prepare(SubWorldCombat.Fighter target)
    {
        if (kind is SpellEventKind.StatusCleared or SpellEventKind.Extinguished) target.Apply(key, 0, double.PositiveInfinity);
        if (kind is SpellEventKind.ResourceRestored or SpellEventKind.ResourceDrained) target.Reserves[key] = 50f;
    }

    private void Commit(SpellEffectContext context)
    {
        var cast = (WorldSpellCast)context.World;
        if (cast.Local == null)
        {
            native(context);
            return;
        }
        var hit = context.Result;
        var scene = cast.Local;
        if (scene.Find(hit.Target) is not { Alive: true } target || (cast.LocalCaster.Allied(target)) != Friendly) return;
        if (kind is SpellEventKind.StatusCleared or SpellEventKind.Extinguished)
        {
            SpellOperations.Clear(context, key, kind);
            return;
        }
        float actual = 0f;
        if (!cast.ConfirmEffect(context.Part, Change)) return;
        context.Emit(kind == SpellEventKind.StatusApplied ? SpellOperations.Applied(target, key, actual) :
            new SpellEvent(kind, hit.Point, hit.Target, actual, hit.Direction, SpellSubject.Actor, recipientFoot: target.Foot));

        bool Change()
        {
            switch (kind)
            {
                case SpellEventKind.StatusApplied:
                    target.Apply(key, scene.Time, amount);
                    actual = amount;
                    return true;
                default:
                    if (!target.Reserves.TryGetValue(key, out float before)) return false;
                    float delta = kind == SpellEventKind.ResourceRestored ? amount : -amount;
                    float after = Mathf.Clamp(before + delta, 0, 100);
                    if (after == before) return false;
                    target.Reserves[key] = after;
                    actual = Mathf.Abs(after - before);
                    return true;
            }
        }
    }
}
