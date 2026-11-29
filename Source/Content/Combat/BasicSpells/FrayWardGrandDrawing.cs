using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把乱线的暗根和错拍细芯织成竖起的厚丝，实际线头仍决定走线的终点。</summary>
internal sealed class FrayWardGrandDrawing : IDisposable
{
    /// <summary>两层画布保持同一像素密度，留出地面展开和竖起的空间。</summary>
    private const int Span = 704, Density = 12;

    /// <summary>暗根、厚面、折面、细芯和裂口亮棱。</summary>
    private const string Ink = "#241733", Back = "#48325F", Face = "#7956A5",
        Rib = "#BA8CDE", Flash = "#F4CDFB";

    /// <summary>丝影在地面，织起的双面在人物前方。</summary>
    private readonly PixelWorldCanvas ground, air;

    /// <summary>同一画布原点对应的像素位置。</summary>
    private static readonly Vector2 Centre = Vector2.one * (Span * .5f);

    /// <summary>为本次阵位建两个可一起回收的画层。</summary>
    /// <param name="root">本次施放的画层根节点。</param>
    internal FrayWardGrandDrawing(Transform root)
    {
        ground = new PixelWorldCanvas(root, "乱线巨相 · 地丝", RenderSortingLayerNames.Objects_4,
            -104, Span, Span, Density);
        air = new PixelWorldCanvas(root, "乱线巨相 · 竖丝", RenderSortingLayerNames.EffectsTop_5,
            1, Span, Span, Density);
    }

    /// <summary>先沿实线走过的范围展开丝影，再抬起暗根。触身时双面真正裂开，受阻时从原路收束。</summary>
    /// <param name="start">实际的出手掌位。</param>
    /// <param name="tip">当前实际线头或确定的触点。</param>
    /// <param name="axis">原线的地面来向。</param>
    /// <param name="scale">这一拍已长出的大小。</param>
    /// <param name="after">收势进度。</param>
    /// <param name="hit">是否确实拆了护身。</param>
    /// <param name="ended">线头是否已停下。</param>
    internal void Draw(Vector3 start, Vector3 tip, Vector2 axis, float scale, float after, bool hit, bool ended)
    {
        Vector2 startFoot = start, tipFoot = tip;
        Vector2 centre = (startFoot + tipFoot) * .5f;
        Vector2 side = new(-axis.y, axis.x);
        ground.Place(centre, false);
        air.Place(centre, false);
        ground.Clear();
        air.Clear();

        Vector2 Pixel(Vector2 point, float height = 0f) =>
            Centre + new Vector2(point.x - centre.x, centre.y - point.y - height) * Density;

        float remaining = 1f - SmoothStep(0f, 1f, after);
        float size = Min(scale, 8f);
        float breadth = .18f * size * remaining;
        float elevation = .82f * size * remaining;
        float open = hit ? Sin(PI * .8f * after) * size * .15f : 0f;
        Vector2 heel = ended && !hit ? Vector2.Lerp(startFoot, tipFoot, after) : startFoot;

        DrawLoom(centre, heel, tip, axis, side, size, after, hit, ended);

        // 地面贴着已走过的线路，几根错开的横结只在纤维已经经过的位置展开。
        for (int index = 0; index < 6; index++)
        {
            float from = index / 6f, to = (index + 1f) / 6f;
            Vector2 first = Vector2.Lerp(heel, tipFoot, from);
            Vector2 last = Vector2.Lerp(heel, tipFoot, to);
            float widen = Sin(PI * (from + to) * .5f) * breadth;
            Vector2 knot = Vector2.Lerp(first, last, .65f);
            ground.Poly(Ink, .72f * remaining, Pixel(first), Pixel(knot + side * widen),
                Pixel(last), Pixel(knot - side * widen * .66f));
            ground.Bar(Pixel(first), Pixel(knot), 1.25f, Rib, .8f * remaining);

            // 双面沿地面并列起丝。外侧折脊逐拍升高，线尖仍紧贴实际触点。
            float low = Lerp(start.z, tip.z, from);
            float nextLow = Lerp(start.z, tip.z, to);
            float ridge = Sin(PI * from) * elevation;
            float nextRidge = Sin(PI * to) * elevation;
            float crease = (index % 2 == 0 ? .70f : 1f) * breadth;
            Vector2 face = Pixel(first + side * (open + crease), low + ridge);
            Vector2 edge = Pixel(last + side * open, nextLow + nextRidge);
            Vector2 back = Pixel(first - side * (open + crease), low + ridge * .60f);
            Vector2 backEdge = Pixel(last - side * open, nextLow + nextRidge * .6f);
            Vector2 root = Pixel(first, low), nextRoot = Pixel(last, nextLow);
            air.Poly(Ink, remaining, back, backEdge, nextRoot, root);
            air.Poly(Back, remaining, back, backEdge, Vector2.Lerp(nextRoot, backEdge, .25f), root);
            air.Poly(Face, remaining, root, face, edge, nextRoot);
            air.Bar(face, Vector2.Lerp(face, edge, .72f), 1.45f, Rib, remaining);
            if (hit && after < .32f)
                air.Bar(edge, backEdge, 1.15f, Flash, (1f - after / .32f) * from);
        }

        ground.Publish();
        air.Publish();
    }

