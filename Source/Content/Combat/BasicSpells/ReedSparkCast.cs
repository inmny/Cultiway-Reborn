using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从手边低送一簇火籽，只点着选中格里的一株原版植被。</summary>
/// <param name="order">本次点选和世界作用许可。</param>
/// <param name="appearance">火籽与确认点火后的巨相画法。</param>
internal static class ReedSparkCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ReedSpark", "element_root/fire",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>登记编号、灵力费用和最大点选距离。</summary>
    internal const string AbilityId = "basic.reed_spark";
    internal const float Cost = 3f, Range = 5f;

    /// <summary>原版植被着火时挂上的状态编号。</summary>
    internal const string Burning = "burning";

    /// <summary>供登记入口在支付前检查实际植被、距离、燃烧状态和路径。</summary>
    /// <param name="caster">原版施术人物。</param>
    /// <param name="target">地图点选和本次世界许可。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target)
    {
        if (caster?.data == null || !caster.isAlive() || target.Object != null ||
            target.WorldScope?.IsValid() == false || World.world is not { } map) return false;

        Vector2 point = target.Position;
        if (!((point - caster.current_position).sqrMagnitude <= Range * Range)) return false;
        Vector2Int selected = Vector2Int.FloorToInt(point);
        WorldTile tile = map.GetTile(selected.x, selected.y);
        if (IgnitablePlant(tile, target.WorldScope) == null) return false;

        Vector2 centre = tile.posV3;
        Vector3 hand = HandAt(caster, centre);
        return ((centre - caster.current_position).sqrMagnitude <= Range * Range) &&
               FirstWall(map, hand, centre, out _) == null;
    }

    /// <summary>只接受实际占据此格、能燃烧且没有挂上燃烧状态的活植被。</summary>
    /// <param name="tile">当前实际落点格。</param>
    /// <param name="scope">本次世界作用许可。</param>
    internal static Building IgnitablePlant(WorldTile tile, ConstructionWorldScope scope)
    {
        if (tile?.building is not { asset: { is_vegetation: true, city_building: false } } plant ||
            IsWall(tile) || !plant.isAlive() || !plant.isBurnable() || plant.hasStatus(Burning) ||
            scope?.Allows(AbilityId, tile) == false) return null;
        return plant;
    }

    /// <summary>按实际人物尺寸得到出手位置，限制平地上火籽的离地高度。</summary>
    /// <param name="caster">实际施术人物。</param>
    /// <param name="centre">目标格的原版中心。</param>
    internal static Vector3 HandAt(Actor caster, Vector2 centre)
    {
        Vector2 offset = centre - caster.current_position;
        Vector2 aim = offset.normalized;
        if (aim == Vector2.zero) aim = caster.flip ? Vector2.right : Vector2.left;
        Vector3 hand = SpatialActorPose.Hand(caster, aim, Mathf.Min(.26f, .12f + offset.magnitude * .25f));
        hand.z = caster.position_height + Mathf.Clamp(hand.z - caster.position_height, .32f, .62f);
        return hand;
    }

    /// <summary>依据原版挡面属性识别铁墙等封闭格。</summary>
    /// <param name="tile">地图上取得的原版格。</param>
    private static bool IsWall(WorldTile tile) =>
        tile.Type.block || tile.Type.wall || tile.top_type is { wall: true } or { block: true };

    /// <summary>找贴地路线撞到的第一面墙，包含擦到的格边和格角。</summary>
    /// <param name="map">这次施放所属的世界。</param>
    /// <param name="from">本段实际起点。</param>
    /// <param name="to">本段预计终点。</param>
    /// <param name="fraction">从本段起点到挡面所占的比例。</param>
    internal static WorldTile FirstWall(MapBox map, Vector2 from, Vector2 to, out float fraction)
    {
        Vector2 delta = to - from;
        float length = delta.magnitude;
        var ray = new Ray(from, delta);
        Vector2 low = Vector2.Min(from, to), high = Vector2.Max(from, to);
        WorldTile first = null;
        float nearest = length;
        for (int row = Mathf.CeilToInt(low.y) - 1; row <= Mathf.FloorToInt(high.y); row++)
        for (int column = Mathf.CeilToInt(low.x) - 1; column <= Mathf.FloorToInt(high.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (tile == null || !IsWall(tile)) continue;

            var bounds = new Bounds(new Vector3(column + .5f, row + .5f), Vector3.one);
            float distance = 0f;
            if (!bounds.Contains(from) && !bounds.IntersectRay(ray, out distance) || distance > nearest) continue;
            first = tile;
            nearest = distance;
        }

        fraction = length > 0f ? nearest / length : 0f;
        return first;
    }
}
