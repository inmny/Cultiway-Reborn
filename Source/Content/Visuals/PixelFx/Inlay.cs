using System.Collections.Generic;
using UnityEngine;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>在板、甲、器面上嵌入有颜色的局部纹片。刻好后只换投影，裂成两块时沿同一条缝切开。</summary>
internal sealed partial class Inlay
{
    private readonly List<(string Color, Vector2[] Points)> pieces = new();
    private readonly List<Vector2> work = new(16), scratch = new(16);

    /// <summary>将给定面内的色片刻进同一块凸板。边缘按逆时针排列。</summary>
    internal void Set(string color, Vector2[] border, params Vector2[] shape)
    {
        work.Clear();
        work.AddRange(shape);
        Vector2 a = border[border.Length - 1];
        foreach (var b in border)
        {
            var normal = Vector2.Perpendicular(b - a);
            Cut(normal, Vector2.Dot(normal, a));
            if (work.Count < 3) return;
            a = b;
        }
        pieces.Add((color, work.ToArray()));
    }

    /// <summary>从已完成的纹饰上取一侧。没有穿过裂口的色片只借用数组。</summary>
    internal Inlay Slice(Vector2 normal, float distance)
    {
        var surface = new Inlay();
        foreach (var piece in pieces)
        {
            int inside = 0;
            foreach (var p in piece.Points)
                if (Vector2.Dot(normal, p) >= distance) inside++;
            if (inside == 0) continue;
            if (inside == piece.Points.Length)
            {
                surface.pieces.Add(piece);
                continue;
            }
            surface.work.Clear();
            surface.work.AddRange(piece.Points);
            surface.Cut(normal, distance);
            if (surface.work.Count > 2) surface.pieces.Add((piece.Color, surface.work.ToArray()));
        }
        return surface;
    }

    /// <summary>每次裁掉一条边线外的部分。</summary>
    private void Cut(Vector2 normal, float distance)
    {
        scratch.Clear();
        var from = work[work.Count - 1];
        float previous = Vector2.Dot(from, normal) - distance;
        foreach (var to in work)
        {
            float next = Vector2.Dot(to, normal) - distance;
            if ((previous < 0) != (next < 0))
                scratch.Add(Vector2.LerpUnclamped(from, to, previous / (previous - next)));
            if (next >= 0) scratch.Add(to);
            previous = next;
            from = to;
        }
        work.Clear();
        work.AddRange(scratch);
    }

    /// <summary>沿实物的两条轴采样，纹片随实物一同倾倒。画布接手后立即复用笔尖数组。</summary>
    internal void Paint(PixelWorldCanvas layer, Vector2 root, Vector2 u, Vector2 v, float alpha, List<Vector2> output)
    {
        if (alpha < .01f || Mathf.Abs(u.x * v.y - u.y * v.x) < .7f) return;
        foreach (var piece in pieces)
        {
            output.Clear();
            foreach (var p in piece.Points) output.Add(root + u * p.x + v * p.y);
            layer.Poly(piece.Color, alpha, output);
        }
    }
}
