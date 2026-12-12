using strings;
using Cultiway.Const;
using System.Collections.Generic;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Visuals.Forms;
using UnityEngine;

namespace Cultiway.Core;

/// <summary>一次长按共用一张动态网格，地块铺薄色，真正的外沿和内孔加亮。</summary>
internal sealed class ControlledSkillAimDrawing
{
    private readonly List<Vector3> points = new();
    private readonly List<Color32> colors = new();
    private readonly List<int> faces = new();
    private readonly Mesh mesh = new() { name = "CultiwayAim" };
    private readonly MeshRenderer renderer;
    private static readonly Color32 Ground = new(67, 231, 205, 70), Edge = new(128, 255, 221, 232),
        Blocked = new(255, 93, 56, 255), Route = new(255, 224, 147, 229);

    internal ControlledSkillAimDrawing(Transform parent, Material material)
    {
        var obj = new GameObject("AimFootprint", typeof(MeshFilter), typeof(MeshRenderer));
        obj.transform.SetParent(parent, false);
        mesh.MarkDynamic();
        obj.GetComponent<MeshFilter>().sharedMesh = mesh;
        renderer = obj.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.sortingLayerName = RenderSortingLayerNames.EffectsTop_5;
        renderer.sortingOrder = 51;
        FormNativeScenePass.Register(renderer);
    }

    /// <summary>仅沿相邻空格收边，避免重叠的阵位和内部地格反复描边。</summary>
    internal void Draw(AbilityAimPreview area)
    {
        points.Clear();
        colors.Clear();
        faces.Clear();
        foreach (var cell in area.Cells)
        {
            Vector2 p = cell;
            Quad(p, p + Vector2.up, p + Vector2.one, p + Vector2.right, Ground);
            if (!area.Cells.Contains(cell + Vector2Int.left)) Line(p, p + Vector2.up, Edge);
            if (!area.Cells.Contains(cell + Vector2Int.down)) Line(p, p + Vector2.right, Edge);
            if (!area.Cells.Contains(cell + Vector2Int.right)) Line(p + Vector2.right, p + Vector2.one, Edge);
            if (!area.Cells.Contains(cell + Vector2Int.up)) Line(p + Vector2.up, p + Vector2.one, Edge);
        }
        foreach (var segment in area.Segments)
            Line(segment.From, segment.To, segment.Blocked ? Blocked : Route);
        renderer.enabled = points.Count > 0;
        mesh.Clear();
        if (points.Count == 0) return;
        if (points.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(points);
        mesh.SetColors(colors);
        mesh.SetTriangles(faces, 0);
    }

    private void Line(Vector2 from, Vector2 to, Color32 color)
    {
        Vector2 side = Vector2.Perpendicular(to - from).normalized * .055f;
        Quad(from - side, from + side, to + side, to - side, color);
    }

    private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 color)
    {
        int start = points.Count;
        points.Add(a);
        points.Add(b);
        points.Add(c);
        points.Add(d);
        for (int i = 0; i < 4; i++) colors.Add(color);
        faces.Add(start);
        faces.Add(start + 1);
        faces.Add(start + 2);
        faces.Add(start);
        faces.Add(start + 2);
        faces.Add(start + 3);
    }

    internal void Hide() => renderer.enabled = false;
    internal void Dispose() => Object.Destroy(mesh);
}
