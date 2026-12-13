using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Cultiway.UI.Components;

/// <summary>两处鉴赏共用拖动手势，按图幅归一化，换装时由窗口保留观察角。</summary>
internal sealed class ArtifactOrbit : MonoBehaviour, IDragHandler, IPointerClickHandler
{
    internal Action<float, float> Move;

    /// <summary>点击位置转为以左下角为原点的画幅比例。</summary>
    internal Action<Vector2> Pick;

    public void OnPointerClick(PointerEventData data)
    {
        var rect = (RectTransform)transform;
        if (data.dragging || !RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, data.position,
                data.pressEventCamera, out var point)) return;
        Pick?.Invoke(Rect.PointToNormalized(rect.rect, point));
    }

    public void OnDrag(PointerEventData data)
    {
        var rect = (RectTransform)transform;
        float span = Mathf.Max(1f, rect.rect.width * Mathf.Abs(rect.lossyScale.x));
        Move?.Invoke(240 * data.delta.x / span, -150 * data.delta.y / span);
    }
}
