using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用厚实的橙红火籽和两枚发暗的尾屑表现低空送火。</summary>
internal sealed class ReedSparkDrawing : IDisposable
{
    /// <summary>画布大小以及每格的像素数。</summary>
    private const int Size = 32, Density = 12;

    /// <summary>驱动火籽每拍形变的像素层。</summary>
    private readonly PixelWorldCanvas canvas;

    /// <summary>创建只在离手到触地之间显示的透明画层。</summary>
    /// <param name="root">施放共用的游戏画层根。</param>
    internal ReedSparkDrawing(Transform root) =>
        canvas = new PixelWorldCanvas(root, "芦火 · 火籽", RenderSortingLayerNames.EffectsTop_5, 1, Size, Size, Density);

    internal void SetSize(Vector3 size) => canvas.SetWorldScale(size.x, size.y);

    /// <summary>先画向后变薄的尾屑，再画歪动的实色火籽、亮芯和贴地前压低的一拍。</summary>
    /// <param name="point">火籽的实际地图位置与离地高度。</param>
    /// <param name="movement">火籽在相邻拍之间的实际位移。</param>
    /// <param name="wake">尾屑从较早一拍留下的位置。</param>
    /// <param name="progress">本次飞行进度。</param>
    /// <param name="direction">投影移动几乎为零时采用的出手朝向。</param>
    internal void Fly(Vector3 point, Vector3 movement, Vector3 wake, float progress, Vector2 direction)
    {
        Vector2 centre = Vector2.one * (Size * .5f);
        Vector2 forward = new Vector2(movement.x, -movement.y - movement.z).normalized;
        if (forward == Vector2.zero) forward = new Vector2(direction.x, -direction.y);
        Vector2 side = new(-forward.y, forward.x);
        float lean = Mathf.Sin(progress * 18f) * .72f;
        float press = Mathf.InverseLerp(.77f, 1f, progress);
        float rear = 3.4f + lean + press * .7f;
        float shoulder = 2.4f - press * .85f;

        canvas.Place(new Vector2(point.x, point.y + point.z), false);
        canvas.Clear();
        if (progress > .13f)
        {
            Vector2 ash = centre + new Vector2(wake.x - point.x, point.y + point.z - wake.y - wake.z) * Density;
            ash -= Vector2.up * (1.5f + lean);
            canvas.Box(ash.x, ash.y, 1f, 1f, "#bc4923", 1f - .45f * progress);
            ash -= forward * 2f + Vector2.up;
            canvas.Box(ash.x, ash.y, 1f, 1f, "#7e3324", .78f - .42f * progress);
        }

        canvas.Poly("#762a21", 1f,
            centre + forward * 2.7f - side * .4f, centre + forward * .8f + side * shoulder,
            centre - forward * 1.7f + side * (shoulder - .4f), centre - forward * rear + side * lean,
            centre - forward * 1.6f - side * .7f, centre - forward * 2.3f - side * (shoulder + .3f),
            centre + forward * .65f - side * shoulder);
        canvas.Poly("#eb6029", 1f,
            centre + forward * 2.2f - side * .3f, centre + forward * .7f + side * (shoulder - .55f),
            centre - forward * (rear - .7f) + side * lean, centre - forward * .65f - side * (shoulder - .5f));
        canvas.Bar(centre - forward * .8f - side * (lean * .6f), centre + forward * 1.35f,
            .68f, "#ffa341");
        Vector2 tip = centre + forward * 1.05f;
        canvas.Box(tip.x, tip.y, 1f, 1f, "#ffd879");
        canvas.Publish();
    }

    /// <summary>触地或遇阻时立即收掉火籽和尾屑。</summary>
    public void Dispose() => canvas.Dispose();
}
