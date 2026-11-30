using System.Linq;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>点选地面，警示后落下一颗混沌碎星，只在触地的一拍结算伤害。</summary>
/// <param name="order">正式施放入口提供的倍率和任务边界。</param>
/// <param name="radiusScale">落击圆的大小倍率。</param>
/// <param name="appearance">坠落星体的最终大小和增长时间。</param>
internal static partial class StarDropCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.star_drop", "Cultiway.BasicSpell.StarDrop", "element_root/entropy",
        7f, Range, Radius)
;

    /// <summary>瞄准距离和落击圆半径，单位为地块。</summary>
    internal const float Range = 12f, Radius = 2.2f;

    /// <summary>从受理到起坠、从起坠到触地，以及触地后的短闪和余屑时长。</summary>
    internal const float WarnFor = .24f, FallFor = .32f, FlashFor = .10f, SettleAfter = .37f;

    /// <summary>星体出现时的高度，以及地面冲击能够触及的脚点高度。</summary>
    internal const float StartHeight = 4.6f, GroundReach = .55f;

    /// <summary>交给通常的抗性和护盾处理的混沌伤害。</summary>
    internal const float BaseDamage = 25f;
}
