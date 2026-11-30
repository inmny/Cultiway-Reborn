using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把低伏的碎水缘卷向中心，在人物真实停处留下短水花。</summary>
internal sealed class UndertowDrawing : IDisposable
{
    /// <summary>每格像素数和分开的水弧数。</summary>
    private const int Density = 16, CurlCount = 6;

    /// <summary>从透地的暗水到翻折处的亮水和白沫。</summary>
    private const string Deep = "#193e60", Water = "#2374a5", Shallow = "#429fc4",
        Glint = "#79d8e3", Foam = "#dbfff5";

    /// <summary>将一次真实拉动换成画布上的起点、终点和受力方向。</summary>
    /// <param name="from">最初的脚下位置。</param><param name="to">真正的停点。</param>
    /// <param name="inward">受力方向。</param><param name="blocked">路径是否被截短。</param>
    private readonly struct Trace(Vector2 from, Vector2 to, Vector2 inward, bool blocked)
    {
        /// <summary>短水痕的两端与水沫的朝向。</summary>
        internal readonly Vector2 From = from, To = to, Inward = inward;

        /// <summary>水沫是否因遇阻提早散开。</summary>
        internal readonly bool Blocked = blocked;
    }

    /// <summary>贴在地图上、绘在人物脚下的水面及本次实际反馈。</summary>
    private readonly PixelWorldCanvas canvas;
    private Vector2 centre;
    private readonly float phase;
    private readonly float radius, pixelCentre;
    private readonly bool showCurls;
    private readonly List<Trace> pulls = new();

    /// <summary>用实际作用圈的圆心摆放地面画布。</summary>
    /// <param name="parent">所属世界的画层根。</param>
    /// <param name="centre">正式点选所得的圆心。</param>
    /// <param name="seed">本次施放的固定种子。</param>
    /// <param name="radius">实际作用半径。</param>
    /// <param name="showCurls">是否由这层绘制低伏水缘。</param>
    internal UndertowDrawing(Transform parent, Vector2 centre, int seed, float radius, bool showCurls)
    {
        this.radius = radius;
        this.showCurls = showCurls;
        phase = PixelMotion.Noise(seed, 0) * (PI * 2f);
        int size = CeilToInt((radius + .45f) * Density) * 2;
        pixelCentre = size * .5f;
        canvas = new PixelWorldCanvas(parent, "绊流 · 回抽水缘", RenderSortingLayerNames.EffectsBack_3,
            showCurls ? 1 : 2, size, size, Density);
        Place(centre);
    }

    internal void Place(Vector3 point)
    {
        centre = point;
        canvas.Place(centre + Vector2.up * point.z, false);
    }

    /// <summary>收下实际结果，之后绘制只读这条线和停点。</summary>
    /// <param name="from">人物拉动前的脚下。</param>
    /// <param name="to">人物真正停止的位置。</param>
    /// <param name="inward">朝中心的受力方向。</param>
    /// <param name="blocked">实际路径是否被截短。</param>
    internal void RecordPull(Vector2 from, Vector2 to, Vector2 inward, bool blocked) =>
        pulls.Add(new Trace(Pixel(from), Pixel(to), new Vector2(inward.x, -inward.y), blocked));

