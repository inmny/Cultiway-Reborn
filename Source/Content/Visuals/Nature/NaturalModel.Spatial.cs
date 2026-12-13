using System;
using Cultiway.Core.Visuals;
using UnityEngine;

namespace Cultiway.Content.Visuals.Nature;

internal sealed partial class NaturalModel
{
    /// <summary>原点落在根座中心。沿用同一组顶点和颜色，空间视角以地图高度为第三轴。</summary>
    internal SpatialVisualMesh Spatial(string name)
    {
        var points = new Vector3[vertices.Count];
        var normals = new Vector3[vertices.Count];
        var indices = new int[faces.Count * 3];
        var paints = new Color32[faces.Count];
        float floor = float.PositiveInfinity;
        foreach (var vertex in vertices) floor = Mathf.Min(floor, vertex.Position.y);
        float scale = .72f / Mathf.Max(.001f, radius);
        for (int i = 0; i < vertices.Count; i++)
        {
            var point = vertices[i].Position;
            var normal = vertices[i].Normal;
            points[i] = new Vector3(point.x, -point.z, point.y - floor) * scale;
            normals[i] = normal.sqrMagnitude < .0001f ? Vector3.forward : new Vector3(normal.x, -normal.z, normal.y);
        }
        int count = 0;
        for (int i = 0; i < faces.Count; i++)
        {
            var face = faces[i];
            var cross = Vector3.Cross(points[face.B] - points[face.A], points[face.C] - points[face.A]);
            if (cross.sqrMagnitude < 1e-18f) continue;
            indices[count * 3] = face.A;
            indices[count * 3 + 1] = face.B;
            indices[count * 3 + 2] = face.C;
            var uv = (vertices[face.A].Uv + vertices[face.B].Uv + vertices[face.C].Uv) / 3f;
            paints[count++] = SampleColor(face, uv, .61f);
        }
        Array.Resize(ref indices, count * 3);
        Array.Resize(ref paints, count);
        return new SpatialVisualMesh(name, points, normals, indices, paints);
    }
}
