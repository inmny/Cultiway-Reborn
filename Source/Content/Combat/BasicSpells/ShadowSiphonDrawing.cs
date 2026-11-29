using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>以低伏折面和短尾残光区分汲影的去向和回程。</summary>
internal sealed class ShadowSiphonDrawing : IDisposable
{
    /// <summary>按原版人物比例使用的地图像素密度和画布边长。</summary>
    private const int Density = 10, Size = 88, GrandSize = 560;

    /// <summary>本次画布的边长，巨相给更高的翻棱留出空间。</summary>
    private readonly int size;

    /// <summary>冷紫影片用深色断口衬出浅紫折面，实际回血时才露出暖紫。</summary>
    private const string Edge = "#241432", Back = "#4d286b", Face = "#8b4fb0",
        Rim = "#c88de9", Glint = "#f7d9ff", WarmFace = "#aa507d", WarmRim = "#f5a7d6";

    /// <summary>底层留在脚下和人物背后，只有翻起的棱和残光主体用前层。</summary>
    private readonly PixelWorldCanvas ground, front;

    /// <summary>这一帧按世界像素对齐的画布中心。</summary>
    private Vector2 centre;

    /// <summary>当前帧收到的触点，由同帧是否画回影来决定是抽影还是收势。</summary>
    private (Vector3 Point, Vector2 Direction, float Age, bool Confirmed)? contact;

    /// <summary>回影最近经过的真实位置，从旧到新排列。</summary>
    private readonly Vector3[] returnPath = new Vector3[8];

    /// <summary>轨迹中已有的位置数。</summary>
    private int pathCount;

    /// <summary>创建随施放回收的两层透明画布。</summary>
    /// <param name="parent">施放所属的世界节点。</param>
    /// <param name="grand">本次是否绘制巨相折片。</param>
    internal ShadowSiphonDrawing(Transform parent, bool grand)
    {
        size = grand ? GrandSize : Size;
        ground = new PixelWorldCanvas(parent, "汲影 · 贴地暗面", RenderSortingLayerNames.Objects_4, -107,
            size, size, Density);
        front = new PixelWorldCanvas(parent, "汲影 · 翻棱残光", RenderSortingLayerNames.EffectsTop_5, 1,
            size, size, Density);
    }

    /// <summary>将这一帧放在影尖附近，保持整像素对齐。</summary>
    /// <param name="point">当前影尖的位置和高度。</param>
    internal void BeginFrame(Vector3 point)
    {
        centre = new Vector2(Round(point.x * Density), Round((point.y + point.z * .5f) * Density)) / Density;
        ground.Place(centre, false);
        front.Place(centre, false);
        ground.Clear();
        front.Clear();
        contact = null;
    }

    /// <summary>从经过的脚地掀起断续折棱，回程让亮面翻到另一侧。</summary>
    /// <param name="origin">本段实际起点。</param>
    /// <param name="point">这一帧的影尖及高度。</param>
    /// <param name="direction">来向或回向。</param>
    /// <param name="growth">按世界时钟增长的尺寸。</param>
    /// <param name="opening">聚影展开的程度。</param>
    /// <param name="retreat">留下断片并收尽的进度。</param>
    /// <param name="returning">是否已有确认结果并正在回收。</param>
    internal void GrandFold(Vector3 origin, Vector3 point, Vector2 direction,
        float growth, float opening, float retreat, bool returning)
    {
        Vector2 foot = Pixel(point, false);
        Vector2 axis = Axis(direction), side = new(-axis.y, axis.x);
        float spread = Min(growth - 1f, 9f) * opening;
        float alpha = Clamp01(spread) * (1f - retreat);
        if (alpha <= 0f) return;
        float close = SmoothStep(0f, 1f, retreat);
        float length = Max(17f * spread, Vector2.Distance(origin, point) * Density) * (1f - close * .72f);
        float width = (4f + spread * 12f) * (1f - close * .88f);
        Vector2 raised = Pixel(point, true);
        float tilt = returning ? -1f : 1f;
        // 大翼贴着起点和影尖之间的地面张开，横向剪影从固定远景也能读到。
        Vector2 pivot = Vector2.Lerp(Pixel(origin, false), foot, .56f);
        float wingSpan = spread * 15f * (1f - close * .82f);
        float wingDepth = spread * 4.1f * (1f - close * .88f);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector2 wing = Vector2.right * sign;
            Vector2 shoulder = pivot + wing * (wingSpan * .56f) + Vector2.up * (wingDepth * .48f);
            Vector2 tip = pivot + wing * wingSpan - Vector2.up * (wingDepth * .22f);
            Vector2 slit = pivot + wing * (wingSpan * .68f) - Vector2.up * (wingDepth * .15f);
            Vector2 heel = pivot + wing * (wingSpan * .37f) - Vector2.up * (wingDepth * .72f);
            ground.Poly(Edge, alpha * .96f, foot, shoulder, tip, slit, heel, pivot);
            ground.Poly(Back, alpha, foot, shoulder, tip, slit, pivot);
            ground.Poly(returning ? WarmFace : Face, alpha * .83f, foot, shoulder,
                Vector2.Lerp(shoulder, tip, .66f), slit, pivot);
            ground.Poly(returning ? WarmRim : Rim, alpha * .68f, shoulder,
                Vector2.Lerp(shoulder, tip, .74f), Vector2.Lerp(shoulder, foot, .37f));
        }

