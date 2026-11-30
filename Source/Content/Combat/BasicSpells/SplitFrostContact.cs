using System;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

internal static partial class SplitFrostCast
{

    internal static float FirstBlock(in AbilityCapsule first, in AbilityCapsule last, Vector2 direction,
        MapBox map, Func<WorldTile, bool> allowed, Kingdom kingdom, long casterId,
        out Vector3 point, out bool wall)
    {
        wall = ConstructedAbilityService.FindSplitFrostBarrier(first, last, kingdom, casterId, out float nearest, out point);
        float radius = first.Radius;
        Vector3 min = Vector3.Min(Vector3.Min(first.A, first.B), Vector3.Min(last.A, last.B));
        Vector3 max = Vector3.Max(Vector3.Max(first.A, first.B), Vector3.Max(last.A, last.B));
        int leftEdge = Mathf.CeilToInt(min.x - radius) - 1, rightEdge = Mathf.FloorToInt(max.x + radius);
        int bottom = Mathf.CeilToInt(min.y - radius) - 1, top = Mathf.FloorToInt(max.y + radius);
        for (int row = bottom; row <= top; row++)
        for (int column = leftEdge; column <= rightEdge; column++)
        {
            WorldTile tile = map.GetTile(column, row);
            bool solid = tile?.Type.block == true || tile?.Type.wall == true || tile?.top_type?.wall == true;
            if (!solid && tile != null && allowed(tile)) continue;
            Vector3 centre = new(column + .5f, row + .5f, first.A.z);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, .5f));
            if (!AbilityPairSweep.Find(first, last, cell, cell, out float fraction, out _, out _) ||
                fraction > nearest || fraction == nearest && (wall || !solid)) continue;

            AbilityBoxContact.Distance(first, last, cell, cell, fraction, out _, out point);
            if (fraction == 0f && point.x > column && point.x < column + 1f && point.y > row && point.y < row + 1f)
            {
                float backX = direction.x == 0f ? float.PositiveInfinity :
                    (point.x - column - (direction.x < 0f ? 1f : 0f)) / direction.x;
                float backY = direction.y == 0f ? float.PositiveInfinity :
                    (point.y - row - (direction.y < 0f ? 1f : 0f)) / direction.y;
                point -= (Vector3)(direction * Mathf.Min(backX, backY));
            }
            nearest = fraction;
            wall = solid;
        }
        return nearest;
    }
}
