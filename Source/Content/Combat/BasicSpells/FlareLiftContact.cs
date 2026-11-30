using System;
using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把正在挑高的火尖与墙、挡面和真实离地的人物同步比较。</summary>
internal static partial class FlareLiftCast
{
    /// <summary>火尖厚度和单次曲线取样的最长世界秒数。</summary>
    internal const float TipRadius = .135f, SweepStep = .018f;

    /// <summary>同一小段最先到达的触面。挡面比同刻的人物优先。</summary>
    /// <param name="fraction">实际接触在该小段中的比例。</param><param name="point">真实触点。</param>
    /// <param name="kind">接触类型。</param><param name="id">人物或墙格编号。</param>
    /// <param name="foot">碰到人物时的真实脚点和相对脚高。</param>
    internal readonly struct Touch(float fraction, Vector3 point, EndKind kind, long id, Vector3 foot = default)
    {
        /// <summary>在小段中的首次接触比例。</summary>
        internal readonly float Fraction = fraction;
        /// <summary>实际触点和人物脚点。</summary>
        internal readonly Vector3 Point = point, Foot = foot;
        /// <summary>挡住还是命中，以及对应编号。</summary>
        internal readonly EndKind Kind = kind;
        internal readonly long Id = id;
    }

    internal static void FindBlock(MapBox map, AbilityHeightField terrain, Kingdom kingdom, long source, List<int> faces,
        Func<WorldTile, bool> allows, in AbilityCapsule before, in AbilityCapsule after, ref Touch first)
    {
        if (ConstructedAbilityService.TryClipLobStone(before, after, kingdom, source,
                out float fraction, out Vector3 point, out _))
            first = new Touch(fraction, point, EndKind.Block, 0);

        Bounds bounds = AbilityContactIndex.Swept(before, after);
        bounds.Expand(.00004f);
        foreach (var obstacle in ConstructedAbilityService.BodyEnvironmentProvider?.Invoke(bounds, terrain) ??
                 Array.Empty<BodySurfaceObstacle>())
        {
            var mesh = obstacle.Mesh;
            mesh.Query(bounds, faces);
            foreach (int face in faces)
            {
                int index = face * 3;
                Vector3 head = mesh.Points[mesh.Triangles[index]];
                Vector3 edge = mesh.Points[mesh.Triangles[index + 1]];
                Vector3 side = mesh.Points[mesh.Triangles[index + 2]];
                if (!AbilityTriangleSweep.Find(before, after, head, edge, side, head, edge, side,
                        out fraction, out point, out _) || fraction >= first.Fraction) continue;
                first = new Touch(fraction, point, EndKind.Block, obstacle.Owner);
            }
        }

        Vector3 low = bounds.min, high = bounds.max;
        for (int row = Mathf.FloorToInt(low.y); row <= Mathf.FloorToInt(high.y); row++)
        for (int column = Mathf.FloorToInt(low.x); column <= Mathf.FloorToInt(high.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            bool outside = !allows(tile);
            TileTypeBase type = tile?.Type;
            bool solid = type is { block: true, block_height: > 0f };
            if (!outside && !solid && tile.building?.isAlive() != true) continue;
            Vector2 ground = new(column + .5f, row + .5f);
            float bottom = low.z - .1f, top = high.z + .1f;
            if (!outside && solid)
            {
                Vector2? wall = type.wall ? ConstructedAbilityService.BodyWallHeights?.Invoke(tile) : null;
                bottom = wall?.x ?? Floor(terrain, ground);
                top = wall?.y ?? bottom + type.block_height;
            }
            Vector3 centre = new(ground.x, ground.y, (bottom + top) * .5f);
            var block = new AbilityCapsule(0, centre, centre, 0f, null,
                halfExtents: new Vector3(.5f, .5f, (top - bottom) * .5f));
            if (AbilityPairSweep.Find(before, after, block, block, out fraction, out point, out _) &&
                fraction < first.Fraction)
                first = new Touch(fraction, point, EndKind.Block, tile?.tile_id ?? 0);
        }
    }

    internal static void FindEnemy(MapBox map, AbilityHeightField terrain, List<CombatTargeting.TargetBody> bodies,
        Dictionary<long, AbilityCapsule> prior, Func<WorldTile, bool> allows, Predicate<long> accepts,
        in AbilityCapsule before, in AbilityCapsule after, float frameStart, float frameEnd, ref Touch first)
    {
        foreach (var body in bodies)
        {
            if (accepts?.Invoke(body.Id) == false) continue;
            var current = body.Boundary;
            if (!prior.TryGetValue(body.Id, out AbilityCapsule previous)) previous = current;
            var start = previous.At(current, frameStart);
            var end = previous.At(current, frameEnd);
            Vector3 footStart = start.A - Vector3.forward * start.Radius;
            Vector3 footEnd = end.A - Vector3.forward * end.Radius;
            if (Mathf.Max(footStart.z, footEnd.z) < MinimumAir) continue;
            float from = footStart.z >= MinimumAir ? 0f : Mathf.InverseLerp(footStart.z, footEnd.z, MinimumAir);
            float to = footEnd.z >= MinimumAir ? 1f : Mathf.InverseLerp(footStart.z, footEnd.z, MinimumAir);
            if (from > first.Fraction) continue;

            var airStart = WorldBody(terrain, start.At(end, from));
            var airEnd = WorldBody(terrain, start.At(end, to));
            if (!AbilityPairSweep.Find(before.At(after, from), before.At(after, to), airStart, airEnd,
                out float step, out Vector3 point, out _)) continue;
            float at = Mathf.Lerp(from, to, step);
            if (at > first.Fraction || at == first.Fraction && (first.Kind == EndKind.Block || body.Id >= first.Id))
                continue;
            if (point.z - Floor(terrain, point) < MinimumAir - .00001f) continue;
            Vector3 foot = Vector3.Lerp(footStart, footEnd, at);
            if (!allows(map.GetTile(Mathf.FloorToInt(foot.x), Mathf.FloorToInt(foot.y)))) continue;
            first = new Touch(at, point, EndKind.Hit, body.Id, foot);
        }
    }

    /// <summary>从人物相对脚高换到墙和火使用的世界高度。</summary>
    /// <param name="body">实际身体边界。</param>
    private static AbilityCapsule WorldBody(AbilityHeightField terrain, in AbilityCapsule body) =>
        body.At(body, 0f, Vector3.back * Floor(terrain, body.A));
}