        // 两翼先贴地摊开，三片断棱在不同位置卷起，露出原地上的缝。
        for (int index = 0; index < 3; index++)
        {
            float reach = (1f - index * .21f) * length;
            float fan = tilt * (index == 1 ? -1f : 1f);
            float extent = width * (1f - index * .26f);
            Vector2 root = foot - axis * (reach * .51f) + side * (fan * extent);
            Vector2 seam = foot - axis * (reach * .21f) + side * (fan * extent * .34f);
            Vector2 tail = foot - axis * reach + side * (fan * extent * .57f);
            Vector2 split = Vector2.Lerp(root, tail, .61f) - side * (fan * extent * .23f);
            ground.Poly(Edge, alpha * .95f, foot, root, split, tail,
                tail - side * (fan * extent * .39f), seam);
            ground.Poly(Back, alpha, seam, root, split, Vector2.Lerp(seam, tail, .56f));
            ground.Poly(Face, alpha * .75f, seam, Vector2.Lerp(root, split, .38f), split);
            // 从根部向翼尾压出三道断开的亮纹，落回地面时随折面一同收拢。
            for (int rib = 0; rib < 3; rib++)
            {
                float fraction = .22f + rib * .23f;
                Vector2 start = Vector2.Lerp(root, tail, fraction);
                Vector2 end = Vector2.Lerp(seam, split, fraction);
                Vector2 taper = Vector2.Lerp(start, end, .65f);
                ground.Poly(Rim, alpha * .52f, start, taper,
                    Vector2.Lerp(start, end, .32f) - axis * (2.2f - rib * .45f));
            }

            float lift = SmoothStep(0f, 1f, InverseLerp(index * .14f, 1f, opening));
            float height = spread * (13f - index * 2.9f) * lift * (1f - close);
            Vector2 crown = root + Vector2.down * height + axis * (reach * .13f);
            Vector2 shoulder = Vector2.Lerp(crown, tail, .32f) + side * (fan * extent * .18f);
            Vector2 breakPoint = Vector2.Lerp(crown, seam, .53f) - side * (fan * extent * .11f);
            front.Poly(Edge, alpha, raised, crown, shoulder, tail, split, seam);
            front.Poly(Back, alpha, seam, crown, shoulder, split);
            front.Poly(returning ? WarmFace : Face, alpha, raised, crown, breakPoint, seam);
            front.Poly(returning ? WarmRim : Rim, alpha, raised, crown,
                Vector2.Lerp(crown, root, .27f), breakPoint);
            Vector2 upperCrease = Vector2.Lerp(crown, shoulder, .42f);
            Vector2 middleCrease = Vector2.Lerp(crown, breakPoint, .68f);
            front.Poly(returning ? WarmRim : Rim, alpha * .65f, upperCrease,
                Vector2.Lerp(shoulder, split, .40f), middleCrease);
            front.Poly(Glint, alpha * .78f, crown, Vector2.Lerp(crown, raised, .46f),
                Vector2.Lerp(crown, breakPoint, .27f));
        }
    }

    /// <summary>脚边两片暗面一先一后咬合，窄亮面在临出手时才露出。</summary>
    /// <param name="point">聚影所在的脚边位置。</param>
    /// <param name="direction">影将送出的方向。</param>
    /// <param name="progress">聚拢进度。</param>
    internal void Gather(Vector3 point, Vector2 direction, float progress)
    {
        Vector2 pivot = Pixel(point, false);
        Vector2 axis = Axis(direction), side = new(-axis.y, axis.x);
        float close = SmoothStep(0f, 1f, progress);
        float early = SmoothStep(0f, 1f, InverseLerp(0f, .74f, progress));
        float late = SmoothStep(0f, 1f, InverseLerp(.23f, 1f, progress));
        float alpha = Lerp(.30f, 1f, close);
        Vector2 left = pivot - axis * Lerp(6.5f, 3.1f, early) - side * Lerp(5.2f, 1f, early);
        Vector2 right = pivot - axis * Lerp(2.3f, 1.5f, late) + side * Lerp(6.2f, 1.4f, late);
        ground.Poly(Edge, alpha, left - side * 1.2f, pivot + axis * 2.7f,
            pivot + side * 1.3f, left - axis * 1.4f, left - axis * 2.7f - side * .8f);
        ground.Poly(Back, alpha, right - axis * 2.0f, right + side * 1.2f,
            pivot + axis * 3.7f, pivot + axis * .6f - side * .6f);
        Vector2 crease = pivot + axis * Lerp(.4f, 2.6f, close);
        ground.Poly(Face, close, left, crease, pivot + side * 1.3f);
        if (late > .45f)
            front.Poly(Rim, late, pivot + axis * 4f, pivot + axis - side * 1.6f,
                pivot - axis * 1.2f, crease + side * 1.25f);
    }

    /// <summary>沿真实来向送出贴地的尖折面，前窄后宽的亮暗边随出手翻转。</summary>
    /// <param name="point">这一帧的影尖。</param>
    /// <param name="origin">影从何处送出。</param>
    /// <param name="direction">从施术者指向触点。</param>
    /// <param name="progress">送影进度。</param>
    internal void Reach(Vector3 point, Vector3 origin, Vector2 direction, float progress)
    {
        Vector2 floor = Pixel(point, false), tip = Pixel(point, true);
        Vector2 axis = Axis(direction), side = new(-axis.y, axis.x);
        float length = Clamp(Vector2.Distance(point, origin) * Density + 3.5f, 3.5f, 10f);
        float width = Lerp(2.6f, 2.2f, progress);
        ground.Poly(Edge, .50f, floor, floor - axis * (length * .6f) - side * 1.6f,
            floor - axis * length, floor - axis * 2f + side * 2.2f);

        Vector2 upper = tip - axis * (length * .38f) - side * width;
        Vector2 heel = tip - axis * length - side * .7f;
        Vector2 notch = heel + axis * 2.2f + side * 1.1f;
        Vector2 lower = tip - axis * (length * .5f) + side * (width + .7f);
        Vector2 fold = tip - axis * (length * .34f) + side * Lerp(-.2f, .95f, progress);
        front.Poly(Edge, 1f, tip, upper, heel, notch, lower);
        front.Poly(Face, 1f, tip - axis, upper + axis, notch, fold);
        front.Poly(Rim, 1f, tip - axis, upper + axis * .8f, upper - axis * 1.65f, fold - axis * .35f);
    }

    /// <summary>记下本帧实际触点和结果，等回影画法确定后提交。</summary>
    /// <param name="point">实际触点或余势最后的位置。</param>
    /// <param name="direction">接触的来向。</param>
    /// <param name="age">从压合走到散尽的进度。</param>
    /// <param name="confirmed">共用入口是否确实扣血或加血。</param>
    internal void Contact(Vector3 point, Vector2 direction, float age, bool confirmed) =>
        contact = (point, direction, age, confirmed);

    /// <summary>压低触点的暗面，散开时留下几块沿来向两侧崩落的短片。</summary>
    /// <param name="point">实际触点或余势最后的位置。</param>
    /// <param name="direction">接触的来向。</param>
    /// <param name="age">触点消退的进度。</param>
    /// <param name="extracting">扣血后是否已有回影从此处脱开。</param>
    private void DrawContact(Vector3 point, Vector2 direction, float age, bool extracting)
    {
        Vector2 floor = Pixel(point, false), tip = Pixel(point, true);
        Vector2 axis = Axis(direction), side = new(-axis.y, axis.x);
        float alpha = 1f - age;
        float span = Lerp(5.6f, 1.7f, age);
        ground.Poly(Edge, .82f * alpha, floor, floor - axis * 2f - side * 2.3f,
            floor - axis * span, floor - axis * 2.5f + side * 2.4f);
        if (extracting)
        {
            front.Poly(Back, alpha, tip + side * 2.6f, tip - axis * (span * .62f) + side * 2.8f,
                tip + side * 4.1f);
            return;
        }

        float spread = SmoothStep(0f, 1f, age);
        Vector2 top = tip - axis * (2f + 3.2f * spread) - side * (2f + 4.3f * spread);
        Vector2 bottom = tip - axis * (2.8f + 4.7f * spread) + side * (1.4f + 3.2f * spread);
        front.Poly(Back, alpha, tip, tip - axis * span - side * 1.8f,
            tip - axis * (span * .7f) + side * 1.8f);
        front.Poly(Rim, alpha * .9f, top + axis * 1.8f, top - side * 1.45f,
            top - axis * 2.1f, top + side * 1.05f);
        front.Poly(Face, alpha, bottom + axis * 2f, bottom - side * 1.25f,
            bottom - axis * 1.75f, bottom + side * 1.6f);
    }

    /// <summary>回血确认后在脚边摊开短暖紫折面，亮面先收窄再回暗。</summary>
    /// <param name="point">实际到账的位置。</param>
    /// <param name="direction">回影抵达的方向。</param>
    /// <param name="age">从到账到收尽的进度。</param>
    private void DrawReceipt(Vector3 point, Vector2 direction, float age)
    {
        Vector2 axis = Axis(direction), side = new(-axis.y, axis.x);
        side = side.y < 0f ? -side : side;
        Vector2 foot = Pixel(point, false) - axis * 1.2f + new Vector2(0f, 1.8f);
        float length = Lerp(9f, 3f, age);
        float height = Lerp(3.7f, .5f, age);
        float alpha = 1f - SmoothStep(0f, 1f, InverseLerp(.23f, 1f, age));
        Vector2 lip = foot - axis * (length * .45f) - side * height;
        Vector2 far = foot - axis * length;
        Vector2 baseEdge = foot - axis * (length * .67f) + side * (height * .7f);
        Vector2 fold = foot - axis * (length * .59f) - side * (height * .24f);
        front.Poly(Edge, alpha, foot + axis * 1.4f, lip, far - axis, baseEdge);
        front.Poly(WarmFace, alpha, foot, fold, far, baseEdge);
        front.Poly(WarmRim, alpha, foot, lip, far, fold);
        front.Poly(Glint, alpha * (1f - age), foot, lip, fold + axis * 1.3f);
    }

    /// <summary>从真触点掰下有厚度的断片，让亮折面随翻转换边。</summary>
    /// <param name="point">残光当前的位置和高度。</param>
    /// <param name="direction">实际回程的方向。</param>
    /// <param name="pull">从触点抽出的凝聚进度。</param>
    /// <param name="travel">回到原施术者的进度。</param>
    internal void Return(Vector3 point, Vector2 direction, float pull, float travel)
    {
        if (contact is { } touch)
        {
            DrawContact(touch.Point, touch.Direction, touch.Age, true);
            contact = null;
        }

        Vector2 floor = Pixel(point, false), tip = Pixel(point, true);
        Vector2 axis = Axis(direction), side = new(-axis.y, axis.x);
        float turn = SmoothStep(0f, 1f, travel);
        float width = Lerp(2.4f, 4f, pull) - turn * .9f;
        ground.Disc(floor - axis, 3f, 1.45f, Edge, .43f * pull);
        DrawTail(point, travel);

        Vector2 nose = tip + axis * Lerp(2.5f, 4.3f, pull) - side * Lerp(1.3f, .2f, turn);
        Vector2 upper = tip + axis * Lerp(-1.2f, .8f, turn) - side * width;
        Vector2 heel = tip - axis * Lerp(3f, 5f, pull) - side * (width * .34f);
        Vector2 notch = heel + axis * 1.75f + side * (width * .53f);
        Vector2 lower = tip - axis * Lerp(.4f, 1.8f, turn) + side * (width * .88f);
        Vector2 fold = tip + side * Lerp(1.3f, -.9f, turn);
        Vector2 innerNose = nose - axis * 1.05f;
        front.Poly(Edge, 1f, nose, upper, heel, notch, lower);
        front.Poly(Face, 1f, innerNose, fold, notch, lower - side);
        front.Poly(Rim, 1f, innerNose, upper + side * .95f, heel + axis * 1.3f, fold);
        front.Poly(Glint, 1f, innerNose, upper + side * (1.65f + turn), fold + axis * 1.1f);
    }

    /// <summary>用走过的位置画短尾，临近脚边时缩短可见的路径。</summary>
    /// <param name="point">这一帧的真实影尖。</param>
    /// <param name="travel">回程进度。</param>
    private void DrawTail(Vector3 point, float travel)
    {
        float limit = Lerp(14f, 4.4f, SmoothStep(0f, 1f, InverseLerp(.48f, 1f, travel)));
        Vector2 near = Pixel(point, true);
        float walked = 0f;
        for (int index = pathCount - 1; index >= 0 && walked < limit; index--)
        {
            Vector2 step = Pixel(returnPath[index], true) - near;
            float length = step.magnitude;
            if (length < .01f) continue;
            float end = Min(walked + length, limit);
            Vector2 far = near + step * ((end - walked) / length);
            Vector2 side = new Vector2(-step.y, step.x) / length;
            Vector2 nearEdge = side * (2.2f * (1f - walked / limit));
            Vector2 farEdge = side * (2.2f * (1f - end / limit));
            front.Poly(Face, Lerp(.88f, .42f, walked / limit),
                near - nearEdge, far - farEdge, far + farEdge, near + nearEdge);
            near = far;
            walked = end;
        }

        if (pathCount > 0 && (point - returnPath[pathCount - 1]).sqrMagnitude < .0001f) return;
        if (pathCount == returnPath.Length)
            Array.Copy(returnPath, 1, returnPath, 0, --pathCount);
        returnPath[pathCount++] = point;
    }

    /// <summary>世界位置转为本画布像素，地表和抬起的折面分别使用各自高度。</summary>
    /// <param name="point">世界平面坐标和离地高度。</param>
    /// <param name="raised">是否显示实际抬起的高度。</param>
    private Vector2 Pixel(Vector3 point, bool raised) => new(
        size * .5f + (point.x - centre.x) * Density,
        size * .5f - (point.y - centre.y + (raised ? point.z : 0f)) * Density);

    /// <summary>将世界朝向转为纵轴向下的图像朝向。</summary>
    /// <param name="direction">世界平面运动方向。</param>
    private static Vector2 Axis(Vector2 direction) => new(direction.x, -direction.y);

    /// <summary>将两层像素一同提交给原版相机。</summary>
    internal void Publish()
    {
        if (contact is { } touch)
        {
            if (touch.Confirmed)
                DrawReceipt(touch.Point, touch.Direction, touch.Age);
            else
                DrawContact(touch.Point, touch.Direction, touch.Age, false);
        }
        ground.Publish();
        front.Publish();
    }

    /// <summary>施放收尽或中止时回收两层。</summary>
    public void Dispose()
    {
        ground.Dispose();
        front.Dispose();
    }
}
