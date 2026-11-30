using System.Linq;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Visuals;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在指定地面上方短聚一颗电珠，到时只结算一次脚边放电。</summary>
/// <param name="order">正式施放提供的伤害倍率和任务边界。</param>
/// <param name="radius">实际放电和地面预警共用的半径。</param>
/// <param name="appearance">悬珠外壳的大小与成形时长。</param>
internal static class SparkMineCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SparkMine", "artifact_atoms/thunder_pattern",
        Cost, Range, Radius, ActiveAbilityTargetMode.Point)
;

    /// <summary>登记和实录共用的编号。</summary>
    internal const string AbilityId = "basic.spark_mine";

    /// <summary>受理灵力、瞄准距离和伤害圆半径，距离以地块计。</summary>
    internal const float Cost = 6f, Range = 5f, Radius = 1.25f;

    /// <summary>聚电时间和放电后画面收净的时长，单位为世界秒。</summary>
    internal const float ChargeFor = .42f, FadeFor = .14f;

    /// <summary>普通雷伤量和贴地放电能够碰到的脚点高度。</summary>
    internal const float BaseDamage = 16f, GroundReach = .20f;
}
