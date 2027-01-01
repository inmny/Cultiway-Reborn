using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Core.Visuals.WorldEffects;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>画出铰边翻起的木鳞，并从原版箭实际触点劈成两片。</summary>
internal sealed class BarkScaleDrawing : IDisposable
{
    /// <summary>每个地图格的画布像素数及画布边长。</summary>
    private const int Density = 12, StandardSize = 76;

    /// <summary>画面投影的近处方向。原版把纵向和离地高度加到同一个屏幕轴上。</summary>
    private static readonly Vector3 Eye = new(0f, -1f, 1f);

    /// <summary>树皮的实色、断面和局部露出的新木。</summary>
    private const string Ink = "#35221e", BarkSide = "#55332a", EndGrain = "#966043",
        LowerWood = "#8c532e", MiddleWood = "#ae703d", UpperWood = "#ca8c50",
        BrightGrain = "#e7ac68", DarkGrain = "#73432a", FreshWood = "#f2c185";

    private static readonly Pigment Heartwood = new(Ink, DarkGrain, MiddleWood, UpperWood, FreshWood, BrightGrain);
    private static readonly Inlay Full = Inlay.Shingles(BarkScaleShape.Rim, Heartwood, 1709, 4, 5);
    private static readonly Inlay Close = Inlay.Shingles(BarkScaleShape.Rim, Heartwood, 1709, 2, 3);
    private readonly List<Vector2> contour = new(12), inlay = new(12);

    /// <summary>每次施放的地面影、实体画布、实物边缘和固定余屑种子。</summary>
    private readonly PixelWorldCanvas ground, wood;
    private BarkScaleShape shape;
    private readonly int seed;
    private readonly Panel whole;

    /// <summary>大鳞使用更宽的画布，仍保持原版格子的像素密度。</summary>
    private readonly int size;
    private readonly bool grand;
    private static readonly Pigment Leaf = new("#2b2b19", "#52452e", "#6f883d", "#adbd56", "#f8db8b", "#c4954c");

    /// <summary>命中后生成的两片及裂缝位置。</summary>
    private Panel left, right;
    private Vector2 crackAxis;
    private float crackAt;

    /// <summary>一片木头的真实边与已裁好的木纹。</summary>
    /// <param name="rim">该片木头的板面边缘。</param>
    /// <param name="skin">已沿箭触点裁开的表面。</param>
    private sealed class Panel(Vector2[] rim, Inlay skin)
    {
        /// <summary>实木边缘和每一带颜色覆盖的板面。</summary>
        internal readonly Vector2[] Rim = rim;
        internal readonly Inlay Skin = skin;
    }

    /// <summary>为本次施放建立贴地影和实体画层。</summary>
    /// <param name="parent">原版场景画布根。</param>
    /// <param name="shape">本次施放与碰撞共用的实体位置。</param>
    /// <param name="seed">本次余屑的稳定种子。</param>
    /// <param name="maximumScale">站稳后能长到的实体尺寸。</param>
    internal BarkScaleDrawing(Transform parent, BarkScaleShape shape, int seed, float maximumScale)
    {
        this.shape = shape;
        this.seed = seed;
        grand = maximumScale > 1f;
        size = grand ? 2 * CeilToInt((2.68f * maximumScale + 1.9f) * Density) : StandardSize;
        whole = new Panel(BarkScaleShape.Rim, grand ? Full : Close);
        ground = new PixelWorldCanvas(parent, "木鳞 · 铰边影", RenderSortingLayerNames.Objects_4, -105,
            size, size, Density);
        wood = new PixelWorldCanvas(parent, "木鳞 · 硬木", RenderSortingLayerNames.EffectsTop_5, 0,
            size, size, Density);
        Place(shape);
    }

    internal void Place(BarkScaleShape current, float lift = 0f)
    {
        shape = current;
        Vector2 display = shape.Root + Vector2.up * lift;
        ground.Place(display, false);
        wood.Place(display, false);
    }

