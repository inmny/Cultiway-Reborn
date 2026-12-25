using System;
using System.Collections.Generic;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Systems.Logic;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using strings;

namespace Cultiway.Content.Crafting;

/// <summary>药材允许推演的深层作用。药性、作用时机和承载条件共用一份定义。</summary>
internal static class MedicinePrinciples
{
    /// <summary>作用的材料条件，逐份核对，不合并多份不达标的材料。</summary>
    private readonly struct Source(DoseAction action, EffectMoment moment, Func<MaterialLot, bool> accept)
    {
        internal readonly DoseAction Action = action;
        internal readonly EffectMoment Moment = moment;
        internal readonly Func<MaterialLot, bool> Accept = accept;
    }

    private static readonly Source[] sources =
    [
        new(DoseAction.Focus, EffectMoment.Attempt, m => m.Conductive && m.Activity >= .4f),
        new(DoseAction.Conserve, EffectMoment.Success, m => m.Supports(MaterialStructure.Absorbent) || m.Form == "Extract"),
        new(DoseAction.Anchor, EffectMoment.Failure, m => m.Supports(MaterialStructure.CrystalLattice) || m.Supports(MaterialStructure.MoonSilk)),
        new(DoseAction.Temper, EffectMoment.Timed, m => m.Supports(MaterialStructure.Grain) && m.Activity >= .5f),
        new(DoseAction.Wash, EffectMoment.Timed, m => m.Form == "Refined" && m.Activity >= .7f && m.Impurity < .2f),
        new(DoseAction.Mend, EffectMoment.Timed, m => ElixirProfile.Property(m, out _) == MedicineKind.Mind),
        new(DoseAction.Longevity, EffectMoment.Timed, m => m.Supports(MaterialStructure.Living) && m.Form == "Refined" && m.Activity >= .8f),
        new(DoseAction.Sustain, EffectMoment.Lethal, m => m.Form == "Refined" && ElixirProfile.Property(m, out _) == MedicineKind.Blood)
    ];

    /// <summary>同一原理最多一项。数量只改变预算，不复制永久收益。</summary>
    internal static IEnumerable<DosePart> Available(MaterialLot[] inputs)
    {
        foreach (var source in sources)
            foreach (var lot in inputs)
                if (lot.Units >= 20 && source.Accept(lot))
                {
                    yield return new DosePart { Action = source.Action, Moment = source.Moment, Share = 1, Count = 1 };
                    break;
                }
    }

    /// <summary>同一人物的长期改善由实际种类累计，改名、改方均不会重置。</summary>
    private static float Room(Actor actor, DoseAction action)
    {
        actor.data.get("Cultiway.Growth." + action, out float used, 0f);
        return Math.Max(0, (action switch
        {
            DoseAction.Temper => 120f, DoseAction.Wash => 1f, DoseAction.Longevity => 60f, _ => 0f
        }) - used);
    }

    /// <summary>本次是否有真实可用的受体。</summary>
    internal static bool Accepts(ActorExtend owner, DoseAction action) => action switch
    {
        DoseAction.Focus or DoseAction.Anchor or DoseAction.Conserve => owner.HasCultisys<Xian>(),
        DoseAction.Wash => owner.HasElementRoot() && Room(owner.Base, action) > 0,
        DoseAction.Temper => Room(owner.Base, action) > 0,
        DoseAction.Longevity => owner.Base.stats[S.lifespan] > 0 && Room(owner.Base, action) >= 1,
        DoseAction.Sustain => owner.Base.getMaxHealth() > 1,
        DoseAction.Mend => owner.TryGetComponent(out YuanshenRuntimeState soul) && soul.injury_locked_share > 0 ||
            Combat.CombatStatusEffects.HasStatus(owner.Base, StatusEffects.SoulTrauma),
        _ => false
    };

    /// <summary>真实修补或永久改变。洗练按现有分量改善灵根，没有灵根时仍要另行开灵。</summary>
    internal static float Apply(ActorExtend owner, DoseAction action, float amount)
    {
        if (!Accepts(owner, action) || !(amount > 0)) return 0;
        if (action == DoseAction.Mend)
        {
            float repaired = YuanshenMindRecoverySystem.Restore(owner, amount * 2);
            return repaired + Combat.CombatStatusEffects.RemoveStatus(owner.Base, StatusEffects.SoulTrauma, null, 1);
        }
        float room = Room(owner.Base, action);
        float change = Math.Min(room, action switch
        {
            DoseAction.Temper => amount * 2,
            DoseAction.Wash => amount * .0125f,
            DoseAction.Longevity => (float)Math.Floor(amount * 1.5f),
            _ => 0
        });
        if (!(change > 0)) return 0;
        if (action == DoseAction.Wash)
        {
            ref var root = ref owner.GetElementRoot();
            float[] values = new float[Cultiway.Const.ElementIndex.Count];
            float sum = 0;
            for (int i = 0; i < values.Length; i++) sum += values[i] = root[i];
            if (!(sum > 0)) return 0;
            for (int i = 0; i < values.Length; i++) values[i] *= 1 + change / sum;
            root = new ElementRoot(values);
            owner.MarkSemanticProfileDirty();
            owner.MarkCultiwayStatsDirty();
        }
        else if (!Combat.LivingEffects.Grow(owner, new Dictionary<string, float>
            { [action == DoseAction.Temper ? S.health : S.lifespan] = change }, 1)) return 0;
        string key = "Cultiway.Growth." + action;
        owner.Base.data.get(key, out float used, 0f);
        owner.Base.data.set(key, used + change);
        return change;
    }
}
