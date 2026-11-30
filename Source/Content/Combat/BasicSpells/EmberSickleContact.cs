using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.EmberSickleShape;

namespace Cultiway.Content.Combat.BasicSpells
{
    /// <summary>为同一片火弧查询真实人体、格角和屏障。</summary>
    internal sealed partial class EmberSickleCast
    {
        /// <summary>本帧候选、上一帧人体与整次施放已入队的人物。</summary>
        private readonly List<CombatTargeting.TargetBody> bodies = new();
        private readonly Dictionary<long, AbilityCapsule> previousBodies = new();
        private readonly HashSet<long> touched = new();

        /// <summary>本段火弧的前后实体及按实际时点排队的接触。</summary>
        private readonly (AbilityCapsule Before, AbilityCapsule After, Bounds Area)[] strips =
            new (AbilityCapsule, AbilityCapsule, Bounds)[RibCount - 1];
        private readonly List<Touch> contacts = new();

        /// <summary>从同世界按共用敌我规则读取原版人物和离地高度。</summary>
        private void CaptureBodies() => CombatTargeting.CaptureBodies(foot,
            Range * shapeScale * Mathf.Lerp(1f, 2.05f, shapeScale - 1f), enemies, touched, bodies);

        /// <summary>留住上一帧身体位置，与同一段内的火弧同步插值。</summary>
        private void RememberBodies()
        {
            previousBodies.Clear();
            foreach (var body in bodies)
                if (!touched.Contains(body.Id)) previousBodies[body.Id] = body.Boundary;
        }

        /// <summary>先找整片弧火最早的阻挡，再收集阻挡前和人物的首次接触。</summary>
        /// <param name="before">火弧的前一个实际姿态。</param>
        /// <param name="after">火弧的后一个实际姿态。</param>
        /// <param name="elapsed">本帧时间，用来同步取人物位置。</param>
        private void Sweep(FlamePose before, FlamePose after, float elapsed)
        {
            float stop = float.PositiveInfinity;
            Vector3 stopPoint = default, stopNormal = default;
            string reason = null;
            for (int index = 0; index < strips.Length; index++)
            {
                AbilityCapsule first = Boundary(index, before, root, forward, side);
                AbilityCapsule last = Boundary(index, after, root, forward, side);
                Bounds area = AbilityContactIndex.Swept(first, last);
                strips[index] = (first, last, area);
                if (FirstWall(first, last, area, stop, out float wallAt, out Vector3 wall, out Vector3 normal))
                {
                    stop = wallAt;
                    stopPoint = wall;
                    stopNormal = normal;
                    reason = "火镰墙挡";
                }
                if (ConstructedAbilityService.TryEmberSickleBarrier(first, last, kingdom, Source.id,
                        out float barrierAt, out Vector3 barrier, out Vector3 toward) && barrierAt < stop)
                {
                    stop = barrierAt;
                    stopPoint = barrier;
                    stopNormal = toward;
                    reason = "火镰屏障挡";
                }
            }

            float start = Mathf.InverseLerp(time, elapsed, before.Time), end = Mathf.InverseLerp(time, elapsed, after.Time);
            contacts.Clear();
            foreach (var body in bodies)
            {
                if (touched.Contains(body.Id)) continue;
                AbilityCapsule current = body.Boundary;
                if (!previousBodies.TryGetValue(body.Id, out AbilityCapsule prior)) prior = current;
                AbilityCapsule first = prior.At(current, start), last = prior.At(current, end);
                Bounds path = AbilityContactIndex.Swept(first, last);
                float nearest = stop;
                Vector3 point = default, direction = default;
                foreach (var strip in strips)
                {
                    if (!path.Intersects(strip.Area) ||
                        !AbilityPairSweep.Find(strip.Before, strip.After, first, last,
                            out float fraction, out Vector3 hit, out Vector3 normal) || fraction >= nearest ||
                        !Allows(TileAt(hit)) || !Allows(TileAt(Vector3.Lerp(first.A, last.A, fraction)))) continue;
                    nearest = fraction;
                    point = hit;
                    direction = normal;
                }
                if (nearest < stop) contacts.Add(new Touch(Mathf.Lerp(before.Time, after.Time, nearest), point, direction, body.Id));
            }

            contacts.Sort(static (left, right) => left.Time == right.Time
                ? left.Target.CompareTo(right.Target) : left.Time.CompareTo(right.Time));
            foreach (Touch touch in contacts) Strike(touch);
            if (reason == null) return;

            FlamePose stopped = before.At(after, stop);
            endPose = stopped;
            wallNormal = stopNormal;
            sparks.Add(new Touch(stopped.Time, stopPoint, stopNormal, 0));
            Note(reason, stopped.Time, stopPoint, EffectEventKind.Clash);
        }

        /// <summary>用共用三维求交找弧面最早触及的挡路地块。边角与正面都能收住火弧。</summary>
        /// <param name="before">此段火弧前态。</param>
        /// <param name="after">此段火弧末态。</param>
        /// <param name="area">此段真实扫过的范围。</param>
        /// <param name="limit">此前已知的阻挡进度。</param>
        /// <param name="at">若提前遇阻，实际接触进度。</param>
        /// <param name="point">接触点和离地高度。</param>
        /// <param name="normal">从火弧指向挡面的方向。</param>
        private bool FirstWall(in AbilityCapsule before, in AbilityCapsule after, Bounds area, float limit,
            out float at, out Vector3 point, out Vector3 normal)
            => FirstWall(Map, order.WorldScope, AbilityId, before, after, area, limit, out at, out point, out normal);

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

        /// <summary>取得触点或人物脚下的实际格子。</summary>
        /// <param name="point">原版世界平面位置。</param>
        private WorldTile TileAt(Vector2 point) => Map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

        /// <summary>检查实际地图范围和本次施放许可。</summary>
        /// <param name="tile">经过或触及的原版地块。</param>
        private bool Allows(WorldTile tile) => tile != null && order.WorldScope?.Allows(AbilityId, tile) != false;
    }
}

namespace Cultiway.Content.Skills
{
    /// <summary>火镰借用现有三维屏障查询处理实体相撞。</summary>
    public sealed partial class ConstructedAbilityService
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
            point.z -= BodyTerrain?.Sample(point.x, point.y) ?? 0f;
            toward = -outward;
            return true;
        }
    }
}
