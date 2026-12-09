using System;
using System.Runtime.CompilerServices;
using Cultiway.Core.Visuals;
using UnityEngine;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>把竖立的模型沿外壁分成可单独抬亮或脱落的面板，并采出实际外沿。</summary>
internal sealed class WardSurfacePanels
{
    internal const int Count = 12;
    private const int ContourSamples = Count * 2;
    private const int Levels = 14;
    private const float Turn = 2f * Mathf.PI;
    private static readonly ConditionalWeakTable<SpatialVisualMesh, WardSurfacePanels> cached = new();
    private readonly Vector3 centre;
    private readonly Vector3[,] contour = new Vector3[Levels, ContourSamples];
    internal readonly SpatialVisualMesh[] Parts = new SpatialVisualMesh[Count];

    internal static WardSurfacePanels For(SpatialVisualMesh model) => cached.GetValue(model, mesh => new WardSurfacePanels(mesh));

    private WardSurfacePanels(SpatialVisualMesh model)
    {
        centre = model.Bounds.center;
        var builders = new SpatialVisualMeshBuilder[Count];
        var triangle = new Vector3[3];
        var normals = new Vector3[3];
        for (int index = 0; index < model.Triangles.Length; index += 3)
        {
            for (int corner = 0; corner < 3; corner++)
            {
                int vertex = model.Triangles[index + corner];
                triangle[corner] = model.Vertices[vertex];
                normals[corner] = model.Normals[vertex];
            }
            int part = PartAt((triangle[0] + triangle[1] + triangle[2]) / 3f);
            // 保留原面的法线和少量材质层次，让新罩色随钟身棱线转折。
            Color32 material = model.Colors[index / 3];
            byte value = (byte)(195 + (material.r + material.g + material.b) * 60 / 765);
            (builders[part] ??= new SpatialVisualMeshBuilder()).AddFace(triangle,
                new Color32(value, value, value, 255), normals);
        }
        for (int part = 0; part < Count; part++) Parts[part] = builders[part]?.Build(model.Name + "_ward_" + part);
        SampleOutline(model);
    }

    internal int PartAt(Vector3 localPoint)
    {
        Vector3 offset = localPoint - centre;
        float turn = Mathf.Repeat(Mathf.Atan2(offset.z, offset.x) / Turn + .5f / Count, 1f);
        return Mathf.FloorToInt(turn * Count) % Count;
    }

    internal static int Distance(int left, int right)
    {
        int gap = Math.Abs(left - right);
        return Math.Min(gap, Count - gap);
    }

    /// <summary>从真实外沿插值，保留口沿尺寸随高度的变化。</summary>
    internal Vector3 At(float level, float turn)
    {
        float row = Mathf.Clamp01(level) * (Levels - 1);
        int before = Mathf.Min(Levels - 2, Mathf.FloorToInt(row));
        float column = Mathf.Repeat(turn, 1f) * ContourSamples;
        int first = Mathf.FloorToInt(column) % ContourSamples, next = (first + 1) % ContourSamples;
        return Vector3.Lerp(Vector3.Lerp(contour[before, first], contour[before, next], column - first),
            Vector3.Lerp(contour[before + 1, first], contour[before + 1, next], column - first), row - before);
    }

    private void SampleOutline(SpatialVisualMesh model)
    {
        var intersections = new Vector2[2];
        for (int row = 0; row < Levels; row++)
        {
            float level = Mathf.Lerp(model.Bounds.min.y, model.Bounds.max.y, Mathf.Lerp(.014f, .986f, row / (float)(Levels - 1)));
            for (int column = 0; column < ContourSamples; column++)
                contour[row, column] = new Vector3(centre.x, level, centre.z);
            for (int index = 0; index < model.Triangles.Length; index += 3)
            {
                int count = 0;
                for (int edge = 0; edge < 3 && count < 2; edge++)
                {
                    Vector3 a = model.Vertices[model.Triangles[index + edge]];
                    Vector3 b = model.Vertices[model.Triangles[index + (edge + 1) % 3]];
                    if ((a.y <= level) == (b.y <= level)) continue;
                    Vector3 hit = Vector3.LerpUnclamped(a, b, (level - a.y) / (b.y - a.y)) - centre;
                    intersections[count++] = new Vector2(hit.x, hit.z);
                }
                if (count != 2) continue;
                Vector2 left = intersections[0], span = intersections[1] - left;
                for (int column = 0; column < ContourSamples; column++)
                {
                    float angle = Turn * column / ContourSamples;
                    Vector2 direction = new(Mathf.Cos(angle), Mathf.Sin(angle));
                    float cross = Cross(direction, span);
                    if (Mathf.Abs(cross) < .000001f) continue;
                    float along = Cross(left, direction) / cross, radius = Cross(left, span) / cross;
                    Vector3 old = contour[row, column] - centre;
                    if (along < 0f || along > 1f || radius <= new Vector2(old.x, old.z).magnitude) continue;
                    Vector2 tip = direction * radius;
                    contour[row, column] = new Vector3(centre.x + tip.x, level, centre.z + tip.y);
                }
            }
        }
    }

    private static float Cross(Vector2 left, Vector2 right) => left.x * right.y - left.y * right.x;
}
