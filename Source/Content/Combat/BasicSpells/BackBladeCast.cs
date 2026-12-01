using Cultiway.Core.Visuals.ActorActions;
using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>脚位不动，收肩后沿选点的反面打出一道短刃。刃面只认第一次接触。</summary>
/// <param name="order">正式受理时的选点、伤害倍率与世界许可。</param>
/// <param name="breadth">刃背展开的宽度比例，越宽时后伸越短。</param>
/// <param name="appearance">确认扣血后抖出的巨刃余形。</param>
/// <param name="markedEnemy">词条选中的活敌。点地施放时为零。</param>
internal static partial class BackBladeCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.BackBlade", "element_root/iron",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, _) => CanStart(caster),
        AlsoCheckDefaultAim = true,
    };

    /// <summary>基础法术编号、灵力成本、选点距离和普通金伤的基础值。</summary>
    internal const string AbilityId = "basic.back_blade";
    internal const float Cost = 4f, Range = 1.70f, BaseDamage = 20f;

    /// <summary>从收肩到出刃，以及出刃至最远处所用的世界秒数。</summary>
    internal const float ReleaseAt = .115f, Travel = .085f;

    /// <summary>第一次接触或挥空后，回正与余屑结束所用的世界秒数。</summary>
    internal const float Recovery = .115f, Fade = .215f;

    /// <summary>检查施术者能否原地收肩。</summary>
    /// <param name="source">当前准备出手的人物。</param>
    internal static bool CanStart(Actor source) => source?.isAlive() == true && IsSteady(source) &&
        !ActorActionControl.IsBusy(source.id);

    /// <summary>人物仍在原地能脚踏实地发力。</summary>
    /// <param name="source">实际施术者。</param>
    internal static bool IsSteady(Actor source) => !source.isInAir() && source.position_height <= .03f &&
        !source.under_forces && !source.isInsideSomething() && !source.isInMagnet();
}