    /// <summary>水束先沿边分开成形，随后错时折进圆心，暗尾沿原路追上。</summary>
    /// <param name="prepare">预警已显示的比例。</param>
    /// <param name="after">从实际作用开始的秒数，负数表示预警阶段。</param>
    internal void Draw(float prepare, float after)
    {
        canvas.Clear();
        float edge = (radius - .17f) * Density;
        float readiness = after < 0f ? prepare : 1f;
        for (int index = 0; showCurls && index < CurlCount; index++)
        {
            float angle = phase + index * (2f * PI / CurlCount);
            float age = after - (index % 3) * .023f;
            float ebb = InverseLerp(.16f, .36f, age);
            float opacity = after < 0f ? Lerp(.26f, .67f, readiness) :
                SmoothStep(.67f, 1f, InverseLerp(0f, .06f, age)) * (1f - ebb);
            if (opacity <= 0f) continue;

            float curl = SmoothStep(0f, 1f, InverseLerp(.023f, .22f, age));
            float follow = InverseLerp(.045f, .30f, age);
            bool broad = index % 2 == 0;
            float inner = (broad ? .24f : .40f) * Density;
            float head = Lerp(edge - 1.6f, inner, curl);
            float tail = Lerp(edge, inner + 2f, follow * follow * (2f - follow));
            float grip = Sin(InverseLerp(0f, .24f, age) * PI);
            float width = (Lerp(1.2f, 2.1f, readiness) + 2.7f * grip) * (1f - .78f * ebb);
            float span = (Lerp(.27f, .43f, readiness) + .26f * grip) * (1f - .56f * ebb);
            WaterCurl(head, tail, angle + .16f * readiness + .42f * curl,
                width * (broad ? 1f : .78f), span * (broad ? 1f : .84f), opacity, grip);
        }

        if (after >= 0f)
            foreach (Trace trace in pulls) DrawTrace(trace, after);
        ClipToRange();
        canvas.Publish();
    }

    /// <summary>暗尾贴着边走，透水的宽身在折处拉长，亮唇顺着水头向心翻过。</summary>
    /// <param name="headRadius">水头离圆心的像素距离。</param>
    /// <param name="tailRadius">水尾离圆心的像素距离。</param>
    /// <param name="angle">水头在圆上的方向。</param>
    /// <param name="width">折处水身的半宽。</param>
    /// <param name="span">沿圆弯曲的长度，以弧度表示。</param>
    /// <param name="opacity">正在显形或褪去的程度。</param>
    /// <param name="grip">这一拍水头最有力的程度。</param>
    private void WaterCurl(float headRadius, float tailRadius, float angle, float width, float span,
        float opacity, float grip)
    {
        Vector2 tail = Polar(tailRadius, angle - span);
        Vector2 shoulder = Polar(Lerp(headRadius, tailRadius, .73f), angle - span * .63f);
        Vector2 fold = Polar(Lerp(headRadius, tailRadius, .40f), angle - span * .25f);
        Vector2 crest = Polar(Lerp(headRadius, tailRadius, .17f), angle - span * .09f);
        Vector2 head = Polar(headRadius, angle);
        Vector2 shoulderSide = Vector2.Perpendicular((fold - tail).normalized) * width;
        Vector2 foldSide = Vector2.Perpendicular((crest - shoulder).normalized) * width;
        Vector2 crestSide = Vector2.Perpendicular((head - fold).normalized) * width;

        canvas.Poly(Deep, opacity * .59f, tail, shoulder + shoulderSide * .49f, fold + foldSide,
            crest + crestSide * .71f, head, crest - crestSide * .56f, fold - foldSide * .84f,
            shoulder - shoulderSide * .49f);
        canvas.Poly(Water, opacity * .73f, tail, shoulder + shoulderSide * .23f, fold + foldSide * .74f,
            crest + crestSide * .58f, head, crest - crestSide * .39f, fold - foldSide * .49f,
            shoulder - shoulderSide * .29f);
        canvas.Poly(Shallow, opacity * .71f, Vector2.Lerp(tail, shoulder, .51f), shoulder + shoulderSide * .04f,
            fold + foldSide * .37f, crest + crestSide * .35f, head, crest - crestSide * .38f,
            fold - foldSide * .43f);
        canvas.Poly(Glint, opacity * (.36f + .49f * grip), fold - foldSide * .27f,
            crest - crestSide * .47f, head, crest + crestSide * .26f);

        if (grip > .45f)
        {
            Vector2 lip = Vector2.Lerp(crest, head, .53f);
            canvas.Poly(Foam, opacity * grip, crest - crestSide * .42f, lip - crestSide * .23f,
                head, lip + crestSide * .18f, crest - crestSide * .07f);
            canvas.Bar(shoulder + shoulderSide * .16f,
                Vector2.Lerp(shoulder, fold, .65f) + foldSide * .36f, .61f, Glint, opacity * grip * .58f);
        }
    }

