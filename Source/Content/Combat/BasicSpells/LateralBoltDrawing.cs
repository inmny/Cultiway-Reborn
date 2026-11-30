using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在人物层上画带粗暗缘的横雷，另在脚下画窄投影。</summary>
internal sealed class LateralBoltDrawing : IDisposable
{
    /// <summary>与原版人物接近的像素大小及画布边长。</summary>
    private const int Size = 96, Density = 12;

    /// <summary>主雷的暗缘、冷色肩部、亮芯、短闪和地面投影。</summary>
    private const string Dark = "#242451", Blue = "#4957A7", Ice = "#8CD9F5", White = "#F4FEFF", Shadow = "#203145";

    /// <summary>主雷在整身贴图上层，投影在人物脚下。</summary>
    private readonly PixelWorldCanvas air, ground;

    /// <summary>这次施放的折角变化和五段主雷。</summary>
    private readonly int seed;
    private readonly Vector2[] knots = new Vector2[6];

    /// <summary>空中和地面画布各自的世界中心。</summary>
    private Vector2 airCentre, groundCentre;

    /// <summary>建立独立的上下两层，交给同一次施放回收。</summary>
    /// <param name="root">当前世界的画层根。</param>
    /// <param name="seed">这次施放的形变种子。</param>
    internal LateralBoltDrawing(Transform root, int seed)
    {
        this.seed = seed;
        ground = new PixelWorldCanvas(root, "横弧 · 地面投影", RenderSortingLayerNames.EffectsBack_3, 1, Size, Size, Density);
        air = new PixelWorldCanvas(root, "横弧 · 主雷与触点", RenderSortingLayerNames.EffectsTop_5, 1, Size, Size, Density);
    }

    internal void SetSize(Vector3 size)
    {
        ground.SetWorldScale(size.x, size.y);
        air.SetWorldScale(size.x, size.y);
    }

    /// <summary>身前两股冷光先错开，再收进狭窄的出手点。</summary>
    /// <param name="launch">实际身前挂点及离地高度。</param>
    /// <param name="forward">法术的地面指向。</param>
    /// <param name="progress">蓄电完成比例。</param>
    internal void Gather(Vector3 launch, Vector2 forward, float progress)
    {
        Begin(launch, launch);
        Vector2 axis = new(forward.x, -forward.y);
        Vector2 side = new(-axis.y, axis.x);
        Vector2 point = OnAir(launch);
        float gap = Mathf.Lerp(3.3f, .55f, progress);
        float alpha = Mathf.Lerp(.48f, 1f, progress);
        Vector2 left = point - 2.8f * axis + gap * side;
        Vector2 right = point - 1.6f * axis - gap * .72f * side;
        air.Bar(left, point, 1.15f, Dark, alpha);
        air.Bar(right, point + axis, .95f, Dark, alpha);
        air.Bar(left, point, .55f, Blue, alpha);
        air.Bar(right, point + axis, .52f, Ice, alpha);
        air.Disc(point, 1.35f + progress * .78f, 1.2f, Blue, alpha);
        air.Bar(point - .55f * axis, point + 1.7f * axis, .58f, progress > .72f ? White : Ice, alpha);
        GroundHint(launch - (Vector3)forward * .12f, launch + (Vector3)forward * .18f, .34f * alpha);
        Publish();
    }

    /// <summary>主雷沿真实前缘伸出，已扫过的短尾逐步离开人物。</summary>
    /// <param name="launch">锁定的离手位置。</param>
    /// <param name="head">这一拍真实雷头中心。</param>
    /// <param name="forward">锁定的出手方向。</param>
    /// <param name="age">离手后经过的世界秒数。</param>
    internal void Travel(Vector3 launch, Vector3 head, Vector2 forward, float age)
    {
        Vector3 tail = Vector3.MoveTowards(head, launch, 1.85f);
        Begin(tail, head);
        GroundHint(tail, head, .48f);
        Arc(tail, head, forward, age, 1f);
        Publish();
    }

