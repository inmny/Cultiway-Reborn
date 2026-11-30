using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>将一片清光送到选定的腐化低土，触地时洗回原版草皮。</summary>
/// <param name="site">受理时选中的原版地格。</param>
/// <param name="scope">本次施放的改地许可。</param>
/// <param name="needsGrassEdge">是否必须从朝向施术者的草边接着清洗。</param>
/// <param name="appearance">只改变折光画法及成功后的收光时长。</param>
internal static class ClearCorruptionCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ClearCorruption", "element_root/pos",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>登记编号、灵力消耗和点选格心的最远距离。</summary>
    internal const string AbilityId = "basic.clear_corruption";
    internal const float Cost = 4f, Range = 3.6f;

    /// <summary>出手、触地、成功收光和空收所用的世界秒数。</summary>
    internal const float ReleaseAt = .13f, ContactAt = .37f, ClearFor = .33f, EmptyFor = .14f;

    /// <summary>付费前检查点选距离、原版腐化低土和改地许可。</summary>
    /// <param name="source">准备出手的原版人物。</param>
    /// <param name="target">地图点选及可选的任务边界。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) => SelectTile(source, target) != null;

    /// <summary>以地块中心量距，并固定本次作用的原版地格。</summary>
    /// <param name="source">用于量距的人物。</param>
    /// <param name="target">地图点选及改地许可。</param>
    private static WorldTile SelectTile(Actor source, in ActiveAbilityTarget target)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null) return null;
        Vector2Int cell = Vector2Int.FloorToInt(target.Position);
        Vector2 centre = (Vector2)cell + Actor.sprite_offset;
        if ((centre - source.current_position).sqrMagnitude > Range * Range) return null;

        WorldTile tile = World.world?.GetTile(cell.x, cell.y);
        return CanWash(tile, target.WorldScope) ? tile : null;
    }

    /// <summary>只接受原版低土上仍露出的腐化表层，检查冻火、建筑和改地许可。</summary>
    /// <param name="tile">待洗的原版地格。</param>
    /// <param name="scope">当前的实际世界许可。</param>
    private static bool CanWash(WorldTile tile, ConstructionWorldScope scope) =>
        tile != null && tile.main_type == TileLibrary.soil_low && tile.top_type == TopTileLibrary.corruption_low &&
        tile.Type == TopTileLibrary.corruption_low && !tile.isFrozen() && !tile.isOnFire() && !tile.hasBuilding() &&
        MapAction.checkTileDamageGaiaCovenant(tile, pDamage: true) &&
        scope?.IsValid() != false && scope?.Allows(AbilityId, tile) != false;
}
