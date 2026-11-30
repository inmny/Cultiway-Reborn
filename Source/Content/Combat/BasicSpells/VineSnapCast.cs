using System.Linq;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>先标定脚前的一条地带，在藤梢甩直的一拍结算其中的敌人。</summary>
/// <param name="order">正式受理的目标、作用倍率与任务边界。</param>
/// <param name="spread">横向展开倍率。展开越宽，藤梢向前甩得越短。</param>
/// <param name="appearance">藤架的外观倍率和长成时间。</param>
internal static class VineSnapCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.vine_snap", "Cultiway.BasicSpell.VineSnap", "element_root/wood",
        5f, Range, 0f)
;

    /// <summary>正式瞄准距离，也是条带末端到施术者的距离，单位为地块。</summary>
    internal const float Range = 6f;

    /// <summary>条带起点、半宽和可触及的脚部高度，单位为地块。</summary>
    internal const float RootAt = .5f, HalfWidth = .9f, ReachHeight = .45f, StrikeTipHeight = .16f;

    /// <summary>预警、甩直、回卷和收尽的时长。回卷和收尽都从甩直起算。</summary>
    internal const float WarningTime = .24f, LashTime = .14f, RecoilAfter = .10f, FinishAfter = .40f;

    /// <summary>交给正式受击队列的基础木伤害。</summary>
    internal const float BaseDamage = 22f;
}
