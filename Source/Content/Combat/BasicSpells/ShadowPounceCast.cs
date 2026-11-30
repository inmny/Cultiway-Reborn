using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在选定的地面蓄起薄影，合拢时只结算一次圆形范围。</summary>
/// <param name="order">本次施放的倍率、敌我关系和任务边界。</param>
/// <param name="targets">选用整阵去重时，共用已经受理的受击对象。</param>
/// <param name="scale">本次薄影占地的倍率。</param>
/// <param name="appearance">影片纵向外观的倍率和生长时长。</param>
internal static class ShadowPounceCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.shadow_pounce", "Cultiway.BasicSpell.ShadowPounce", "element_root/neg",
        6f, Range, Radius)
;

    /// <summary>选点距离与实际伤害半径，单位为地块。</summary>
    internal const float Range = 12f, Radius = 2.4f;

    /// <summary>薄影离地和合拢的预定时点，以及实际合拢后散开和回收的时长。</summary>
    internal const float RiseAt = .30f, CloseAt = .54f, PeelAfter = .07f, FadeAfter = .52f;

    /// <summary>交给普通抗性和护盾处理的单次阴伤害。</summary>
    internal const float BaseDamage = 24f;
}
