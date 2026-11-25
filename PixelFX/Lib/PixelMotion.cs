#if PIXELFX_LIBRARY
using System;
using System.Numerics;

namespace PixelFx;

/// <summary>用独立时间和种子计算形体、轨迹和碎片。</summary>
public static class PixelMotion
{
    /// <summary>将比例限制在零到一。</summary>
    public static float Clamp01(float value) => Math.Max(0, Math.Min(1, value));

    /// <summary>按比例在两值间插值。</summary>
    public static float Lerp(float a, float b, float t) => a + (b - a) * t;

    /// <summary>开始快、接近终点时收住。</summary>
    public static float EaseOut(float time)
    {
        float rest = 1f - Clamp01(time);
        return 1f - rest * rest * rest;
    }

    /// <summary>相同的种子和序号永远取到同一个随机数。</summary>
    public static float Noise(int seed, int index)
    {
        uint hash = unchecked((uint)seed + (uint)index * 0x9e3779b9u);
        hash = (hash ^ (hash >> 16)) * 0x7feb352du;
        hash = (hash ^ (hash >> 15)) * 0x846ca68bu;
        return ((hash ^ (hash >> 16)) >> 8) / 16777216f;
    }

    /// <summary>碎片从原点按初速度和重力飞行。</summary>
    public static Vector3 Ballistic(Vector3 origin, Vector3 velocity, float gravity, float age) =>
        origin + velocity * age + Vector3.UnitZ * (.5f * gravity * age * age);
}

/// <summary>一张像素图在世界中的摆放方式。</summary>
public enum PixelPlacement
{
    /// <summary>沿地面摆放，必要时采样脚下高度。</summary>
    Ground,
    /// <summary>用提交者给出的朝向摆放。</summary>
    Oriented,
    /// <summary>对着当前观察方向摆放。</summary>
    Billboard
}

/// <summary>两种视角共读的像素图、摆放尺寸和颜色。</summary>
public readonly struct PixelDraw
{
    /// <summary>已经固定的像素图。</summary>
    public readonly PixelImage Image;
    /// <summary>地图位置，Z 是与姿态同一份资料的高度。</summary>
    public readonly Vector3 Position;
    /// <summary>局部左右和上下方向，长度表示实际地块尺寸。</summary>
    public readonly Vector3 Right, Up;
    /// <summary>显示额外使用的染色，白色保留像素原色。</summary>
    public readonly Rgba32 Tint;
    /// <summary>摆放方式。</summary>
    public readonly PixelPlacement Placement;
    /// <summary>是否进入独立的光层。</summary>
    public readonly bool Light;
    /// <summary>是否需要在世界地面上补高度。</summary>
    public readonly bool RelativeHeight;

    /// <summary>创建一条像素绘制指令。</summary>
    public PixelDraw(PixelImage image, Vector3 position, Vector3 right, Vector3 up, PixelPlacement placement,
        Rgba32 tint, bool light = false, bool relativeHeight = false)
    {
        Image = image;
        Position = position;
        Right = right;
        Up = up;
        Placement = placement;
        Tint = tint;
        Light = light;
        RelativeHeight = relativeHeight;
    }
}
#endif
