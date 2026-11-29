using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>按实际冰棱角点绘制厚亮前缘、蓝黑侧面、脚下投影和触点碎屑。</summary>
internal sealed class RisingPrismDrawing : IDisposable
{
    /// <summary>按原版人物比例的像素密度和画布中心。</summary>
    private const int Size = 56, GrandSize = 768, Density = 16;
    private readonly Vector2 middle;
    private readonly bool grand;
    private static readonly Vector3 View = new(0f, -1f, 1f);

    /// <summary>与碰撞共用的三角棱体的封口及三条侧边，绕序朝外。</summary>
    private static readonly int[][] Faces =
    {
        new[] { 0, 1, 2 }, new[] { 3, 5, 4 },
        new[] { 0, 3, 4, 1 }, new[] { 1, 4, 5, 2 }, new[] { 2, 5, 3, 0 }
    };

    /// <summary>投影、背手侧和前层各自跟随同一实体。</summary>
    private readonly PixelWorldCanvas shadow, back, front;
    private readonly Vector3[] corners = new Vector3[6];
    private readonly Vector2[] pixels = new Vector2[6];
    private readonly int seed;

    /// <summary>建立与施放同寿命的原版世界画层。</summary>
    /// <param name="root">本次画层根。</param><param name="seed">固定碎屑种子。</param>
    /// <param name="grand">使用能容纳宽影和裂片的巨相画层。</param>
    internal RisingPrismDrawing(Transform root, int seed, bool grand)
    {
        this.seed = seed;
        this.grand = grand;
        int size = grand ? GrandSize : Size;
        middle = Vector2.one * (size * .5f);
        shadow = new PixelWorldCanvas(root, "升棱 · 地影", RenderSortingLayerNames.Objects_4, -108, size, size, Density);
        back = new PixelWorldCanvas(root, "升棱 · 背手", RenderSortingLayerNames.Objects_4, -62, size, size, Density);
        front = new PixelWorldCanvas(root, "升棱 · 冰身", RenderSortingLayerNames.EffectsTop_5, 1, size, size, Density);
    }

    /// <summary>地面用平面坐标投影，实体按真实离地高度绘制。</summary>
    /// <param name="shape">当前实体。</param><param name="floor">冰棱下方的地表高。</param>
    /// <param name="heading">地面路线方向。</param><param name="behind">是否在施术者背手侧。</param>
    /// <param name="from">起势脚点或真实离手点。</param><param name="to">瞄准点或当前飞行点。</param>
    /// <param name="trace">地面标线已经展开的比例。</param>
    internal void Flight(in AbilityCapsule shape, float floor, Vector2 heading, bool behind,
        Vector2 from, Vector2 to, float trace)
    {
        BeginFrame(shape.A, shape.A, floor);
        if (grand) DrawTrack(shape.A, from, to, trace, 1f);
        DrawShadow(shape, floor, heading, 1f);
        DrawPrism(behind ? back : front, shape, shape.A, 1f);
        PublishFrame();
    }

    /// <summary>碰撞时从实际触点裂开。到达弧线末端时冰身顺来向收小。</summary>
    /// <param name="shape">停止移动当时的实体。</param><param name="point">实际触点或到达位置。</param>
    /// <param name="floor">触点下方的地表高。</param><param name="shadowFloor">棱体正下方的地表高。</param>
    /// <param name="heading">地面路线。</param><param name="scatter">沿来向或挡面反弹的碎裂方向。</param>
    /// <param name="age">收尾经过的比例。</param><param name="shattered">是否真正接触。</param>
    /// <param name="launch">实际离手点。</param>
    internal void End(in AbilityCapsule shape, Vector3 point, float floor, float shadowFloor, Vector2 heading,
        Vector3 scatter, Vector2 launch, float age, bool shattered)
    {
        BeginFrame(shape.A, point, floor);
        if (grand) DrawTrack(shape.A, launch, shape.A, 1f, 1f - Mathf.Clamp01(age));
        DrawShadow(shape, shadowFloor, heading, 1f - Mathf.Clamp01(age * 2.4f));
        if (shattered)
        {
            if (age < .14f) DrawPrism(front, shape, point, 1f - age * 4f);
            DrawShards(scatter, age, true);
        }
        else
        {
            if (age < .56f) DrawPrism(front, shape, point - scatter * (.28f * age), 1f - age / .56f);
            if (grand) DrawShards(scatter, age, false);
        }
        PublishFrame();
    }