    /// <summary>裂缝穿过触点所在的厚面，分出两片可以分别倒下的木头。</summary>
    /// <param name="point">包含离地高度的原版箭触点。</param>
    /// <param name="scale">实际挡箭时的尺寸，开裂后保持该尺寸。</param>
    internal void Crack(Vector3 point, float scale)
    {
        Vector2 local = shape.Local(point, scale);
        crackAxis = new Vector2(1f, local.x < 0f ? -.35f : .35f);
        crackAt = Vector2.Dot(local, crackAxis);
        left = new Panel(Cut(whole.Rim, -crackAxis, -crackAt), whole.Skin.Slice(-crackAxis, -crackAt));
        right = new Panel(Cut(whole.Rim, crackAxis, crackAt), whole.Skin.Slice(crackAxis, crackAt));
    }

    /// <summary>先画脚下投影，再画真实厚面，最后在原触点发出木屑。</summary>
    /// <param name="opened">同一铰边翻起的进度。</param>
    /// <param name="after">收势进度，尚未收势时为负值。</param>
    /// <param name="contact">本次已确认的原版箭触点。</param>
    /// <param name="incoming">箭本步的实际入射方向。</param>
    /// <param name="scale">实体与绘制共用的当前尺寸。</param>
    /// <param name="elapsed">本片木鳞翻起以来经过的世界秒数。</param>
    internal void Draw(float opened, float after, Vector3? contact, Vector3 incoming, float scale, float elapsed)
    {
        ground.Clear();
        wood.Clear();
        float remaining = 1f - SmoothStep(0f, 1f, InverseLerp(.52f, .99f, after));
        float alpha = InverseLerp(0f, .28f, opened) * remaining;
        Vector2 basePixel = Project(Vector3.zero);
        Vector2 tipPixel = Project((Vector3)shape.Forward * ((.27f + .45f * opened) * scale));
        ground.Bar(basePixel, tipPixel, 8f, Ink, alpha * .29f);
        ground.Bar(basePixel - ScreenDelta(shape.Across * (.82f * scale)), basePixel + ScreenDelta(shape.Across * (.75f * scale)),
            1.25f, BarkSide, alpha * .73f);
        // 根须从铰边向外钻，箭来时伏倒。始终低于实木，不用额外的竖墙暗示更大的挡箭面。
        if (grand)
        {
            float rise = SmoothStep(0, 1, elapsed / .32f) * (1 - SmoothStep(0, 1, after));
            for (int i = -2; i <= 2; i++)
            {
                Vector3 across = shape.Across * (i * .37f);
                Vector3 root = across * scale;
                Vector3 to = root + (across * .56f - (Vector3)shape.Forward * (.47f + .16f * (i & 1))) * (scale * rise);
                Vector2 p = Project(to);
                Brushwork.Plume(ground, Project(root), Project(root + across * .79f * rise), p,
                    1.44f * Sqrt(scale), Pigment.Rock, alpha * .86f);
                if ((i & 1) == 0)
                    Brushwork.Scute(ground, p, Project(to - (Vector3)shape.Forward * .28f), 1.27f, Leaf, alpha * rise);
            }
        }

        if (contact.HasValue)
        {
            DrawFallen(left, -1f, after, incoming, alpha, scale);
            DrawFallen(right, 1f, after, incoming, alpha, scale);
            DrawSplinters(contact.Value, incoming, after, grand ? 15 : 7);
        }
        else
        {
            float fold = SmoothStep(0f, 1f, after);
            DrawPanel(whole, BarkScaleShape.StandingAngle * opened * (1f - fold),
                Vector3.forward * (BarkScaleShape.RootHeight - .24f * (1f - opened + fold)), alpha, scale);
        }

        ground.Publish();
        wood.Publish();
    }

    /// <summary>从撞点开始，两片木鳞顺着箭的推力先后翻倒。</summary>
    /// <param name="panel">其中一片实木。</param>
    /// <param name="side">该片离开裂缝的方向。</param>
    /// <param name="after">收势进度。</param>
    /// <param name="incoming">箭推向哪一边。</param>
    /// <param name="alpha">落木剩下的可见程度。</param>
    /// <param name="scale">挡箭那一刻的实体倍率。</param>
    private void DrawFallen(Panel panel, float side, float after, Vector3 incoming, float alpha, float scale)
    {
        float drop = SmoothStep(0f, 1f, InverseLerp(side < 0f ? .04f : .10f, .80f, after));
        float destination = Vector2.Dot(incoming, shape.Forward) < 0f ? 177f : 3f;
        float angle = Lerp(BarkScaleShape.StandingAngle, destination, drop);
        Vector3 offset = (Vector3)(Vector2)incoming * (.34f * drop) + shape.Across * (side * .27f * after) +
                         Vector3.forward * (BarkScaleShape.RootHeight - .16f * drop);
        DrawPanel(panel, angle, offset, alpha, scale);
    }

