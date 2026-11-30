using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从指定建筑外侧顶出一块短石楔，接触建筑占地边缘时只结算一次。</summary>
internal static partial class StoneWedgeCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.StoneWedge", "element_root/earth",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>基础法术和实录使用的正式编号。</summary>
    internal const string AbilityId = "basic.stone_wedge";

    /// <summary>一次施放的灵力费用和点选距离。</summary>
    internal const float Cost = 6f, Range = 5f;

    /// <summary>石楔开始顶出、抵达建筑以及两种收势的世界秒数。</summary>
    internal const float RiseAt = .11f, HitAt = .25f, HitRecovery = .31f, EmptyRecovery = .23f;

    /// <summary>巨相命中后留出岩脊逐层回落的时间。</summary>
    internal const float GrandHitRecovery = .62f;

    /// <summary>石楔前沿实际接触的离地高度。</summary>
    internal const float ContactHeight = .41f;

    /// <summary>一次实际接触交给原版结算的基础伤害。</summary>
    internal const float Damage = 24f;

    /// <summary>在支付前确认点击格确实属于敌方建筑，且建筑外侧有可起楔的实地。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="order">点地入口交付的瞄准和地块许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget order) => TryLock(source, order, out _);
}
