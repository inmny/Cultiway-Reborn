using Cultiway.Content.Skills;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从点击格的建筑占地中选一面，沿原版格边界核对真实挡点。</summary>
internal sealed partial class StoneWedgeCast
{
    /// <summary>石脚退离建筑边缘的距离，以及楔身最大半宽。</summary>
    internal const float Setback = .76f, HalfWidth = .28f;

    /// <summary>占地格可以朝向的四个原版格邻面。</summary>
    private static readonly Vector2Int[] Neighbours =
        [Vector2Int.left, Vector2Int.right, Vector2Int.down, Vector2Int.up];

    /// <summary>同一座建筑的固定身份、占地格以及石楔从地面顶向外沿的方向。</summary>
    /// <param name="building">点击时的原版建筑对象。</param>
    /// <param name="cell">实际参与接触的一格占地。</param>
    /// <param name="root">石楔脚下的实地点。</param>
    /// <param name="contact">建筑占地外沿的真实触点。</param>
    /// <param name="forward">石楔从根部顶向建筑的方向。</param>
    internal readonly struct Site(Building building, WorldTile cell, Vector2 root, Vector2 contact, Vector2 forward)
    {
        /// <summary>锁定时的建筑对象、编号和接触格。</summary>
        internal readonly Building Building = building;
        internal readonly long Id = building.id;
        internal readonly WorldTile Cell = cell;

        /// <summary>相邻实地、建筑外沿和从脚下顶向建筑的方向。</summary>
        internal readonly Vector2 Root = root, Contact = contact, Forward = forward;
    }

    /// <summary>先认点击格的建筑，再从面向施术者的外沿中选择最贴近点击的合法边缘。</summary>
    /// <param name="source">实际施术者，敌我以本人当前阵营为准。</param>
    /// <param name="order">原版地面选点与任务许可。</param>
    /// <param name="site">选中的真实建筑边沿和相邻石脚。</param>
    internal static bool TryLock(Actor source, in ActiveAbilityTarget order, out Site site)
    {
        site = default;
        MapBox map = World.world;
        if (map == null || source?.data == null || !source.isAlive() || order.Object != null ||
            order.WorldScope?.IsValid() == false) return false;

        Vector2 foot = source.current_position, aim = order.Position;
        if (!((foot - aim).sqrMagnitude <= Range * Range)) return false;
        WorldTile clicked = TileAt(map, aim);
        Building building = clicked?.building;
        if (!CanStrike(source.kingdom, building) || !Allows(clicked, order.WorldScope)) return false;

        float best = float.PositiveInfinity;
        foreach (WorldTile cell in building.tiles)
        {
            if (!ReferenceEquals(cell.building, building) || !Allows(cell, order.WorldScope)) continue;
            Vector2 centre = new(cell.pos.x + .5f, cell.pos.y + .5f);
            foreach (Vector2Int neighbour in Neighbours)
            {
                Vector2 outward = neighbour;
                Vector2 across = new(-outward.y, outward.x);
                Vector2 face = centre + outward * .5f;
                if (Vector2.Dot(foot - face, outward) <= .04f) continue;
                WorldTile adjacent = map.GetTile(cell.pos.x + neighbour.x, cell.pos.y + neighbour.y);
                if (!CanRoot(adjacent, order.WorldScope)) continue;

                Vector2 contact = face + across * Mathf.Clamp(Vector2.Dot(aim - face, across), -.20f, .20f);
                float distance = (foot - contact).sqrMagnitude;
                float score = (aim - contact).sqrMagnitude + distance * .01f;
                if (distance > Range * Range || score >= best) continue;
                best = score;
                site = new Site(building, cell, contact + outward * Setback, contact, -outward);
            }
        }
        return site.Building != null;
    }

    /// <summary>只认当前可受击的敌方结构。篝火倒塌会牵连城墙，因此不作为目标。</summary>
    /// <param name="kingdom">来源当前的真实阵营。</param>
    /// <param name="building">点击格或原锁定格里的建筑。</param>
    internal static bool CanStrike(Kingdom kingdom, Building building)
    {
        if (kingdom == null || building?.data == null || building.kingdom == null || building.asset.flora ||
            building.asset.type == "type_bonfire" ||
            !building.isUsable() || !building.hasHealth() || !building.isAnimationState(BuildingAnimationState.Normal))
            return false;
        Kingdom owner = building.kingdom;
        return owner != kingdom && !Alliance.isSame(kingdom.getAlliance(), owner.getAlliance()) && kingdom.isEnemy(owner);
    }

