using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>短暂接管原人物的脚点与高度，沿检查过的地面路线完成一次短跳。</summary>
/// <param name="order">正式施放入口给出的点选位置和任务许可。</param>
/// <param name="appearance">落岩外形的大小和增长时间。</param>
internal static partial class StoneHopCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.StoneHop", "element_root/earth",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanReach(caster, target),
    };

    /// <summary>正式编号，供地面许可及实录使用。</summary>
    internal const string AbilityId = "basic.stone_hop";

    /// <summary>由共用入口在受理时支付的灵力。</summary>
    internal const float Cost = 4f;

    /// <summary>从实际脚点量出的最短与最长距离，单位为地块。</summary>
    internal const float MinRange = 1f, Range = 2.8f;

    /// <summary>压身、受阻后垂直落下和落地回正所用的世界秒数。</summary>
    internal const float Windup = .11f, BlockedFall = .10f, Recovery = .23f;

    internal static float TimeFor(float distance) => Mathf.Lerp(.28f, .36f, Mathf.InverseLerp(MinRange, Range, distance));
    internal static float PeakFor(float distance) => Mathf.Lerp(.45f, .8f, Mathf.InverseLerp(MinRange, Range, distance));
}
