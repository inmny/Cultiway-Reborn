using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>一次施放沿同一方向先后送出两枚木叶，每枚只在自己的第一个触点停下。</summary>
/// <param name="order">本次受理提供的攻击归属、倍率与地块许可。</param>
/// <param name="appearance">木叶折面的目标大小与展开时间。</param>
internal static partial class TwinLeafCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.TwinLeaf", "element_root/wood",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
;

    /// <summary>登记编号、一次施放的灵力、从脚下量到叶尖的最大距离和每叶基础木伤。</summary>
    internal const string AbilityId = "basic.twin_leaf";
    internal const float Cost = 4f, Range = 7.2f, BaseDamage = 12f;

    /// <summary>两次离手和回身时点，叶心离手位置、飞行速度及叶身大小。</summary>
    internal const float FirstRelease = .12f, SecondRelease = FirstRelease + .20f, RecoverAt = .45f;
    internal const float LaunchLead = .64f, Speed = 12f, HalfLength = .60f, Radius = .15f;
    internal const float FlightTime = (Range - LaunchLead - HalfLength) / Speed;
}
