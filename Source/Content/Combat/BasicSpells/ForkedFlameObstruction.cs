using System;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells
{
    /// <summary>岔火逐支查询真实墙格和在场屏障。</summary>
    internal static partial class ForkedFlameCast
    {

        internal static bool FirstObstruction(Vector3 foot, Vector2 axis, float tip, float radius, SkillV4.WorldSpellCast cast,
             out Vector3 point, out string phase, out float limit)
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
                if (cast.Local != null)
                {
                    if (!cast.Local.Wall(new Vector2Int(column, row))) continue;
                }
                else
                {
                    WorldTile tile = World.world.GetTile(column, row);
                    if (cast.Allows(tile) && tile.Type is { block: false, wall: false } && tile.top_type?.wall != true &&
                        tile.building?.isAlive() != true) continue;
                }
                Vector3 center = new(column + .5f, row + .5f, area.center.z);
                var wall = new AbilityCapsule(0, center, center, 0f, null,
                    halfExtents: new Vector3(.5f, .5f, area.extents.z + .01f));
                if (!AbilityPairSweep.Find(from, to, wall, wall, out float at, out Vector3 surface, out _) ||
                    at >= first) continue;

                first = at;
                point = surface;
                phase = "岔火墙挡";
            }

            if (cast.Local == null && ConstructedAbilityService.TryClipForkedFlame(from, to,
                    cast.AttackKingdom ?? cast.Caster.kingdom, cast.Caster.id, out float barrierAt,
                    out Vector3 barrierPoint) && barrierAt < first)
            {
                first = barrierAt;
                point = barrierPoint;
                phase = "岔火屏障挡";
            }

            limit = phase == null ? tip : Mathf.Lerp(RootReach, tip, first);
            return phase != null;
        }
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
