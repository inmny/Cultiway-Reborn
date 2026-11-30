using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells
{
    internal static partial class FlameElbowCast
    {
        /// <summary>同一次施放最后可能停在敌身、盾面、硬地或路尽处。</summary>
        internal enum End { Open, Enemy, Wall, Barrier, Boundary, Range }

        /// <summary>最早抵达的表面位置及受力方向。</summary>
        /// <param name="fraction">碰触时当前小段已经走过的比例。</param>
        /// <param name="point">实际碰触坐标及离地高度。</param>
        /// <param name="normal">火舌指向表面的方向。</param>
        /// <param name="kind">这次停下来的原因。</param>
        /// <param name="target">真正碰到的人物编号，非人物时为零。</param>
        internal readonly struct Contact(float fraction, Vector3 point, Vector3 normal, End kind, long target = 0)
        {
            /// <summary>当前小段内的实际首触比例。</summary>
            internal readonly float Fraction = fraction;

            /// <summary>实际表面和入射侧。</summary>
            internal readonly Vector3 Point = point, Normal = normal;

            /// <summary>拦截原因及人物编号。</summary>
            internal readonly End Kind = kind;
            internal readonly long Target = target;
        }

        /// <summary>同一火舌扫过地图实格及在场屏障，保留最早挡面。</summary>
        /// <param name="from">短段起态。</param>
        /// <param name="to">短段末态。</param>
        /// <param name="bounds">短段覆盖的实际范围。</param>
        internal static Contact FirstObstruction(MapBox map, ConstructionWorldScope scope, Kingdom kingdom, long source,
            in AbilityCapsule from, in AbilityCapsule to, Bounds bounds)
        {
            Contact first = new(float.PositiveInfinity, default, default, End.Open);
            Vector3 low = bounds.min, high = bounds.max;
            for (int row = Mathf.CeilToInt(low.y) - 1; row <= Mathf.FloorToInt(high.y); row++)
            for (int column = Mathf.CeilToInt(low.x) - 1; column <= Mathf.FloorToInt(high.x); column++)
            {
                WorldTile tile = map.GetTile(column, row);
                bool allowed = tile != null && scope?.Allows(AbilityId, tile) != false;
                if (allowed && tile.Type is { block: false, wall: false } &&
                    tile.top_type is not ({ block: true } or { wall: true }) && tile.building?.isAlive() != true) continue;

                Vector3 centre = new(column + .5f, row + .5f, bounds.center.z);
                var wall = new AbilityCapsule(0, centre, centre, 0f, null,
                    halfExtents: new Vector3(.5f, .5f, bounds.extents.z + .01f));
                if (!AbilityPairSweep.Find(from, to, wall, wall, out float at, out Vector3 point, out Vector3 normal) ||
                    at >= first.Fraction) continue;

                point.x = Mathf.Clamp(point.x, column, column + 1f);
                point.y = Mathf.Clamp(point.y, row, row + 1f);
                first = new Contact(at, point, normal, allowed ? End.Wall : End.Boundary);
            }

            if (ConstructedAbilityService.TryClipFlameElbow(from, to, kingdom, source,
                    out float barrierAt, out Vector3 barrierPoint, out Vector3 toward) && barrierAt < first.Fraction)
                first = new Contact(barrierAt, barrierPoint, toward, End.Barrier);
            return first;
        }
    }
}

namespace Cultiway.Content.Skills
{
    public sealed partial class ConstructedAbilityService
    {
        /// <summary>用共用三维屏障查询折焰首触，换回画布使用的离地高度。</summary>
        /// <param name="from">真实火舌起态。</param>
        /// <param name="to">真实火舌末态。</param>
        /// <param name="kingdom">实际攻击阵营。</param>
        /// <param name="source">施术者编号。</param>
        /// <param name="fraction">火舌被截住时走过的比例。</param>
        /// <param name="point">真实表面位置及离地高度。</param>
        /// <param name="toward">火舌指向挡面的方向。</param>
        internal static bool TryClipFlameElbow(in AbilityCapsule from, in AbilityCapsule to, Kingdom kingdom, long source,
            out float fraction, out Vector3 point, out Vector3 toward)
        {
            fraction = float.PositiveInfinity;
            point = toward = default;
            if (barriers.Count == 0) return false;
            var start = from.At(from, 0f, from.A - BarrierWorldPoint(from.A));
            var end = to.At(to, 0f, to.A - BarrierWorldPoint(to.A));
            if (!FindBarrier(start, end, kingdom, source, null, false, out _, out fraction, out point,
                    out Vector3 outward, allowWaterVeil: true)) return false;
            point.z -= BodyTerrain?.Sample(point.x, point.y) ?? 0f;
            toward = -outward;
            return true;
        }
    }
}
