using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>固定在点选处的一段厚弧。画面和脚点用同一对内外边界。</summary>
/// <param name="centre">点选处的圆心。</param>
/// <param name="forward">圆心指向弯脊中点的单位方向。</param>
/// <param name="scale">地面作用边界的倍率。</param>
internal readonly struct MoonCrescentShape(Vector2 centre, Vector2 forward, float scale)
{
    /// <summary>弯脊的半径、张角的一半与最厚处的半宽，距离以格计。</summary>
    internal const float SpineRadius = 1.56f, HalfAngle = 80f, HalfWidth = .46f;

    /// <summary>从圆心量到弯带最远处的距离。</summary>
    internal const float Reach = SpineRadius + HalfWidth;

    /// <summary>弧所在的圆心和朝向。</summary>
    internal readonly Vector2 Centre = centre, Forward = forward;

    /// <summary>地面弯带的尺寸倍率。</summary>
    internal readonly float Scale = scale;

    /// <summary>与朝向垂直的横向轴，用于区分弧的两端。</summary>
    private readonly Vector2 side = new(-forward.y, forward.x);

    /// <summary>沿弯带从一端量到另一端，取内缘到外缘间的真实地面点。</summary>
    /// <param name="along">沿弯的有向比例。</param>
    /// <param name="across">从弯脊向两边量出的半宽倍数。</param>
    internal Vector2 Edge(float along, float across)
    {
        float angle = along * HalfAngle * Mathf.Deg2Rad;
        float width = Mathf.Lerp(HalfWidth, .06f, along * along);
        return Centre + (Forward * Mathf.Cos(angle) + side * Mathf.Sin(angle)) *
            ((SpineRadius + across * width) * Scale);
    }

    /// <summary>检查地面的一点是否落在弯带里，同时给出它沿弧和横过弧的位置。</summary>
    /// <param name="point">原版地图上的平面位置。</param>
    /// <param name="along">从一侧弧尖的负一，到弯脊正中的零，再到另一侧的正一。</param>
    /// <param name="across">从弧内缘的零到外缘的一。</param>
    internal bool TrySample(Vector2 point, out float along, out float across)
    {
        along = across = 0f;
        Vector2 offset = (point - Centre) / Scale;
        float ahead = Vector2.Dot(offset, Forward);
        float distance = offset.magnitude;
        if (ahead <= 0f || distance < SpineRadius - HalfWidth || distance > Reach) return false;

        along = Mathf.Atan2(Vector2.Dot(offset, side), ahead) * (Mathf.Rad2Deg / HalfAngle);
        if (Mathf.Abs(along) > 1f) return false;

        float width = Mathf.Lerp(HalfWidth, .06f, along * along);
        across = .5f + (distance - SpineRadius) / (2f * width);
        return across is >= 0f and <= 1f;
    }
}
