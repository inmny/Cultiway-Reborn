using System.Collections.Generic;
using Cultiway.Core.Visuals;
using UnityEngine;

namespace Cultiway.Core.Skills;

/// <summary>局部作用面，按显示模型的同一顺序拆成三角形。</summary>
internal sealed class AbilityMeshSurface
{
    private readonly BodySurfaceMesh mesh;
    private readonly int[] order;
    private readonly Node[] nodes;
    internal Bounds Bounds => mesh.Bounds;
    internal int FaceCount => order.Length;

    private readonly struct Node(Bounds bounds, int first, int count, int right)
    {
        internal readonly Vector3 Centre = bounds.center, Half = bounds.extents;
        internal readonly int First = first, Count = count, Right = right;
    }

    internal AbilityMeshSurface(IEnumerable<Vector3[]> faces)
    {
        mesh = new BodySurfaceMesh(faces);
        order = new int[mesh.Faces.Length];
        for (int i = 0; i < order.Length; i++) order[i] = i;
        var tree = new List<Node>();
        if (order.Length != 0) Split(tree, 0, order.Length);
        nodes = tree.ToArray();
    }

    // 先序存储，左子树紧跟父节点。建树只改变访问次序，原面号仍用于并列裁决。
    private int Split(List<Node> tree, int start, int count)
    {
        int root = tree.Count;
        Bounds bounds = mesh.Faces[order[start]];
        for (int i = start + 1; i < start + count; i++) bounds.Encapsulate(mesh.Faces[order[i]]);
        tree.Add(new Node(bounds, start, count, 0));
        if (count <= 4) return root;
        Vector3 size = bounds.size;
        int axis = size.x > size.y ? 0 : 1;
        if (size.z > size[axis]) axis = 2;
        System.Array.Sort(order, start, count, Comparer<int>.Create((a, b) =>
            mesh.Faces[a].center[axis].CompareTo(mesh.Faces[b].center[axis])));
        int left = count / 2;
        Split(tree, start, left);
        int right = Split(tree, start + left, count - left);
        tree[root] = new Node(bounds, start, 0, right);
        return root;
    }

    /// <summary>单次姿态的查询暂存。树只读，整阵及不同世界可同时访问。</summary>
    internal struct Search
    {
        private readonly Vector3 a, b, mid, half;
        private readonly float tolerance;
        private readonly bool plane;
        private Matrix4x4 frame;
        private int best;
        internal float Distance;
        internal Vector3 Point, Normal;

        internal Search(in AbilityCapsule target, bool plane)
        {
            this = default;
            this.plane = plane;
            a = target.A;
            b = target.B;
            mid = (a + b) * .5f;
            half = Vector3.Max(mid - a, mid - b);
            tolerance = target.Radius + .00001f;
        }

        internal bool Nearest(AbilityMeshSurface surface, in Matrix4x4 pose, bool indexed)
        {
            frame = pose;
            best = int.MaxValue;
            Distance = float.PositiveInfinity;
            if (indexed && surface.nodes.Length > 1) Visit(surface, 0);
            else for (int i = 0; i < surface.FaceCount && best == int.MaxValue; i++) Test(surface.mesh, i);
            return best != int.MaxValue;
        }

        // 仿射变换后的包围盒在每个轴上的投影，保留镜像、非等比缩放和建筑平面。
        private float Lower(in Node node)
        {
            Vector3 d = frame.MultiplyPoint3x4(node.Centre) - mid, h = node.Half;
            float x = Mathf.Max(0f, Mathf.Abs(d.x) - half.x - Mathf.Abs(frame.m00)*h.x - Mathf.Abs(frame.m01)*h.y - Mathf.Abs(frame.m02)*h.z);
            float y = Mathf.Max(0f, Mathf.Abs(d.y) - half.y - Mathf.Abs(frame.m10)*h.x - Mathf.Abs(frame.m11)*h.y - Mathf.Abs(frame.m12)*h.z);
            float z = Mathf.Max(0f, Mathf.Abs(d.z) - half.z - Mathf.Abs(frame.m20)*h.x - Mathf.Abs(frame.m21)*h.y - Mathf.Abs(frame.m22)*h.z);
            return x*x + y*y + z*z;
        }

        private void Visit(AbilityMeshSurface surface, int index)
        {
            ref readonly Node node = ref surface.nodes[index];
            if (node.Count != 0)
            {
                for (int i = node.First; i < node.First + node.Count; i++)
                    if (surface.order[i] < best) Test(surface.mesh, surface.order[i]);
                return;
            }
            int left = index + 1, right = node.Right;
            float l = Lower(surface.nodes[left]), r = Lower(surface.nodes[right]);
            // 两子树都要保留可能更早接触的面。大地图坐标的浮点舍入只影响剪枝余量。
            float slack = .00002f + (Mathf.Abs(mid.x) + Mathf.Abs(mid.y) + Mathf.Abs(mid.z)) * .0000005f;
            float limit = Mathf.Max(Distance, tolerance) + slack;
            if (Mathf.Min(l, r) > limit * limit) return;
            Visit(surface, l <= r ? left : right);
            limit = Mathf.Max(Distance, tolerance) + slack;
            if (Mathf.Max(l, r) <= limit * limit) Visit(surface, l <= r ? right : left);
        }

