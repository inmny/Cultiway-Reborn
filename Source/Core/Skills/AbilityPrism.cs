using UnityEngine;

namespace Cultiway.Core.Skills;

/// <summary>有限厚度的凸形作用面。轮廓留在制作坐标，姿态取自部位的实际变换。</summary>
internal sealed class AbilityPrism
{
    internal static readonly Vector2[] Rectangle = { new(-1, -1), new(1, -1), new(1, 1), new(-1, 1) };
    private readonly Vector2[] outline;
    private readonly Matrix4x4 transform;

    internal AbilityPrism(Vector2[] outline, Matrix4x4 transform)
    {
        this.outline = outline;
        this.transform = transform;
    }

    internal Frame Pose => new(outline, transform);
    /// <summary>轮廓两轴的实际缩放，供以同一形体定义圆形范围的结算使用。</summary>
    internal float OutlineScale => Mathf.Max(transform.GetColumn(0).magnitude, transform.GetColumn(2).magnitude);

    internal AbilityPrism Move(Matrix4x4 world) => new(outline, world * transform);
    internal bool SharesOutline(AbilityPrism other) => other != null && ReferenceEquals(outline, other.outline);
    internal AbilityPrism At(AbilityPrism to, in AbilitySweepTurn turn, float at) =>
        at <= 0f ? this : at >= 1f ? to : new(outline, turn.Frame(transform, to.transform, at));

    internal float MotionTo(AbilityPrism to, in AbilitySweepTurn turn, out float padding)
    {
        float maximum = 0f;
        padding = 0f;
        Frame a = Pose, b = to.Pose;
        for (int i = 0; i < a.VertexCount; i++)
        {
            turn.Measure(a.Vertex(i), b.Vertex(i), out float speed, out float deviation);
            maximum = Mathf.Max(maximum, speed);
            padding = Mathf.Max(padding, deviation);
        }
        return maximum;
    }

    /// <summary>同一轮廓的前后顶点同时确定扫掠范围和表面速度上界。</summary>
    internal Bounds SweptBounds(AbilityPrism to, in AbilitySweepTurn turn, out float speed)
    {
        Frame before = Pose, after = to.Pose;
        Vector3 first = before.Vertex(0), last = after.Vertex(0);
        var startBounds = new Bounds(first, Vector3.zero);
        var endBounds = new Bounds(last, Vector3.zero);
        turn.Measure(first, last, out float firstSpeed, out float firstPadding);
        speed = Mathf.Max(0f, firstSpeed);
        float padding = Mathf.Max(0f, firstPadding);
        for (int i = 1; i < before.VertexCount; i++)
        {
            Vector3 start = before.Vertex(i), end = after.Vertex(i);
            startBounds.Encapsulate(start);
            endBounds.Encapsulate(end);
            turn.Measure(start, end, out float measured, out float deviation);
            speed = Mathf.Max(speed, measured);
            padding = Mathf.Max(padding, deviation);
        }
        startBounds.Encapsulate(endBounds);
        startBounds.Expand(2f * padding + .00004f);
        return startBounds;
    }

    internal Vector3 VelocityTo(AbilityPrism to, in AbilitySweepTurn turn, Vector3 point, float at)
    {
        Vector3 local = turn.Frame(transform, to.transform, at).inverse.MultiplyPoint3x4(point);
        return turn.Velocity(transform.MultiplyPoint3x4(local), to.transform.MultiplyPoint3x4(local), at);
    }

    internal static Frame Sample(in AbilityCapsule from, in AbilityCapsule to, in AbilitySweepTurn turn, float at)
    {
        if (to.Prism != null) return new Frame(to.Prism.outline, turn.Frame(from.Prism.transform, to.Prism.transform, at));
        return new Frame(Rectangle, Matrix4x4.TRS(Vector3.Lerp(from.A, to.A, at), Quaternion.identity,
            Vector3.Lerp(from.HalfExtents, to.HalfExtents, at)));
    }

