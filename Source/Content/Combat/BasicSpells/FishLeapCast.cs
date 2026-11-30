using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从原版浅水蹬出，短跃到点选的岸边，并把整身控制交还给原人物。</summary>
/// <param name="order">点选的脚点和任务许可。</param>
/// <param name="speed">主位指定的飞行速度倍率。</param>
/// <param name="appearance">本次水唇的巨相及增长时长。</param>
/// <param name="returning">本段是否沿岸滑回浅水。</param>
internal static partial class FishLeapCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FishLeap", "element_root/water",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanReach(caster, target),
    };

    /// <summary>基础法术登记、地块许可和实录使用的编号。</summary>
    internal const string AbilityId = "basic.fish_leap";

    /// <summary>基础法术入口一次支付的灵力。</summary>
    internal const float Cost = 4f;

    /// <summary>从实际脚点到点选干岸的最远距离，单位为地块。</summary>
    internal const float Range = 2.25f;

    /// <summary>泳姿收身、跃起和贴岸回正的世界秒数，以及离水的最高高度。</summary>
    internal const float Windup = .10f, Flight = .31f, Recovery = .17f, Peak = .66f;

    /// <summary>滑回浅水时贴地行进，入水后多留一拍稳定泳姿。</summary>
    internal const float ReturnTravel = .34f, ReturnRecovery = .24f;
}
