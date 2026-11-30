using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells
{
    internal sealed partial class FlameElbowCast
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

        /// <summary>读取周围敌人当前的实际身体范围。</summary>
        private void CaptureBodies() =>
            CombatTargeting.CaptureBodies(foot, Range * Mathf.Max(1f, RouteScale), enemies, excluded, bodies);

        /// <summary>保留这一帧的人物位置，下一帧按相同时窗扫掠。</summary>
        private void RememberBodies()
        {
            previousBodies.Clear();
            foreach (var body in bodies) previousBodies[body.Id] = body.Boundary;
        }

        /// <summary>截出本帧已走的路，比较挡面和移动中敌身的首触时点。</summary>
        /// <param name="begin">这一段运动的开始秒数。</param>
        /// <param name="finish">这一段运动的结束秒数。</param>
        /// <param name="opened">这一段运动开始时的火舌。</param>
        /// <param name="closed">这一段运动结束时的火舌。</param>
        /// <param name="elapsed">当前帧时点。</param>
        private void Sweep(float begin, float finish, in AbilityCapsule opened, in AbilityCapsule closed, float elapsed)
        {
            float start = Mathf.Max(time, begin), end = Mathf.Min(elapsed, finish);
            if (start > end || !float.IsPositiveInfinity(stopAt)) return;

            AbilityCapsule from = opened.At(closed, Mathf.InverseLerp(begin, finish, start));
            AbilityCapsule to = opened.At(closed, Mathf.InverseLerp(begin, finish, end));
            Bounds bounds = AbilityContactIndex.Swept(from, to);
            Contact first = FirstObstruction(Map, order.WorldScope, kingdom, Source.id, from, to, bounds);
            float bodyStart = Mathf.InverseLerp(time, elapsed, start), bodyEnd = Mathf.InverseLerp(time, elapsed, end);
            foreach (var body in bodies)
            {
                if (!previousBodies.TryGetValue(body.Id, out AbilityCapsule prior)) prior = body.Boundary;
                AbilityCapsule before = prior.At(body.Boundary, bodyStart), after = prior.At(body.Boundary, bodyEnd);
                if (!bounds.Intersects(AbilityContactIndex.Swept(before, after)) ||
                    !AbilityPairSweep.Find(from, to, before, after, out float fraction, out Vector3 point, out Vector3 normal))
                    continue;
                if (fraction > first.Fraction ||
                    fraction == first.Fraction && (first.Kind != End.Enemy || body.Id >= first.Target)) continue;
                if (!Allows(TileAt(point)) || !Allows(TileAt(Vector3.Lerp(before.A, after.A, fraction)))) continue;
                first = new Contact(fraction, point, normal, End.Enemy, body.Id);
            }

            flame = first.Kind == End.Open ? to : from.At(to, first.Fraction);
            if (first.Kind != End.Open) Stop(first, Mathf.Lerp(start, end, first.Fraction));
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

        /// <summary>取得碰触位置对应的原版地块。</summary>
        /// <param name="point">地图位置。</param>
        private WorldTile TileAt(Vector2 point) => Map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

        /// <summary>各段只能扫到实际存在且本次可用的地块。</summary>
        /// <param name="tile">实际经过或碰到的地块。</param>
        private bool Allows(WorldTile tile) => tile != null && order.WorldScope?.Allows(AbilityId, tile) != false;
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
