using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在脚边翻出一片硬木鳞，只等第一支实际碰上它的普通箭。</summary>
/// <param name="root">木鳞铰边的地面点。</param>
/// <param name="forward">从施术者脚边指向落点的方向。</param>
/// <param name="scale">站稳后能长到的实体尺寸。</param>
/// <param name="appearance">本片木鳞的生长时长与曲线。</param>
internal static class BarkScaleCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.BarkScale", "element_root/wood",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        Mobility = ActiveAbilityCastMobility.Mobile,
        AimRule = (caster, target) => CanPlace(caster, target),
    };

    /// <summary>集中登记用的能力编号。</summary>
    internal const string AbilityId = "basic.bark_scale";

    /// <summary>灵力消耗、最远及最近的点选距离。</summary>
    internal const float Cost = 4f, Range = 3f;
    private const float MinimumRange = .75f;

    /// <summary>翻起、站立至到期、收势完毕所需的世界秒数。</summary>
    internal const float Rise = .14f, Lifetime = 1.05f, Fold = .27f, Break = .38f;

    /// <summary>只允许点选脚边距离内的可用干地。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">点选位置及世界许可。</param>
    internal static bool CanPlace(Actor source, in ActiveAbilityTarget target)
    {
        if (source == null || target.WorldScope?.IsValid() == false) return false;
        Vector2 point = target.Position;
        return InRange(point - source.current_position) && IsDryPlot(point, target.WorldScope);
    }

    internal static bool InRange(Vector2 offset) =>
        offset.sqrMagnitude >= MinimumRange * MinimumRange && offset.sqrMagnitude <= Range * Range;

    internal static bool IsDryPlot(Vector2 point, ConstructionWorldScope scope)
    {
        WorldTile tile = World.world?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile?.Type is { ground: true, block: false, liquid: false } &&
               scope?.Allows(AbilityId, tile) != false;
    }
}
