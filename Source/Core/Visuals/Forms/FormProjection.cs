using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Cultiway.Core.Visuals.Forms;

/// <summary>一次固定几何的投影输入。相机只决定显示尺寸，原始局部位置、法线和部位始终保留。</summary>
internal sealed class FormProjection
{
    internal readonly Vector3[] Points, Normals;
    internal readonly Vector4[] Attributes;
    internal readonly Vector3[] Details;
    internal readonly int[] Indices;
    internal readonly List<Vector4> Palette = new();
    internal Vector4 Extra;
    internal Mesh Mesh;
    internal ComputeBuffer Paint;
    internal int Last;
    internal int Bytes => Points.Length * 52 + Indices.Length * 4 + Palette.Count * 16;

    internal FormProjection(int count, int triangles)
    {
        Points = new Vector3[count];
        Normals = new Vector3[count];
        Attributes = new Vector4[count];
        Details = new Vector3[count];
        Indices = new int[triangles * 3];
    }

    /// <summary>每个通道只解析一次色板。纹理坐标和器物固有色均不在像素循环查字符串。</summary>
    internal int Add(Color32[] ramp, Vector4 ink, Vector4 light = default, Vector4 spec = default, Vector4 thresholds = default)
    {
        int start = Palette.Count;
        Palette.Add(ink); Palette.Add(light); Palette.Add(spec); Palette.Add(thresholds);
        foreach (var c in ramp) Palette.Add((Color)c);
        return start;
    }

    internal void Upload()
    {
        if (Mesh != null) return;
        Mesh = new Mesh
        {
            name = "Form projection",
            hideFlags = HideFlags.DontSave,
            indexFormat = Points.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16
        };
        Mesh.SetVertices(Points);
        Mesh.SetNormals(Normals);
        Mesh.SetUVs(0, Attributes);
        Mesh.SetUVs(1, Details);
        Mesh.SetTriangles(Indices, 0);
        Mesh.UploadMeshData(true);
        Paint = new ComputeBuffer(Palette.Count, 16, ComputeBufferType.Structured);
        Paint.SetData(Palette);
    }

    internal void Release()
    {
        if (Mesh != null) Object.Destroy(Mesh);
        Mesh = null;
        Paint?.Release();
        Paint = null;
    }
}

/// <summary>中心、朝向与原模型像素相机一致，硬表面另带模型空间光线。</summary>
internal readonly struct FormLens(Vector3 origin, Quaternion rotation, float scale, float depth, Vector3 light = default, float diameter = 0)
{
    internal readonly Vector3 Origin = origin, Light = light;
    internal readonly Quaternion Turn = rotation;
    internal readonly float Scale = scale, Depth = depth, Diameter = diameter;
}

internal sealed partial class FormGrowth
{
    private Matrix4x4[] poses;
    /// <summary>一次更新关节。用同一个变换求挂点并交给显卡，不从显卡回读轮廓。</summary>
    internal void Prepare(FormProjection model, FormLens lens, MaterialPropertyBlock properties, List<Vector4> rows)
    {
        poses ??= new Matrix4x4[joints.Count];
        var turn = Matrix4x4.Rotate(lens.Turn);
        properties.SetMatrix("_Turn", turn);
        properties.SetVector("_Origin", new Vector4(lens.Origin.x, lens.Origin.y, lens.Origin.z, lens.Scale * 2));
        properties.SetVector("_Centre", new Vector4(bounds.center.x, bounds.center.y, bounds.center.z, lens.Depth));
        properties.SetVector("_Growth", new Vector4(low, 1 / length, front, bend));
        Vector4 direction = default;
        direction[axis] = 1;
        direction.w = path == Path.Extend ? 1 : 0;
        properties.SetVector("_Axis", direction);
        bool extend = path == Path.Extend;
        for (int i = 0; i < joints.Count; i++)
        {
            var j = joints[i];
            Vector3 pivot = j.Bounds.center;
            float s = extend ? 1 : Mathf.Max(.000001f, j.Scale);
            var local = Matrix4x4.TRS(Vector3.zero, j.Turn, new Vector3(s, s, s));
            Vector3 offset = j.Offset - lens.Origin;
            if (!extend) offset += pivot - local.MultiplyVector(pivot);
            local.SetColumn(3, new Vector4(offset.x, offset.y, offset.z, 1));
            poses[i] = turn * local;
            local.m03 += lens.Origin.x; local.m13 += lens.Origin.y; local.m23 += lens.Origin.z;
            for (int row = 0; row < 3; row++) rows.Add(local.GetRow(row));
        }
        // 遍历原始控制点，精确保留三种投影极值。无需求值法线、色阶和遮挡。
        float factor = lens.Diameter > 0 ? 1f / lens.Diameter : lens.Scale;
        for (int i = 0; i < model.Points.Length; i++)
        {
            var v = model.Points[i];
            ref var pose = ref poses[(int)model.Attributes[i].z];
            float u = (v[axis] - low) / length;
            if (extend && front - u < .13f) v = Contract(v, u);
            float x = pose.m00 * v.x + pose.m01 * v.y + pose.m02 * v.z + pose.m03;
            float y = pose.m10 * v.x + pose.m11 * v.y + pose.m12 * v.z + pose.m13;
            if (bend != 0)
            {
                float shift = bend * length * .085f * Mathf.Sin(u * 5 + bend * 2);
                int side = axis == 0 ? 1 : 0;
                x += turn[0, side] * shift; y += turn[1, side] * shift;
            }
            // 近似矩阵只作候选剔除，边缘并列时按正式投影的顺序和舍入重新求值。
            x *= factor; y *= factor;
            if (Mathf.Abs(x) + .00002f < Edge.x && y + .00002f < Crown.y &&
                (y < -.00002f || x * x + y * y + .00005f < Tip.sqrMagnitude)) continue;
            current = joints[(int)model.Attributes[i].z];
            Vector3 normal = default;
            var point = lens.Turn * (Move(model.Points[i], ref normal, out _) - lens.Origin);
            Track(lens.Diameter > 0 ? point / lens.Diameter : point * lens.Scale);
        }
    }

    private Vector3 Contract(Vector3 point, float u)
    {
        var tip = bounds.center;
        tip[axis] = low + length * Mathf.Min(front, u);
        return Vector3.Lerp(tip, point, Mathf.SmoothStep(0, 1, (front - u + .04f) / .17f));
    }
}
