using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class RoofPebbleCast
{
    /// <summary>首个实际触点及其朝外方向。只有所选原屋的屋面可结算伤害。</summary>
    /// <param name="fraction">落在本小段上的进度。</param>
    /// <param name="point">挡面上的接触位置。</param>
    /// <param name="normal">从挡面指向石头的方向。</param>
    /// <param name="target">实体编号，墙格等无实体表面记为零。</param>
    /// <param name="roof">是否为下降时触到所选原屋屋面。</param>
    internal readonly struct Touch(float fraction, Vector3 point, Vector3 normal, long target, bool roof)
    {
        /// <summary>接触时的进度、位置、朝外方向和实际对象。</summary>
        internal readonly float Fraction = fraction;
        internal readonly Vector3 Point = point, Normal = normal;
        internal readonly long Target = target;
        internal readonly bool Roof = roof;
    }

    /// <summary>原版贴图每一列实色顶沿的位置和用于落砾的连续高处。</summary>
    /// <param name="top">各列从支点量起的实色顶边，空列为负无穷。</param>
    /// <param name="firstX">原版贴图第一列的左边缘。</param>
    /// <param name="pixel">一个原版像素在世界中的尺寸。</param>
    /// <param name="ridge">连续屋面上选出的落砾列。</param>
    internal sealed class Profile(float[] top, float firstX, float pixel, int ridge)
    {
        /// <summary>实色顶沿、左边缘、原版像素大小和预定落砾列。</summary>
        internal readonly float[] Top = top;
        internal readonly float FirstX = firstX, Pixel = pixel;
        internal readonly int Ridge = ridge;
    }

    /// <summary>同一帧的原版屋身位置、翻面和缩放，地基中线作为屋面投影的深度基准。</summary>
    /// <param name="shape">当前贴图的实色轮廓。</param>
    /// <param name="position">原版绘制支点。</param>
    /// <param name="scale">含原版水平翻面的缩放。</param>
    /// <param name="rotation">原版绘制角度。</param>
    /// <param name="foot">地基中线在地图上的纵向位置。</param>
    internal sealed class RoofPose(Profile shape, Vector3 position, Vector3 scale, Quaternion rotation, float foot)
    {
        /// <summary>当前贴图的顶沿与原版地基中线。</summary>
        internal readonly Profile Shape = shape;
        internal readonly float Foot = foot;

        /// <summary>把原版轮廓像素移到同一世界画面。</summary>
        /// <param name="x">相对于贴图支点的横向位置。</param>
        /// <param name="y">相对于贴图支点的纵向位置。</param>
        internal Vector3 SpritePoint(float x, float y) =>
            position + rotation * Vector3.Scale(new Vector3(x, y), scale);

        /// <summary>从真实屋面选一个远离空边和尖角的落点。</summary>
        internal Vector3 Aim()
        {
            Vector3 point = SpritePoint(Shape.FirstX + (Shape.Ridge + .5f) * Shape.Pixel, Shape.Top[Shape.Ridge]);
            return new Vector3(point.x, Foot, GroundAt(new Vector2(point.x, Foot)) + point.y - Foot);
        }
    }

    /// <summary>同一原版图片只取一次像素。建筑位置、翻转和几何体每帧读取。</summary>
    private readonly RoofProbe probe = new();

    /// <summary>从原版图片逐列读取实色顶边，取中央连续实色区中一段较高的屋面。</summary>
    /// <param name="sprite">原版当前的主贴图。</param>
    private static Profile ReadRoof(Sprite sprite)
    {
        if (sprite == null || !sprite.texture.isReadable) return null;
        Rect rect = sprite.rect;
        int width = (int)rect.width, height = (int)rect.height;
        int atlasX = (int)rect.x, atlasY = (int)rect.y;
        float pixel = 1f / sprite.pixelsPerUnit;
        var top = new float[width];
        int left = width, right = -1;
        for (int column = 0; column < width; column++)
        {
            top[column] = float.NegativeInfinity;
            for (int row = height - 1; row >= 0; row--)
            {
                if (sprite.texture.GetPixel(atlasX + column, atlasY + row).a < .5f) continue;
                top[column] = (row + 1 - sprite.pivot.y) * pixel;
                left = Mathf.Min(left, column);
                right = column;
                break;
            }
        }
        if (right < left) return null;

        int ridge = left;
        float best = float.NegativeInfinity;
        int inset = (right - left) / 4;
        for (int column = left + inset; column <= right - inset; column++)
        {
            float supported = Mathf.Min(top[column], Mathf.Min(top[Mathf.Max(left, column - 1)],
                top[Mathf.Min(right, column + 1)]));
            float score = supported - Mathf.Abs(column - (left + right) * .5f) * pixel * .22f;
            if (score <= best) continue;
            best = score;
            ridge = column;
        }
        return new Profile(top, -sprite.pivot.x * pixel, pixel, ridge);
    }

    /// <summary>用原版当前贴图和绘制姿态把轮廓放回原位。</summary>
    /// <param name="building">实际登记在地图上的建筑。</param>
    private RoofPose RoofFor(Building building) => probe.RoofFor(building);

    internal sealed class RoofProbe
    {
        private readonly Dictionary<Sprite, Profile> profiles = new();
        private readonly HashSet<Building> buildings = new();
        private readonly List<int> faces = new();
        private readonly Dictionary<long, AbilityCapsule> previousBodies = new(), bodies = new();

        internal RoofPose RoofFor(Building building) => ReadPose(building, profiles);

        internal void Capture(MapBox map, Actor source, Vector3 launch) => CaptureBodies(map, source, launch, bodies);

        internal void Remember()
        {
            previousBodies.Clear();
            foreach (var body in bodies) previousBodies.Add(body.Key, body.Value);
        }

        internal Touch First(MapBox map, Building house, Kingdom kingdom, long sourceId, Vector3 from, Vector3 to,
            float radius, bool descending, float frameStart, float frameEnd)
        {
            var first = new AbilityCapsule(0, from, from, radius, null);
            var last = new AbilityCapsule(0, to, to, radius, null);
            Bounds area = AbilityContactIndex.Swept(first, last);
            area.Expand(.00004f);
            var hit = new Touch(float.PositiveInfinity, default, default, 0, false);
            FindWalls(first, last, area, kingdom, sourceId, faces, ref hit);
            FindBuildings(map, house, first, last, area, descending, buildings, profiles, ref hit);
            foreach (var body in bodies)
            {
                AbilityCapsule previous = previousBodies.TryGetValue(body.Key, out var before) ? before : body.Value;
                AbilityCapsule firstBody = previous.At(body.Value, frameStart), lastBody = previous.At(body.Value, frameEnd);
                if (!AbilityPairSweep.Find(first, last, firstBody, lastBody,
                    out float fraction, out Vector3 point, out Vector3 normal) || !Earlier(fraction, false, body.Key, hit))
                    continue;
                hit = new Touch(fraction, point, -normal, body.Key, false);
            }
            return hit;
        }
    }

    private static RoofPose ReadPose(Building building, Dictionary<Sprite, Profile> profiles)
    {
        Sprite sprite = building.calculateMainSprite();
        if (sprite == null) return null;
        if (!profiles.TryGetValue(sprite, out Profile roof)) profiles.Add(sprite, roof = ReadRoof(sprite));
        if (roof == null) return null;
        Vector3 scale = building.getCurrentScale();
        if (building.flip_x) scale.x = -scale.x;
        return new RoofPose(roof, building.cur_transform_position, scale,
            Quaternion.Euler(building.current_rotation), building.current_tile.posV3.y);
    }

    /// <summary>采集附近在场人物的原版身体位置，人物只阻挡，阵营不影响空间接触。</summary>
    private void CaptureBodies() => probe.Capture(Map, Source, launch);

    private static void CaptureBodies(MapBox map, Actor source, Vector3 launch, Dictionary<long, AbilityCapsule> bodies)
    {
        bodies.Clear();
        WorldTile tile = TileAt(map, launch);
        if (tile == null) return;
        foreach (Actor actor in Finder.getUnitsFromChunk(tile, 2))
        {
            if (actor == null || actor == source || !actor.isAlive() || actor.isInsideSomething() ||
                actor.isInMagnet() || (actor.current_position - (Vector2)launch).sqrMagnitude > 64f) continue;
            Vector3 foot = SpatialActorPose.Foot(actor);
            foot.z += GroundAt(foot);
            bodies[actor.id] = ActorHitBoundary.Create(foot, SpatialActorPose.Height(actor), Vector3.zero);
        }
    }

    /// <summary>保存本帧人物位置，下一帧用前后两态同时比较。</summary>
    private void RememberBodies() => probe.Remember();

    /// <summary>按真实时间比较墙、建筑和人物的首触点。同一时刻有挡物时先截断弹道。</summary>
    /// <param name="start">小段的开始时点。</param>
    /// <param name="end">小段的结束时点。</param>
    /// <param name="elapsed">当前游戏帧的实际时点。</param>
    private void Sweep(float start, float end, float elapsed)
    {
        Vector3 from = centre, to = CentreAt(end);
        float frameStart = Mathf.InverseLerp(time, elapsed, start), frameEnd = Mathf.InverseLerp(time, elapsed, end);
        Touch hit = probe.First(Map, house, kingdom, sourceId, from, to, Radius,
            Progress(start) >= .64f && to.z < from.z, frameStart, frameEnd);
        if (hit.Fraction <= 1f)
        {
            centre = Vector3.Lerp(from, to, hit.Fraction);
            Break(hit, Mathf.Lerp(start, end, hit.Fraction));
        }
        else centre = to;
    }

    /// <summary>复用共同世界的原版墙面、边界和场景实体表面，只读取它们的首个触点。</summary>
    /// <param name="first">上一个实际石心范围。</param>
    /// <param name="last">本小段末端的石心范围。</param>
    /// <param name="area">实际扫过的空间。</param>
    /// <param name="hit">截至此刻的最早接触。</param>
    private static void FindWalls(in AbilityCapsule first, in AbilityCapsule last, Bounds area, Kingdom kingdom,
        long sourceId, List<int> faces, ref Touch hit)
    {
        foreach (var obstacle in ConstructedAbilityService.CaptureBodyEnvironment(area, ConstructedAbilityService.BodyTerrain))
        {
            BodySurfaceMesh mesh = obstacle.Mesh;
            if (!mesh.Bounds.Intersects(area)) continue;
            mesh.Query(area, faces);
            foreach (int face in faces)
            {
                int index = face * 3;
                Vector3 corner = mesh.Points[mesh.Triangles[index]], along = mesh.Points[mesh.Triangles[index + 1]],
                    across = mesh.Points[mesh.Triangles[index + 2]];
                if (!AbilityTriangleSweep.Find(first, last, corner, along, across, corner, along, across,
                        out float at, out Vector3 point, out Vector3 normal) || !Earlier(at, false, 0, hit)) continue;
                hit = new Touch(at, point, -normal, 0L, false);
            }
        }

        if (ConstructedAbilityService.TryClipRoofPebble(first, last, kingdom, sourceId,
                out float fraction, out Vector3 contact, out Vector3 outward) &&
            Earlier(fraction, false, 0, hit))
            hit = new Touch(fraction, contact, outward, 0, false);
    }

    /// <summary>用当前格子上的原版实体截住石头。房屋占地负责找候选，实色轮廓决定接触高度。</summary>
    /// <param name="first">石身前态。</param>
    /// <param name="last">石身后态。</param>
    /// <param name="area">本小段实际扫过区域。</param>
    /// <param name="descending">是否到了向下折落的尾段。</param>
    /// <param name="hit">截至此刻的最早接触。</param>
    private static void FindBuildings(MapBox map, Building house, in AbilityCapsule first, in AbilityCapsule last,
        Bounds area, bool descending, HashSet<Building> buildings, Dictionary<Sprite, Profile> profiles, ref Touch hit)
    {
        buildings.Clear();
        buildings.Add(house);
        for (int row = Mathf.FloorToInt(area.min.y) - 1; row <= Mathf.FloorToInt(area.max.y) + 1; row++)
        for (int column = Mathf.FloorToInt(area.min.x) - 1; column <= Mathf.FloorToInt(area.max.x) + 1; column++)
            if (map.GetTile(column, row)?.building is { current_tile: not null } building && building.isAlive())
                buildings.Add(building);

        foreach (Building building in buildings)
        {
            if (ReadPose(building, profiles) is not { } roof || roof.Foot + .45f < area.min.y || roof.Foot - .45f > area.max.y)
                continue;
            Profile profile = roof.Shape;
            for (int column = 0; column < profile.Top.Length; column++)
            {
                float top = profile.Top[column];
                if (float.IsNegativeInfinity(top)) continue;
                float x = profile.FirstX + column * profile.Pixel;
                Vector3 left = roof.SpritePoint(x, top), right = roof.SpritePoint(x + profile.Pixel, top);
                float minX = Mathf.Min(left.x, right.x), maxX = Mathf.Max(left.x, right.x);
                if (maxX < area.min.x || minX > area.max.x) continue;
                float baseHeight = GroundAt(new Vector2((minX + maxX) * .5f, roof.Foot));
                float height = (left.y + right.y) * .5f - roof.Foot;
                if (height <= 0f || baseHeight + height < area.min.z) continue;
                Vector3 middle = new((minX + maxX) * .5f, roof.Foot, baseHeight + height * .5f);
                var obstacle = new AbilityCapsule(0, middle, middle, 0f, null,
                    halfExtents: new Vector3((maxX - minX) * .5f, .45f, height * .5f));
                if (!AbilityPairSweep.Find(first, last, obstacle, obstacle, out float at, out _, out _)) continue;
                AbilityBoxContact.Distance(first, last, obstacle, obstacle, at, out Vector3 rock, out Vector3 point);
                Vector3 normal = (rock - point).normalized;
                bool targetRoof = building == house && descending && normal.z > .45f &&
                    point.z >= baseHeight + height - .00005f;
                if (Earlier(at, targetRoof, building.id, hit))
                    hit = new Touch(at, point, normal, building.id, targetRoof);
            }
        }
    }

    /// <summary>同一时点挡物先于屋面，实体同点时按编号稳定取首触。</summary>
    /// <param name="at">待比对的接触进度。</param>
    /// <param name="roof">是否为可受击屋面。</param>
    /// <param name="target">实际接触实体编号。</param>
    /// <param name="current">已经找到的首触。</param>
    private static bool Earlier(float at, bool roof, long target, in Touch current) =>
        at < current.Fraction || at == current.Fraction && (roof != current.Roof ? !roof : target < current.Target);
}
