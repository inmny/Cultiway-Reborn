using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>对点选位置附近的原版麦苗补一次生长时间。</summary>
/// <param name="order">正式点选入口给出的目标与任务许可。</param>
/// <param name="power">超过一倍时，将这一份生长量集中到离点选最近的麦苗。</param>
/// <param name="appearance">本阵位抽茎和翻叶的巨相进度。</param>
/// <param name="targets">同一阵内已确实促进过的麦苗。</param>
internal static class SproutPulseCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SproutPulse", "element_root/wood",
        4f, Range, Radius, ActiveAbilityTargetMode.Point)
;

    /// <summary>正式点选入口使用的能力编号。</summary>
    internal const string AbilityId = "basic.sprout_pulse";

    /// <summary>点选距离与作用半径，单位为地块。</summary>
    internal const float Range = 8f, Radius = 2f;

    /// <summary>受理后到实际催芽的世界秒数。</summary>
    internal const float PulseTime = .12f;

    /// <summary>本次交给原版更新的生长量占一个阶段的比例。</summary>
    internal const float GrowthFraction = .25f;

    internal static bool ApplyGrowth(Building crop, float fraction, out float gained)
    {
        Wheat wheat = crop.component_wheat;
        float before = crop.data.grow_time;
        int stage = wheat.getCurrentLevel();
        wheat.update(crop.asset.growth_time * fraction);
        gained = crop.data.grow_time - before;
        return gained > 0f || wheat.getCurrentLevel() > stage;
    }
}
