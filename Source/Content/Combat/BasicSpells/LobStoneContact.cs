using System;
using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells
{
    /// <summary>用共用的身体、墙面和地表查询决定实际碎裂点。</summary>
    internal sealed partial class LobStoneCast
    {
        /// <summary>分开记录敌人、地面和挡物，结算与画面共用这一结果。</summary>
        private enum Ending { Enemy, Ground, Blocked }

        /// <summary>同一小步的首次接触，法线朝向岩石一侧。</summary>
        /// <param name="fraction">岩石走过本小步的比例。</param>
        /// <param name="point">实际触点的世界位置。</param>
        /// <param name="normal">离开触面的方向。</param>
        /// <param name="kind">碰到的表面种类。</param>
        /// <param name="target">触敌时的人物编号。</param>
        private readonly struct Contact(float fraction, Vector3 point, Vector3 normal, Ending kind, long target = 0)
        {
            /// <summary>岩石走过本小步的比例。</summary>
            internal readonly float Fraction = fraction;
            /// <summary>实际触点及离开触面的方向。</summary>
            internal readonly Vector3 Point = point, Normal = normal;
            /// <summary>触点种类与实际碰到的人物。</summary>
            internal readonly Ending Kind = kind;
            internal readonly long Target = target;
        }

        /// <summary>非平坦地形使用共用曲面扫掠。底点与空中岩石半径一致，坡面也可接住岩块。</summary>
        private static readonly BodySurfaceMesh GroundShape = new(
            new[]
            {
                Vector3.back * Radius, Vector3.forward * Radius,
                Vector3.right * Radius, Vector3.up * Radius, Vector3.left * Radius, Vector3.down * Radius
            },
            new[] { 0, 3, 2, 0, 4, 3, 0, 5, 4, 0, 2, 5, 1, 2, 3, 1, 3, 4, 1, 4, 5, 1, 5, 2 });

        /// <summary>保留前后两帧的真实身体范围，以及本步要查询的环境面。</summary>
        private readonly List<CombatTargeting.TargetBody> bodies = new();
        private readonly Dictionary<long, AbilityCapsule> previousBodies = new();
        private readonly HashSet<long> excluded = new();
        private readonly List<int> faces = new();

        /// <summary>用共用敌我规则采集投掷路线附近的人物。</summary>
        private void CaptureBodies() => CombatTargeting.CaptureBodies(launch, Range, enemies, excluded, bodies);

        /// <summary>保留本帧边界，下一帧人物移动和岩石飞行使用同步时间。</summary>
        private void RememberBodies()
        {
            previousBodies.Clear();
            foreach (var body in bodies) previousBodies[body.Id] = body.Boundary;
        }

        /// <summary>在同一个短段上比较地面、挡物与敌人；同一时点优先挡物。</summary>
        /// <param name="start">本小段起始时刻。</param>
        /// <param name="end">本小段结束时刻。</param>
        /// <param name="elapsed">当前原版帧的时刻。</param>
        private void Sweep(float start, float end, float elapsed)
        {
            Vector3 from = CentreAt(start), to = CentreAt(end);
            var first = new AbilityCapsule(0, from, from, Radius, null);
            var last = new AbilityCapsule(0, to, to, Radius, null);
            Bounds bounds = AbilityContactIndex.Swept(first, last);
            bounds.Expand(.00004f);
            var nearest = new Contact(float.PositiveInfinity, default, default, Ending.Blocked);
            FindObstacles(first, last, bounds, ref nearest);
            FindGround(from, to, bounds, ref nearest);

            float frameStart = Mathf.InverseLerp(time, elapsed, start), frameEnd = Mathf.InverseLerp(time, elapsed, end);
            foreach (var body in bodies)
            {
                AbilityCapsule current = body.Boundary;
                if (!previousBodies.TryGetValue(body.Id, out AbilityCapsule previous)) previous = current;
                AbilityCapsule before = WorldBody(previous.At(current, frameStart));
                AbilityCapsule after = WorldBody(previous.At(current, frameEnd));
                if (!AbilityPairSweep.Find(first, last, before, after, out float at, out Vector3 hit, out Vector3 normal) ||
                    at > nearest.Fraction || at == nearest.Fraction && (nearest.Target == 0 || body.Id >= nearest.Target) ||
                    !Allows(Vector3.Lerp(before.A, after.A, at)) || !Allows(hit)) continue;
                nearest = new Contact(at, hit, -normal, Ending.Enemy, body.Id);
            }

            float reach = nearest.Fraction <= 1f ? Mathf.Lerp(start, end, nearest.Fraction) : end;
            if (apexAt > ReleaseAt && apexAt >= start && apexAt < reach)
                Note("飞岩过顶", CentreAt(apexAt), apexAt, PixelFx.EffectEventKind.Active);
            if (nearest.Fraction <= 1f) Break(reach, Vector3.Lerp(from, to, nearest.Fraction), nearest);
        }

        /// <summary>共用身体边界以原版脚下高度采集；加上所在位置的地表才能与世界岩心比较。</summary>
        /// <param name="body">当前取样时点的身体范围。</param>
        private AbilityCapsule WorldBody(in AbilityCapsule body)
        {
            Vector3 rise = Vector3.forward * GroundAt(body.A);
            return new AbilityCapsule(0, body.A + rise, body.B + rise, body.Radius, null);
        }

        /// <summary>共用地表为平面时沿球底精确定位；曲面交给共用的实体地面扫掠。</summary>
        /// <param name="from">岩心前态。</param>
        /// <param name="to">岩心后态。</param>
        /// <param name="bounds">岩石本段扫过的区域。</param>
        /// <param name="nearest">当前已找到的最早接触。</param>
        private void FindGround(Vector3 from, Vector3 to, Bounds bounds, ref Contact nearest)
        {
            Vector3 normal = Vector3.forward;
            float offset = 0f;
            if (terrain == null || terrain.Plane(new Rect(bounds.min.x, bounds.min.y, bounds.size.x, bounds.size.y),
                    out normal, out offset, out _, out _))
            {
                float support = offset + Radius * normal.magnitude;
                float before = Vector3.Dot(normal, from) - support, after = Vector3.Dot(normal, to) - support;
                if (after > BodySurfaceSweep.Tolerance || after >= before) return;
                float at = Mathf.Clamp01(before / (before - after));
                if (at >= nearest.Fraction) return;
                Vector3 contact = Vector3.Lerp(from, to, at) - normal.normalized * Radius;
                contact.z = GroundAt(contact);
                nearest = new Contact(at, contact, normal.normalized, Ending.Ground);
                return;
            }

            var start = new BodySurfaceTransform(Vector3.zero, from, Quaternion.identity);
            var end = new BodySurfaceTransform(Vector3.zero, to, Quaternion.identity);
            if (BodySurfaceSweep.Find(GroundShape, start, end, terrain, Array.Empty<BodySurfaceObstacle>(), out var hit) &&
                hit.Fraction < nearest.Fraction)
                nearest = new Contact(hit.Fraction, hit.Point, hit.Normal, Ending.Ground);
        }

        /// <summary>用共用有限墙面、场景模型和敌方屏障裁掉最早受阻后的路径。</summary>
        /// <param name="first">岩石的前态。</param>
        /// <param name="last">岩石的后态。</param>
        /// <param name="bounds">真实扫掠范围。</param>
        /// <param name="nearest">当前最早接触。</param>
        private void FindObstacles(in AbilityCapsule first, in AbilityCapsule last, Bounds bounds, ref Contact nearest)
        {
            if (order.WorldScope != null) FindScopeEdge(first, last, bounds, ref nearest);
            if (ConstructedAbilityService.TryClipLobStone(first, last, kingdom, sourceId,
                    out float barrierAt, out Vector3 barrierPoint, out Vector3 barrierNormal) && barrierAt < nearest.Fraction)
                nearest = new Contact(barrierAt, barrierPoint, barrierNormal, Ending.Blocked);

            foreach (var obstacle in ConstructedAbilityService.CaptureBodyEnvironment(bounds, terrain))
            {
                BodySurfaceMesh mesh = obstacle.Mesh;
                if (!bounds.Intersects(mesh.Bounds)) continue;
                mesh.Query(bounds, faces);
                foreach (int face in faces)
                {
                    int index = face * 3;
                    Vector3 corner = mesh.Points[mesh.Triangles[index]];
                    Vector3 along = mesh.Points[mesh.Triangles[index + 1]];
                    Vector3 across = mesh.Points[mesh.Triangles[index + 2]];
                    if (!AbilityTriangleSweep.Find(first, last, corner, along, across, corner, along, across,
                            out float at, out Vector3 point, out Vector3 normal) || at >= nearest.Fraction ||
                        at == 0f && Vector3.Dot(last.A - first.A, normal) <= 0f) continue;
                    nearest = new Contact(at, point, -normal, Ending.Blocked);
                }
            }
        }

        /// <summary>受任务限制时，用同一块岩石的实际宽度裁掉进入禁止格的路段。</summary>
        /// <param name="first">岩石的前态。</param>
        /// <param name="last">岩石的后态。</param>
        /// <param name="bounds">本小步实际扫过的范围。</param>
        /// <param name="nearest">当前最早接触。</param>
        private void FindScopeEdge(in AbilityCapsule first, in AbilityCapsule last, Bounds bounds, ref Contact nearest)
        {
            int left = Mathf.Max(0, Mathf.FloorToInt(bounds.min.x)), right = Mathf.Min(MapBox.width - 1, Mathf.FloorToInt(bounds.max.x));
            int bottom = Mathf.Max(0, Mathf.FloorToInt(bounds.min.y)), top = Mathf.Min(MapBox.height - 1, Mathf.FloorToInt(bounds.max.y));
            for (int row = bottom; row <= top; row++)
            for (int column = left; column <= right; column++)
            {
                WorldTile tile = Map.GetTileSimple(column, row);
                if (order.WorldScope.Allows(AbilityId, tile)) continue;
                Vector3 centre = new(column + .5f, row + .5f, bounds.center.z);
                var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, bounds.extents.z));
                if (!AbilityPairSweep.Find(first, last, cell, cell, out float at, out _, out Vector3 normal) ||
                    at >= nearest.Fraction) continue;
                AbilityBoxContact.Distance(first, last, cell, cell, at, out _, out Vector3 point);
                nearest = new Contact(at, point, -normal, Ending.Blocked);
            }
        }

        /// <summary>实际触敌位置及人物脚下仍须在任务许可内。</summary>
        /// <param name="point">地图上的实际接触点或人物位置。</param>
        private bool Allows(Vector2 point)
        {
            WorldTile tile = Map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
            return tile != null && order.WorldScope?.Allows(AbilityId, tile) != false;
        }
    }
}

namespace Cultiway.Content.Skills
{
    /// <summary>飞岩使用正式屏障的现有空间接触入口。</summary>
    public sealed partial class ConstructedAbilityService
    {
        /// <summary>按岩石的共同世界高度查询首次敌方挡面，只取其接触资料。</summary>
        /// <param name="from">岩石在共同世界中的前态。</param>
        /// <param name="to">岩石在共同世界中的后态。</param>
        /// <param name="kingdom">出手时的攻击阵营。</param>
        /// <param name="source">出手者编号。</param>
        /// <param name="fraction">碰到屏障时走过的比例。</param>
        /// <param name="point">共用世界里的真实挡面触点。</param>
        /// <param name="normal">从挡面指向岩石的方向。</param>
        internal static bool TryClipLobStone(in AbilityCapsule from, in AbilityCapsule to, Kingdom kingdom, long source,
            out float fraction, out Vector3 point, out Vector3 normal) =>
            FindBarrier(from, to, kingdom, source, null, false, out _, out fraction, out point, out normal);
    }
}
