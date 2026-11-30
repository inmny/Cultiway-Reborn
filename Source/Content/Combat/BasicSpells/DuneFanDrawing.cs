using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从贴地的暗脚画到翻亮的砂脊，最后沿原来的扇面滚落砂粒。</summary>
internal sealed class DuneFanDrawing : IDisposable
{
    /// <summary>按地块铺整像素，左右每隔一度取一次实际通路。</summary>
    private const int Density = 12, Size = 72, RayCount = 81;

    /// <summary>每个方向到墙或扇面边界的距离。</summary>
    private readonly float[] limits = new float[RayCount];

    /// <summary>地面起点、朝向、横向，以及脚点在画布上的像素偏移。</summary>
    private Vector2 origin, forward, side, foot;
    private float scale, height;

    /// <summary>固定每次砂脊的细节，一块地面画层与实地上的人物互相遮挡。</summary>
    private readonly int seed;
    private readonly PixelWorldCanvas canvas;

    /// <summary>为脚边到扇缘之间的低矮砂层准备世界画布。</summary>
    /// <param name="root">本次施放的原版画面根。</param>
    /// <param name="seed">本次施放的画面种子。</param>
    internal DuneFanDrawing(Transform root, int seed)
    {
        this.seed = seed;
        canvas = new PixelWorldCanvas(root, "砂展 · 低砂", RenderSortingLayerNames.Objects_4, -104, Size, Size, Density);
    }

    /// <summary>按当前砂扇姿态安放画布，姿态变化时需要重读挡点。</summary>
    /// <param name="origin">砂扇的地面坐标。</param>
    /// <param name="forward">当前推出方向。</param>
    /// <param name="scale">扇面的大小倍率。</param>
    /// <param name="height">砂扇相对地面的高度。</param>
    internal bool Fit(Vector2 origin, Vector2 forward, float scale, float height = 0f)
    {
        if (this.origin.Equals(origin) && this.forward.Equals(forward) && this.scale == scale && this.height == height)
            return false;
        this.origin = origin;
        this.forward = forward;
        this.scale = scale;
        this.height = height;
        side = new Vector2(-forward.y, forward.x);
        float pixels = Density / scale;
        Vector2 shown = origin + Vector2.up * (height * .83f);
        Vector2 anchor = (shown + forward * (1.9f * scale)) * pixels;
        Vector2 centre = new Vector2(Mathf.Round(anchor.x), Mathf.Round(anchor.y)) / pixels;
        foot = (shown - centre) * pixels;
        canvas.SetWorldScale(scale);
        canvas.Place(centre, false);
        return true;
    }

    /// <summary>按真实挡格读各向边界。画面用这一组止步点，命中另按目标的精确方向检查。</summary>
    /// <param name="reach">沿给定方向取得第一个挡点的距离。</param>
    internal void ReadEdge(Func<Vector2, float> reach)
    {
        for (int index = 0; index < limits.Length; index++)
            limits[index] = Mathf.Min(DuneFanCast.Range, reach(Axis(2f * index / (RayCount - 1) - 1f)) / scale);
    }

    /// <summary>未被挡住的前缘按原画法先快后慢地展开。</summary>
    /// <param name="progress">砂层从脚边推出的时间比例。</param>
    internal static float FrontAt(float progress) =>
        Mathf.Lerp(DuneFanCast.InnerRange, DuneFanCast.Range, progress * (1.55f - .55f * progress));

    /// <summary>先涂连续的矮砂脊，再画滚离前沿的颗粒。</summary>
    /// <param name="progress">砂层从脚边推出的时间比例。</param>
    /// <param name="settling">砂层铺地后散尽的时间比例。</param>
    internal void Draw(float progress, float settling)
    {
        canvas.Clear();
        float front = FrontAt(progress);
        canvas.Dune(new Vector4(Size * .5f + foot.x, Size * .5f - foot.y, forward.x, forward.y),
                new Vector4(front, progress, settling, seed),
                new Vector4(Density, DuneFanCast.HalfAngle * Mathf.Deg2Rad, RayCount, DuneFanCast.InnerRange), limits);
        for (int index = 0; index < 36; index++) DrawGrain(index, front, settling);
        canvas.Publish();
    }

    /// <summary>各处抵到地面边界后，粗砂沿原方向跳一小下，细粒很快落回地块。</summary>
    /// <param name="index">每粒砂的固定序号。</param>
    /// <param name="front">无遮挡时砂浪的前沿距离。</param>
    /// <param name="settling">整张砂扇抵达后的消散比例。</param>
    private void DrawGrain(int index, float front, float settling)
    {
        int sample = 12 + index * 7;
        float lane = Mathf.Lerp(-.96f, .96f, (index + Noise(sample)) / 36f);
        float limit = Limit(lane);
        float age = settling + (front - limit) * .34f - .17f * Noise(sample + 1);
        float life = Mathf.Lerp(.37f, .80f, Noise(sample + 2));
        if (limit <= .42f || age <= 0f || age >= life) return;

        float fall = age / life;
        float distance = limit - Mathf.Lerp(.38f, .88f, Noise(sample + 3)) * (1f - fall) - .08f;
        Vector2 local = foot + Axis(lane) * (distance * Density);
        float column = Size * .5f + local.x, row = Size * .5f - local.y;
        float lift = Mathf.Lerp(.045f, .15f, Noise(sample + 4)) * (4f * fall * (1f - fall)) * Density;
        float size = Noise(sample + 5) > .66f && fall < .60f ? 2f : 1f;
        float alpha = 1f - Mathf.InverseLerp(.42f, 1f, fall);
        canvas.Box(column, row, size, 1f, "#5F382A", alpha * .68f);
        canvas.Box(column, row - lift, size, 1f, index % 3 == 0 ? "#E5AC69" : "#A8653B", alpha);
    }

    /// <summary>把扇内比例换为固定朝向上的地面单位向量。</summary>
    /// <param name="lane">从左缘负一到右缘正一的比例。</param>
    private Vector2 Axis(float lane)
    {
        float radians = lane * DuneFanCast.HalfAngle * Mathf.Deg2Rad;
        return forward * Mathf.Cos(radians) + side * Mathf.Sin(radians);
    }

    /// <summary>读最接近这一方向的止步距离。</summary>
    /// <param name="lane">从左缘负一到右缘正一的比例。</param>
    private float Limit(float lane) => limits[Mathf.RoundToInt((lane + 1f) * (RayCount - 1) * .5f)];

    /// <summary>为砂脊和余粒提供每次施放固定的颗粒纹理。</summary>
    /// <param name="index">此处的固定序号。</param>
    private float Noise(int index) => PixelMotion.Noise(seed, index);

    /// <summary>施放退出时一起收回整张地面画布。</summary>
    public void Dispose() => canvas.Dispose();
}
