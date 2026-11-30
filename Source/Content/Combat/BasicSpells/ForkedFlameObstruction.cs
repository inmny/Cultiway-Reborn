using System;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells
{
    /// <summary>岔火逐支查询真实墙格和在场屏障。</summary>
    internal sealed partial class ForkedFlameCast
    {
        /// <summary>沿圆端真实走过的路查第一处阻挡，包括墙的侧面和格角。</summary>
        /// <param name="axis">当前这一支的方向。</param>
        /// <param name="tip">本来能走到的圆端中心距离。</param>
        /// <param name="point">最早触及的阻挡表面。</param>
        /// <param name="phase">相应的实录事件名称。</param>
        /// <param name="limit">遇挡时圆端中心实际能走到的距离。</param>
        private bool FirstObstruction(Vector2 axis, float tip, out Vector3 point, out string phase, out float limit) =>
            FirstObstruction(foot, axis, tip, Radius, Map, kingdom, Source.id, Allows, out point, out phase, out limit);

        internal static bool FirstObstruction(Vector3 foot, Vector2 axis, float tip, float radius, MapBox map, Kingdom kingdom,
            long source, Func<WorldTile, bool> allows, out Vector3 point, out string phase, out float limit)
        {
            Vector3 start = At(foot, axis, RootReach), end = At(foot, axis, tip);
            var from = new AbilityCapsule(0, start, start, radius, null);
            var to = new AbilityCapsule(0, end, end, radius, null);
            Bounds area = AbilityContactIndex.Swept(from, to);
            Vector3 low = area.min, high = area.max;
            float first = float.PositiveInfinity;
            phase = null;
            point = default;
            for (int row = Mathf.CeilToInt(low.y) - 1; row <= Mathf.FloorToInt(high.y); row++)
            for (int column = Mathf.CeilToInt(low.x) - 1; column <= Mathf.FloorToInt(high.x); column++)
            {
                WorldTile tile = map.GetTile(column, row);
                if (allows(tile) && tile.Type is { block: false, wall: false } && tile.top_type?.wall != true &&
                    tile.building?.isAlive() != true) continue;
                Vector3 center = new(column + .5f, row + .5f, area.center.z);
                var wall = new AbilityCapsule(0, center, center, 0f, null,
                    halfExtents: new Vector3(.5f, .5f, area.extents.z + .01f));
                if (!AbilityPairSweep.Find(from, to, wall, wall, out float at, out Vector3 surface, out _) ||
                    at >= first) continue;

                first = at;
                point = surface;
                phase = "岔火墙挡";
            }

            if (ConstructedAbilityService.TryClipForkedFlame(from, to, kingdom, source, out float barrierAt,
                    out Vector3 barrierPoint) && barrierAt < first)
            {
                first = barrierAt;
                point = barrierPoint;
                phase = "岔火屏障挡";
            }

            limit = phase == null ? tip : Mathf.Lerp(RootReach, tip, first);
            return phase != null;
        }

        /// <summary>取得触点或人物脚下的原版地图格。</summary>
        /// <param name="point">世界位置。</param>
        private WorldTile TileAt(Vector2 point) => Map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

        /// <summary>读取本次任务的地图权限。</summary>
        /// <param name="tile">经过或碰到的地块。</param>
        private bool Allows(WorldTile tile) => tile != null && order.WorldScope?.Allows(AbilityId, tile) != false;
    }
}

namespace Cultiway.Content.Skills
{
    /// <summary>从共用的三维屏障入口读取岔火的实际挡点。</summary>
    public sealed partial class ConstructedAbilityService
    {
        /// <summary>将火舌前端送进现有屏障查询，完成后换回相对地表的触点。</summary>
        /// <param name="from">前端起点。</param>
        /// <param name="to">前端末态。</param>
        /// <param name="kingdom">该招的实际攻击阵营。</param>
        /// <param name="source">施术者编号。</param>
        /// <param name="fraction">触及屏障的实际途中比例。</param>
        /// <param name="point">屏障表面的位置与离地高度。</param>
        internal static bool TryClipForkedFlame(in AbilityCapsule from, in AbilityCapsule to, Kingdom kingdom,
            long source, out float fraction, out Vector3 point)
        {
            fraction = float.PositiveInfinity;
            point = default;
            if (barriers.Count == 0) return false;
            var start = from.At(from, 0f, from.A - BarrierWorldPoint(from.A));
            var end = to.At(to, 0f, to.A - BarrierWorldPoint(to.A));
            if (!FindBarrier(start, end, kingdom, source, null, false, out _, out fraction, out point, out _))
                return false;
            point.z -= BodyTerrain?.Sample(point.x, point.y) ?? 0f;
            return true;
        }
    }
}
