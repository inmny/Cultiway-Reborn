using System.Collections.Generic;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Core.Pathfinding;

/// <summary>被实际屏障截停后才采集。只把局部不可行的有向边交给后台，不共享敌我判定。</summary>
internal sealed class BlockedEdges
{
    private readonly HashSet<long> edges = new();
    private static long Key(int from, int to) => ((long)from << 32) | (uint)to;
    internal bool Contains(int from, int to) => edges.Contains(Key(from, to));

    internal static BlockedEdges Capture(Actor actor)
    {
        var barriers = SkillRuntime.Barriers;
        if (barriers?.HasGroundBarriers != true || actor.isFlying()) return null;
        var blocked = new BlockedEdges();
        var start = actor.current_tile;
        for (int y = start.y - 3; y <= start.y + 3; y++)
        for (int x = start.x - 3; x <= start.x + 3; x++)
        {
            var tile = World.world.GetTile(x, y);
            if (tile == null) continue;
            Vector2 source = tile == start ? actor.current_position : (Vector2)tile.posV3;
            foreach (var next in tile.neighboursAll)
            {
                Vector2 destination = next.posV3;
                if (barriers.RestrictGroundActor(actor, source, destination) != destination)
                    blocked.edges.Add(Key(tile.tile_id, next.tile_id));
            }
        }
        return blocked.edges.Count == 0 ? null : blocked;
    }
}
