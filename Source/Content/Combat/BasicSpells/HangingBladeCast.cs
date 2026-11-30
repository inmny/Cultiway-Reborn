using System.Linq;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>短铁剑从固定刃线上方直落，只在真正触地的一拍结算金伤。</summary>
/// <param name="order">正式点选、施放倍率和地块许可。</param>
/// <param name="appearance">阵位的外观大小和生长时间。</param>
/// <param name="targets">整阵只结算一次时共享的受术名单。</param>
/// <param name="gateFace">巨相阵位的刃面朝向。零为中阙，两翼分别向外倾。</param>
internal static class HangingBladeCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.HangingBlade", "element_root/iron",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>基础法术编号、灵力消耗和点选距离。</summary>
    internal const string AbilityId = "basic.hanging_blade";
    internal const float Cost = 4f, Range = 3.5f;

    /// <summary>接地线以东西展开，半长、半宽和剑身高度均以地块计。剑肩比刃口略收窄。</summary>
    internal const float HalfSpan = .58f, HalfWidth = .18f, BladeHeight = 1.48f, ShoulderRatio = .68f;

    /// <summary>空中成形、自由落下和收走余势的世界秒数。</summary>
    internal const float FallAt = .15f, FallFor = .34f, RecoverFor = .24f;

    /// <summary>空地起坠高度、贴地脚位上限和基础金伤。</summary>
    internal const float DropHeight = 3.55f, FootHeight = .15f, BaseDamage = 16f;

    /// <summary>付费前确认短刃覆盖的格子、射程和点选位置。</summary>
    /// <param name="source">实际施术人物。</param>
    /// <param name="target">本次固定点选和地块许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) =>
        source != null && target.Object == null && target.WorldScope?.IsValid() != false &&
        ((Vector2)target.Position - source.current_position).sqrMagnitude <= Range * Range &&
        HangingBladeContact.Allows(World.world, target.Position, target.WorldScope);
}
