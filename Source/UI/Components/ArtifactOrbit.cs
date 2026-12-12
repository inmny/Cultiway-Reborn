using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Cultiway.UI.Components;

/// <summary>两处鉴赏共用拖动手势，按图幅归一化，换装时由窗口保留观察角。</summary>
internal sealed class ArtifactOrbit : MonoBehaviour, IDragHandler
{
    internal Action<float, float> Move;

    public void OnDrag(PointerEventData data)
    {
        var rect = (RectTransform)transform;
        float span = Mathf.Max(1f, rect.rect.width * Mathf.Abs(rect.lossyScale.x));
        Move?.Invoke(240 * data.delta.x / span, -150 * data.delta.y / span);
    }
}
