using PixelFx;
using UnityEngine;

namespace Cultiway.Core.Visuals.WorldEffects;

/// <summary>脚点取世界平面，离地高度只改变虚实。轮廓像素由同层所有施放共用。</summary>
internal readonly struct PixelShadow
{
    /// <summary>沿地图方向展开的柔边轮廓，长轴指向刃尖。</summary>
    internal enum Outline { Round, Shaft, Blade, Cloud }

    /// <summary>每种轮廓只生成一次，同一批次只上传一份。</summary>
    private static readonly PixelImage[] Masks =
        [Mask(Outline.Round), Mask(Outline.Shaft), Mask(Outline.Blade), Mask(Outline.Cloud)];

    /// <summary>世界坐标中的垂足与两条全长轴。</summary>
    private readonly Vector2 foot, along, across;
    /// <summary>投影形状。</summary>
    private readonly Outline outline;
    /// <summary>画稿浓度与高度衰减的乘积。</summary>
    private readonly float opacity;

    /// <summary>以当前可见形体的半长、半宽和真实垂足建影，贴地收紧，升高时晕开。</summary>
    internal PixelShadow(Vector3 centre, Vector2 direction, float length, float width, float strength, Outline shape)
    {
        float height = Mathf.Max(0f, centre.z);
        float lift = height / (height + 2f);
        float blur = .018f + lift * .095f;
        foot = centre;
        outline = shape;
        opacity = Mathf.Clamp01(strength) * (.47f - .27f * lift);
        Vector2 axis = direction.sqrMagnitude > .00001f ? direction.normalized : Vector2.right;
        along = axis * (2f * (length + blur));
        across = Vector2.Perpendicular(axis) * (2f * (width + blur));
    }

    /// <summary>交给已有的贴图批次时沿用同一投影、柔边与高度衰减。</summary>
    internal (PixelImage Image, Vector2 Centre, Vector2 Size, Quaternion Rotation, Color Tint) Project() =>
        (Masks[(int)outline], foot, new Vector2(along.magnitude, across.magnitude),
         Quaternion.Euler(0,0,Mathf.Atan2(along.y,along.x)*Mathf.Rad2Deg), Ink(opacity));

    /// <summary>保留原版冷色阴影。</summary>
    private static Color Ink(float alpha) => new(.075f,.09f,.14f,alpha);

    /// <summary>在本场相机裁切之后才写四边形，重合的多发法体共用一处明暗预算。</summary>
    internal void Submit(PixelWorldBatch batch, Rect view, Vector2 offset)
    {
        Vector2 point = foot + offset;
        float x = (Mathf.Abs(along.x) + Mathf.Abs(across.x)) * .5f;
        float y = (Mathf.Abs(along.y) + Mathf.Abs(across.y)) * .5f;
        if (point.x + x < view.xMin || point.y + y < view.yMin || point.x - x > view.xMax || point.y - y > view.yMax) return;
        float alpha = batch.ShadowOpacity(point, opacity);
        if (alpha < .01f) return;
        batch.Image(Masks[(int)outline], point, along, across, Ink(alpha), false);
    }

    /// <summary>沿长轴取刃柄、护手、尖端或云腹，保留三层像素过渡。</summary>
    private static PixelImage Mask(Outline shape)
    {
        const int width = 48, height = 24;
        var pixels = new Rgba32[width * height];
        for (int row = 0; row < height; row++)
        for (int col = 0; col < width; col++)
        {
            float x = (col + .5f) * (2f / width) - 1f;
            float y = (row + .5f) * (2f / height) - 1f;
            float d = Mathf.Sqrt(x * x + y * y);
            if (shape == Outline.Cloud)
                d += .07f * Mathf.Sin(13f * x + y * 2f) + .045f * Mathf.Cos(21f * x - y * 3f);
            else if (shape == Outline.Shaft)
                d = Mathf.Max(Mathf.Abs(y), Mathf.Abs(x) * .97f);
            else if (shape == Outline.Blade)
            {
                float edge = x < -.63f ? .15f : Mathf.Min(.34f, (1f - x) * .96f);
                float grip = Mathf.Max(Mathf.Abs(x + .63f - .06f * y * y) * 13f, Mathf.Abs(y));
                float blade = Mathf.Max((Mathf.Abs(y) - edge) * 1.8f + .74f, Mathf.Abs(x));
                float pommel = Mathf.Sqrt((x + .92f) * (x + .92f) * 130f + y * y * 14f);
                d = Mathf.Min(blade, Mathf.Min(grip, pommel));
            }
            float alpha = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(.50f, 1f, d));
            pixels[row * width + col] = new Rgba32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255));
        }
        return new PixelImage(width, height, pixels);
    }
}
