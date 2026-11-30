using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从树的当前原版贴图取枝边，并沿真实的短行程比较树、墙和其他挡物。</summary>
internal static class WindPruneContact
{
    /// <summary>刃尖的实际厚度，以及让挡面优先的接触误差。</summary>
    internal const float TipRadius = .065f;
    private const float Tie = .00001f;

    /// <summary>同一段行程的首个边界及接触结果。</summary>
    /// <param name="fraction">走过本段的比例。</param>
    /// <param name="point">实际触点及其离地高度。</param>
    /// <param name="outward">表面朝外的平面方向。</param>
    /// <param name="id">树、格子或障碍的编号。</param>
    /// <param name="tree">是否碰到点选的原株。</param>
    /// <param name="restricted">是否碰到许可边界。</param>
    internal readonly struct Touch(float fraction, Vector3 point, Vector2 outward, long id,
        bool tree = false, bool restricted = false)
    {
        /// <summary>走过本段的比例。</summary>
        internal readonly float Fraction = fraction;
        /// <summary>实际触点及其离地高度。</summary>
        internal readonly Vector3 Point = point;
        /// <summary>表面朝外的平面方向。</summary>
        internal readonly Vector2 Outward = outward;
        /// <summary>树、格子或障碍的编号。</summary>
        internal readonly long Id = id;
        /// <summary>原株接触和许可边界使用各自的结果。</summary>
        internal readonly bool Tree = tree, Restricted = restricted;
    }

    /// <summary>从树形取一段有效横截，低刃取下冠，走高的重刃取上冠。</summary>
    /// <param name="tree">原版正常状态的树。</param>
    /// <param name="high">是否瞄准上冠。</param>
    /// <param name="section">本帧测得的树截面。</param>
    internal static bool TryTreeSection(Building tree, bool high, out AbilityCapsule section) =>
        TrySection(tree, high ? .73f : .43f, .16f, .09f, out section);

    /// <summary>从当前原版图片的实色横截取边，换算支点、翻面、缩放和摇摆。</summary>
    /// <param name="building">当前图样所属的建筑。</param>
    /// <param name="up">在完整图片中由下向上的比例。</param>
    /// <param name="depth">截面从原版根位向前后的半深度。</param>
    /// <param name="thickness">有效横截面的半高度。</param>
    /// <param name="section">本帧测得的建筑横截。</param>
    private static bool TrySection(Building building, float up, float depth, float thickness,
        out AbilityCapsule section)
    {
        section = default;
        Sprite sprite = building.last_main_sprite ?? building.calculateMainSprite();
        if (sprite == null) return false;
        Vector3 position = building.cur_transform_position;
        float left = sprite.bounds.min.x, right = sprite.bounds.max.x;
        float height = Mathf.Lerp(sprite.bounds.min.y, sprite.bounds.max.y, up);
        Rect rect = sprite.rect;
        if (sprite.texture.isReadable)
        {
            int row = Mathf.Clamp(Mathf.FloorToInt(rect.height * up), 0, (int)rect.height - 1);
            int first = (int)rect.width, last = -1;
            for (int column = 0; column < (int)rect.width; column++)
            {
                if (sprite.texture.GetPixel((int)rect.x + column, (int)rect.y + row).a < .5f) continue;
                first = Mathf.Min(first, column);
                last = column;
            }
            if (last >= first)
            {
                left = (first - sprite.pivot.x) / sprite.pixelsPerUnit;
                right = (last + 1f - sprite.pivot.x) / sprite.pixelsPerUnit;
                height = (row + .5f - sprite.pivot.y) / sprite.pixelsPerUnit;
            }
        }
        Vector2 centre = new((left + right) * .5f, height);
        Vector3 scale = building.getCurrentScale();
        if (building.flip_x) scale.x = -scale.x;
        Vector3 offset = Quaternion.Euler(building.current_rotation) * Vector3.Scale(centre, scale);
        Vector3 middle = new(position.x + offset.x, position.y, Mathf.Max(.06f, offset.y));
        section = Box(middle, new Vector3(Mathf.Max(.04f, (right - left) * Mathf.Abs(scale.x) * .5f), depth, thickness));
        return true;
    }