    /// <summary>起手点出航线，离手后沿已飞过的地面投影留下短纹。</summary>
    /// <param name="origin">地影画层原点。</param><param name="from">标线起点。</param>
    /// <param name="to">标线终点。</param><param name="progress">已经铺开的比例。</param>
    /// <param name="alpha">收势时的透明度。</param>
    private void DrawTrack(Vector2 origin, Vector2 from, Vector2 to, float progress, float alpha)
    {
        Vector2 start = middle + Project((Vector3)(from - origin));
        Vector2 line = Project((Vector3)(to - from));
        if (line.sqrMagnitude < 9f) return;
        Vector2 along = line.normalized;
        Vector2 across = new(-along.y, along.x);
        for (int index = 0; index < 5; index++)
        {
            float reach = (index + .5f) / 5f;
            float reveal = Mathf.Clamp01((progress - reach + .20f) * 5f);
            if (reveal <= 0f) break;
            Vector2 point = start + line * reach;
            float stroke = Mathf.Lerp(5f, 14f, reach);
            Vector2 tail = point - along * 4f, tip = point + along * 4f;
            shadow.Poly("#18364B", alpha * reveal * .88f, tail - across * stroke, tip, tail + across * stroke);
            shadow.Bar(tail - across * stroke, tip, 2.15f, "#C6F3FF", alpha * reveal * .9f);
            shadow.Bar(tail + across * stroke, tip, 1.8f, "#9AD2E6", alpha * reveal * .9f);
        }
    }

    /// <summary>清空上一帧并将地影和离地图层各自摆到实际坐标。</summary>
    /// <param name="ground">棱体所在的地图点。</param><param name="air">绘制原点。</param>
    /// <param name="floor">绘制原点下方的地表。</param>
    private void BeginFrame(Vector2 ground, Vector3 air, float floor)
    {
        Vector2 screen = (Vector2)air + Vector2.up * (air.z - floor);
        shadow.Place(ground, false);
        back.Place(screen, false);
        front.Place(screen, false);
        shadow.Clear();
        back.Clear();
        front.Clear();
    }

    /// <summary>影子始终平贴脚点，随实际高度变淡，不带任何发光层。</summary>
    /// <param name="shape">本帧棱体。</param><param name="floor">正下方的地表。</param>
    /// <param name="heading">地面方向。</param><param name="alpha">收尾时的淡出比例。</param>
    private void DrawShadow(in AbilityCapsule shape, float floor, Vector2 heading, float alpha)
    {
        var pose = shape.Prism.Pose;
        float span = ((Vector2)(pose.Vertex(4) - pose.Vertex(0))).magnitude * Density;
        float thickness = Mathf.Abs(Vector2.Dot(pose.Vertex(3) - pose.Vertex(0),
            new Vector2(-heading.y, heading.x))) * Density;
        float opacity = (grand ? Mathf.Lerp(.8f, .6f, (shape.A.z - floor) / 5.3f) :
            Mathf.Lerp(.52f, .25f, (shape.A.z - floor) / 2.4f)) * alpha;
        Vector2 edge = new Vector2(heading.x, -heading.y) * (span * .38f);
        Vector2 side = new Vector2(-edge.y, edge.x).normalized * (thickness * .74f);
        shadow.Poly("#101C30", opacity, middle - edge, middle - edge * .55f + side, middle + edge * .54f + side,
            middle + edge, middle + edge * .50f - side, middle - edge * .54f - side);
        if (grand && thickness > 12f)
        {
            shadow.Poly("#506580", opacity * .8f, middle - edge * .8f, middle + side * .72f,
                middle + edge * .54f, middle + side * .30f);
            shadow.Poly("#405471", opacity * .7f, middle - edge * .64f, middle - side * .56f,
                middle + edge * .9f, middle - side * .21f);
        }
    }

    /// <summary>投影实际角点，只在可见的面上铺实体颜色，迎风斜面留一截厚亮边。</summary>
    /// <param name="canvas">当下所用的人物前层或背层。</param><param name="shape">碰撞实体。</param>
    /// <param name="origin">画布在空中的原点。</param><param name="amount">余势收束比例。</param>
    private void DrawPrism(PixelWorldCanvas canvas, in AbilityCapsule shape, Vector3 origin, float amount)
    {
        var pose = shape.Prism.Pose;
        for (int index = 0; index < corners.Length; index++)
        {
            corners[index] = pose.Vertex(index);
            pixels[index] = middle + Project((corners[index] - shape.A) * amount + shape.A - origin);
        }

        for (int index = 0; index < Faces.Length; index++)
        {
            int[] face = Faces[index];
            Vector3 normal = Vector3.Cross(corners[face[1]] - corners[face[0]], corners[face[2]] - corners[face[0]]);
            if (Vector3.Dot(normal, View) <= 0f) continue;
            Vector2 a = pixels[face[0]], b = pixels[face[1]], c = pixels[face[2]];
            if (face.Length == 3)
            {
                canvas.Poly("#102942", amount, a, b, c);
                canvas.Poly("#20476A", amount, Vector2.Lerp(a, b, .31f), Vector2.Lerp(c, b, .28f),
                    Vector2.Lerp(c, a, .22f));
                if (grand && Vector2.Distance(a, b) > 24f)
                    canvas.Poly("#4EA4C8", amount, Vector2.Lerp(a, c, .37f), Vector2.Lerp(b, c, .62f),
                        Vector2.Lerp(a, c, .56f));
                continue;
            }

            Vector2 d = pixels[face[3]];
            string colour = index == 3 ? "#74D4EB" : normal.z > 0f ? "#368ABA" : "#163554";
            canvas.Poly(colour, amount, a, b, c, d);
            if (index == 3)
            {
                canvas.Poly("#CBF8FF", amount, a, b, Vector2.Lerp(b, c, .36f), Vector2.Lerp(a, d, .44f));
                canvas.Bar(Vector2.Lerp(a, b, .15f), Vector2.Lerp(a, b, .8f), .65f, "#F5FCFF", amount);
            }
            else if (index == 4)
            {
                canvas.Poly("#559EC5", amount, a, b, Vector2.Lerp(b, c, .42f), Vector2.Lerp(a, d, .20f));
            }
            if (grand && Vector2.Distance(a, b) + Vector2.Distance(a, d) > 32f)
                DrawFractures(canvas, a, b, c, d, amount);
        }
    }