    /// <summary>水身沿真实拉动线收短，在实际停点翻折，两侧短沫向来路散落。</summary>
    /// <param name="trace">这次拉动已经确认的位置和方向。</param>
    /// <param name="age">从拉动开始的世界秒数。</param>
    private void DrawTrace(Trace trace, float age)
    {
        float fade = 1f - SmoothStep(0f, 1f, InverseLerp(.07f, .29f, age));
        if (fade <= 0f) return;
        Vector2 side = Vector2.Perpendicular(trace.Inward);
        float spread = InverseLerp(0f, .20f, age);
        if (trace.From != trace.To)
        {
            Vector2 tail = Vector2.Lerp(trace.From, trace.To, .85f * spread);
            Vector2 shoulder = Vector2.Lerp(tail, trace.To, .55f);
            Vector2 fold = Vector2.Lerp(tail, trace.To, .84f);
            float width = Lerp(3.2f, 1.4f, spread);
            canvas.Poly(Deep, fade * .71f, tail, shoulder + side * width, fold + side * width,
                trace.To, fold - side * (width * .72f), shoulder - side * (width * .42f));
            canvas.Poly(Shallow, fade * .73f, tail, shoulder + side * (width * .43f),
                fold + side * width, trace.To, fold - side * (width * .35f));
            canvas.Poly(Glint, fade * .86f, fold - side * (width * .35f),
                fold + side * (width * .76f), trace.To);
        }

        Vector2 back = trace.Inward * Lerp(.7f, 2.3f, spread);
        Vector2 splash = side * Lerp(2.2f, trace.Blocked ? 5.2f : 4.3f, spread);
        canvas.Poly(Deep, fade * .76f, trace.To, trace.To - back + splash,
            trace.To - back * 1.65f, trace.To - back - splash * .77f);
        canvas.Poly(Glint, fade * .93f, trace.To, trace.To - back + splash * .82f,
            trace.To - back * .88f, trace.To - back - splash * .57f);
        canvas.Poly(Foam, fade * (1f - spread), trace.To, trace.To - back + splash * .44f,
            trace.To - back - splash * .29f);

        if (spread > .18f)
        {
            Vector2 drop = trace.To - back + splash * 1.22f;
            canvas.Bar(drop - trace.Inward * 1.7f, drop, .72f, Glint, fade * .83f);
            drop = trace.To - back * 1.4f - splash * .91f;
            canvas.Bar(drop - trace.Inward * 1.25f, drop, .62f, Shallow, fade * .76f);
        }
    }

    /// <summary>擦掉水束横向铺开时越过实际作用圈的像素。</summary>
    private void ClipToRange()
    {
        canvas.Cut(new Vector4(pixelCentre, pixelCentre, radius * Density, -3f));
    }

    /// <summary>将世界坐标映射到画布，保留人物与作用圈的真实比例。</summary>
    /// <param name="point">实际地面位置。</param>
    private Vector2 Pixel(Vector2 point) =>
        new(pixelCentre + (point.x - centre.x) * Density, pixelCentre - (point.y - centre.y) * Density);

    /// <summary>在圆心周围取贴地的一个水纹像素点。</summary>
    /// <param name="radius">离圆心的像素距离。</param>
    /// <param name="angle">围绕圆心的方向，以弧度表示。</param>
    private Vector2 Polar(float radius, float angle) =>
        new(pixelCentre + Cos(angle) * radius, pixelCentre + Sin(angle) * radius);

    /// <summary>归还本次绘制使用的画布。</summary>
    public void Dispose() => canvas.Dispose();
}
