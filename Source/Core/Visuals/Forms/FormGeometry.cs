using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Core.Visuals.Forms;

/// <summary>运行时部件的局部面片，保留曲面法线、表面坐标和分离方向。纹饰由使用者定义。</summary>
internal abstract class FormGeometry<TPattern> where TPattern : struct, Enum
{
    /// <summary>同一部件的几何和当前拆解方向。</summary>
    protected readonly List<Vertex> vertices = new();
    protected readonly List<Face> faces = new();
    /// <summary>同一逻辑部件的曲面和硬边共用编号。</summary>
    protected int part = 1;
    protected Vector3 separation;
    /// <summary>最远视角只降低曲面密度，保留叶缘和晶尖的连接。</summary>
    protected bool distant;
    private Vector3[] grid = new Vector3[256];

    /// <summary>一个局部几何采样点。</summary>
    protected readonly struct Vertex(Vector3 position, Vector3 normal, Vector2 uv, Vector3 offset)
    {
        internal readonly Vector3 Position = position;
        internal readonly Vector3 Normal = normal;
        internal readonly Vector2 Uv = uv;
        internal readonly Vector3 Offset = offset;
    }
    /// <summary>面与其所属的色阶和纹饰。</summary>
    protected readonly struct Face(int a, int b, int c, Color32[] paint, TPattern texture, int owner)
    {
        internal readonly int Owner = owner;
        internal readonly int A = a;
        internal readonly int B = b;
        internal readonly int C = c;
        internal readonly Color32[] Paint = paint;
        internal readonly TPattern Texture = texture;
    }

    /// <summary>对相邻行列作差求曲面法线，网格内共用顶点。</summary>
    protected void Surface(int columns, int rows, Func<float, float, Vector3> sample, Color32[] paint,
        TPattern pattern = default)
    {
        if (distant)
        {
            columns = Max(3, (columns + 1) / 2);
            rows = Max(1, (rows + 1) / 2);
        }
        int stride = columns + 1, start = vertices.Count;
        if (grid.Length < stride * (rows + 1)) grid = new Vector3[stride * (rows + 1)];
        for (int j = 0; j <= rows; j++)
        for (int i = 0; i <= columns; i++) grid[j * stride + i] = sample(i / (float)columns, j / (float)rows);
        for (int j = 0; j <= rows; j++)
        for (int i = 0; i <= columns; i++)
        {
            int k = i + j * stride;
            var du = grid[i < columns ? k + 1 : k] - grid[i > 0 ? k - 1 : k];
            var dv = grid[j < rows ? k + stride : k] - grid[j > 0 ? k - stride : k];
            vertices.Add(new Vertex(grid[k], Vector3.Cross(du, dv).normalized,
                new Vector2(i / (float)columns, j / (float)rows), separation));
            if (i == 0 || j == 0) continue;
            int end = start + k;
            faces.Add(new Face(end - stride - 1, end - stride, end, paint, pattern, part));
            faces.Add(new Face(end - stride - 1, end, end - 1, paint, pattern, part));
        }
    }

    /// <summary>平面独立法线，沿晶体边棱保留明暗断面。</summary>
    protected void Panel(Vector3 a, Vector3 b, Vector3 c, Color32[] paint, TPattern pattern, Vector3? d = null)
    {
        int k = vertices.Count;
        var n = Vector3.Cross(b - a, c - a).normalized;
        vertices.Add(new Vertex(a, n, Vector2.zero, separation));
        vertices.Add(new Vertex(b, n, Vector2.right, separation));
        vertices.Add(new Vertex(c, n, d.HasValue ? Vector2.one : Vector2.up, separation));
        faces.Add(new Face(k, k + 1, k + 2, paint, pattern, part));
        if (d is not { } point) return;
        vertices.Add(new Vertex(point, n, Vector2.up, separation));
        faces.Add(new Face(k, k + 2, k + 3, paint, pattern, part));
    }


    /// <summary>复合曲面沿用原有纹理、法线和色阶。查看时归属宿主的当前插口。</summary>
    protected void Attach(FormGeometry<TPattern> piece, FormPlacement placement)
    {
        int start = vertices.Count;
        foreach (var vertex in piece.vertices)
            vertices.Add(new Vertex(placement.Point(vertex.Position), placement.Normal(vertex.Normal), vertex.Uv, separation));
        foreach (var face in piece.faces)
            faces.Add(new Face(start + face.A, start + face.B, start + face.C, face.Paint, face.Texture, part));
    }

    /// <summary>以最长外径等比安放，输出后仍由宿主负责自身的局部变换。</summary>
    internal IEnumerable<FormLocalFace> Mount(Vector3 pivot, float span, string surface, string name)
    {
        if (vertices.Count == 0 || span <= 0) yield break;
        var bounds = new Bounds(vertices[0].Position, Vector3.zero);
        foreach (var vertex in vertices) bounds.Encapsulate(vertex.Position);
        var extent = bounds.size;
        float scale = span / Max(.0001f, Max(extent.x, Max(extent.y, extent.z)));
        var placement = new FormPlacement(bounds.center, pivot, Vector3.one * scale, Vector3.zero);
        foreach (var face in faces)
        {
            var a = vertices[face.A];
            var b = vertices[face.B];
            var c = vertices[face.C];
            yield return new FormLocalFace([placement.Point(a.Position), placement.Point(b.Position), placement.Point(c.Position)],
                [a.Normal, b.Normal, c.Normal], FormPalette.Channel(face.Paint), surface, name);
        }
    }
}
