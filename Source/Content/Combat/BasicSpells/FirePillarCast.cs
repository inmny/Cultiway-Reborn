using System.Linq;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>锁住一个地面小圈，只在火柱冲到最高的一拍结算火伤。</summary>
/// <param name="order">本次实际倍率和任务允许的地块。</param>
/// <param name="scale">地面作用半径倍率。</param>
/// <param name="heightScale">命中高度倍率。</param>
/// <param name="hold">达到峰值后保持柱身的时间。</param>
/// <param name="warningSeconds">地面预警时间。</param>
/// <param name="visualScale">柱身和火冠的外观倍率。</param>
/// <param name="visualGrowth">从起焰开始逐渐长大的时间。</param>
/// <param name="scorchOnHit">实际扣血后是否留下附身灼烧。</param>
internal static class FirePillarCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FirePillar", "element_root/fire",
        Cost, Range, Radius, ActiveAbilityTargetMode.Point);

    /// <summary>供基础法术入口和录制工具使用的编号。</summary>
    internal const string AbilityId = "basic.fire_pillar";

    /// <summary>支付灵力、实际点选距离、作用半径与峰值离地高度。</summary>
    internal const float Cost = 6f, Range = 5.5f, Radius = 1.25f, PeakHeight = 3f;

    /// <summary>预警、起焰到峰值，以及峰值后断焰与余烬收完的世界秒数。</summary>
    internal const float WarningTime = .25f, RiseTime = .12f, BreakAfter = .09f, FinishAfter = .69f;
}
