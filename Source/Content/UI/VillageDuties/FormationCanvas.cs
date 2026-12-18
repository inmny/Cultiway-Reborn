using System;
using Cultiway.Content.VillageMilitary;
using Cultiway.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Cultiway.Content.UI.VillageDuties;

/// <summary>一个可交互的像素画布，按整块画出骑兵和战车，不为每个格子创建按钮。</summary>
// 原版会在按下右键时独立检查返回操作。让它识别画布，擦除仍由本组件处理。
[RequireComponent(typeof(EventTrigger))]
internal sealed class FormationCanvas : MaskableGraphic, IPointerDownHandler, IPointerClickHandler, IDragHandler, IInitializePotentialDragHandler
{
    /// <summary>当前显示层。</summary>
    internal FormationLayer Layer;
    /// <summary>左上角为原点的选框。</summary>
    internal RectInt Selection;
    /// <summary>按下和拖动传给编辑器。</summary>
    internal Action<int, int, bool, bool> Stroke;
    /// <summary>双击同一格进入其下级。</summary>
    internal Action<int, int> OpenUnit;
    /// <summary>上次单击的位置，防止连续点不同的格子被当成双击。</summary>
    private Vector2Int clicked = new(-1, -1);
    /// <summary>上次单击的图层。</summary>
    private FormationLayer clickedLayer;
    /// <summary>上次经过的格子。</summary>
    private Vector2Int last;
    /// <summary>格子大小保持相同，矩形阵图居中。</summary>
    private float Step => Mathf.Min(rectTransform.rect.width / Layer.Columns, rectTransform.rect.height / Layer.Rows);
    /// <summary>左上角的局部坐标。</summary>
    private Vector2 Origin => rectTransform.rect.center + new Vector2(-Layer.Columns, Layer.Rows) * (.5f * Step);

    /// <summary>先画底格和选框，最后绘制完整的阵位色块。</summary>
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (Layer == null) return;
        var palette = UiTheme.Current.Palette;
        float step = Step;
        var start = Origin;
        void Quad(int x, int y, int w, int h, float pad, Color32 tint)
        {
            float left = start.x + x * step + pad, top = start.y - y * step - pad;
            float right = left + w * step - 2 * pad, bottom = top - h * step + 2 * pad;
            int i = mesh.currentVertCount;
            mesh.AddVert(new Vector3(left, top), tint, Vector2.zero);
            mesh.AddVert(new Vector3(right, top), tint, Vector2.zero);
            mesh.AddVert(new Vector3(right, bottom), tint, Vector2.zero);
            mesh.AddVert(new Vector3(left, bottom), tint, Vector2.zero);
            mesh.AddTriangle(i, i + 1, i + 2);
            mesh.AddTriangle(i + 2, i + 3, i);
        }
        for (int y = 0; y < Layer.Rows; y++)
        for (int x = 0; x < Layer.Columns; x++)
            Quad(x, y, 1, 1, .45f, Selection.Contains(new Vector2Int(x, y)) ? palette.AccentText : palette.SegmentTrack);
        foreach (var s in Layer.Slots)
            Quad(s.X, s.Y, s.Width, s.Height, 1.6f, VillageFormationPreview.Colors[s.Unit?.ColorKind(s.Unit.Rank) ?? s.Kind]);
    }

    /// <summary>不要求先拖动一段距离。</summary>
    public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;

    /// <summary>只在画布内开始落笔。</summary>
    public void OnPointerDown(PointerEventData e)
    {
        last = new Vector2Int(-1, -1);
        if (e.button != PointerEventData.InputButton.Middle) Draw(e, true);
    }

    /// <summary>在松键后切层，避免第二次按下落到下一层。</summary>
    public void OnPointerClick(PointerEventData e)
    {
        if (e.button != PointerEventData.InputButton.Left || last.x < 0 || e.dragging) return;
        if (e.clickCount >= 2 && clickedLayer == Layer && clicked == last)
        {
            clickedLayer = null;
            OpenUnit(last.x, last.y);
            return;
        }
        clickedLayer = Layer;
        clicked = last;
    }

    /// <summary>拖动连续经过的格子。</summary>
    public void OnDrag(PointerEventData e)
    {
        if (last.x >= 0) Draw(e, false);
    }

    /// <summary>屏幕坐标转为阵图坐标，快速划过时补齐中间格。</summary>
    private void Draw(PointerEventData e, bool down)
    {
        if (Layer == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, e.position,
                e.pressEventCamera, out var local)) return;
        var offset = (local - Origin) / Step;
        var cell = new Vector2Int(Mathf.FloorToInt(offset.x), Mathf.FloorToInt(-offset.y));
        if ((uint)cell.x >= Layer.Columns || (uint)cell.y >= Layer.Rows || last == cell) return;
        int steps = down ? 1 : Math.Max(Math.Abs(cell.x - last.x), Math.Abs(cell.y - last.y));
        for (int i = 1; i <= steps; i++)
        {
            var point = Vector2Int.RoundToInt(Vector2.Lerp(last, cell, (float)i / steps));
            Stroke(point.x, point.y, e.button == PointerEventData.InputButton.Right, down);
        }
        last = cell;
    }
}
