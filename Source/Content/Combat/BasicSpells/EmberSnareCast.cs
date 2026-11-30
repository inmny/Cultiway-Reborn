using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在点选的实地上放一撮伏烬，只在首个敌人踏入时翻焰一次。</summary>
/// <param name="order">正式施放给出的倍率、伤害归属和地块许可。</param>
/// <param name="appearance">炭床和翻焰的外观倍率与增长时间。</param>
/// <param name="radiusScale">捕捉贴地入圈者的实际半径倍率。</param>
/// <param name="targets">整组伏烬可共用的首次受击人物记录。</param>
internal static class EmberSnareCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.EmberSnare", "element_root/fire",
        Cost, Range, Radius,
ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanPlace(caster, target),
    };

    /// <summary>基础法术登记和实录使用的编号。</summary>
    internal const string AbilityId = "basic.ember_snare";

    /// <summary>灵力费用、点选距离和脚点触发半径。距离以地块计。</summary>
    internal const float Cost = 5f, Range = 3.5f, Radius = .72f;

    /// <summary>可触发的世界秒数及交给普通减伤的基础火伤。</summary>
    internal const float WaitFor = 1.20f, BaseDamage = 15f;

    /// <summary>支付前核对近处实地与本次任务许可。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">本次地面点选。</param>
    internal static bool CanPlace(Actor source, in ActiveAbilityTarget target) => CanPlaceAt(source, target.Position, target);

    /// <summary>点选必须在实际范围内，当前地皮也要允许放下伏烬。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="point">未吸附到格心的点选位置。</param>
    /// <param name="target">正式地面点选及其任务许可。</param>
    private static bool CanPlaceAt(Actor source, Vector2 point, in ActiveAbilityTarget target)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null ||
            !((point - source.current_position).sqrMagnitude <= Range * Range) ||
            target.WorldScope?.IsValid() == false) return false;
        WorldTile tile = TileAt(World.world, point);
        return HasGround(tile) && target.WorldScope?.Allows(AbilityId, tile) != false;
    }

    internal static bool AllowsGround(MapBox map, Vector2 point, in ActiveAbilityTarget target)
    {
        WorldTile tile = TileAt(map, point);
        return HasGround(tile) && target.WorldScope?.Allows(AbilityId, tile) != false;
    }

    /// <summary>实地须可站立，排除液体、墙、山体和仍存在的建筑。</summary>
    /// <param name="tile">原版地图地块。</param>
    private static bool HasGround(WorldTile tile) =>
        tile?.Type is { ground: true, liquid: false, lava: false, block: false, wall: false, mountains: false } &&
        tile.top_type?.wall != true && tile.building?.isAlive() != true;

    /// <summary>从实际地图坐标读取原版地块，地图外返回空。</summary>
    /// <param name="map">本次所属的世界。</param>
    /// <param name="point">平面脚点或落点。</param>
    private static WorldTile TileAt(MapBox map, Vector2 point) =>
        map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
}
