using System;
using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells
{
    /// <summary>用同一次球体扫掠比较身体、地表和挡面。</summary>
    internal static partial class SnowballCast
    {
        /// <summary>雪球终点的实际表面种类。</summary>
        internal enum Ending { Ground, Blocked, Ward, Enemy }

        /// <summary>同一个飞行小段的实际接触结果。</summary>
        /// <param name="fraction">接触时的小段进度。</param>
        /// <param name="point">共同世界中的实际触点。</param>
        /// <param name="normal">由触面指向雪球的外侧法线。</param>
        /// <param name="kind">实际遇到的表面。</param>
        /// <param name="target">触敌时的人物编号。</param>
        internal readonly struct Contact(float fraction, Vector3 point, Vector3 normal, Ending kind, long target = 0)
        {
            /// <summary>触碰时在小段中走过的比例。</summary>
            internal readonly float Fraction = fraction;
            /// <summary>实际触点和从触面向外的法线。</summary>
            internal readonly Vector3 Point = point, Normal = normal;
            /// <summary>碰到的表面种类。</summary>
            internal readonly Ending Kind = kind;
            /// <summary>实际碰到的人物编号。</summary>
            internal readonly long Target = target;
        }

        internal static BodySurfaceMesh CreateGroundShape(float radius) => new(
            new[]
            {
                Vector3.back * radius, Vector3.forward * radius,
                Vector3.right * radius, Vector3.up * radius, Vector3.left * radius, Vector3.down * radius
            },
            new[] { 0, 3, 2, 0, 4, 3, 0, 5, 4, 0, 2, 5, 1, 2, 3, 1, 3, 4, 1, 4, 5, 1, 5, 2 });

        internal static Contact FirstSurface(MapBox map, AbilityHeightField terrain, BodySurfaceMesh shape, float radius,
            in AbilityCapsule before, in AbilityCapsule after, Bounds bounds, ConstructionWorldScope scope,
            string ability, Kingdom kingdom, long sourceId, List<int> faces)
        {
            Contact nearest = new(float.PositiveInfinity, default, default, Ending.Ground);
            FindGround(before.A, after.A, bounds, terrain, shape, radius, ref nearest);
            FindObstruction(before, after, bounds, map, terrain, scope, ability, kingdom, sourceId, faces, ref nearest);
            return nearest;
        }

        /// <summary>平面按球底取真实触点，起伏地面交给共用曲面查询。</summary>
        /// <param name="from">球心前态。</param>
        /// <param name="to">球心后态。</param>
        /// <param name="bounds">该段扫过的共同空间。</param>
        /// <param name="nearest">当前最早的接触。</param>
        private static void FindGround(Vector3 from, Vector3 to, Bounds bounds, AbilityHeightField terrain,
            BodySurfaceMesh shape, float radius, ref Contact nearest)
        {
            Vector3 normal = Vector3.forward;
            float offset = 0f;
            if (terrain == null || terrain.Plane(new Rect(bounds.min.x, bounds.min.y, bounds.size.x, bounds.size.y),
                    out normal, out offset, out _, out _))
            {
                float support = offset + radius * normal.magnitude;
                float start = Vector3.Dot(from, normal) - support, end = Vector3.Dot(to, normal) - support;
                if (end > BodySurfaceSweep.Tolerance || end >= start) return;
                float fraction = Mathf.Clamp01(start / (start - end));
                Vector3 point = Vector3.Lerp(from, to, fraction) - normal.normalized * radius;
                point.z = terrain?.Sample(point.x, point.y) ?? 0f;
                nearest = new Contact(fraction, point, normal.normalized, Ending.Ground);
                return;
            }

            var before = new BodySurfaceTransform(Vector3.zero, from, Quaternion.identity);
            var after = new BodySurfaceTransform(Vector3.zero, to, Quaternion.identity);
            if (BodySurfaceSweep.Find(shape, before, after, terrain, Array.Empty<BodySurfaceObstacle>(), out var hit))
                nearest = new Contact(hit.Fraction, hit.Point, hit.Normal, Ending.Ground);
        }

        /// <summary>墙格、地图边界、模型挡面与敌方屏障按实际球宽截住雪球。</summary>
        /// <param name="before">雪球的前态。</param>
        /// <param name="after">雪球的后态。</param>
        /// <param name="bounds">本小段的扫掠范围。</param>
        /// <param name="nearest">当前最早的接触。</param>
        private static void FindObstruction(in AbilityCapsule before, in AbilityCapsule after, Bounds bounds,
            MapBox map, AbilityHeightField terrain, ConstructionWorldScope scope, string ability, Kingdom kingdom,
            long sourceId, List<int> faces, ref Contact nearest)
        {
            if (ConstructedAbilityService.TryClipSnowball(before, after, kingdom, sourceId,
                    out float barrierAt, out Vector3 barrierPoint, out Vector3 outward) && barrierAt <= nearest.Fraction)
                nearest = new Contact(barrierAt, barrierPoint, outward, Ending.Ward);

            foreach (var obstacle in ConstructedAbilityService.CaptureBodyEnvironment(bounds, terrain))
            {
                BodySurfaceMesh mesh = obstacle.Mesh;
                if (!bounds.Intersects(mesh.Bounds)) continue;
                mesh.Query(bounds, faces);
                foreach (int face in faces)
                {
                    int index = face * 3;
                    Vector3 first = mesh.Points[mesh.Triangles[index]];
                    Vector3 second = mesh.Points[mesh.Triangles[index + 1]];
                    Vector3 third = mesh.Points[mesh.Triangles[index + 2]];
                    if (!AbilityTriangleSweep.Find(before, after, first, second, third, first, second, third,
                            out float fraction, out Vector3 point, out Vector3 inward) || fraction > nearest.Fraction ||
                        fraction == 0f && Vector3.Dot(after.A - before.A, inward) <= 0f) continue;
                    nearest = new Contact(fraction, point, -inward, Ending.Blocked);
                }
            }

            if (scope == null) return;
            int left = Mathf.Max(0, Mathf.FloorToInt(bounds.min.x));
            int right = Mathf.Min(MapBox.width - 1, Mathf.FloorToInt(bounds.max.x));
            int bottom = Mathf.Max(0, Mathf.FloorToInt(bounds.min.y));
            int top = Mathf.Min(MapBox.height - 1, Mathf.FloorToInt(bounds.max.y));
            for (int row = bottom; row <= top; row++)
            for (int column = left; column <= right; column++)
            {
                if (scope.Allows(ability, map.GetTileSimple(column, row))) continue;
                Vector3 centre = new(column + .5f, row + .5f, bounds.center.z);
                var cell = new AbilityCapsule(0, centre, centre, 0f, null,
                    halfExtents: new Vector3(.5f, .5f, bounds.extents.z));
                if (!AbilityPairSweep.Find(before, after, cell, cell, out float fraction, out _, out Vector3 inward) ||
                    fraction > nearest.Fraction) continue;
                AbilityBoxContact.Distance(before, after, cell, cell, fraction, out _, out Vector3 point);
                nearest = new Contact(fraction, point, -inward, Ending.Blocked);
            }
        }
    }
}

namespace Cultiway.Content.Skills
{
    /// <summary>雪球查询已有屏障的首次触面。</summary>
    public sealed partial class ConstructedAbilityService
    {
        /// <summary>沿用现有的屏障扫掠，只取接触位置。</summary>
        /// <param name="before">雪球的前态。</param>
        /// <param name="after">雪球的后态。</param>
        /// <param name="kingdom">来源阵营。</param>
        /// <param name="source">施术人编号。</param>
        /// <param name="fraction">挡住时的小段进度。</param>
        /// <param name="point">挡面的真实触点。</param>
        /// <param name="normal">指向雪球的外侧法线。</param>
        internal static bool TryClipSnowball(in AbilityCapsule before, in AbilityCapsule after, Kingdom kingdom, long source,
            out float fraction, out Vector3 point, out Vector3 normal) =>
            FindBarrier(before, after, kingdom, source, null, false, out _, out fraction, out point, out normal);
    }
}
