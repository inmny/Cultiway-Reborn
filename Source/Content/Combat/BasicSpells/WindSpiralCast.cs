using System.Linq;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>随施术者聚起一股短旋风，到点以实际脚下为中心结算一次。</summary>
/// <param name="order">正式施放提供的伤害倍率和任务许可。</param>
/// <param name="radiusScale">本阵位的真实作用范围倍率。</param>
/// <param name="appearance">巨相风卷的生长设定。</param>
/// <param name="targets">整阵只作用一次时共用的对象记录。</param>
internal static class WindSpiralCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.WindSpiral", "skills/purification_wave",
        Cost, 0f, Radius, ActiveAbilityTargetMode.Self)
    {
        Mobility = ActiveAbilityCastMobility.Mobile,
        AiWeight = BasicSpellDefinition.NearbyWeight(Radius),
    };

    /// <summary>技能栏使用的编号、灵力消耗和作用半径。</summary>
    internal const string AbilityId = "basic.wind_spiral";
    internal const float Cost = 6f, Radius = 1.85f;

    /// <summary>绘制与结算共用的起势时长。</summary>
    internal const float Windup = .26f;

    /// <summary>可触及的脚点高度差和基础风伤。</summary>
    internal const float HeightReach = .40f, BaseDamage = 20f;
}
