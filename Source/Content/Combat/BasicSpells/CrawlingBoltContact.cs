using System.Collections.Generic;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

internal static partial class CrawlingBoltCast
{

    /// <summary>用现有胶囊与箱形扫掠找最早碰到的格面或格角，地图外也当作挡路格。</summary>
    /// <param name="first">查询的前态。</param>
    /// <param name="last">查询的后态。</param>
    /// <param name="point">挡路格上实际接触的地图位置。</param>
    internal static float FirstBlock(MapBox map, ConstructionWorldScope scope, in AbilityCapsule first,
        in AbilityCapsule last, out Vector2 point)
    {
        float nearest = float.PositiveInfinity;
        point = default;
        int left = Mathf.CeilToInt(Mathf.Min(first.A.x - first.Radius, last.A.x - last.Radius)) - 1;
        int right = Mathf.FloorToInt(Mathf.Max(first.A.x + first.Radius, last.A.x + last.Radius));
        int bottom = Mathf.CeilToInt(Mathf.Min(first.A.y - first.Radius, last.A.y - last.Radius)) - 1;
        int top = Mathf.FloorToInt(Mathf.Max(first.A.y + first.Radius, last.A.y + last.Radius));
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            if (OpenTile(map.GetTile(column, row), scope)) continue;
            Vector3 centre = new(column + .5f, row + .5f, HalfWidth);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null,
                halfExtents: new Vector3(.5f, .5f, HalfWidth));
            if (!AbilityPairSweep.Find(first, last, cell, cell, out float fraction, out _, out _) ||
                fraction >= nearest) continue;

            Vector2 start = first.A;
            if (fraction == 0f && first.Radius == 0f &&
                (start.x <= column || start.x >= column + 1f || start.y <= row || start.y >= row + 1f))
            {
                Vector2 step = Vector3.Lerp(first.A, last.A, .01f);
                float width = Mathf.Lerp(first.Radius, last.Radius, .01f);
                if (Vector2.Distance(step, CellSurface(step, column, row)) > width + .00001f) continue;
            }
            Vector3 front = Vector3.Lerp(first.A, last.A, fraction);
            point = CellSurface(front, column, row);
            nearest = fraction;
        }
        return nearest;
    }

    /// <summary>返回方格上最靠近路径中心的格面或格角。</summary>
    /// <param name="point">路径的地图位置。</param>
    /// <param name="column">挡路格的列。</param>
    /// <param name="row">挡路格的行。</param>
    private static Vector2 CellSurface(Vector2 point, int column, int row) =>
        new(Mathf.Clamp(point.x, column, column + 1f), Mathf.Clamp(point.y, row, row + 1f));

    /// <summary>地块类型、地图和任务许可是判定与地面画布共同的裁剪边界。</summary>
    /// <param name="tile">原版地块，地图外为空。</param>
    private static bool OpenTile(WorldTile tile, ConstructionWorldScope scope) =>
        tile?.Type is { ground: true, block: false, wall: false, liquid: false, lava: false } &&
        tile.top_type?.wall != true && scope?.Allows(AbilityId, tile) != false;

    internal static bool OpenAt(MapBox map, ConstructionWorldScope scope, Vector2 point) =>
        OpenTile(map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)), scope);

    internal static bool FindBody(MapBox map, ConstructionWorldScope scope, in AbilityCapsule first,
        in AbilityCapsule last, in AbilityCapsule before, in AbilityCapsule after, float block,
        out float fraction, out Vector3 point)
    {
        if (!AbilityPairSweep.FindWithin(first, last, before, after, 0f, 1f, block,
                out fraction, out point, out _)) return false;
        Vector2 head = Vector3.Lerp(first.A, last.A, fraction);
        Vector2 foot = Vector3.Lerp(before.A, after.A, fraction);
        return OpenAt(map, scope, foot) && OpenAt(map, scope, point) &&
               FirstBlock(map, scope, Front(head, 0f), Front(foot, 0f), out _) > 1f;
    }
}
