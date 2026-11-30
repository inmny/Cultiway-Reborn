using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>送出贴地的短水团，碰到点选格时调用一次原版岩浆冷却。</summary>
/// <param name="order">正式点选提供的目标与世界许可。</param>
/// <param name="repeat">第一拍确认降温后是否在同一格补送一团水。</param>
/// <param name="appearance">本阵位的水脊和蒸汽外观。</param>
internal static class ChillLavaCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ChillLava", "element_root/water",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>正式登记与地块许可共用的能力编号。</summary>
    internal const string AbilityId = "basic.chill_lava";

    /// <summary>消耗的灵力与离目标格心的最远距离。</summary>
    internal const float Cost = 4f, Range = 4f;

    /// <summary>聚水、行进、成功退场和空收的世界秒数。</summary>
    internal const float GatherTime = .16f, TravelTime = .28f, SettleTime = .58f, GrandSettleTime = .88f, EmptyTime = .12f;

    /// <summary>支付前只接受近处有冷却余地的原版岩浆点选。</summary>
    /// <param name="source">准备施放的原版人物。</param>
    /// <param name="target">实际点选与世界许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null) return false;

        Vector2Int selected = Vector2Int.FloorToInt(target.Position);
        WorldTile tile = World.world?.GetTile(selected.x, selected.y);
        return CanCool(source, tile, target.WorldScope);
    }

    /// <summary>复用原版最低级的凝固条件，其余级别依原版冷却链退一级。</summary>
    /// <param name="source">用当前位置量距离的施术者。</param>
    /// <param name="tile">当前地图里的点选格。</param>
    /// <param name="scope">这次地块作用的许可。</param>
    private static bool CanCool(Actor source, WorldTile tile, ConstructionWorldScope scope) =>
        CanCoolTile(tile, scope) && ((Vector2)tile.posV3 - source.current_position).sqrMagnitude <= Range * Range;

    internal static bool CanCoolTile(WorldTile tile, ConstructionWorldScope scope)
    {
        if (!GeneralSettings.EnableSkillSystems || tile?.Type is not TileType type ||
            (type != TileLibrary.lava0 && type != TileLibrary.lava1 &&
             type != TileLibrary.lava2 && type != TileLibrary.lava3))
            return false;

        if (type == TileLibrary.lava0 && (WorldLawLibrary.world_law_forever_lava.isEnabled() ||
                                        WorldLawLibrary.world_law_gaias_covenant.isEnabled()))
            return false;

        return scope?.IsValid() != false && scope?.Allows(AbilityId, tile) != false;
    }
}
