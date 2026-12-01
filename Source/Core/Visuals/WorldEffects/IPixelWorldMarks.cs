using UnityEngine;

namespace Cultiway.Core.Visuals.WorldEffects;

/// <summary>同一份像素轮廓可交给画布或显卡。</summary>
internal interface IPixelWorldMarks
{
    /// <summary>填充矩形。</summary>
    void Box(float x, float y, float width, float height, string color, float alpha = 1f);

    /// <summary>填充闭合轮廓。</summary>
    void Poly(string color, float alpha, params Vector2[] points);

    /// <summary>沿两点填充有厚度的线条。</summary>
    void Bar(Vector2 start, Vector2 end, float half, string color, float alpha = 1f);

    /// <summary>填充椭圆。</summary>
    void Disc(Vector2 centre, float radiusX, float radiusY, string color, float alpha);
}
