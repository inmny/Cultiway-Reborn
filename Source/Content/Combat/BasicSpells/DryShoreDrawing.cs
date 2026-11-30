using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>两片铜橙热根贴岸入水，水汽从分开的触点向上卷散。</summary>
internal sealed class DryShoreDrawing : IDisposable
{
    /// <summary>以地块为单位画原版大小的像素，画布留出汽头上卷的空间。</summary>
    private const int Density = 20, Size = 80;

    /// <summary>热气的贴地暗根、铜色折面和少量亮尖。</summary>
    private const string Shadow = "#513735", Heel = "#793D28", Copper = "#BF652F", Tip = "#EF9A47";

    /// <summary>水汽的冷灰薄边、灰绿卷面和窄亮侧。</summary>
    private const string VapourEdge = "#527987", Vapour = "#ABC3BD", VapourLip = "#D0D8BD";

    /// <summary>贴地图层收住热根和地影，浮层只画离地热气和水汽。</summary>
    private readonly PixelWorldCanvas floor, air;

    /// <summary>为本次施放建立共用像素画布。</summary>
    /// <param name="parent">施放所属的原版世界节点。</param>
    internal DryShoreDrawing(Transform parent)
    {
        floor = new PixelWorldCanvas(parent, "烘滩 · 热根与地影", RenderSortingLayerNames.Objects_4, -94,
            Size, Size, Density);
        air = new PixelWorldCanvas(parent, "烘滩 · 热气与浅汽", RenderSortingLayerNames.EffectsTop_5, 1,
            Size, Size, Density);
    }

    internal void SizeBy(Vector3 size)
    {
        floor.SetWorldScale(size.x, size.y);
        air.SetWorldScale(size.x, size.y);
    }

    /// <summary>前掌聚起两片参差的热气，地影停在正下方。</summary>
    /// <param name="point">人物前方的热气实际高度与位置。</param>
    /// <param name="facing">原版整身的出手方向。</param>
    /// <param name="progress">蓄热的经过比例。</param>
    internal void Gather(Vector3 point, Vector2 facing, float progress)
    {
        float fill = SmoothStep(0f, 1f, progress);
        Heat(point, facing, .10f + .11f * fill, .12f + .20f * fill, fill);
    }

    /// <summary>前端压低、两侧拉开，把暗根送到同一格岸沿。</summary>
    /// <param name="front">本帧热气最前端的实际位置和高度。</param>
    /// <param name="along">本帧热气来向。</param>
    /// <param name="progress">离手后经过的比例。</param>
    internal void Flight(Vector3 front, Vector2 along, float progress)
    {
        float spread = SmoothStep(0f, 1f, progress);
        Heat(front, along, Lerp(.10f, .26f, spread), Lerp(.31f, .56f, spread), 1f);
    }

    /// <summary>失效时在最后出现处缩短热根，原地散去。</summary>
    /// <param name="front">最后已经画出的热气位置和高度。</param>
    /// <param name="along">热气短边的朝向。</param>
    /// <param name="progress">空收的经过比例。</param>
    internal void Empty(Vector3 front, Vector2 along, float progress) =>
        Heat(front, along, .14f * (1f - progress), .31f * (1f - progress), .65f * (1f - progress));

    /// <summary>原版浅水改为裸沙后，热根从两侧熄下，原触点的薄汽错时断开。</summary>
    /// <param name="edge">原版干沙与浅水的真实交界中点。</param>
    /// <param name="inward">从干沙指向浅水的地图方向。</param>
    /// <param name="age">真正触水后经过的秒数。</param>
    internal void Steam(Vector2 edge, Vector2 inward, float age)
    {
        Place(edge, 0f);
        Vector2 side = new(-inward.y, inward.x);
        Vector2 farRoot = inward * .11f - side * .26f;
        Vector2 nearRoot = inward * .11f + side * .26f;
        float farHeat = 1f - SmoothStep(0f, 1f, age / .14f);
        float nearHeat = 1f - SmoothStep(0f, 1f, age / .19f);
        if (farHeat > 0f) Tongue(floor, farRoot, inward, .36f * farHeat, .085f, farHeat);
        if (nearHeat > 0f) Tongue(floor, nearRoot, inward, .43f * nearHeat, .105f, nearHeat);
        Curl(farRoot, -.32f, age, .48f, .92f);
        Curl(nearRoot, .41f, age - .046f, .55f, 1.18f);
        Curl(inward * .15f - side * .035f, -.21f, age - .12f, .43f, .69f);
        Publish();
    }

    /// <summary>热气与下方的投影分别随本次实际高度和位置走。</summary>
    /// <param name="front">两片热气的前沿。</param>
    /// <param name="along">前沿的地图来向。</param>
    /// <param name="split">两片热气的错开距离。</param>
    /// <param name="length">较长热根的长度。</param>
    /// <param name="alpha">热气可见程度。</param>
    private void Heat(Vector3 front, Vector2 along, float split, float length, float alpha)
    {
        Place(front, front.z);
        Vector2 side = new(-along.y, along.x);
        Vector2 first = -side * split - along * (.048f + split * .18f);
        Vector2 second = side * split;
        floor.Disc(Pixel(first - along * length * .45f), length * 4f, 1.1f, Shadow, alpha * .37f);
        floor.Disc(Pixel(second - along * length * .40f), length * 5f, 1.25f, Shadow, alpha * .40f);
        Tongue(air, first, along, length * .75f, .079f, alpha * .86f);
        Tongue(air, second, along, length, .105f, alpha);
        Publish();
    }