    /// <summary>同一时点的形状，距离查询只读数值并复用同一局部轮廓。</summary>
    internal readonly unsafe struct Frame
    {
        private readonly Vector2[] outline;
        private readonly Matrix4x4 localToWorld;
        internal int VertexCount => outline.Length * 2;
        private int FaceCount => 4 * outline.Length - 4;
        private int EdgeCount => 3 * outline.Length;

        internal Frame(Vector2[] outline, Matrix4x4 localToWorld)
        {
            this.outline = outline;
            this.localToWorld = localToWorld;
        }

        internal Vector3 Vertex(int index)
        {
            Vector2 p = outline[index % outline.Length];
            return localToWorld.MultiplyPoint3x4(new Vector3(p.x, index < outline.Length ? -1f : 1f, p.y));
        }

        internal Bounds Bounds()
        {
            var bounds = new Bounds(Vertex(0), Vector3.zero);
            for (int i = 1; i < VertexCount; i++) bounds.Encapsulate(Vertex(i));
            return bounds;
        }

        private void WorldVertices(Vector3* vertices)
        {
            int count = outline.Length;
            for (int i = 0; i < count; i++)
            {
                Vector2 point = outline[i];
                vertices[i] = localToWorld.MultiplyPoint3x4(new Vector3(point.x, -1f, point.y));
                vertices[i + count] = localToWorld.MultiplyPoint3x4(new Vector3(point.x, 1f, point.y));
            }
        }

        private void Face(Vector3* vertices, int face, out Vector3 a, out Vector3 b, out Vector3 c)
        {
            int count = outline.Length, cap = count - 2;
            if (face < 2 * cap)
            {
                int first = face < cap ? 0 : count, offset = face % cap;
                a = vertices[first]; b = vertices[first + offset + 1]; c = vertices[first + offset + 2];
                return;
            }
            face -= 2 * cap;
            int left = face / 2, right = (left + 1) % count;
            a = vertices[left]; c = vertices[right + count];
            b = vertices[(face & 1) == 0 ? right : left + count];
        }

        private void Edge(Vector3* vertices, int index, out Vector3 p, out Vector3 q)
        {
            int count = outline.Length, i = index % count, ring = index / count;
            p = vertices[i + (ring == 1 ? count : 0)];
            q = vertices[ring == 2 ? i + count : (i + 1) % count + ring * count];
        }

        private bool Contains(Vector3 point, Matrix4x4 inverse)
        {
            Vector3 local = inverse.MultiplyPoint3x4(point);
            if (Mathf.Abs(local.y) > 1f) return false;
            for (int i = 0; i < outline.Length; i++)
            {
                Vector2 a = outline[i], b = outline[(i + 1) % outline.Length];
                if ((b.x - a.x) * (local.z - a.y) < (b.y - a.y) * (local.x - a.x)) return false;
            }
            return true;
        }

        internal float Line(Vector3 start, Vector3 end, out Vector3 solid, out Vector3 line)
        {
            Vector3* vertices = stackalloc Vector3[VertexCount];
            WorldVertices(vertices);
            return Line(vertices, localToWorld.inverse, start, end, out solid, out line);
        }

        private float Line(Vector3* vertices, in Matrix4x4 inverse, Vector3 start, Vector3 end,
            out Vector3 solid, out Vector3 line)
        {
            if (inverse.m33 != 0f && Contains(start, inverse)) { solid = line = start; return 0f; }
            if (inverse.m33 != 0f && Contains(end, inverse)) { solid = line = end; return 0f; }
            float best = float.PositiveInfinity;
            solid = line = default;
            for (int i = 0; i < FaceCount; i++)
            {
                Face(vertices, i, out var a, out var b, out var c);
                float distance = AbilityTriangleSweep.Segment(start, end, a, b, c, out var p, out var q);
                if (distance >= best) continue;
                best = distance; solid = q; line = p;
                if (best == 0f) break;
            }
            return best;
        }

        internal float Distance(Frame other, out Vector3 left, out Vector3 right)
        {
            // 两个作用面在同一时点的顶点不变，所有边共用同一份换算结果。
            Vector3* vertices = stackalloc Vector3[VertexCount];
            Vector3* otherVertices = stackalloc Vector3[other.VertexCount];
            WorldVertices(vertices);
            other.WorldVertices(otherVertices);
            Matrix4x4 inverse = localToWorld.inverse;
            float best = float.PositiveInfinity;
            left = right = default;
            for (int i = 0; i < other.EdgeCount; i++)
            {
                other.Edge(otherVertices, i, out var a, out var b);
                float distance = Line(vertices, inverse, a, b, out var p, out var q);
                if (distance >= best) continue;
                best = distance; left = p; right = q;
                if (best == 0f) return best;
            }
            Matrix4x4 otherInverse = other.localToWorld.inverse;
            for (int i = 0; i < EdgeCount; i++)
            {
                Edge(vertices, i, out var a, out var b);
                float distance = other.Line(otherVertices, otherInverse, a, b, out var q, out var p);
                if (distance >= best) continue;
                best = distance; left = p; right = q;
                if (best == 0f) return best;
            }
            return best;
        }

        internal float Triangle(Vector3 a, Vector3 b, Vector3 c, out Vector3 solid, out Vector3 face)
        {
            Vector3* vertices = stackalloc Vector3[VertexCount];
            WorldVertices(vertices);
            Matrix4x4 inverse = localToWorld.inverse;
            float best = Line(vertices, inverse, a, b, out solid, out face);
            float next = Line(vertices, inverse, b, c, out var p, out var q);
            if (next < best) { best = next; solid = p; face = q; }
            next = Line(vertices, inverse, c, a, out p, out q);
            if (next < best) { best = next; solid = p; face = q; }
            for (int i = 0; i < EdgeCount && best > 0f; i++)
            {
                Edge(vertices, i, out var start, out var end);
                next = AbilityTriangleSweep.Segment(start, end, a, b, c, out p, out q);
                if (next < best) { best = next; solid = p; face = q; }
            }
            return best;
        }
    }
}
