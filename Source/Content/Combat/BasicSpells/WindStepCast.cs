using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>引风步短暂接管原人物的站姿，沿地面移动到点选的位置。</summary>
internal static partial class WindStepCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.wind_step", "Cultiway.BasicSpell.WindStep", "skills/haste_blessing",
        4f, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanReach(caster, target, "basic.wind_step"),
    };

    /// <summary>从人物实际位置量出的最远点选距离，单位为地块。</summary>
    internal const float Range = 4f;

    /// <summary>蹬地前的收身、实际掠行和收步所需的世界秒数。</summary>
    internal const float Windup = .065f, Travel = .235f, Settle = .15f;
}