    /// <summary>检查到达起楔点的通路，再检查楔身到目标边缘的短段。</summary>
    /// <param name="foot">施术者此刻的真实脚位。</param>
    /// <param name="stop">最先接触的挡面。</param>
    /// <param name="footing">挡面前可用于局部收势的实地。</param>
    private bool TryObstruction(Vector2 foot, out Vector2 stop, out Vector2 footing) =>
        TryObstruction(Source, site, order.WorldScope, foot, out stop, out footing);

    internal static bool TryObstruction(Actor source, in Site site, ConstructionWorldScope scope, Vector2 foot,
        out Vector2 stop, out Vector2 footing)
    {
        if (FirstBlock(source, site.Building, scope, AtHeight(foot, .08f), AtHeight(site.Root, .08f), null, .04f,
                out Vector3 block, out float fraction))
        {
            stop = block;
            Vector2 span = site.Root - foot;
            footing = Vector2.Lerp(foot, site.Root, fraction - .38f / Mathf.Max(.38f, span.magnitude));
            return true;
        }

        footing = site.Root;
        if (!CanRoot(TileAt(World.world, site.Root), scope))
        {
            stop = site.Root;
            footing = foot;
            return true;
        }
        bool blocked = FirstBlock(source, site.Building, scope, AtHeight(site.Root, .08f),
            AtHeight(site.Contact, ContactHeight), site.Cell, HalfWidth, out block, out _);
        stop = block;
        return blocked;
    }

    internal static Vector3 AtHeight(Vector2 point, float height) => new(point.x, point.y, height);

    internal static bool FirstBlock(Actor source, Building target, ConstructionWorldScope scope, Vector3 start,
        Vector3 end, WorldTile contactCell, float radius, out Vector3 stop, out float fraction)
    {
        var before = new AbilityCapsule(0, start, start, radius, null);
        var after = new AbilityCapsule(0, end, end, radius, null);
        Bounds swept = AbilityContactIndex.Swept(before, after);
        Vector3 low = swept.min, high = swept.max;
        fraction = float.PositiveInfinity;
        stop = end;
        for (int row = Mathf.CeilToInt(low.y) - 1; row <= Mathf.FloorToInt(high.y); row++)
        for (int column = Mathf.CeilToInt(low.x) - 1; column <= Mathf.FloorToInt(high.x); column++)
        {
            WorldTile tile = World.world.GetTile(column, row);
            if (Allows(tile, scope) && !HardGround(tile) &&
                (tile.building?.isAlive() != true ||
                 tile == contactCell && ReferenceEquals(tile.building, target))) continue;
            Vector3 centre = new(column + .5f, row + .5f, .5f);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: Vector3.one * .5f);
            if (!AbilityPairSweep.Find(before, after, cell, cell, out float at, out Vector3 surface, out _) ||
                at >= fraction) continue;
            fraction = at;
            stop = surface;
        }
        if (ConstructedAbilityService.TryClipSweepRay(start, end, source.kingdom, source.id, out float barrierAt) &&
            barrierAt < fraction)
        {
            fraction = barrierAt;
            stop = Vector3.Lerp(start, end, barrierAt);
        }
        return !float.IsPositiveInfinity(fraction);
    }

    /// <summary>石脚需要能行走、未被建筑占用且有任务许可的实地。</summary>
    /// <param name="tile">准备起楔的原版格。</param>
    /// <param name="scope">可选的任务许可。</param>
    private static bool CanRoot(WorldTile tile, ConstructionWorldScope scope) =>
        Allows(tile, scope) && !HardGround(tile) &&
        tile.Type is { ground: true, liquid: false, lava: false, damage_units: false, walk_multiplier: > 0f } &&
        tile.building?.isAlive() != true;

    /// <summary>原版墙、山和阻挡地表都会截断石楔。</summary>
    /// <param name="tile">通路经过的原版格。</param>
    private static bool HardGround(WorldTile tile) =>
        tile.Type is { block: true } or { wall: true } or { mountains: true } ||
        tile.top_type is { block: true } or { wall: true };

    /// <summary>查地块是否存在且允许本次施放。</summary>
    /// <param name="tile">需要检查的原版格。</param>
    /// <param name="scope">可选的任务许可。</param>
    private static bool Allows(WorldTile tile, ConstructionWorldScope scope) =>
        tile != null && scope?.Allows(AbilityId, tile) != false;

    /// <summary>按点地入口的世界坐标读取原版格。</summary>
    /// <param name="map">施放所在世界。</param>
    /// <param name="point">世界平面坐标。</param>
    private static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
}
