using Cultiway.Content.Combat;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>一口短冰息触到点选格后，只用原版规则冻结这一格。</summary>
/// <param name="order">点选目标和本次世界作用的许可。</param>
/// <param name="appearance">确认冻结后晶脊的外观倍率和长成时间。</param>
internal static class FrostSoilCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FrostSoil", "element_root/water",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>公共登记和地格许可共用的编号。</summary>
    internal const string AbilityId = "basic.frost_soil";

    /// <summary>一次施放的灵力代价和距格心的最大距离。</summary>
    internal const float Cost = 3f, Range = 3.5f;

    /// <summary>吸气、冰息下落、晶脊回落和空收的世界秒数。</summary>
    internal const float GatherTime = .14f, TravelTime = .24f, SettleTime = .50f, EmptyTime = .12f;

    /// <summary>付费前核对点选、距离、许可及可单独冻结的原版地表。</summary>
    /// <param name="source">准备出手的原版人物。</param>
    /// <param name="target">玩家点中的位置与本次世界许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null) return false;

        Vector2Int cell = Vector2Int.FloorToInt(target.Position);
        WorldTile tile = World.world?.GetTile(cell.x, cell.y);
        return InRange(source, CentreOf(cell)) && CanFreezeTile(tile, target.WorldScope);
    }

    /// <summary>只认可原版两种普通土及相配的普通草皮，并读出可自然解冻的原版冻层。</summary>
    /// <param name="tile">当前世界里待核对的原版地格。</param>
    internal static TopTileType FreezeSurface(WorldTile tile)
    {
        if (tile?.main_type is not { soil: true, ground: true, liquid: false, lava: false, block: false,
                can_be_frozen: true } ||
            tile.Type is not { ground: true, liquid: false, lava: false, block: false, fast_freeze: false } ||
            tile.hasBuilding() || !tile.canBeFrozen())
            return null;

        TopTileType grass, frozen;
        if (tile.main_type == TileLibrary.soil_low)
        {
            grass = TopTileLibrary.grass_low;
            frozen = TopTileLibrary.frozen_low;
        }
        else if (tile.main_type == TileLibrary.soil_high)
        {
            grass = TopTileLibrary.grass_high;
            frozen = TopTileLibrary.frozen_high;
        }
        else return null;

        if (tile.top_type != null && tile.top_type != grass) return null;

        return frozen is { ground: true, liquid: false, lava: false, block: false, fast_freeze: false,
                   can_be_unfrozen: true, forever_frozen: false } &&
               tile.main_type.freeze_to_id == frozen.id ? frozen : null;
    }

    /// <summary>读取任务仍有效且允许作用于这一格。</summary>
    /// <param name="tile">打算冻结的原版格。</param>
    /// <param name="scope">手动施放可留空的世界许可。</param>
    internal static bool CanFreezeTile(WorldTile tile, ConstructionWorldScope scope) =>
        Allowed(tile, scope) && FreezeSurface(tile) != null;

    private static bool Allowed(WorldTile tile, ConstructionWorldScope scope) =>
        tile != null && scope?.IsValid() != false && scope?.Allows(AbilityId, tile) != false;

    /// <summary>用格心测近距离，与点到格内哪一角无关。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="point">选中格的格心。</param>
    private static bool InRange(Actor source, Vector2 point) =>
        (point - source.current_position).sqrMagnitude <= Range * Range;

    /// <summary>把地图格号换成格心。</summary>
    /// <param name="position">原版格坐标。</param>
    private static Vector2 CentreOf(Vector2Int position) => (Vector2)position + Actor.sprite_offset;
}