    /// <summary>用橙褐阶梯色块压出薄根，窄亮边留在前侧。</summary>
    /// <param name="canvas">贴地或离地的实际画层。</param>
    /// <param name="head">热根前端在当前画布里的地图偏移。</param>
    /// <param name="along">从后缘指向前缘的地图方向。</param>
    /// <param name="length">根的长度，以地块计。</param>
    /// <param name="width">根的半宽，以地块计。</param>
    /// <param name="alpha">热根可见程度。</param>
    private static void Tongue(PixelWorldCanvas canvas, Vector2 head, Vector2 along, float length, float width,
        float alpha)
    {
        Vector2 side = new(-along.y, along.x);
        Vector2 At(float back, float cross) => Pixel(head - along * (length * back) + side * (width * cross));
        canvas.Poly(Heel, alpha, At(0f, .12f), At(.18f, 1f), At(.56f, .68f), At(1f, -.3f),
            At(.65f, -.18f), At(.42f, -.92f), At(.14f, -.62f));
        canvas.Poly(Copper, alpha, At(0f, .12f), At(.18f, .80f), At(.47f, .50f), At(.77f, -.10f),
            At(.45f, -.12f), At(.22f, -.51f));
        canvas.Poly(Tip, alpha, At(0f, .12f), At(.18f, .53f), At(.36f, .31f), At(.19f, -.21f));
    }

    /// <summary>一缕水汽从实际水面抽高、弯头、断根，最后留一小段稀薄汽边。</summary>
    /// <param name="root">接触时留在原版水面上的起点。</param>
    /// <param name="bend">汽尖的横卷方向与距离。</param>
    /// <param name="age">这一缕出现后的秒数。</param>
    /// <param name="life">这一缕可见的世界秒数。</param>
    /// <param name="height">汽尖散开时约有多少格高。</param>
    private void Curl(Vector2 root, float bend, float age, float life, float height)
    {
        if (age < 0f || age >= life) return;
        float advance = age / life;
        float rise = 1f - (1f - advance) * (1f - advance);
        float top = height * (.12f + .88f * rise);
        float lift = top * SmoothStep(0f, .75f, InverseLerp(.15f, .83f, advance));
        float thick = Sin(PI * Clamp01(.20f + advance * .78f));
        float alpha = .88f * SmoothStep(0f, 1f, advance * 9f + .28f) *
                      (1f - SmoothStep(0f, 1f, InverseLerp(.39f, .98f, advance)));
        Vector2 At(float altitude, float across)
        {
            float drift = bend * (rise * altitude * altitude - .21f * Sin(altitude * PI));
            return Pixel(root + new Vector2(drift + across * (.033f + thick * .063f),
                Lerp(lift, top, altitude)));
        }

        floor.Disc(Pixel(root), 2.25f, .9f, Shadow, alpha * (1f - rise) * .65f);
        air.Poly(VapourEdge, alpha, At(0f, -.39f), At(.24f, -.71f), At(.57f, -1f), At(.86f, -.63f),
            At(1f, .12f), At(.86f, 1.02f), At(.57f, .57f), At(.26f, .31f));
        air.Poly(Vapour, alpha * .87f, At(.10f, -.21f), At(.42f, -.38f), At(.68f, -.56f),
            At(.93f, -.20f), At(1f, .12f), At(.86f, .66f), At(.64f, .12f), At(.37f, .23f));
        if (advance > .20f)
        {
            air.Bar(At(.60f, -.25f), At(.84f, .18f), .53f, VapourLip, alpha * .70f);
            Vector2 shred = At(1f, .29f) + new Vector2(Sign(bend) * advance * 4f, -advance * 5f);
            air.Bar(shred, shred + new Vector2(Sign(bend) * 1.5f, -.5f), .52f, Vapour, alpha * .6f);
        }
    }

    /// <summary>把地图的横竖与地势高度送进俯视画层。</summary>
    /// <param name="point">图样正下方的地图坐标。</param>
    /// <param name="height">图样高出地图的距离。</param>
    private void Place(Vector2 point, float height)
    {
        floor.Place(point, false);
        air.Place(point + Vector2.up * height, false);
        floor.Clear();
        air.Clear();
    }

    /// <summary>把地图偏移换成从上向下编号的画布坐标。</summary>
    /// <param name="offset">相对画布中心的地图偏移。</param>
    private static Vector2 Pixel(Vector2 offset) => Vector2.one * (Size * .5f) +
        new Vector2(offset.x, -offset.y) * Density;

    /// <summary>同时提交本帧的地影和浮层。</summary>
    private void Publish()
    {
        floor.Publish();
        air.Publish();
    }

    /// <summary>施放结束时卸下两张临时画布。</summary>
    public void Dispose()
    {
        floor.Dispose();
        air.Dispose();
    }
}
