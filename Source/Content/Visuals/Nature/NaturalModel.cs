using System;
using System.Collections.Generic;
using Cultiway.Content.Crafting;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.Nature;

/// <summary>同一组部件按观察对象组装。采收时仅保留相应部件的几何。</summary>
internal enum NaturalView { Whole, Produce, Side }

/// <summary>灵物谱的参数曲面。局部空间向上为生长方向，分离查看沿各部件自己的方向展开。</summary>
internal sealed partial class NaturalModel
{
    private const float Tau = 2 * PI;
    private readonly NaturalForm form;
    private readonly NaturalView view;
    private readonly bool small;
    private readonly List<Vertex> vertices = new();
    private readonly List<Face> faces = new();
    private Vector3 center, separation;
    private float radius;
    private Vector3[] grid = new Vector3[256];

    /// <summary>纹路用局部坐标采样，旋转时保持在同一表面。</summary>
    private enum Pattern { Plain, Leaf, Petal, Prism, Tip, Fruit, Stone }
    private readonly struct Vertex(Vector3 position, Vector3 normal, Vector2 uv, Vector3 offset)
    {
        internal readonly Vector3 Position = position;
        internal readonly Vector3 Normal = normal;
        internal readonly Vector2 Uv = uv;
        internal readonly Vector3 Offset = offset;
    }
    private readonly struct Face(int a, int b, int c, Color32[] paint, Pattern texture)
    {
        internal readonly int A = a;
        internal readonly int B = b;
        internal readonly int C = c;
        internal readonly Color32[] Paint = paint;
        internal readonly Pattern Texture = texture;
    }

    /// <summary>以示例的色阶保留暗面、材质色和高光。</summary>
    private static Color32[] Ramp(params int[] stops)
    {
        Color32 Read(int n) => new((byte)(n >> 16), (byte)(n >> 8), (byte)n, 255);
        var result = new Color32[32];
        for (int i = 0; i < result.Length; i++)
        {
            float at = i * (stops.Length - 1) / 31f;
            result[i] = Color32.Lerp(Read(stops[FloorToInt(at)]), Read(stops[CeilToInt(at)]), at % 1);
        }
        return result;
    }

    private static readonly Color32[] Gold = Ramp(0x391c21, 0x984729, 0xe79b35, 0xffdb75, 0xfffbe8);
    private static readonly Color32[] Wood = Ramp(0x151324, 0x532836, 0xad5e3d, 0xe59b5e, 0xffde93);
    private static readonly Color32[] Snow = Ramp(0x122852, 0x1d58a7, 0x36afe9, 0x77eeff, 0xd9ffff, 0xffffff);
    private static readonly Color32[] Violet = Ramp(0x201644, 0x553193, 0x9461dd, 0xe0aeff, 0xfff0ff);
    private static readonly Color32[] Amber = Ramp(0x551827, 0xb63a20, 0xf87b1c, 0xffca42, 0xfff8b5);
    private static readonly Color32[] Ruby = Ramp(0x340d2d, 0x8d1339, 0xe51d45, 0xff6238, 0xffbc8b, 0xfffada);
    private static readonly Color32[] Emerald = Ramp(0x06172e, 0x00435b, 0x008882, 0x0ed4a0, 0x8dffd2, 0xe6fff8);
    private static readonly Color32[] Pearl = Ramp(0x34234e, 0x6962a2, 0x9ea9d8, 0xd9e6ff, 0xfffdeb);
    private static readonly Color32[] Silver = Ramp(0x0b1832, 0x284566, 0x5d90a1, 0xaccfda, 0xe2f6f9, 0xfffffd);
    private static readonly Color32[] Ink = Ramp(0x050e19, 0x0b1e2c, 0x162b40, 0x34576b, 0x7d9198);
    private static readonly Color32[] Purple = Ramp(0x150f2a, 0x272043, 0x503368, 0x8864a8, 0xeec5f7);
    private static readonly Color32[][] Leaves =
    [
        Ramp(0x041934, 0x06334a, 0x05636b, 0x14ae95, 0x57e8bc, 0xcaffbf),
        Ramp(0x09262d, 0x074241, 0x167160, 0x50b477, 0xa8da77, 0xfff8b9), Purple, Silver,
        Ramp(0x061725, 0x083236, 0x125047, 0x25815b, 0x7eb553, 0xd4d664)
    ];
    private static readonly Color32[][] Flowers =
    [
        Ramp(0x621541, 0x9f2054, 0xf03d73, 0xff7194, 0xffb4ba, 0xffe8d9, 0xfffff4),
        Snow, Amber, Violet, Pearl, Ruby, Emerald
    ];
    private static readonly Color32[][] Jewels = [Snow, Violet, Amber, Emerald, Ruby, Pearl];
    private static readonly Color32[][] Rocks = [Ink, Ramp(0x060f1f, 0x12192e, 0x222846, 0x384469, 0x969ec3), Wood, Purple, Silver];
    private static readonly Color32[][] Veins = [Gold, Silver, Ruby, Emerald, Violet];

