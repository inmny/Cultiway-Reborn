using System.Collections.Generic;
using Cultiway.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.Content.UI.CreatureInfoPages;

/// <summary>整张图共用画布。线和远景人物不占独立控件，头像和数目很多时按顶点上限分批。</summary>
internal sealed class KinDrawing : MaskableGraphic
{
    /// <summary>每个图元最多占 12 个顶点。</summary>
    private const int Capacity = 5000;
    private readonly List<(Vector2 A, Vector2 B, float Size, Color32 Tint)> marks = new();
    private KinDrawing next;

    /// <summary>贴在画心下层，不抢占视口指针。</summary>
    internal static KinDrawing Create(Transform host)
    {
        var layer = new GameObject("InkPaths", typeof(RectTransform), typeof(KinDrawing)).GetComponent<KinDrawing>();
        layer.transform.SetParent(host, false);
        UiJournal.Place(layer.rectTransform, 0, 0, 566, 174);
        layer.raycastTarget = false;
        return layer;
    }

    /// <summary>投影改变时才重建，保留上一帧的缓冲。</summary>
    internal void Begin()
    {
        marks.Clear();
        SetVerticesDirty();
        next?.Begin();
    }

    /// <summary>同点画玉扣，两点画细线。</summary>
    internal void Mark(Vector2 a, Vector2 b, float size, Color tint)
    {
        if (marks.Count < Capacity) marks.Add((a, b, size, tint));
        else
        {
            next ??= Create(transform);
            next.Mark(a, b, size, tint);
        }
    }

    /// <summary>用纸面坐标画定宽线，缩小时线条不会消失。玉扣以八角收边。</summary>
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        foreach (var (a, b, size, tint) in marks)
        {
            int first = mesh.currentVertCount;
            if (a != b)
            {
                var side = Vector2.Perpendicular(b - a).normalized * (size * .5f);
                mesh.AddVert(a - side, tint, Vector2.zero);
                mesh.AddVert(a + side, tint, Vector2.zero);
                mesh.AddVert(b + side, tint, Vector2.zero);
                mesh.AddVert(b - side, tint, Vector2.zero);
                mesh.AddTriangle(first, first + 1, first + 2);
                mesh.AddTriangle(first, first + 2, first + 3);
                continue;
            }
            float notch = Mathf.Round(size * .46f);
            Corner(-notch, size); Corner(notch, size);
            Corner(size, notch); Corner(size, -notch);
            Corner(notch, -size); Corner(-notch, -size);
            Corner(-size, -notch); Corner(-size, notch);
            for (int i = 1; i <= 6; i++) mesh.AddTriangle(first, first + i, first + i + 1);
            void Corner(float x, float y) => mesh.AddVert(a + new Vector2(x, y), tint, Vector2.zero);
        }
    }
}
