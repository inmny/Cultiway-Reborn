using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在点选位置降下一次水幕，只熄灭拍地当时获准作用的地块火。</summary>
/// <param name="order">正式施放入口提供的世界目标和任务边界。</param>
/// <param name="radiusScale">阵位真正覆盖的半径倍率。</param>
/// <param name="appearance">水幕体积和成形时间。</param>
/// <param name="nearestOnly">主阵位是否只扑灭距落点最近的一格火。</param>
internal static class DouseMistCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.douse_mist", "Cultiway.BasicSpell.DouseMist", "element_root/water",
        4f, Range, Radius, ActiveAbilityTargetMode.Point)
;

    /// <summary>人物到点选位置的最远距离，单位为地块。</summary>
    internal const float Range = 8f;

    /// <summary>从点选位置量到地块中心的最大距离。</summary>
    internal const float Radius = 2f;

    /// <summary>从水幕成形到拍地的世界秒数。</summary>
    internal const float DropTime = .24f;

    /// <summary>普通水幕拍地后的水花和短汽时长。</summary>
    internal const float AfterTime = .68f;
}
