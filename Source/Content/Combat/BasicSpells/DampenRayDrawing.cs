using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把短而硬的光签折成浅金余片，只有确认衰弱时才在人物旁压出暖白亮面。</summary>
internal sealed class DampenRayDrawing : IDisposable
{
    /// <summary>与原版地块同量级的像素密度和小画幅。</summary>
    private const int Density = 16, Size = 48;

    /// <summary>从压暗的硬边到暖白亮芯，收光只保留较浅的实色。</summary>
    private const string Edge = "#795131", Brass = "#c39958", Gold = "#edc783",
        Ivory = "#ffe9bd", White = "#fff8de", After = "#eddcba";

    /// <summary>局部画布的中心像素。</summary>
    private static readonly Vector2 Centre = Vector2.one * (Size * .5f);

    /// <summary>贴实地的短反光和独立于地面的空中光签。</summary>
    private readonly PixelWorldCanvas ground, front;

    /// <summary>创建随本次施放归还的两张透明画布。</summary>
    /// <param name="parent">所在的原版世界节点。</param>
    internal DampenRayDrawing(Transform parent)
    {
        ground = new PixelWorldCanvas(parent, "折锋 · 地面受光", RenderSortingLayerNames.Objects_4,
            -104, Size, Size, Density);
        front = new PixelWorldCanvas(parent, "折锋 · 短签", RenderSortingLayerNames.EffectsTop_5,
            1, Size, Size, Density);
    }

    /// <summary>两片哑金小面在施术者身前合成闭合的短棱。</summary>
    /// <param name="point">实际出光点。</param><param name="heading">当前朝向。</param>
    /// <param name="progress">蓄势已过比例。</param>
    internal void Prepare(Vector3 point, Vector2 heading, float progress)
    {
        Place(point);
        Vector2 axis = new(heading.x, -heading.y), side = new(-axis.y, axis.x);
        float fold = SmoothStep(0f, 1f, progress);
        float visibility = InverseLerp(0f, .45f, progress);
        Vector2 joined = Centre + axis * Lerp(1.7f, 3.1f, fold);
        Vector2 back = joined - axis * Lerp(2f, 4.6f, fold);
        Vector2 opening = side * Lerp(2.5f, .4f, fold);
        front.Poly(Edge, visibility, joined, back - side * 2.05f - opening, back - axis, back + side * 1.25f + opening);
        front.Poly(Brass, visibility, joined, back - side * 1.2f - opening, back);
        front.Poly(Gold, visibility, joined, back + side * .85f + opening, back);
        Publish();
    }

    /// <summary>现有实体宽度内露出淡金实面和短白芯，亮面随签身打开后向前收拢。</summary>
    /// <param name="tail">包含尾帽的实际签尾。</param><param name="tip">包含前端的实际签尖。</param>
    /// <param name="direction">光签实际前进方向。</param><param name="radius">光签接触半宽。</param>
    /// <param name="progress">飞行已经推进的比例。</param>
    internal void Fly(Vector3 tail, Vector3 tip, Vector3 direction, float radius, float progress)
    {
        Vector3 middle = (tail + tip) * .5f;
        Place(middle);
        Vector2 axis = ScreenAxis(direction), side = new(-axis.y, axis.x);
        Vector2 start = At(tail, middle), end = At(tip, middle);
        float tilt = Sin(progress * PI);
        float half = radius * Density;
        Vector2 shoulder = Vector2.Lerp(start, end, Lerp(.47f, .28f, tilt));
        Vector2 heel = Vector2.Lerp(start, end, .15f);
        front.Poly(Edge, 1f, end, shoulder - side * half, heel - side * (.56f * half),
            start + side * (.20f * half), heel + side * (.68f * half), shoulder + side * (.77f * half));
        front.Poly(Brass, 1f, end, heel + side * (.41f * half), shoulder + side * (.65f * half));
        front.Poly(Gold, 1f, end, shoulder - side * (.73f * half), heel - side * (.31f * half),
            Vector2.Lerp(start, end, .35f) + side * (.34f * half));

        Vector2 spine = Vector2.Lerp(start, end, Lerp(.56f, .35f, tilt));
        Vector2 tipInset = Vector2.Lerp(start, end, .93f);
        front.Poly(White, 1f, tipInset, spine - side * .66f, spine - axis * 1.15f + side * .25f,
            Vector2.Lerp(spine, tipInset, .57f) + side * .43f);
        SurfaceLight(middle, direction, .22f * (1f - .45f * progress));
        Publish();
    }

