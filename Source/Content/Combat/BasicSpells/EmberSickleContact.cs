using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.EmberSickleShape;

namespace Cultiway.Content.Combat.BasicSpells
{
    /// <summary>为同一片火弧查询真实人体、格角和屏障。</summary>
    internal static partial class EmberSickleCast
    {

        internal static bool FirstWall(MapBox map, ConstructionWorldScope scope, string ability,
            in AbilityCapsule before, in AbilityCapsule after, Bounds area, float limit,
            out float at, out Vector3 point, out Vector3 normal)
        {
            at = limit;
            point = normal = default;
            Vector3 min = area.min, max = area.max;
            int left = Mathf.CeilToInt(min.x) - 1, right = Mathf.FloorToInt(max.x);
            int bottom = Mathf.CeilToInt(min.y) - 1, top = Mathf.FloorToInt(max.y);
            for (int row = bottom; row <= top; row++)
            for (int column = left; column <= right; column++)
            {
                WorldTile tile = map.GetTile(column, row);
                if (tile != null && scope?.Allows(ability, tile) != false &&
                    tile.Type is { block: false, wall: false } && tile.top_type?.wall != true &&
                    tile.building?.isAlive() != true) continue;

                Vector3 center = new(column + .5f, row + .5f, area.center.z);
                var cell = new AbilityCapsule(0, center, center, 0f, null,
                    halfExtents: new Vector3(.5f, .5f, area.extents.z + .01f));
                if (!AbilityPairSweep.Find(before, after, cell, cell, out float fraction, out Vector3 hit, out Vector3 toward) ||
                    fraction >= at) continue;
                at = fraction;
                point = hit;
                normal = toward;
            }
            return at < limit;
        }
    }
}

namespace Cultiway.Content.Skills
{
    /// <summary>火镰借用现有三维屏障查询处理实体相撞。</summary>
    public sealed partial class ActionSimulation
    {
        /// <summary>按整段火弧的实际形状取最先接触的敌方屏障。</summary>
        /// <param name="before">火弧前态，使用原版的相对地表高度。</param>
        /// <param name="after">火弧末态，使用原版的相对地表高度。</param>
        /// <param name="kingdom">攻击阵营。</param>
        /// <param name="source">施术者编号。</param>
        /// <param name="at">碰撞进度。</param>
        /// <param name="point">换回原版相对高度的真实触点。</param>
        /// <param name="toward">从火弧指向屏障的方向。</param>
        internal static bool TryEmberSickleBarrier(in AbilityCapsule before, in AbilityCapsule after, Kingdom kingdom,
            long source, out float at, out Vector3 point, out Vector3 toward)
        {
            at = float.PositiveInfinity;
            point = toward = default;
            if (barriers.Count == 0) return false;
            AbilityCapsule start = before.At(before, 0f, before.A - BarrierWorldPoint(before.A));
            AbilityCapsule end = after.At(after, 0f, after.A - BarrierWorldPoint(after.A));
            if (!FindBarrier(start, end, kingdom, source, null, false, out _, out at, out point, out Vector3 outward))
                return false;
            point.z -= CombatTerrain.BodyTerrain?.Sample(point.x, point.y) ?? 0f;
            toward = -outward;
            return true;
        }
    }
}