    /// <summary>按朝向画可见的木头侧面，再铺上分层的木纹。</summary>
    /// <param name="panel">这次要画的实木形状。</param>
    /// <param name="angle">该片绕脚边转过的角度。</param>
    /// <param name="offset">相对铰边的实际位置。</param>
    /// <param name="alpha">材料可见程度。</param>
    /// <param name="scale">画面与实体共用的尺寸。</param>
    private void DrawPanel(Panel panel, float angle, Vector3 offset, float alpha, float scale)
    {
        if (panel.Rim.Length < 3 || alpha <= 0f) return;
        (Vector3 rise, Vector3 face) = shape.Axes(angle);
        bool canSeeFront = Vector3.Dot(Eye, face) >= 0f;
        Vector3 depth = (canSeeFront ? face : -face) * (BarkScaleShape.HalfDepth * scale);
        Vector3 near = offset + depth, far = offset - depth;
        Vector2 At(Vector2 point, Vector3 origin) => Project(origin + (shape.Across * point.x + rise * point.y) * scale);

        for (int index = 0; index < panel.Rim.Length; index++)
        {
            Vector2 start = panel.Rim[index], end = panel.Rim[(index + 1) % panel.Rim.Length], edge = end - start;
            Vector3 outward = shape.Across * edge.y - rise * edge.x;
            if (Vector3.Dot(outward, Eye) <= 0f) continue;
            bool broken = panel != whole && Abs(Vector2.Dot(start, crackAxis) - crackAt) < .001f &&
                          Abs(Vector2.Dot(end, crackAxis) - crackAt) < .001f;
            Vector2 outerStart = At(start, far), outerEnd = At(end, far);
            var edgeCentre = (start + end) * .5f;
            var joint = offset + (shape.Across * edgeCentre.x + rise * edgeCentre.y) * scale;
            var anchor = (Vector3)shape.Root + joint;
            wood.Bind(WorldPlane.Panel(anchor, (shape.Across * edge.x + rise * edge.y) * (scale * .5f), depth), 24);
            Vector2 topStart = At(start, near), topEnd = At(end, near);
            contour.Clear();
            contour.Add(outerStart); contour.Add(outerEnd); contour.Add(topEnd); contour.Add(topStart);
            wood.Poly(broken ? FreshWood : edge.x < -.2f ? EndGrain : BarkSide, alpha, contour);
            wood.Bar(outerStart, outerEnd, .52f, Ink, alpha);
            // 侧向也要有能辨明厚度的年轮、暗榫和射断后露出的新木。
            int seams = Clamp(RoundToInt((outerEnd - outerStart).magnitude / 4.1f), 1, 17);
            for (int i = 0; i < seams; i++)
            {
                float u = (i + .16f + .67f * PixelMotion.Noise(191, i)) / seams;
                var top = Vector2.Lerp(topStart, topEnd, u);
                var grain = Vector2.Lerp(outerStart, outerEnd, u);
                wood.Bar(top, Vector2.Lerp(top, grain, i % 2 == 0 ? .93f : .46f), .68f,
                    broken ? DarkGrain : i % 3 == 1 ? Ink : MiddleWood, alpha * .81f);
            }
        }
        var centre = (Vector3)shape.Root + near + rise * (.78f * scale);
        wood.Bind(WorldPlane.Panel(centre, shape.Across * (1.1f * scale), rise * (.78f * scale)).Closer(.009f), 167);
        contour.Clear();
        foreach (var knot in panel.Rim) contour.Add(At(knot, near));
        wood.Poly(canSeeFront ? LowerWood : BarkSide, alpha, contour);
        panel.Skin.Paint(wood, Project(near), ScreenDelta(shape.Across * scale), ScreenDelta(rise * scale),
            alpha * (canSeeFront ? .98f : .87f), inlay);
        for (int i = 0; i < contour.Count; i++)
        {
            int j = (i + 1) % contour.Count;
            bool crown = panel.Rim[i].y > .82f && panel.Rim[j].y > .82f;
            bool split = panel != whole && Abs(Vector2.Dot(panel.Rim[i], crackAxis) - crackAt) < .001f &&
                Abs(Vector2.Dot(panel.Rim[j], crackAxis) - crackAt) < .001f;
            wood.Bar(contour[i], contour[j], split ? 1.02f : .59f, split ? FreshWood : crown ? BrightGrain : Ink, alpha);
        }
    }

