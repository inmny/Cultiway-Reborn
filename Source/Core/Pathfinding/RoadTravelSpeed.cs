using System.Collections.Generic;

namespace Cultiway.Core.Pathfinding;

/// <summary>行走和寻路共用的地表道路速度。</summary>
internal static class RoadTravelSpeed
{
    /// <summary>土路的步行倍率。</summary>
    internal const float Dirt = 1.5f;
    /// <summary>砖石路的步行倍率。</summary>
    internal const float Brick = 1.65f;
    /// <summary>柏油路的步行倍率，也是预估最快道路线时使用的上限。</summary>
    internal const float Asphalt = 1.8f;
    /// <summary>资产初始化时登记可用于步行的路面，寻路线程只读取地格快照。</summary>
    private static readonly HashSet<TileTypeBase> surfaces = new();
    /// <summary>同时具有桥下航道的路面，供港口连通计算枚举。</summary>
    private static readonly HashSet<TopTileType> bridges = new();

    /// <summary>登记可供船只从下方通过的道路。</summary>
    /// <param name="surface">桥面地皮。</param>
    /// <param name="speed">与连接道路相同的通行倍率。</param>
    internal static void RegisterBridge(TopTileType surface, float speed)
    {
        Register(surface, speed);
        bridges.Add(surface);
    }

    /// <summary>必须仍有真实水面，普通道路不能通船。</summary>
    internal static bool Underpass(WorldTile tile) => tile?.top_type?.road == true &&
        tile.main_type?.ocean == true && bridges.Contains(tile.top_type);

    /// <summary>只遍历桥面，不逐格扫描整个世界。</summary>
    internal static IEnumerable<WorldTile> Underpasses()
    {
        foreach (var bridge in bridges)
        foreach (var tile in bridge.hashset)
            if (Underpass(tile)) yield return tile;
    }

    /// <summary>登记道路并把同一个速度写入地表资产。</summary>
    /// <param name="surface">地表资产。</param>
    /// <param name="speed">相对平地的步行倍率。</param>
    internal static void Register(TopTileType surface, float speed)
    {
        surface.walk_multiplier = speed;
        surfaces.Add(surface);
    }

    /// <summary>判断这块实际地表能否提供道路加速。</summary>
    /// <param name="surface">已经考虑过覆盖层的实际地表。</param>
    internal static bool IsRoad(TileTypeBase surface) => surface?.road == true && surfaces.Contains(surface);

    /// <summary>给移动速度缓存识别当前所在的道路等级。</summary>
    /// <param name="surface">单位脚下实际使用的地表。</param>
    internal static float SurfaceMultiplier(TileTypeBase surface) => IsRoad(surface) ? surface.walk_multiplier : 1f;

    /// <summary>只有使用地表速度的陆地单位参加道路加速。</summary>
    /// <param name="actor">行走的单位。</param>
    internal static bool CanUseRoads(Actor actor) => !actor.asset.ignore_tile_speed_multiplier &&
        !actor.asset.is_boat && !actor.isWaterCreature() && !actor.isInAir();

    /// <summary>补上尚未由原版计入的道路倍率。</summary>
    /// <param name="actor">正在计算速度的单位。</param>
    internal static float MovementModifier(Actor actor)
    {
        var surface = actor.current_tile?.Type;
        if (!IsRoad(surface) || !CanUseRoads(actor)) return 1f;
        bool applied = !string.IsNullOrEmpty(surface.ignore_walk_multiplier_if_tag) &&
                       !actor.stats.hasTag(surface.ignore_walk_multiplier_if_tag);
        return applied ? 1f : surface.walk_multiplier;
    }

    /// <summary>切换路面时立即更新步速，普通地面之间的移动继续使用原版缓存。</summary>
    /// <param name="actor">完成换格的单位。</param>
    /// <param name="previous">换格前的道路倍率。</param>
    internal static void RefreshAfterStep(Actor actor, float previous)
    {
        if (previous != SurfaceMultiplier(actor.current_tile?.Type) && actor.is_moving && CanUseRoads(actor))
            actor.precalcMovementSpeed(true);
    }
}
