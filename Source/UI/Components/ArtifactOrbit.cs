using System;
using UnityEngine;

namespace Cultiway.UI.Components;

/// <summary>两处鉴赏共用拖动手势，按图幅归一化，换装时由窗口保留观察角。</summary>
internal sealed class ArtifactOrbit : MonoBehaviour
{
    internal Action<float, float> Move;

    /// <summary>点击位置转为以左下角为原点的画幅比例。</summary>
    internal Action<Vector2> Pick;

    private void Awake()
    {
        var rect = (RectTransform)transform;
        var input = gameObject.AddComponent<UiViewportInput>();
        input.Pick = point => Pick?.Invoke(Rect.PointToNormalized(rect.rect, point + rect.rect.center));
        input.TransformView = (_, _, delta) =>
        {
            float span = Mathf.Max(1, rect.rect.width);
            if (delta != Vector2.zero) Move?.Invoke(240 * delta.x / span, -150 * delta.y / span);
        };
    }
}
