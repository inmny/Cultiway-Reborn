using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>沿原版浅水裁出短浪和推力能够经过的地格。</summary>
/// <param name="map">施放所属的原版地图。</param>
/// <param name="scope">本次实际可用的地块许可。</param>
internal sealed class SwimSlapPath(MapBox map, ConstructionWorldScope scope, Core.SubWorlds.Runtime.SubWorldCombat local = null)
{
    /// <summary>留在边界水侧的最小距离，避免浮点取整时落入岸格。</summary>
    private const float BankGap = .012f;

    /// <summary>从地图坐标取包含该点的原版地格。</summary>
    /// <param name="point">实际地图坐标。</param>
    internal WorldTile TileAt(Vector2 point) => map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>识别有液体的原版浅水，岩壁和覆盖在水上的墙也会拦住。</summary>
    /// <param name="tile">要检查的地格。</param>
    internal static bool IsShallow(WorldTile tile) => tile?.main_type == TileLibrary.shallow_waters &&
        tile.Type is { liquid: true, lava: false } && !IsWall(tile);

    /// <summary>同时核对原版底格和覆盖物的真实阻挡属性。</summary>
    /// <param name="tile">要检查的地格。</param>
    private static bool IsWall(WorldTile tile) =>
        tile.Type is { wall: true } or { block: true } or { mountains: true } ||
        tile.top_type is { wall: true } or { block: true };

    /// <summary>确认点仍属于可以作用的浅水。</summary>
    /// <param name="point">要检查的地图点。</param>
    internal bool ShallowAt(Vector2 point) => local?.Wet(Vector2Int.FloorToInt(point)) ?? IsShallow(TileAt(point));
    internal bool AllowsWater(Vector2 point) => local?.Wet(Vector2Int.FloorToInt(point)) ?? IsOpen(TileAt(point), true);

    /// <summary>在第一格不可用的地块之前停住，完整检查斜向线段经过的地格。</summary>
    /// <param name="from">当前已确认的位置。</param>
    /// <param name="to">本段计划到达的位置。</param>
    /// <param name="waterOnly">浪和人物推移只走浅水，施术者到取水点只检查实体墙。</param>
    internal Vector2 Limit(Vector2 from, Vector2 to, bool waterOnly = true)
    {
        if (local != null)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(from, to) * 6));
            for (int i = 1; i <= steps; i++)
            {
                var cell = Vector2Int.FloorToInt(Vector2.Lerp(from, to, (float)i / steps));
                if (local.Wall(cell) || waterOnly && !local.Wet(cell)) return Vector2.Lerp(from, to, (float)(i - 1) / steps);
            }
            return to;
        }
        if (!IsOpen(TileAt(from), waterOnly)) return from;
        Vector2 delta = to - from;
        float nearest = 1f;
        int right = Mathf.FloorToInt(Mathf.Max(from.x, to.x)), top = Mathf.FloorToInt(Mathf.Max(from.y, to.y));
        for (int row = Mathf.FloorToInt(Mathf.Min(from.y, to.y)); row <= top; row++)
        for (int column = Mathf.FloorToInt(Mathf.Min(from.x, to.x)); column <= right; column++)
        {
            float enter = 0f, leave = nearest;
            if (!Clip(from.x, delta.x, column, ref enter, ref leave) ||
                !Clip(from.y, delta.y, row, ref enter, ref leave) || leave <= 0f || enter >= nearest) continue;
            if (!IsOpen(map?.GetTile(column, row), waterOnly)) nearest = enter;
        }
        if (nearest == 1f && IsOpen(TileAt(to), waterOnly)) return to;
        return from + delta * Mathf.Max(0f, nearest - BankGap / Mathf.Max(BankGap, delta.magnitude));
    }

    /// <summary>判断当前模式下这一格能否通过。</summary>
    /// <param name="tile">路径经过的原版地格。</param>
    /// <param name="waterOnly">是否需要有许可的浅水。</param>
    private bool IsOpen(WorldTile tile, bool waterOnly) => waterOnly
        ? IsShallow(tile) && scope?.Allows(SwimSlapCast.AbilityId, tile) != false
        : tile != null && !IsWall(tile);

    /// <summary>计算线段在这一轴上进入和离开地格的比例。</summary>
    /// <param name="from">线段在本轴上的起点。</param>
    /// <param name="delta">线段在本轴上的位移。</param>
    /// <param name="cell">地格沿本轴的较小边界。</param>
    /// <param name="enter">合并后的进入比例。</param>
    /// <param name="leave">合并后的离开比例。</param>
    private static bool Clip(float from, float delta, int cell, ref float enter, ref float leave)
    {
        if (delta == 0f) return Mathf.FloorToInt(from) == cell;
        float first = (cell - from) / delta, last = (cell + 1f - from) / delta;
        enter = Mathf.Max(enter, Mathf.Min(first, last));
        leave = Mathf.Min(leave, Mathf.Max(first, last));
        return enter <= leave;
    }
}
