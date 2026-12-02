using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在起点短暂收身，整段路线复查通过后一次移到地面落点。</summary>
/// <param name="order">正式入口交付的点选位置和任务许可。</param>
/// <param name="appearance">折影在地面铺开和向上翻起的外观设置。</param>
internal static partial class VoidStepCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.VoidStep", "element_root/entropy",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanReach(caster, target),
    };

    /// <summary>能力、实录及地块许可使用同一编号。</summary>
    internal const string AbilityId = "basic.void_step";

    /// <summary>受理支付的灵力和从实际脚点量出的最远距离。</summary>
    internal const float Cost = 5f, Range = 2.5f;

    /// <summary>从收身到换脚点所用的世界秒数。</summary>
    internal const float Windup = .10f;

}