    /// <summary>在已走过的线头后织出地面丝架和两面大折帛。断面向两侧打开，再从末端逐段收回。</summary>
    /// <param name="centre">本拍两张画布的世界中心。</param>
    /// <param name="heel">实际来路的起点，受阻收势时会朝线头收拢。</param>
    /// <param name="tip">实际线头或被确认的拆甲触点。</param>
    /// <param name="axis">短线来向。</param>
    /// <param name="side">与来向垂直的横向。</param>
    /// <param name="size">限制在画布可容纳范围内的画面大小。</param>
    /// <param name="after">从触碰或中止开始的收尾进度。</param>
    /// <param name="hit">是否真正拆除了护身。</param>
    /// <param name="ended">是否已经离开飞行阶段。</param>
    private void DrawLoom(Vector2 centre, Vector2 heel, Vector3 tip, Vector2 axis, Vector2 side,
        float size, float after, bool hit, bool ended)
    {
        Vector2 point = tip;
        float reach = Vector2.Distance(heel, point);
        float opening = SmoothStep(.42f, 1f, InverseLerp(0f, 2.55f, reach));
        float retreat = SmoothStep(0f, 1f, InverseLerp(.12f, 1f, after));
        float opacity = 1f - SmoothStep(0f, 1f, InverseLerp(.35f, 1f, after));
        float spread = size * opening * (1f - retreat);
        Vector2 rear = heel - axis * (2.15f * spread);
        float crack = hit ? Sin(PI * after) * size * .24f : 0f;
        float fold = ended && !hit ? 1f - after : 1f;

        Vector2 Pixel(Vector2 at, float height = 0f) =>
            Centre + new Vector2(at.x - centre.x, centre.y - at.y - height) * Density;

        // 十二段经丝从实线背后向左右展开，暗根和细芯之间保留能看到地面的空隙。
        const int pleats = 12;
        for (int index = 0; index < pleats; index++)
        {
            float a = index / (float)pleats, b = (index + 1f) / pleats;
            Vector2 root = Vector2.Lerp(rear, point, a), next = Vector2.Lerp(rear, point, b);
            float curl = Sin(PI * a), nextCurl = Sin(PI * b);
            float taper = index % 2 == 0 ? .90f : 1f;
            float width = .88f * spread * curl * taper;
            float nextWidth = .88f * spread * nextCurl * (1.90f - taper);
            float top = 1.72f * spread * curl * fold;
            float nextTop = 1.72f * spread * nextCurl * fold;
            float gap = crack * curl, nextGap = crack * nextCurl;
            float weak = opacity * Lerp(.62f, 1f, curl);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector2 outward = side * sign;
                Vector2 seam = root + outward * gap, nextSeam = next + outward * nextGap;
                Vector2 rim = root + outward * (width + gap), nextRim = next + outward * (nextWidth + nextGap);
                Vector2 low = Pixel(seam, tip.z), nextLow = Pixel(nextSeam, tip.z);
                float tier = sign < 0 ? .65f : 1f;
                Vector2 high = Pixel(rim, tip.z + top * tier), nextHigh = Pixel(nextRim, tip.z + nextTop * tier);
                Vector2 crease = Vector2.Lerp(low, high, .63f);
                Vector2 nextCrease = Vector2.Lerp(nextLow, nextHigh, .63f);

                ground.Poly(Ink, .5f * weak, Pixel(seam), Pixel(rim), Pixel(nextRim), Pixel(nextSeam));
                ground.Bar(Pixel(rim), Pixel(Vector2.Lerp(rim, nextRim, .68f)), 2.3f, Rib, .85f * weak);
                ground.Bar(Pixel(seam), Pixel(Vector2.Lerp(seam, rim, .75f)), 1.45f, Face, .85f * weak);

                air.Poly(Ink, .94f * weak, low, high, nextHigh, nextLow);
                air.Poly(sign < 0 ? Back : Face, weak, high, nextHigh, nextCrease, crease);
                air.Bar(high, Vector2.Lerp(high, nextHigh, .78f), 2.9f, Rib, weak);
                air.Bar(crease, Vector2.Lerp(crease, nextCrease, .57f), 1.7f, Back, weak);
                if (hit && after < .28f)
                    air.Bar(crease, Vector2.Lerp(crease, high, .85f), 2.3f, Flash,
                        weak * (1f - after / .28f));
            }
        }
    }

    /// <summary>归还地面和离地画层。</summary>
    public void Dispose()
    {
        ground.Dispose();
        air.Dispose();
    }
}