        private void Test(BodySurfaceMesh mesh, int id)
        {
            int i = id * 3;
            Vector3 p = frame.MultiplyPoint3x4(mesh.Points[mesh.Triangles[i]]);
            Vector3 q = frame.MultiplyPoint3x4(mesh.Points[mesh.Triangles[i + 1]]);
            Vector3 r = frame.MultiplyPoint3x4(mesh.Points[mesh.Triangles[i + 2]]);
            float distance = AbilityTriangleSweep.Segment(a, b, p, q, r, out Vector3 axis, out Vector3 face);
            Distance = Mathf.Min(Distance, distance);
            if (distance > tolerance) return;
            best = id;
            Point = face;
            Normal = (axis - face).normalized;
            if (!plane && Normal.sqrMagnitude < .00001f) Normal = Vector3.Cross(q - p, r - p).normalized;
        }
    }
}

/// <summary>以同一份模型姿态连续检查真实表面，包围范围只负责筛选。</summary>
internal readonly struct AbilityMeshSweep
{
    private readonly AbilityMeshSurface surface;
    private readonly Matrix4x4 before, after;
    private readonly AbilitySweepTurn turn;
    private readonly float speed;
    internal readonly Bounds Bounds;

    internal bool IsActive => surface != null;

    internal AbilityMeshSweep(AbilityMeshSurface surface, in SpatialVisualMeshInstance from,
        in SpatialVisualMeshInstance to, AbilityHeightField terrain)
    {
        this.surface = surface;
        Vector3 start = AtTerrain(from, terrain), end = AtTerrain(to, terrain);
        before = Matrix4x4.TRS(start, from.Rotation, from.Scale);
        after = Matrix4x4.TRS(end, to.Rotation, to.Scale);
        turn = new AbilitySweepTurn(new AbilitySweepPose(start, from.Rotation), new AbilitySweepPose(end, to.Rotation));
        speed = 0f;
        float padding = 0f;
        var bounds = new Bounds(before.MultiplyPoint3x4(surface.Bounds.min), Vector3.zero);
        Vector3 min = surface.Bounds.min, max = surface.Bounds.max;
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = new((i & 1) == 0 ? min.x : max.x,
                (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
            Vector3 a = before.MultiplyPoint3x4(corner), b = after.MultiplyPoint3x4(corner);
            turn.Measure(a, b, out float travel, out float deviation);
            speed = Mathf.Max(speed, travel);
            padding = Mathf.Max(padding, deviation);
            bounds.Encapsulate(a);
            bounds.Encapsulate(b);
        }
        bounds.Expand(padding * 2f + .00004f);
        Bounds = bounds;
    }

    /// <summary>沿原扫掠找首次接触，并保留刃面实际位置和朝向。</summary>
    internal bool Find(in AbilityCapsule target, bool plane, out Vector3 point, out Vector3 normal) =>
        Find(target, plane, out point, out normal, out _);

    internal bool Find(in AbilityCapsule target, bool plane, out Vector3 point, out Vector3 normal, out float fraction) =>
        Trace(target, plane, true, out point, out normal, out fraction);

    internal bool Trace(in AbilityCapsule target, bool plane, bool indexed, out Vector3 point, out Vector3 normal, out float fraction)
    {
        point = normal = default;
        fraction = 0f;
        Bounds limits = Bounds;
        if (plane)
        {
            Vector3 center = limits.center, size = limits.size;
            center.z = size.z = 0f;
            limits = new Bounds(center, size);
        }
        if (!limits.Intersects(AbilityContactIndex.Swept(target, target))) return false;

        var search = new AbilityMeshSurface.Search(target, plane);
        float at = 0f;
        for (int step = 0; step < 128; step++)
        {
            Matrix4x4 frame = turn.Frame(before, after, at);
            // 建筑仍按平面占地判断，刃部先按真实的俯仰和转向移动，再投到平面。
            if (plane) frame.SetRow(2, Vector4.zero);
            if (search.Nearest(surface, frame, indexed))
            {
                fraction = at;
                point = search.Point;
                normal = search.Normal;
                return true;
            }

            // 最近面距离与任意顶点的最大移动速度给出下一步的安全前进量。
            if (speed <= 1e-10f) return false;
            at += (search.Distance - target.Radius) / speed;
            if (at > 1f) return false;
        }

        return false;
    }

    private static Vector3 AtTerrain(in SpatialVisualMeshInstance pose, AbilityHeightField terrain)
        => pose.Position + Vector3.forward * (terrain?.Sample(pose.GroundAnchor.x, pose.GroundAnchor.y) ?? 0f);
}
