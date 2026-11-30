using System.Linq;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>点地预告一簇雹粒，整簇触地时只结算一次范围冰伤。</summary>
/// <param name="order">正式施放入口提供的倍率和任务边界。</param>
/// <param name="radiusScale">本阵位实际作用的范围倍率。</param>
/// <param name="appearance">本阵位的巨相尺寸及成形时间。</param>
/// <param name="sharedTargets">启用整阵去重时记录已作用的人物。</param>
internal static class HailFallCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.HailFall", "skill_modifiers/freeze",
        Cost, Range, Radius, ActiveAbilityTargetMode.Point)
;

    /// <summary>正式登记使用的法术编号。</summary>
    internal const string AbilityId = "basic.hail_fall";

    /// <summary>灵力消耗、射程和落击半径，距离以地块为单位。</summary>
    internal const float Cost = 6f, Range = 5f, Radius = 1.45f;

    /// <summary>首枚起坠、整簇触地、触地亮面退去和余粒收尽的时点，单位为世界秒。</summary>
    internal const float FallAt = .16f, LandAt = .48f;
    internal const float FlashFor = .10f, ScatterFor = .44f;

    /// <summary>经过通常抗性和护盾处理的基础冰伤。</summary>
    internal const float BaseDamage = 22f;

    /// <summary>只有未悬空、没有被抛起且脚下是坚实地面的人物在原雹落作用内。</summary>
    internal static bool HasGroundedFoot(Actor actor) =>
        !actor.isInAir() && !actor.under_forces && actor.position_height <= .0001f && !actor.isAffectedByLiquid() &&
        actor.current_tile?.Type.ground == true;
}