    /// <summary>对准实际触点收住，亮点在接触后与回缩的主雷短暂脱开。</summary>
    /// <param name="launch">本次真实离手位置。</param>
    /// <param name="point">首个接触面或空走终点。</param>
    /// <param name="forward">固定的来向。</param>
    /// <param name="flight">停止前实际飞行了多久。</param>
    /// <param name="age">停止后经过的世界秒数。</param>
    /// <param name="ending">实际结束原因。</param>
    internal void Finish(Vector3 launch, Vector3 point, Vector2 forward, float flight, float age, LateralBoltCast.Ending ending)
    {
        Vector3 axis = forward;
        Vector3 tail = Vector3.MoveTowards(point, launch, 1.85f);
        Begin(tail, point);
        float burst = 1f - Mathf.SmoothStep(0f, 1f, age / .16f);
        float wake = 1f - Mathf.SmoothStep(0f, 1f, age / .14f);
        if (wake > 0f)
        {
            float gap = Mathf.SmoothStep(0f, .30f, (age - .027f) / .086f);
            Vector3 tip = Vector3.MoveTowards(point, tail, gap);
            Vector3 looseTail = Vector3.Lerp(tail, tip, (1f - wake) * .3f);
            GroundHint(looseTail, tip, .42f * wake);
            Arc(looseTail, tip, forward, flight + age * .45f, wake);
        }

        if (ending != LateralBoltCast.Ending.Empty)
        {
            bool body = ending == LateralBoltCast.Ending.Contact;
            Vector2 hit = OnAir(point), along = new(axis.x, -axis.y);
            Vector2 across = new(-along.y, along.x);
            if (burst > 0f)
            {
                air.Disc(hit, (body ? 3.4f : 2.65f) * (.65f + burst * .35f), 2.25f, Dark, burst);
                air.Bar(hit - along * 3.2f, hit, 1.52f, Blue, burst);
                air.Bar(hit - across * (1.1f + burst * 1.45f), hit + across * 1.8f, 1.05f, Ice, burst);
                if (age < .07f)
                    air.Disc(hit, body ? 1.95f : 1.25f, 1.12f, body ? White : Ice, burst);
            }

            float drift = age / .27f;
            for (int index = 0; index < 3; index++)
            {
                float side = index == 0 ? -1f : index == 1 ? .75f : 1.32f;
                float visibility = Mathf.Clamp01((1f - drift) * 1.4f - index * .08f);
                Vector2 root = hit - along * (.8f + drift * (3f + index)) + across * side * (1f + 3f * drift);
                Vector2 bend = root - along * (1.3f + index * .42f) + across * side * 1.3f;
                Vector2 tip = bend - along * 1.35f + across * side * .4f;
                air.Bar(root, bend, .62f, index == 0 && age < .10f ? Ice : Blue, visibility);
                air.Bar(bend, tip, .46f, Blue, visibility);
            }
        }

        Publish();
    }

