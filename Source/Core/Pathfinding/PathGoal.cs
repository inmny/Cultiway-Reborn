namespace Cultiway.Core.Pathfinding;

/// <summary>用实际脚点检查落位。原版在起步时就可能提前发布下一格。</summary>
internal static class PathGoal
{
    internal static bool Reached(Actor actor, int tile, float range = 0f)
    {
        if (actor == null || (uint)tile >= (uint)(MapBox.width * MapBox.height)) return false;
        var position = actor.current_position;
        float x = tile % MapBox.width + .5f, y = tile / MapBox.width + .5f;
        if (range <= 0) return position.x >= x - .5f && position.x < x + .5f &&
                               position.y >= y - .5f && position.y < y + .5f;
        float dx = position.x - x, dy = position.y - y;
        return dx * dx + dy * dy <= range * range;
    }
}
