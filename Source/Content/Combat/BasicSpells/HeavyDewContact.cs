using Cultiway.Content.Skills;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用露团的扁厚边界扫过原版墙格和建筑占地，读取实际挡面。</summary>
internal sealed partial class HeavyDewCast
{
    /// <summary>成形水团的平面半宽、纵深和一半厚度，按地格计。</summary>
    private static readonly Vector3 Half = new(.52f, .24f, .24f);

    /// <summary>从共用地面读取当前坐标的高度。</summary>
    /// <param name="point">地面投影。</param>
    internal static float GroundAt(Vector2 point) => ConstructedAbilityService.BodyTerrain?.Sample(point.x, point.y) ?? 0f;

    /// <summary>把世界高度换成原版画面使用的离地高度。</summary>
    /// <param name="point">实际空间位置。</param>
    private static float Lift(Vector3 point) => point.z - GroundAt(point);

    /// <summary>墙和实心格按原版属性进入扫描。</summary>
    /// <param name="tile">要检查的原版格。</param>
    private static bool IsWall(WorldTile tile) => tile?.Type is { block: true } or { wall: true } or { mountains: true } ||
        tile?.top_type is { block: true } or { wall: true };

    /// <summary>原版把作物等也存作建筑，只让房屋类实体阻挡露团。</summary>
    /// <param name="building">格子上实际登记的物件。</param>
    private static bool IsStructure(Building building) => building?.isAlive() == true &&
        (building.asset.city_building || building.asset.building_type is BuildingType.Building_Civ or BuildingType.Building_None);

    /// <summary>比较本拍之前的第一处挡面，先遇到挡面时不再走触地结算。</summary>
    /// <param name="from">上拍水团底部。</param>
    /// <param name="to">这拍预定的底部。</param>
    /// <param name="point">实际挡面上的接触点。</param>
    /// <param name="obstacle">实际挡格，地图外为空。</param>
    private bool TryBlock(Vector3 from, Vector3 to, out Vector3 point, out WorldTile obstacle) =>
        TryObstruction(Map, order, from, to, Vector3.one, out point, out obstacle, out _);

    /// <summary>沿原来实际扁盒扫掠障碍并返回首触时点。</summary>
    internal static bool TryObstruction(MapBox map, in ActiveAbilityTarget order, Vector3 from, Vector3 to,
        Vector3 size, out Vector3 point, out WorldTile obstacle, out float earliest)
    {
        Vector3 half = Vector3.Scale(Half, size);
        var first = DewBody(from, half);
        var last = DewBody(to, half);
        Bounds area = AbilityContactIndex.Swept(first, last);
        Vector3 low = area.min, high = area.max;
        earliest = float.PositiveInfinity;
        point = default;
        obstacle = null;
        for (int row = Mathf.CeilToInt(low.y) - 1; row <= Mathf.FloorToInt(high.y); row++)
        for (int column = Mathf.CeilToInt(low.x) - 1; column <= Mathf.FloorToInt(high.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            bool boundary = tile == null || order.WorldScope?.Allows(AbilityId, tile) == false;
            Building building = tile?.building;
            bool wall = IsWall(tile);
            if (!boundary && !wall && !IsStructure(building)) continue;

            Vector2 cell = new(column + .5f, row + .5f);
            float bottom = GroundAt(cell);
            float top = bottom;
            if (boundary)
            {
                bottom = low.z - 1f;
                top = high.z + 1f;
            }
            else if (wall)
            {
                Vector2? wallHeights = ConstructedAbilityService.BodyWallHeights?.Invoke(tile);
                bottom = wallHeights?.x ?? bottom;
                top = wallHeights?.y ?? bottom + Mathf.Max(tile.Type.block_height, tile.top_type?.block_height ?? 0f);
            }
            else if (building.calculateMainSprite() is { } sprite)
            {
                top += sprite.bounds.max.y * building.asset.scale_base.y;
            }
            if (top <= bottom || top < low.z || bottom > high.z) continue;

            Vector3 centre = new(cell.x, cell.y, (bottom + top) * .5f);
            var box = new AbilityCapsule(0, centre, centre, 0f, null,
                halfExtents: new Vector3(.5f, .5f, (top - bottom) * .5f));
            if (!AbilityPairSweep.Find(first, last, box, box, out float fraction, out _, out _) ||
                fraction >= earliest) continue;

            earliest = fraction;
            obstacle = tile;
            AbilityBoxContact.Distance(first, last, box, box, fraction, out _, out point);
        }
        return earliest <= 1f;
    }

    /// <summary>用水团的底部定位共用扫掠所需的扁盒。</summary>
    /// <param name="bottom">本拍露团底部。</param>
    private static AbilityCapsule DewBody(Vector3 bottom, Vector3 half)
    {
        Vector3 centre = bottom + Vector3.forward * half.z;
        return new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: half);
    }
}