    /// <summary>粗暗缘连成一段，错开的折点露出中亮芯和零星短支。</summary>
    /// <param name="tail">雷弧已扫过的后端。</param>
    /// <param name="head">当前真实前端。</param>
    /// <param name="forward">实际瞄准方向。</param>
    /// <param name="age">从出手时点取样的折角相位。</param>
    /// <param name="alpha">本段应保留的亮度。</param>
    private void Arc(Vector3 tail, Vector3 head, Vector2 forward, float age, float alpha)
    {
        Vector2 start = OnAir(tail), end = OnAir(head), axis = (end - start).normalized;
        if (axis == Vector2.zero) axis = new Vector2(forward.x, -forward.y);
        Vector2 side = new(-axis.y, axis.x);
        float span = Vector2.Distance(start, end);
        if (span < 1.4f)
        {
            air.Disc(end, 1.45f, 1.25f, Dark, alpha);
            air.Disc(end, .85f, .65f, Ice, alpha);
            return;
        }

        knots[0] = start;
        knots[5] = end;
        for (int index = 1; index < 5; index++)
        {
            float fraction = (index + (PixelMotion.Noise(seed, index) - .5f) * .37f) / 5f;
            float kick = (index % 2 == 0 ? -1f : 1f) *
                Mathf.Min(2.5f, span * .17f) * (.77f + .23f * Mathf.Sin(age * 34f + index * 1.7f));
            knots[index] = Vector2.Lerp(start, end, fraction) + side * kick;
        }

        if (span > 6f)
        {
            for (int index = 2; index <= 4; index += 2)
            {
                Vector2 branch = knots[index];
                float sign = index == 2 ? -1f : 1f;
                Vector2 elbow = branch - axis * 2.1f + side * sign * 2.1f;
                air.Bar(branch, elbow, .83f, Dark, alpha);
                air.Bar(elbow, elbow - axis * 1.7f + side * sign, .53f, Blue, alpha * .82f);
            }
        }

        for (int index = 1; index < knots.Length; index++)
        {
            float width = index == 4 ? 2.18f : index == 1 ? .95f : 1.61f;
            air.Bar(knots[index - 1], knots[index], width, Dark, alpha);
            if (index is > 1 and < 5) air.Disc(knots[index], width * .8f, width * .75f, Dark, alpha);
        }
        for (int index = 1; index < knots.Length; index++)
        {
            Vector2 from = knots[index - 1], to = knots[index];
            air.Bar(from, to, index == 4 ? 1.29f : .92f, Blue, alpha);
            air.Bar(from, to, index == 4 ? .79f : .52f, Ice, alpha * (index == 1 ? .68f : 1f));
        }
        air.Bar(Vector2.Lerp(knots[4], end, .34f), end, .52f, Ice, alpha);
    }

    /// <summary>在地块上留一小段压暗的来向提示。</summary>
    /// <param name="tail">提示实际走过的地面起点。</param>
    /// <param name="head">提示对应的地面前沿。</param>
    /// <param name="alpha">投影的透明度。</param>
    private void GroundHint(Vector3 tail, Vector3 head, float alpha)
    {
        Vector2 start = Pixel(tail, groundCentre), end = Pixel(head, groundCentre);
        ground.Bar(start, end, .72f, Shadow, alpha);
        ground.Bar(Vector2.Lerp(start, end, .67f), end, 1.18f, Shadow, alpha * .75f);
    }

    /// <summary>地面画布用地图坐标，上层画布加入原版高度偏移。</summary>
    /// <param name="tail">当前形状的后部。</param>
    /// <param name="tip">当前形状的前部。</param>
    private void Begin(Vector3 tail, Vector3 tip)
    {
        Vector3 middle = (tail + tip) * .5f;
        groundCentre = middle;
        airCentre = new Vector2(middle.x, middle.y + middle.z);
        ground.Place(groundCentre, false);
        air.Place(airCentre, false);
        ground.Clear();
        air.Clear();
    }

    /// <summary>按原版的地图位置加离地高度投影主雷。</summary>
    /// <param name="point">真实地图位置和离地高度。</param>
    private Vector2 OnAir(Vector3 point) => Pixel(new Vector2(point.x, point.y + point.z), airCentre);

    /// <summary>将世界投影换成从左上起算的画布坐标。</summary>
    /// <param name="point">欲绘制的世界投影。</param>
    /// <param name="centre">对应画布的世界中心。</param>
    private static Vector2 Pixel(Vector2 point, Vector2 centre) =>
        new(Size * .5f + (point.x - centre.x) * Density, Size * .5f - (point.y - centre.y) * Density);

    /// <summary>把这一拍的两张透明图交给原版渲染。</summary>
    private void Publish()
    {
        ground.Publish();
        air.Publish();
    }

    /// <summary>归还两层本次施放专用的画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        air.Dispose();
    }
}
