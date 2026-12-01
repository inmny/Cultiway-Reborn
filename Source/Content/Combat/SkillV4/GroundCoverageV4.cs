using System.Collections.Generic;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal static class GroundCoverageV4
{
    internal static Vector3 Centre(WorldTile tile) => new(tile.x + .5f, tile.y + .5f, 0f);

    internal static WorldTile At(Vector2 point) =>
        World.world.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>核对实际地表是否可以承接地面法术。</summary>
    internal static bool OpenGround(WorldTile tile) => tile?.Type is { ground: true, liquid: false, lava: false, block: false } &&
        tile.top_type?.wall != true;

    internal static IEnumerable<WorldTile> Cells(WorldSpellCast world, SpellVolume volume, float inner = 0f,
        bool clip = false)
    {
        float reach = volume.Reach;
        int left = Mathf.Max(0, Mathf.FloorToInt(volume.Centre.x - reach));
        int right = Mathf.Min(MapBox.width - 1, Mathf.FloorToInt(volume.Centre.x + reach));
        int bottom = Mathf.Max(0, Mathf.FloorToInt(volume.Centre.y - reach));
        int top = Mathf.Min(MapBox.height - 1, Mathf.FloorToInt(volume.Centre.y + reach));
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            WorldTile tile = World.world.GetTileSimple(column, row);
            Vector3 point = Centre(tile);
            if (!world.Allows(point) || !Contains(volume, point, inner)) continue;
            if (clip && !Clear(world, volume.Centre, point)) continue;
            yield return tile;
        }
    }

    internal static bool Contains(SpellVolume volume, Vector3 point, float inner)
    {
        point.z = volume.Centre.z;
        return (inner <= 0f || (point - volume.Centre).sqrMagnitude >= inner * inner) &&
            volume.SweepPoint(point, point, 0f, out _);
    }

    internal static bool Clear(WorldSpellCast world, Vector2 start, Vector2 end)
    {
        int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(start, end) * 3f));
        for (int index = 0; index <= steps; index++)
        {
            Vector2 point = Vector2.Lerp(start, end, index / (float)steps);
            if (!world.Allows(point) || !OpenGround(At(point))) return false;
        }
        return true;
    }
}
