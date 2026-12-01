using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Content.Components;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>短暂藏起自己，隐匿的实际作用由已有状态处理。</summary>
/// <param name="order">本次自身施放的作用倍率和任务范围。</param>
/// <param name="appearance">藏影巨相的大小与生长时间。</param>
internal static class VeilSelfCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.VeilSelf", "element_root/neg",
        Cost, 0f, 0f, ActiveAbilityTargetMode.Self)
    {
        Mobility = ActiveAbilityCastMobility.Mobile,
        Ready = CanStart,
        AiWeight = static (_, _) => 5,
        Role = BasicSpellRole.Guard,
    };

    /// <summary>登记编号、灵力费用和持续的世界秒数。</summary>
    internal const string AbilityId = "basic.veil_self";
    internal const float Cost = 5f, Duration = 2.4f;

    /// <summary>支付前检查人物及任意来源的现有隐匿。</summary>
    /// <param name="source">实际施术者。</param>
    internal static bool CanStart(Actor source) =>
        source?.data != null && source.isAlive() &&
        !CombatStatusEffects.TryGetActiveStatus(source, StatusEffects.Concealed, out _);

    internal static Entity ConcealSelf(Actor source, float scale)
    {
        Entity status = CombatStatusEffects.ApplyConfirmedStatus(source, StatusEffects.Concealed, Duration * scale,
            source, source.GetExtend().GetPowerLevel());
        if (status.IsNull) return status;
        status.RemoveComponent<StatusParticleState>();
        status.AddComponent(new VeilStatusAppearance());
        source.updateStats();
        return status;
    }
}