    /// <summary>小图降低采样密度，保留所有主要部件和生长方向。近景复用该网格直至换物。</summary>
    internal NaturalModel(NaturalForm form, NaturalView view, bool small, int growth = 7, bool trimmed = false)
    {
        this.form = form;
        this.view = view;
        this.small = small;
        if (form.Ore) Deposit();
        else Plant(growth, trimmed);
        Vector3 low = vertices[0].Position, high = low;
        foreach (var v in vertices)
        {
            low = Vector3.Min(low, v.Position);
            high = Vector3.Max(high, v.Position);
        }
        center = (low + high) * .5f;
        foreach (var v in vertices) radius = Max(radius, (v.Position - center).magnitude);
    }

    private static Vector3 Radial(float angle, float distance, float height, float width = 0) =>
        new(Sin(angle) * distance + Cos(angle) * width, height, Cos(angle) * distance - Sin(angle) * width);

    /// <summary>对相邻行列作差求曲面法线，网格内共用顶点。</summary>
    private void Surface(int columns, int rows, Func<float, float, Vector3> sample, Color32[] paint,
        Pattern pattern = Pattern.Plain)
    {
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
            faces.Add(new Face(end - stride - 1, end - stride, end, paint, pattern));
            faces.Add(new Face(end - stride - 1, end, end - 1, paint, pattern));
        }
    }

    /// <summary>平面独立法线，沿晶体边棱保留明暗断面。</summary>
    private void Panel(Vector3 a, Vector3 b, Vector3 c, Color32[] paint, Pattern pattern, Vector3? d = null)
    {
        int k = vertices.Count;
        var n = Vector3.Cross(b - a, c - a).normalized;
        vertices.Add(new Vertex(a, n, Vector2.zero, separation));
        vertices.Add(new Vertex(b, n, Vector2.right, separation));
        vertices.Add(new Vertex(c, n, d.HasValue ? Vector2.one : Vector2.up, separation));
        faces.Add(new Face(k, k + 1, k + 2, paint, pattern));
        if (d is not { } point) return;
        vertices.Add(new Vertex(point, n, Vector2.up, separation));
        faces.Add(new Face(k, k + 2, k + 3, paint, pattern));
    }

    private void Stem(Vector3 a, Vector3 b, float thickness, Color32[] paint)
    {
        var axis = (b - a).normalized;
        var right = Vector3.Cross(axis, Abs(axis.z) < .9f ? Vector3.forward : Vector3.right).normalized * thickness;
        var side = Vector3.Cross(axis, right);
        Surface(small ? 4 : 7, 1, (u, v) => Vector3.Lerp(a, b, v) + right * Cos(Tau * u) + side * Sin(Tau * u), paint);
    }

    private void Bud(Vector3 point, float width, float height, Color32[] paint, bool fruit = false)
    {
        Surface(small ? 6 : fruit ? 24 : 10, small ? 4 : 10, (u, v) =>
        {
            float a = Tau * u, b = (v - .5f) * PI * .999f;
            float w = fruit ? Pow(Cos(b), .7f) * (1 + .09f * Cos(6 * a)) : Cos(b);
            return point + Radial(a, width * w, height * Sin(b));
        }, paint, fruit ? Pattern.Fruit : Pattern.Plain);
    }
}
