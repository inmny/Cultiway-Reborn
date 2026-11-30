using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把一片硬木芽尖沿侧弧送向瞄点，第一次实触后停止。</summary>
/// <param name="order">正式入口提供的施放归属、倍率和地图许可。</param>
/// <param name="appearance">离手后随弯路长出的木冠。</param>
/// <param name="targets">阵内已被其他木芽触及的目标。</param>
internal static partial class CurvedTwigCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.CurvedTwig", "element_root/wood",
        Cost, Range, 0f,
ActiveAbilityTargetMode.Point)
;

    /// <summary>用于基础法术登记的编号。</summary>
    internal const string AbilityId = "basic.curved_twig";

    /// <summary>灵力花费、最远瞄准距离和减伤前的普通木伤。</summary>
    internal const float Cost = 4f, Range = 3.4f, BaseDamage = 16f;

    /// <summary>蓄势、飞行、折断和落地收尾的世界秒数。</summary>
    internal const float ReleaseAt = .11f, FlightTime = .39f, BreakTime = .20f, LandTime = .16f;

    /// <summary>停止接触的原因。</summary>
    internal enum End
    {
        Flying,
        Enemy,
        Wall,
        Barrier,
        Land
    }
}
