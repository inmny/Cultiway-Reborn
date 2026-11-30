using System.Linq;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>锁住一个地面点，预警后在破土的一拍结算圆形范围。</summary>
/// <param name="order">本次瞄准的对象、作用倍率和任务边界。</param>
/// <param name="radiusScale">当前阵位的伤害范围倍率。</param>
/// <param name="appearance">岩层的外观大小和生长时间。</param>
/// <param name="targets">整阵只结算一次时共用的受击人物记录。</param>
internal static class EarthSpikeCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.earth_spike", "Cultiway.BasicSpell.EarthSpike", "element_root/earth",
        7f, Range, Radius)
;

    /// <summary>瞄准距离与实际伤害半径，单位为地块。</summary>
    internal const float Range = 12f, Radius = 2.5f;

    /// <summary>预警时长，以及破土后开始松裂和画面收完的时间。</summary>
    internal const float WarningTime = .36f, FractureAfter = .25f, SettleAfter = .85f;

    /// <summary>交给正常抗性及护盾处理的土伤害。</summary>
    internal const float BaseDamage = 26f;
}
