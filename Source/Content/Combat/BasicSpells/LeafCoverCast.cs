using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在附近的一格普通裸低土上卷开短叶，触地时铺一层原版草皮。</summary>
/// <param name="site">起手时选中的唯一地格。</param>
/// <param name="scope">本次施放的改地许可。</param>
/// <param name="needsGrassEdge">这份卷叶是否要从施术者一侧的草边接力。</param>
/// <param name="appearance">阵位的外观倍率和连续生长时间。</param>
internal static class LeafCoverCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.LeafCover", "element_root/wood",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>能力登记和改地许可使用的同一个编号。</summary>
    internal const string AbilityId = "basic.leaf_cover";

    /// <summary>一次施放的灵力代价和距格心的上限。</summary>
    internal const float Cost = 3f, Range = 3.5f;

    /// <summary>初展、触地、落叶收尽与空收所用的世界秒数。</summary>
    internal const float UnfurlAt = .16f, ContactAt = .46f, SettleFor = .19f, FoldFor = .14f;

    /// <summary>付费前只读检查点选、距离、地面和改地许可。</summary>
    /// <param name="source">准备施放的原版人物。</param>
    /// <param name="target">正式入口收到的点选。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) => SelectTile(source, target) != null;

    /// <summary>取得鼠标点所在格，以人物到格心的距离判断够不够近。</summary>
    /// <param name="source">用当前位置量距离的人物。</param>
    /// <param name="target">原版点选和改地许可。</param>
    private static WorldTile SelectTile(Actor source, in ActiveAbilityTarget target)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null) return null;
        Vector2Int pos = Vector2Int.FloorToInt(target.Position);
        Vector2 centre = (Vector2)pos + Actor.sprite_offset;
        if ((centre - source.current_position).sqrMagnitude > Range * Range) return null;
        WorldTile tile = World.world?.GetTile(pos.x, pos.y);
        return CanCover(tile, target.WorldScope) ? tile : null;
    }

    /// <summary>只认普通裸低土，同时遵守原版地形保护和本次的改地许可。</summary>
    /// <param name="tile">点选格在这一拍的原版资料。</param>
    /// <param name="scope">本次施放的改地许可。</param>
    internal static bool CanCover(WorldTile tile, ConstructionWorldScope scope) =>
        tile != null && tile.main_type == TileLibrary.soil_low && tile.top_type == null &&
        tile.Type == TileLibrary.soil_low && !tile.isFrozen() && !tile.hasBuilding() &&
        tile.burned_stages == 0 && !tile.isOnFire() &&
        MapAction.checkTileDamageGaiaCovenant(tile, pDamage: true) &&
        (scope == null || scope.IsValid() && scope.Allows(AbilityId, tile));
}