    /// <summary>短促的浅色木茬贴在触点，带重量的屑沿原来箭路落地。</summary>
    /// <param name="point">原版箭停止的三维位置。</param>
    /// <param name="incoming">实际入射方向。</param>
    /// <param name="after">破片散开的进度。</param>
    /// <param name="count">从真实触点飞出的木屑数。</param>
    private void DrawSplinters(Vector3 point, Vector3 incoming, float after, int count)
    {
        wood.Bind(WorldPlane.Upright(point.y).Closer(.08f), count + 3);
        Vector3 origin = point - (Vector3)shape.Root;
        float flash = 1f - InverseLerp(.03f, .23f, after);
        Vector2 mark = Project(origin);
        wood.Bar(mark, Project(origin + incoming * .16f + shape.Across * .17f), .72f, FreshWood, flash);
        wood.Bar(mark, Project(origin - incoming * .13f - shape.Across * .14f), .68f, BrightGrain, flash);
        Vector3 travel = ((Vector2)incoming).normalized;
        for (int index = 0; index < count; index++)
        {
            float speed = PixelMotion.Noise(seed, index * 3);
            float scatter = PixelMotion.Noise(seed, index * 3 + 1) * 2f - 1f;
            float rise = PixelMotion.Noise(seed, index * 3 + 2);
            Vector3 drift = travel * (.12f + speed * .77f) + shape.Across * (scatter * .82f);
            Vector3 chip = origin + drift * after;
            chip.z = Max(.015f, origin.z + (.50f + .98f * rise) * after - 2.5f * after * after);
            float opacity = 1f - SmoothStep(0f, 1f, InverseLerp(.47f + speed * .16f, .98f, after));
            Vector2 pixel = Project(chip);
            Vector2 edge = ScreenDelta(drift.normalized * (index < 3 ? .16f : .08f));
            Vector2 corner = new(-edge.y, edge.x);
            wood.Poly(index < 3 ? EndGrain : BrightGrain, opacity, pixel - edge,
                pixel + corner * .56f, pixel + edge, pixel - corner * .32f);
        }
    }

    /// <summary>用一条界线裁出其中一片木头或一带木纹。</summary>
    /// <param name="polygon">要裁的板面。</param>
    /// <param name="axis">界线指向保留部分的方向。</param>
    /// <param name="threshold">界线到板面坐标原点的有向距离。</param>
    private static Vector2[] Cut(Vector2[] polygon, Vector2 axis, float threshold)
    {
        if (polygon.Length == 0) return polygon;
        List<Vector2> result = new(polygon.Length + 1);
        Vector2 previous = polygon[polygon.Length - 1];
        float before = Vector2.Dot(previous, axis) - threshold;
        foreach (Vector2 point in polygon)
        {
            float after = Vector2.Dot(point, axis) - threshold;
            if ((before < 0f) != (after < 0f))
                result.Add(Vector2.LerpUnclamped(previous, point, before / (before - after)));
            if (after >= 0f) result.Add(point);
            previous = point;
            before = after;
        }
        return result.ToArray();
    }

    /// <summary>把相对铰边的世界坐标投到画布。</summary>
    /// <param name="point">相对铰边的位置及离地高度。</param>
    private Vector2 Project(Vector3 point) => new Vector2(size * .5f, size * .5f) + ScreenDelta(point);

    /// <summary>把世界位移换成原版相机下的像素偏移。</summary>
    /// <param name="point">含高度的世界位移。</param>
    private static Vector2 ScreenDelta(Vector3 point) => new Vector2(point.x, -point.y - point.z) * Density;

    /// <summary>收起本次绘制的底影和木头。</summary>
    public void Dispose()
    {
        ground.Dispose();
        wood.Dispose();
    }
}
