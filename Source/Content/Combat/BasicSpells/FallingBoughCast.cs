using System.Linq;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>点地落下一根折枝，触地的一拍对圆内敌人结算一次木伤。</summary>
/// <param name="order">受理时交来的倍率、来源归属和世界边界。</param>
/// <param name="scale">本次折枝的落击半径倍率。</param>
/// <param name="appearance">枝身的巨相和成形速度。</param>
/// <param name="targets">同组落击已经碰到的敌人。</param>
internal static class FallingBoughCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FallingBough", "element_root/wood",
        Cost, Range, Radius,
ActiveAbilityTargetMode.Point)
;

    /// <summary>用于基础法术登记的编号。</summary>
    internal const string AbilityId = "basic.falling_bough";

    /// <summary>灵力消耗、射程与落击半径，距离以地块为单位。</summary>
    internal const float Cost = 5f, Range = 4f, Radius = 1.1f;

    /// <summary>从预告到起坠、触地的时点，以及触地后压碎、收尽的时长，单位为世界秒。</summary>
    internal const float FallAt = .15f, LandAt = .50f, CrushFor = .105f, ScatterFor = .39f;

    /// <summary>枝条起坠的离地高度、来向距离和触地时能碰到的脚点高度，单位为地块。</summary>
    internal const float StartHeight = 3.15f, StartDistance = 1.85f;
    internal const float GroundReach = .26f;

    /// <summary>进入常规防御结算的基础木伤。</summary>
    internal const float BaseDamage = 20f;
}
