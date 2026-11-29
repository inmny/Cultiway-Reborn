using UnityEngine;

namespace Cultiway.Content.Combat.Affixes;

/// <summary>同一个目标倍率和增长曲线可以交给不同的法术画法。</summary>
internal readonly struct SpellAppearance(float target, float seconds)
{
    internal float Target => target;
    internal float Seconds => seconds;
    internal bool NeedsScaleDrawing => target > 3f || target > 1f && seconds > 0f;

    /// <summary>增长从一倍开始，按比例逐渐放大，到顶前自然减速。</summary>
    internal float At(float elapsed, float duration) => duration <= 0f ? target :
        Mathf.Pow(target, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration)));
}