    /// <summary>从实挡或触点断开，墙挡的光往来路折，成功亮面贴着人物迅速下收。</summary>
    /// <param name="point">光真正截停的点。</param><param name="direction">来光方向。</param>
    /// <param name="age">收光经过比例。</param><param name="blocked">遇到实体遮挡。</param>
    /// <param name="flash">经确认的瞬时贴身亮面位置。</param>
    internal void Settle(Vector3 point, Vector3 direction, float age, bool blocked, Vector3? flash)
    {
        Place(point);
        Vector2 axis = ScreenAxis(direction), side = new(-axis.y, axis.x);
        float drift = PixelMotion.EaseOut(age);
        float fade = 1f - SmoothStep(0f, 1f, age);
        Vector2 upper = Centre - axis * Lerp(.65f, 4.9f, drift) - side * Lerp(.65f, 2.8f, drift);
        Vector2 lower = Centre - axis * Lerp(3.3f, 7.4f, drift) + side * Lerp(.85f, 1.9f, drift);
        front.Poly(After, fade * (flash.HasValue || blocked ? .96f : .73f), upper,
            upper - axis * Lerp(4.35f, 1.55f, drift) - side * Lerp(1.05f, .40f, drift),
            upper - axis * Lerp(2.55f, .85f, drift) + side * Lerp(.57f, 1.2f, drift));
        front.Poly(Brass, fade * .81f, lower, lower - axis * Lerp(3.8f, 1.2f, drift) + side * .95f,
            lower - axis * 1.6f - side * .71f);

        if (blocked)
        {
            float nip = 1f - SmoothStep(0f, 1f, InverseLerp(0f, .48f, age));
            front.Poly(Gold, nip, Centre, Centre - axis * 2.2f - side * 1.9f,
                Centre - axis * 1.6f + side * 1.25f);
        }

        if (flash is { } mark)
        {
            float lit = 1f - SmoothStep(0f, 1f, InverseLerp(.04f, .65f, age));
            Vector2 at = At(mark, point) + Vector2.down * (drift * 2f);
            Vector2 wing = at - axis * (1.1f + drift * 1.6f);
            front.Poly(Edge, lit * .91f, at + axis * 1.1f, wing - side * 2.9f,
                wing - axis * 1.8f, wing + side * 2.4f);
            front.Poly(Ivory, lit, at, wing - side * 2.15f, wing - axis * 1.15f, wing + side * 1.65f);
            front.Poly(White, 1f - SmoothStep(0f, 1f, InverseLerp(0f, .28f, age)),
                at + axis * .65f, wing - side * 1.36f, wing - axis * .64f, wing + side * .68f);
        }

        SurfaceLight(point, direction, fade * (flash.HasValue ? .36f : .17f));
        Publish();
    }

    /// <summary>把局部受光压在真正下方的地纹上。</summary>
    /// <param name="point">受光位置以及上方主光的高度。</param><param name="direction">来光方向。</param>
    /// <param name="strength">当拍的受光强度。</param>
    private void SurfaceLight(Vector3 point, Vector3 direction, float strength)
    {
        Vector2 axis = new Vector2(direction.x, -direction.y).normalized;
        ground.Bar(Centre - axis * 4.6f, Centre + axis * .8f, 1.2f, Brass,
            strength / (1f + Max(0f, point.z) * .45f));
    }

    /// <summary>按原版投影把空中画层抬到真实高度，地面画层仍对着脚点。</summary>
    /// <param name="point">当前实际位置和相对于地面的高度。</param>
    private void Place(Vector3 point)
    {
        ground.Place(point, false);
        front.Place(new Vector2(point.x, point.y + point.z), false);
        ground.Clear();
        front.Clear();
    }

    /// <summary>计算实际世界点相对当前画布中心的像素位置。</summary>
    /// <param name="point">待投影的世界点。</param><param name="origin">当前画布中心。</param>
    private static Vector2 At(Vector3 point, Vector3 origin)
    {
        Vector3 offset = point - origin;
        return Centre + new Vector2(offset.x, -offset.y - offset.z) * Density;
    }

    /// <summary>纵向叠上离地高度，和画布的向下像素轴对齐。</summary>
    /// <param name="direction">实际来向。</param>
    private static Vector2 ScreenAxis(Vector3 direction)
    {
        Vector2 axis = new(direction.x, -direction.y - direction.z);
        return axis.sqrMagnitude > .000001f ? axis.normalized : Vector2.right;
    }

    /// <summary>透明度和调色完成后同时交付两个图层。</summary>
    private void Publish()
    {
        ground.Publish();
        front.Publish();
    }

    /// <summary>原版施放退出时释放两张临时画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        front.Dispose();
    }
}
