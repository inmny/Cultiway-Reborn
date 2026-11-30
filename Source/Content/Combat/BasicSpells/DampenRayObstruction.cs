using Cultiway.Content.Skills;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells
{
    /// <summary>用同一截光签与真实墙面比较首次接触。</summary>
    internal sealed partial class DampenRayCast
    {
        /// <summary>从格面、任务边界和敌方屏障中取最早的实际挡点。</summary>
        /// <param name="from">光签的前态。</param><param name="to">光签的后态。</param>
        /// <param name="point">真正挡住光的位置。</param><param name="phase">对应实录事件。</param>
        private float FirstObstruction(in AbilityCapsule from, in AbilityCapsule to, out Vector3 point, out string phase) =>
            FindObstruction(Map, order, Source, from, to, out point, out phase);

        /// <summary>复用原光签的墙格及屏障定位。</summary>
        internal static float FindObstruction(MapBox map, in ActiveAbilityTarget order, Actor caster,
            in AbilityCapsule from, in AbilityCapsule to, out Vector3 point, out string phase)
        {
            Bounds sweep = AbilityContactIndex.Swept(from, to);
            Vector3 min = sweep.min, max = sweep.max;
            float first = float.PositiveInfinity;
            point = default;
            phase = null;
            for (int row = Mathf.CeilToInt(min.y) - 1; row <= Mathf.FloorToInt(max.y); row++)
            for (int column = Mathf.CeilToInt(min.x) - 1; column <= Mathf.FloorToInt(max.x); column++)
            {
                WorldTile tile = map.GetTile(column, row);
                if (Allows(tile, order) && tile.Type is { block: false, wall: false } && tile.top_type?.wall != true)
                    continue;

                Vector3 centre = new(column + .5f, row + .5f, sweep.center.z);
                var wall = new AbilityCapsule(0, centre, centre, 0f, null,
                    halfExtents: new Vector3(.5f, .5f, sweep.extents.z + .01f));
                if (!AbilityPairSweep.Find(from, to, wall, wall, out float at, out Vector3 surface, out _) ||
                    at >= first) continue;

                first = at;
                point = new Vector3(Mathf.Clamp(surface.x, column, column + 1f), Mathf.Clamp(surface.y, row, row + 1f), surface.z);
                phase = "折锋墙挡";
            }

            if (ConstructedAbilityService.TryClipDampenRay(from, to, order.AttackKingdom ?? caster.kingdom,
                    caster.id, out float wardAt, out Vector3 ward) && wardAt < first)
            {
                point = ward;
                phase = "折锋屏障挡";
                return wardAt;
            }

            return first;
        }
    }
}

namespace Cultiway.Content.Skills
{
    /// <summary>折锋沿用共用三维屏障表面。</summary>
    public sealed partial class ConstructedAbilityService
    {
        /// <summary>查询敌方屏障的实挡位置，未携带伤害的光签只在此熄灭。</summary>
        /// <param name="from">光签在本段起点的范围。</param><param name="to">光签在本段末端的范围。</param>
        /// <param name="kingdom">这次攻击的阵营。</param><param name="source">施术者的原版编号。</param>
        /// <param name="fraction">碰到屏障时占本段的比例。</param><param name="point">挡点和相对地面的高度。</param>
        internal static bool TryClipDampenRay(in AbilityCapsule from, in AbilityCapsule to, Kingdom kingdom,
            long source, out float fraction, out Vector3 point)
        {
            fraction = float.PositiveInfinity;
            point = default;
            if (barriers.Count == 0) return false;

            var start = from.At(from, 0f, from.B - BarrierWorldPoint(from.B));
            var end = to.At(to, 0f, to.B - BarrierWorldPoint(to.B));
            if (!FindBarrier(start, end, kingdom, source, null, false, out _, out fraction, out point, out _))
                return false;

            point.z -= BodyTerrain?.Sample(point.x, point.y) ?? 0f;
            return true;
        }
    }
}
