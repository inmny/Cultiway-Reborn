using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Effects;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在固定的小圈落一阵短雨，只在落地时为圈内友方恢复一次生命。</summary>
/// <param name="order">正式入口确认的阵营和任务边界。</param>
/// <param name="widthScale">按阵位确定的实际雨区大小。</param>
/// <param name="sharedTargets">整阵已经实际恢复过的人物。</param>
/// <param name="recoveryScale">当前阵位的回血倍率。</param>
/// <param name="appearance">当前阵位的巨相高度与成形速度。</param>
internal static partial class HealingRainCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.HealingRain", "skills/healing_light",
        Cost, Range, Radius,
ActiveAbilityTargetMode.Point)
    {
        Role = BasicSpellRole.Support    };

    /// <summary>供公共入口登记和实录识别的编号。</summary>
    internal const string AbilityId = "basic.healing_rain";

    /// <summary>受理时消耗的灵力、瞄准射程和落雨半径。</summary>
    internal const float Cost = 6f, Range = 5f, Radius = 1.8f;

    /// <summary>从起手到结算的时间，以及结算后雨丝散开和画面结束的时间。</summary>
    internal const float WindupTime = .30f;
    internal const float FinishAfter = .34f;

    /// <summary>单次恢复占生命上限的比例。</summary>
    internal const float HealRatio = .07f;
}