    /// <summary>从已画出的上一点扫到下一点，实体挡面优先于同时碰到的原株。</summary>
    /// <param name="map">本次实际地图。</param>
    /// <param name="from">刃尖之前的世界位置。</param>
    /// <param name="to">刃尖下一位置。</param>
    /// <param name="section">原株本帧的实际横截。</param>
    /// <param name="tree">选中的原株。</param>
    /// <param name="scope">本次动态许可。</param>
    /// <param name="kingdom">施法归属。</param>
    /// <param name="source">施术者编号。</param>
    /// <param name="seen">供本帧的建筑扫掠去重。</param>
    internal static Touch First(MapBox map, Vector3 from, Vector3 to, AbilityCapsule section, Building tree,
        ConstructionWorldScope scope, Kingdom kingdom, long source, HashSet<Building> seen, float radius = TipRadius)
    {
        var start = new AbilityCapsule(0, from, from, radius, null);
        var end = new AbilityCapsule(0, to, to, radius, null);
        Bounds area = AbilityContactIndex.Swept(start, end);
        Vector2 back = ((Vector2)(from - to)).normalized;
        var best = new Touch(float.PositiveInfinity, default, default, 0);
        Consider(section, tree.id, selected: true);
        seen.Clear();
        for (int row = Mathf.CeilToInt(area.min.y) - 1; row <= Mathf.FloorToInt(area.max.y); row++)
        for (int column = Mathf.CeilToInt(area.min.x) - 1; column <= Mathf.FloorToInt(area.max.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            bool allowed = tile != null && scope?.Allows(WindPruneCast.AbilityId, tile) != false;
            if (!allowed || tile.Type is { block: true } or { wall: true } or { mountains: true } ||
                tile.top_type is { block: true } or { wall: true })
            {
                float x = column + .5f, y = row + .5f;
                float bottom = area.min.z - 1f, top = area.max.z + 1f;
                if (allowed)
                {
                    Vector2? height = tile.top_type?.wall == true
                        ? ConstructedAbilityService.BodyWallHeights?.Invoke(tile) : null;
                    float ground = HoppingCoalContact.GroundAt(new Vector2(x, y));
                    bottom = (height?.x ?? ground) - ground;
                    top = (height?.y ?? ground + Mathf.Max(tile.Type.block_height, tile.top_type?.block_height ?? 0f)) - ground;
                }
                if (top > bottom)
                    Consider(Box(new Vector3(x, y, (top + bottom) * .5f), new Vector3(.5f, .5f, (top - bottom) * .5f)),
                        tile?.tile_id ?? 0, restricted: !allowed);
            }

            Building building = tile?.building;
            if (building == null || building == tree || !building.isUsable() || !seen.Add(building)) continue;
            bool trunk = building.asset.building_type == BuildingType.Building_Tree;
            if (TrySection(building, trunk ? .27f : .32f, trunk ? .17f : .46f, trunk ? .22f : .55f, out var body))
                Consider(body, building.id);
        }

        if (ConstructedAbilityService.TryClipCrossBlades(start, end, kingdom, source, out float barrier, out Vector3 point) &&
            (barrier < best.Fraction || best.Tree && barrier <= best.Fraction + Tie))
            best = new Touch(barrier, point, back, 0);
        return best;

        /// <summary>对同一个真实盒面求首次接触，使用挡面上的点而非刃尖中心。</summary>
        /// <param name="box">挡物或原株的横截。</param>
        /// <param name="id">接触对象的编号。</param>
        /// <param name="selected">这个盒子是否属于原株。</param>
        /// <param name="restricted">这个盒子是否代表许可边界。</param>
        void Consider(AbilityCapsule box, long id, bool selected = false, bool restricted = false)
        {
            if (!AbilityPairSweep.Find(start, end, box, box, out float at, out _, out _) ||
                !(at < best.Fraction || best.Tree && at <= best.Fraction + Tie)) return;

            AbilityBoxContact.Distance(start, end, box, box, at, out Vector3 head, out Vector3 surface);
            Vector2 side = head - surface;
            best = new Touch(at, surface, side.sqrMagnitude > 1e-8f ? side.normalized : back, id, selected, restricted);
        }
    }

    /// <summary>构造供共用碰撞查询使用的有限厚度盒面。</summary>
    /// <param name="centre">盒面中心。</param>
    /// <param name="half">三个方向的半宽。</param>
    private static AbilityCapsule Box(Vector3 centre, Vector3 half) =>
        new(0, centre, centre, 0f, null, halfExtents: half);
}
