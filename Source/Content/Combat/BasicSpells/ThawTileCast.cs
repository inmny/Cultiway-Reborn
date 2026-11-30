using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从掌前送出一缕暖光，触地时解开点选格的原版冻结。</summary>
/// <param name="order">正式点选提供的目标和世界许可。</param>
/// <param name="appearance">暖翼的展开尺寸和增长时间。</param>
internal static class ThawTileCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ThawTile", "element_root/pos",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>登记和世界许可共用的编号。</summary>
    internal const string AbilityId = "basic.thaw_tile";

    /// <summary>一次施放的灵力代价和距格心的最大距离。</summary>
    internal const float Cost = 3f, Range = 3.5f;

    /// <summary>聚光、行进、湿边回落和空收的世界秒数。</summary>
    internal const float GatherTime = .18f, TravelTime = .27f, SettleTime = .46f, EmptyTime = .12f;

    /// <summary>付费前只接受近处一块可单格解冻的原版冻土。</summary>
    /// <param name="source">准备施放的原版人物。</param>
    /// <param name="target">实际点选与世界许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null) return false;

        Vector2Int selected = Vector2Int.FloorToInt(target.Position);
        WorldTile tile = World.world?.GetTile(selected.x, selected.y);
        return CanThaw(source, tile, target.WorldScope);
    }

    /// <summary>共同检查格心距离和许可。原版解冻刷新地表后才检查是否外扩，因此也查恢复后的地表。</summary>
    /// <param name="source">用当前位置量距离的施术者。</param>
    /// <param name="tile">当前世界里的原版格。</param>
    /// <param name="scope">本次地块作用的许可。</param>
    private static bool CanThaw(Actor source, WorldTile tile, ConstructionWorldScope scope) =>
        CanThawTile(tile, scope) && (CentreOf(tile.pos) - source.current_position).sqrMagnitude <= Range * Range;

    internal static bool CanThawTile(WorldTile tile, ConstructionWorldScope scope) =>
        tile?.main_type is { ground: true, liquid: false, lava: false } &&
        tile.Type is { ground: true, liquid: false, lava: false, fast_freeze: false } &&
        (tile.top_type ?? (TileTypeBase)tile.main_type) is
            { ground: true, liquid: false, lava: false, fast_freeze: false, forever_frozen: false } &&
        tile.canBeUnFrozen() &&
        scope?.IsValid() != false && scope?.Allows(AbilityId, tile) != false;

    /// <summary>从原版格号取格心，用于测距、接触和画层定位。</summary>
    /// <param name="position">原版地图格坐标。</param>
    private static Vector2 CentreOf(Vector2Int position) => (Vector2)position + Actor.sprite_offset;
}
