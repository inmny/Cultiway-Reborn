using System;
using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>向前送出一片厚冰，主叶飞到半程才沿裂缝分为两片。</summary>
/// <param name="order">正式入口传入的目标、倍率和任务边界。</param>
/// <param name="scale">阵位形体倍率，厚冰提早向更外侧裂开。</param>
/// <param name="appearance">巨相的冰脊高度和增长时间。</param>
/// <param name="guidedSide">有选敌的阵位用这一侧裂片对准目标，零表示沿点选方向发出主叶。</param>
internal static partial class SplitFrostCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SplitFrost", "element_root/water",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
;

    /// <summary>技能登记编号、灵力消耗和最大瞄准距离。</summary>
    internal const string AbilityId = "basic.split_frost";
    internal const float Cost = 5f, Range = 8f;

    /// <summary>离手时间、离手处和裂开处的冰叶中心距离。</summary>
    internal const float ReleaseAt = .18f, LaunchLead = .84f, SplitDistance = 3.94f;

    /// <summary>主叶及双片的飞行速度，以及原术的离轴角度。</summary>
    internal const float LeafSpeed = 9f, ShardSpeed = 10.5f, Spread = 13f;

    /// <summary>主叶的半长、半宽和首次触敌送入正常结算的基础冰伤。</summary>
    internal const float LeafHalf = .84f, LeafRadius = .45f, LeafDamage = 22f, ShardDamage = 15f;
}