    /// <summary>随着冰面长开，在实际面内露出错开的冻层与裂纹。</summary>
    /// <param name="canvas">当前冰面画层。</param>
    /// <param name="a">面第一角。</param><param name="b">面第二角。</param>
    /// <param name="c">面第三角。</param><param name="d">面第四角。</param>
    /// <param name="alpha">冰面的显现程度。</param>
    private static void DrawFractures(PixelWorldCanvas canvas, Vector2 a, Vector2 b, Vector2 c, Vector2 d, float alpha)
    {
        for (int index = 0; index < 4; index++)
        {
            float across = .18f + .19f * index;
            Vector2 left = Vector2.Lerp(a, d, across), right = Vector2.Lerp(b, c, across);
            Vector2 tip = Vector2.Lerp(left, right, index % 2 == 0 ? .57f : .74f);
            Vector2 seam = Vector2.Lerp(left, right, .26f);
            Vector2 shoulder = Vector2.Lerp(Vector2.Lerp(a, d, across + .085f),
                Vector2.Lerp(b, c, across + .085f), .33f);
            canvas.Poly("#24486A", alpha * .78f, seam, shoulder, tip);
            canvas.Bar(shoulder, tip, 2f, "#A4E4F3", alpha * .75f);
        }
    }

    /// <summary>碎屑沿接触来向或反弹方向错时分开，短亮片先退，暗色碎角随后落下。</summary>
    /// <param name="direction">真实接触确定的碎裂方向。</param><param name="age">碎裂经过的比例。</param>
    /// <param name="impact">实际接触才有碰撞闪光。</param>
    private void DrawShards(Vector3 direction, float age, bool impact)
    {
        Vector2 along = Project(direction).normalized;
        Vector2 side = new(-along.y, along.x);
        if (impact && age < .24f)
        {
            float flash = 1f - age / .24f;
            front.Poly("#E5FAFF", flash, middle - along * 2f, middle - side * 3.1f,
                middle + along * (4f + age * 10f), middle + side * 2f);
        }

        int count = grand ? 20 : 8;
        for (int index = 0; index < count; index++)
        {
            int sample = index * 4;
            float delay = PixelMotion.Noise(seed, sample) * .17f;
            float step = Mathf.InverseLerp(delay, .66f + PixelMotion.Noise(seed, sample + 1) * .34f, age);
            if (step <= 0f || step >= 1f) continue;
            float spread = (PixelMotion.Noise(seed, sample + 2) - .5f) * 2.1f;
            float reach = 6f + PixelMotion.Noise(seed, sample + 3) * 16f;
            Vector2 ray = (along + side * spread).normalized;
            float weight = grand ? (index % 3 == 0 ? 3.2f : 1.9f) : 1f;
            Vector2 at = middle + ray * (weight * reach * PixelMotion.EaseOut(step)) +
                Vector2.up * (weight * 8f * step * step);
            float length = Mathf.Lerp(index < 3 ? 6f : 3.5f, 1f, step);
            length *= weight;
            Vector2 width = new Vector2(-ray.y, ray.x) * (length * .36f);
            float alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.42f, 1f, step));
            Vector2 tip = at + ray * length;
            front.Poly("#173954", alpha, at - width, tip, at + width);
            front.Poly(index < 3 ? "#A7E7F4" : "#5EBDD9", alpha, at, tip, at + width);
        }
    }

    /// <summary>用原版的离地屏幕方向将世界位移换成画布像素。</summary>
    /// <param name="offset">三维世界偏移。</param>
    private static Vector2 Project(Vector3 offset) => new Vector2(offset.x, -offset.y - offset.z) * Density;

    /// <summary>提交同一帧的地影和冰面。</summary>
    private void PublishFrame()
    {
        shadow.Publish();
        back.Publish();
        front.Publish();
    }

    /// <summary>随施放退出回收三张世界画层。</summary>
    public void Dispose()
    {
        shadow.Dispose();
        back.Dispose();
        front.Dispose();
    }
}
