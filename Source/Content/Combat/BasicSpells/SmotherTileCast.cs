using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>两侧土盖在点选格合压，只熄灭这次碰到的原版地块火。</summary>
/// <param name="order">正式点选提供的目标和世界许可。</param>
/// <param name="guardRekindle">首次熄火后是否等候一次复燃。</param>
/// <param name="appearance">阵位土盖的外观与生长时间。</param>
internal static class SmotherTileCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SmotherTile", "element_root/earth",
        3f, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>登记和世界许可共用的能力编号。</summary>
    internal const string AbilityId = "basic.smother_tile";

    /// <summary>施术者离目标格心的最远距离。</summary>
    internal const float Range = 3.5f;

    /// <summary>从拢土到合压触地的世界秒数。</summary>
    internal const float PressTime = .27f;

    /// <summary>支付前确认点到的是近处确实着火的干地格。</summary>
    /// <param name="source">准备施放的原版人物。</param>
    /// <param name="target">实际点选和本次世界许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null) return false;

        Vector2Int selected = Vector2Int.FloorToInt(target.Position);
        WorldTile tile = World.world?.GetTile(selected.x, selected.y);
        return CanPress(source, tile, target.WorldScope);
    }

    /// <summary>受理、守火和触地共用格心距离、地表和许可检查。</summary>
    /// <param name="source">用当前位置量距离的施术者。</param>
    /// <param name="tile">当前地图里的点选格。</param>
    /// <param name="scope">这次地块作用的许可。</param>
    private static bool CanReach(Actor source, WorldTile tile, ConstructionWorldScope scope) =>
        CanReachTile(tile, scope) && ((Vector2)tile.posV3 - source.current_position).sqrMagnitude <= Range * Range;

    private static bool CanReachTile(WorldTile tile, ConstructionWorldScope scope) =>
        tile?.main_type is { ground: true, liquid: false, lava: false } &&
        tile.Type is { ground: true, liquid: false, lava: false } &&
        scope?.IsValid() != false && scope?.Allows(AbilityId, tile) != false;

    /// <summary>只有仍可触及且有原版火的干地能被土盖压熄。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="tile">当前地图里的点选格。</param>
    /// <param name="scope">这次地块作用的许可。</param>
    internal static bool CanPress(Actor source, WorldTile tile, ConstructionWorldScope scope) =>
        CanReach(source, tile, scope) && (tile.isOnFire() || SkillV4.WorldInfluence.Burning(tile));

    internal static bool CanExtinguishTile(WorldTile tile, ConstructionWorldScope scope) =>
        CanReachTile(tile, scope) && (tile.isOnFire() || SkillV4.WorldInfluence.Burning(tile));
}
