using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在点选上方短暂展开折线水幕，下落至首个挡面或地面。</summary>
/// <param name="order">正式施放的点选、伤害倍率和地块许可。</param>
/// <param name="appearance">巨幕的外观大小和张开时间。</param>
/// <param name="targets">选择整阵只触敌一次时，共用的人物记录。</param>
/// <param name="curtainLane">悬空水冠向左、中、右错开的画面位置。</param>
internal static class CrossFallCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.CrossFall", "element_root/water",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanPlace(caster, target),
    };

    /// <summary>供统一基础法术入口登记的编号。</summary>
    internal const string AbilityId = "basic.cross_fall";

    /// <summary>灵力、点选距离和未受减伤的生命伤害。</summary>
    internal const float Cost = 5f, Range = 4.5f, BaseDamage = 14f;

    /// <summary>起势、下坠及触面后水沫的世界秒数。</summary>
    internal const float ReleaseAt = .17f, DropFor = .29f, RecoverFor = .25f;

    /// <summary>普通地面上方的起落差和高挡面上方留出的下落距离。</summary>
    internal const float DropHeight = 2.65f, WallClearance = .86f;

    /// <summary>支付前检查是否为射程内的点选，且折带在允许的格子内。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">正式点选和地块许可。</param>
    /// <returns>能建立本次施放。</returns>
    internal static bool CanPlace(Actor source, in ActiveAbilityTarget target) =>
        TryPlace(source, target.Position, target, out _, out _);

    /// <summary>使用统一的坐标检查起势与支付时的实际点位。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="aim">实际点选。</param>
    /// <param name="target">本次正式请求。</param>
    /// <param name="band">按施法来向建立的折带。</param>
    /// <param name="covered">折带实际覆盖的原版地块。</param>
    /// <returns>点选有效且全部覆盖格可用。</returns>
    private static bool TryPlace(Actor source, Vector2 aim, in ActiveAbilityTarget target,
        out CrossFallFootprint band, out List<(WorldTile Tile, Vector2 Point)> covered)
    {
        band = default;
        covered = null;
        MapBox map = World.world;
        if (map == null || source?.data == null || !source.isAlive() || target.Object != null ||
            !((aim - source.current_position).sqrMagnitude <= Range * Range) ||
            target.WorldScope?.IsValid() == false || !CrossFallFootprint.CanReceive(WallSparkContact.TileAt(map, aim)))
            return false;

        band = new CrossFallFootprint(source.current_position, aim, source.flip);
        covered = band.Capture(map);
        return Allows(covered, target.WorldScope);
    }

    /// <summary>检查折带是否仍完整落在允许使用的地图格子内。</summary>
    /// <param name="covered">本次实际覆盖格子。</param>
    /// <param name="scope">可选的地块许可。</param>
    /// <returns>每格都可使用。</returns>
    private static bool Allows(List<(WorldTile Tile, Vector2 Point)> covered, ConstructionWorldScope scope)
    {
        foreach (var cell in covered)
            if (cell.Tile == null || scope?.Allows(AbilityId, cell.Tile) == false) return false;
        return true;
    }
}
