using System;
using System.IO;
using UnityEngine;

namespace Cultiway.Core.Visuals.Forms;

/// <summary>以局部控制点、拓扑和权重生成精确接触表面。只在贴地、切割或分送取样时展开。</summary>
internal static partial class ActionStructures
{
    private static FormPartGeometry Patch(string id, Vector3 center, Vector3 size, Func<Surface> build) =>
        new(id, new Bounds(center, size), build);

    /// <summary>各列以相同顺序展开，保留分件接缝两侧和连续形变所需的独立顶点。</summary>
    internal sealed class Surface
    {
        internal readonly Vector3[] Points;
        internal readonly int[] Faces;
        internal readonly Vector4[] Bones, Weights, Builds;

        internal Surface(Vector3[] points, int[] faces, Vector4[] bones = null, Vector4[] weights = null,
            Vector4[] builds = null, int[] order = null)
        {
            if (points.Length == 0 || faces.Length % 3 != 0 || (bones == null) != (weights == null) ||
                bones != null && (bones.Length != points.Length || weights.Length != points.Length) ||
                builds != null && builds.Length != points.Length)
                throw new InvalidDataException("碰撞表面的通道数量不一致");
            Points = Select(points, order);
            Bones = Select(bones, order);
            Weights = Select(weights, order);
            Builds = Select(builds, order);
            Faces = faces;
            foreach (int index in faces)
                if ((uint)index >= Points.Length) throw new InvalidDataException("三角面超出部件范围");
        }
    }

    private static T[] Select<T>(T[] points, int[] order)
    {
        if (order == null || points == null) return points;
        var result = new T[order.Length];
        for (int i = 0; i < order.Length; i++) result[i] = points[order[i]];
        return result;
    }

    private static Vector3[] Points3(float[] values)
    {
        var result = new Vector3[values.Length / 3];
        for (int i = 0; i < values.Length; i += 3)
            result[i / 3] = new Vector3(values[i], values[i + 1], values[i + 2]);
        return result;
    }

    private static Vector4[] Points4(float[] values)
    {
        var result = new Vector4[values.Length / 4];
        for (int i = 0; i < values.Length; i += 4)
            result[i / 4] = new Vector4(values[i], values[i + 1], values[i + 2], values[i + 3]);
        return result;
    }

    private static int[] Series(int count) => Repeat(count, 1, [0]);

    /// <summary>沿列或环复制同一连接方式，每段只移动索引。</summary>
    private static int[] Repeat(int count, int stride, int[] unit)
    {
        var result = new int[checked(count * unit.Length)];
        for (int i = 0, at = 0; i < count; i++)
            for (int j = 0; j < unit.Length; j++) result[at++] = unit[j] + i * stride;
        return result;
    }
}
