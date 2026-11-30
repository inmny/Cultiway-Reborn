using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>以同一条实际路线比较地面、有限墙面和身体的首次接触。</summary>
internal static partial class BouncingSeedCast
{
    /// <summary>碰到的表面决定是否弹起、伤人或直接结束。</summary>
    internal enum Surface { Dry, Water, Wall, Boundary, Other, Enemy }

    /// <summary>种籽的实心轮廓，用共用扫掠求地面和墙面的实际触点。</summary>
    internal static readonly BodySurfaceMesh Shell = new(
        new[]
        {
            Vector3.back * Radius, Vector3.forward * Radius, Vector3.right * Radius,
            Vector3.up * Radius, Vector3.left * Radius, Vector3.down * Radius
        },
        new[] { 0, 3, 2, 0, 4, 3, 0, 5, 4, 0, 2, 5, 1, 2, 3, 1, 3, 4, 1, 4, 5, 1, 5, 2 });

    internal static Surface SurfaceAt(WorldTile tile)
    {
        if (tile == null) return Surface.Boundary;
        if (tile.Type.block || tile.Type.wall) return Surface.Wall;
        if (tile.Type.liquid) return Surface.Water;
        return tile.Type.ground ? Surface.Dry : Surface.Other;
    }
}
