using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Core.Visuals.Forms;

/// <summary>曲面顶点与装配面共用的局部形变。几何来自原件，只写本次投影的寄存器。</summary>
internal sealed partial class FormGrowth
{
    internal enum Path { Extend, Assemble, Condense, Descend, Burst, Fall }

    private sealed class Joint(Vector3 first)
    {
        internal Vector3 Min = first, Max = first;
        internal Bounds Bounds;
        internal Quaternion Turn;
        internal Vector3 Offset;
        internal float Scale;
    }

    private readonly Dictionary<int, int> keys = new();
    private readonly List<Joint> joints = new();
    private readonly int[] owners;
    private Bounds bounds;
    private Vector3 minimum, maximum;
    private int previousKey, previousId = -1;
    internal int Owner(int index) => owners[index];

    private static void Include(ref Vector3 lo, ref Vector3 hi, Vector3 p)
    {
        if (p.x < lo.x) lo.x = p.x; if (p.x > hi.x) hi.x = p.x;
        if (p.y < lo.y) lo.y = p.y; if (p.y > hi.y) hi.y = p.y;
        if (p.z < lo.z) lo.z = p.z; if (p.z > hi.z) hi.z = p.z;
    }

    internal FormGrowth Seal()
    {
        bounds.SetMinMax(minimum, maximum);
        foreach (var joint in joints) joint.Bounds.SetMinMax(joint.Min, joint.Max);
        return this;
    }
    private int axis;
    private float low, length, front, bend;
    private Path path;
    private Joint current;
    internal Vector2 Crown, Edge, Tip;
    internal bool Slim { get; private set; }
    internal int Count => owners.Length;
    internal int Groups => joints.Count;

    internal FormGrowth(int count) => owners = new int[count];

    /// <summary>编号对应原始曲面部位或法宝槽位，与像素、朝向、相机完全无关。</summary>
    internal void Bind(int index, int owner, Vector3 point)
    {
        // 累积最小、最大值。仅在绑定结束时生成包围盒，避免逐角反复展开 Bounds。
        if (joints.Count == 0) minimum = maximum = point;
        Include(ref minimum, ref maximum, point);
        int id = previousId;
        if ((id < 0 || owner != previousKey) && !keys.TryGetValue(owner, out id))
        {
            keys.Add(owner, id = joints.Count);
            joints.Add(new Joint(point));
        }
        previousKey = owner;
        owners[index] = previousId = id;
        var joint = joints[id];
        Include(ref joint.Min, ref joint.Max, point);
    }

    internal static FormGrowth Bind(FormAssembly assembly)
    {
        var growth = new FormGrowth(assembly.Faces.Length);
        var slots = new Dictionary<string, int>();
        for (int i = 0; i < assembly.Faces.Length; i++)
        {
            var face = assembly.Faces[i];
            string slot = face.Slot ?? "";
            if (!slots.TryGetValue(slot, out int id)) slots.Add(slot, id = slots.Count);
            foreach (var p in face.Points) growth.Bind(i, id, p);
        }
        return growth.Seal();
    }

    /// <summary>一件器物的部件共享轴线，装配围绕各自接点转动。未抵达的截面收束到生长前沿。</summary>
    internal void Pose(Path mode, float build, float release, float flex)
    {
        path = mode;
        var size = bounds.size;
        axis = size.x > size.y ? 0 : 1;
        if (size.z > size[axis]) axis = 2;
        Slim = size[axis] > 1.8f * Max(size[(axis + 1) % 3], size[(axis + 2) % 3]);
        if (!Slim && size.y > .48f * size[axis]) axis = 1;
        low = bounds.min[axis];
        length = Max(.0001f, size[axis]);
        front = Clamp01(build * (1 - release));
        bend = flex;
        Tip = Crown = Edge = default;
        for (int i = 0; i < joints.Count; i++)
        {
            var j = joints[i];
            Vector3 delta = j.Bounds.center - bounds.center;
            float order = (j.Bounds.center[axis] - low) / length;
            float delay = .29f * (mode == Path.Descend ? 1 - order : order);
            float outwards = SmoothStep(0, 1, (release - (.29f - delay)) / .71f);
            float loose = 1 - SmoothStep(0, 1, (build - delay) / (1 - delay)) + outwards;
            float side = i % 2 == 0 ? 1 : -1;
            Vector3 dir = (delta / length + new Vector3(.19f * side, .12f, .16f * Sin(i * 2.4f))).normalized;
            j.Offset = mode switch
            {
                Path.Extend => Vector3.zero,
                Path.Condense => -delta * loose,
                Path.Descend => Vector3.up * (.24f * length * loose),
                Path.Burst => -delta * (loose - outwards) + dir * (.18f * length * outwards),
                _ => dir * (.19f * length * loose)
            };
            j.Offset += Vector3.down * (length * outwards * outwards * (mode == Path.Fall ? .54f : .12f));
            j.Turn = mode == Path.Extend ? Quaternion.identity :
                Quaternion.AngleAxis(side * loose * (mode == Path.Assemble ? 64 : 35), new Vector3(.4f, .75f, side));
            j.Scale = mode == Path.Extend ? 1 : 1 - loose;
        }
    }

    /// <summary>对连续生成的一组部件施加同一枢轴动作。握把与器身共用变换，CPU 和显卡读同一份关节。</summary>
    internal void Swing(int first, int end, Vector3 pivot, Quaternion turn)
    {
        if (first >= end || path == Path.Extend) return;
        int from = owners[first], to = owners[end - 1];
        for (int i = from; i <= to; i++)
        {
            var joint = joints[i];
            var arm = joint.Bounds.center - pivot;
            joint.Offset = turn * (arm + joint.Offset) - arm;
            joint.Turn = turn * joint.Turn;
        }
    }

    internal void Select(int index) => current = joints[owners[index]];

    /// <summary>法线随关节转动，柔性脊线在原始空间弯曲，纹坐标仍属原表面。</summary>
    internal Vector3 Move(Vector3 point, ref Vector3 normal, out float heat)
    {
        var joint = current;
        float u = (point[axis] - low) / length;
        float d = front - u;
        heat = .48f * Max(0, 1 - Abs(d) * 10) * (1 - front);
        if (path == Path.Extend)
        {
            if (d < .13f)
            {
                point = Contract(point, u);
            }
        }
        else
        {
            var pivot = joint.Bounds.center;
            point = pivot + joint.Turn * (point - pivot) * joint.Scale;
            normal = joint.Turn * normal;
        }
        if (bend != 0)
        {
            float angle = u * 5 + bend * 2;
            int side = axis == 0 ? 1 : 0;
            point[side] += bend * length * .085f * Sin(angle);
            normal[axis] -= normal[side] * bend * .425f * Cos(angle);
            normal.Normalize();
        }
        return point + joint.Offset;
    }

    /// <summary>从当前投影的几何求挂点，包含尚在移动的刃尖和冠部。</summary>
    internal void Track(Vector2 p)
    {
        if (p.y > Crown.y) Crown = p;
        if (Abs(p.x) > Edge.x) Edge = new Vector2(Abs(p.x), p.y);
        if (p.sqrMagnitude > Tip.sqrMagnitude && p.y >= 0) Tip = p;
    }
}
