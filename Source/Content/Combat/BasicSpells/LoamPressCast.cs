using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>两片泥在点选格错时翻落，合拢时只把原版裸砂换成裸土。</summary>
/// <param name="site">受理时确认过的目标格。</param>
/// <param name="scope">本次地块作用的许可。</param>
/// <param name="appearance">阵位可使用的巨相外观。</param>
internal static class LoamPressCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.LoamPress", "element_root/earth",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>能力登记和地块许可共用的编号。</summary>
    internal const string AbilityId = "basic.loam_press";

    /// <summary>一次施放的灵力代价和距离格心的上限。</summary>
    internal const float Cost = 3f, Range = 3.5f;

    /// <summary>第一片落稳、第二片合缝、实土露出和空收结束的世界秒数。</summary>
    internal const float FirstLanding = .30f, ContactTime = .44f, SettleTime = .52f, EmptyTime = .14f;

    /// <summary>支付前确认点到的是近处、获准改地的原版普通裸砂。</summary>
    /// <param name="source">准备施放的原版人物。</param>
    /// <param name="target">正式入口收到的点选与许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) => SelectTile(source, target) != null;

    /// <summary>只读点到的格子，用格心量起手距离。</summary>
    /// <param name="source">用当前位置量距离的施术者。</param>
    /// <param name="target">原版点选和改地许可。</param>
    private static WorldTile SelectTile(Actor source, in ActiveAbilityTarget target)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null) return null;
        Vector2Int pos = Vector2Int.FloorToInt(target.Position);
        WorldTile tile = World.world?.GetTile(pos.x, pos.y);
        Vector2 centre = (Vector2)pos + Actor.sprite_offset;
        return (centre - source.current_position).sqrMagnitude <= Range * Range &&
            CanPress(tile, target.WorldScope) ? tile : null;
    }

    /// <summary>确认本格是裸砂，并同时遵守原版地形保护和本次改地许可。</summary>
    /// <param name="tile">点选格的当前原版资料。</param>
    /// <param name="scope">本次地块作用的许可。</param>
    internal static bool CanPress(WorldTile tile, ConstructionWorldScope scope) =>
        tile != null && tile.main_type == TileLibrary.sand && tile.top_type == null &&
        tile.Type == TileLibrary.sand && !tile.isFrozen() && !tile.hasBuilding() &&
        MapAction.checkTileDamageGaiaCovenant(tile, pDamage: true) &&
        scope?.IsValid() != false && scope?.Allows(AbilityId, tile) != false;
}
