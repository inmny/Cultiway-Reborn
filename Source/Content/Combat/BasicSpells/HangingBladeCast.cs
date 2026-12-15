using System.Linq;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>悬剑自上而下落向固定位置，剑尖实落后产生圆形冲击。</summary>
internal static class HangingBladeCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.HangingBlade", "element_root/iron",
        Cost, Range, ImpactRadius, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>基础法术编号、灵力消耗和点选距离。</summary>
    internal const string AbilityId = "basic.hanging_blade";
    internal const float Cost = 4f, Range = 3.5f;

    /// <summary>落地范围独立于剑身，聚势后按实际尺寸放大。</summary>
    internal const float ImpactRadius = 1.35f;

    /// <summary>空中测墙和护面使用剑身半长、半宽和高度。</summary>
    internal const float HalfSpan = .58f, HalfWidth = .18f, BladeHeight = 1.48f, ShoulderRatio = .68f;

    /// <summary>空中成形和自由落下的世界秒数。</summary>
    internal const float FallAt = .15f, FallFor = .34f;

    /// <summary>空地起坠高度和基础金伤。</summary>
    internal const float DropHeight = 3.55f, BaseDamage = 16f;

    /// <summary>付费前确认短刃覆盖的格子、射程和点选位置。</summary>
    /// <param name="source">实际施术人物。</param>
    /// <param name="target">本次固定点选和地块许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) =>
        source != null && target.Object == null && target.WorldScope?.IsValid() != false &&
        ((Vector2)target.Position - source.current_position).sqrMagnitude <= Range * Range &&
        HangingBladeContact.Allows(World.world, target.Position, target.WorldScope);
}
