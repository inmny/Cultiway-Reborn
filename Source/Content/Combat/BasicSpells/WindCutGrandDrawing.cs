using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把巨相折刃画成贴地锋根和沿锋根卷起的三段风面。</summary>
internal sealed partial class WindCutCast
{
    /// <summary>固定每格像素数，以风面几何生长改变尺寸。</summary>
    private const int GrandCanvas = 352;
    private const float GrandDensity = 8f;

    /// <summary>同一世界坐标基准上的锋根和高处卷面。</summary>
    private PixelWorldCanvas grandFloor, grandAir;
    private Vector2 grandCentre;

    /// <summary>建立折刃足印与卷面，随施放销毁。</summary>
    private void CreateGrandDrawing()
    {
        grandCentre = origin - forward * 3f + Vector2.up * 3f;
        grandFloor = Own(new PixelWorldCanvas(Root, "风切 · 锋根", RenderSortingLayerNames.Objects_4, -95,
            GrandCanvas, GrandCanvas, GrandDensity));
        grandAir = Own(new PixelWorldCanvas(Root, "风切 · 卷空", RenderSortingLayerNames.EffectsTop_5, 1,
            GrandCanvas, GrandCanvas, GrandDensity));
        grandFloor.Place(grandCentre, false);
        grandAir.Place(grandCentre, false);
    }

    /// <summary>先画全部下脚的预告，送刃时卷高三段，最后只留飞散的断面。</summary>
    /// <param name="elapsed">目前的折刃姿态时点。</param>
    private void DrawGrand(float elapsed)
    {
        grandFloor.Clear();
        grandAir.Clear();
        float sinceRelease = Mathf.Max(0f, WorldSeconds(elapsed) - ReleaseAt);
        float size = Mathf.Clamp(appearance.At(sinceRelease, appearance.Seconds), 1f, 6f);
        if (elapsed < ReleaseAt)
        {
            float glow = Mathf.InverseLerp(.012f, ReleaseAt, elapsed);
            Edge projected = EdgeAt(SlowAt);
            for (int segment = 0; segment < 3; segment++)
            {
                var line = projected.Segment(segment);
                Vector2 middle = (line.A + line.B) * .5f;
                if (!Allows(middle)) continue;
                grandFloor.Bar(GrandPixel(line.A), GrandPixel(line.B), 1.6f, "#b7dbb7", glow * .9f);
                Vector2 start = Vector2.Lerp(origin, middle, .16f);
                Vector2 end = Vector2.Lerp(origin, middle, .72f);
                if (Allows(start) && Allows(end))
                    grandFloor.Bar(GrandPixel(start), GrandPixel(end), .8f, "#568571", glow * .76f);
            }
        }
        else
        {
            float rise = Mathf.SmoothStep(.22f, 1f, Mathf.InverseLerp(ReleaseAt, OpenAt + .025f, elapsed));
            float unwind = Mathf.InverseLerp(SlowAt, FinishAt, elapsed);
            float opacity = 1f - unwind * unwind;
            Edge edge = EdgeAt(elapsed);
            for (int segment = 0; segment < 3; segment++)
                DrawGrandFold(edge, segment, size, rise, unwind, opacity);
            DrawGrandContacts();
        }
        grandFloor.Publish();
        grandAir.Publish();
    }

    /// <summary>每段保留原来的弯折点，再分片画锋根、斜向肋骨和翻卷的刃口。</summary>
    /// <param name="edge">参与同一帧接触判定的折刃。</param>
    /// <param name="segment">从长端经主锋到短端的编号。</param>
    /// <param name="size">此刻卷面放大的倍数。</param>
    /// <param name="rise">风面卷高的进度。</param>
    /// <param name="unwind">风面开裂的进度。</param>
    /// <param name="opacity">该姿态剩余的浓度。</param>
    private void DrawGrandFold(Edge edge, int segment, float size, float rise, float unwind, float opacity)
    {
        var line = edge.Segment(segment);
        int panels = Mathf.CeilToInt(2f + size * (segment == 1 ? 2f : 1f));
        for (int panel = 0; panel < panels; panel++)
        {
            float start = panel / (float)panels, end = (panel + 1f) / panels;
            float middle = (start + end) * .5f;
            Vector2 contact = Vector3.Lerp(line.A, line.B, middle);
            float breakAt = PixelMotion.Noise(unchecked((int)Id * 129 + segment), panel);
            if (!Allows(contact) || unwind > .51f + breakAt * .47f) continue;

            Vector2 from = Vector3.Lerp(line.A, line.B, start);
            Vector2 to = Vector3.Lerp(line.A, line.B, end);
            Vector2 rootA = GrandPixel(from);
            Vector2 rootB = GrandPixel(to);
            if (unwind < .56f)
                grandFloor.Bar(rootA, rootB, (1.3f + line.Radius * GrandDensity) * opacity,
                    "#325b52", opacity * .77f);

            Vector2 backA = GrandBack(edge.Tip, from, start, segment, size, unwind);
            Vector2 backB = GrandBack(edge.Tip, to, end, segment, size, unwind);
            Vector2 curlA = GrandCrest(backA, start, segment, size, rise);
            Vector2 curlB = GrandCrest(backB, end, segment, size, rise);
            float flight = Mathf.InverseLerp(.48f, 1f, unwind);
            Vector2 baseLift = Vector2.up * height * GrandDensity;
            Vector2 innerA = Vector2.Lerp(rootA + baseLift, curlA, .43f + flight * .51f);
            Vector2 innerB = Vector2.Lerp(rootB + baseLift, curlB, .43f + flight * .51f);
            if (unwind < .75f && Allows((backA + backB) * .5f))
            {
                grandFloor.Poly("#274e47", opacity * .29f, rootA, rootB, GrandPixel(backB), GrandPixel(backA));
                if (panel % 3 == 0)
                    grandFloor.Bar(Vector2.Lerp(rootA, GrandPixel(backA), .22f), GrandPixel(backA),
                        .68f, "#8cc0a1", opacity * .54f);
            }
            if (flight < .85f)
            {
                Vector2 lowerA = Vector2.Lerp(rootA + baseLift, innerA, flight);
                Vector2 lowerB = Vector2.Lerp(rootB + baseLift, innerB, flight);
                grandAir.Poly(segment == 1 ? "#317c72" : "#397365", opacity * .79f,
                    lowerA, lowerB, innerB, innerA);
            }
            grandAir.Poly(panel % 3 == 0 ? "#a2e6c6" : "#69c7ae", opacity * .88f,
                innerA, innerB, curlB, curlA);
            Vector2 lip = (forward * .55f - Vector2.up * .32f) * (size * GrandDensity * .36f);
            grandAir.Poly("#285e57", opacity * .83f, curlA, curlB, curlB + lip, curlA + lip);
            grandAir.Bar(curlA, curlB, .72f + rise * .56f, "#e7ffdd", opacity * .9f);
            if (panel % 2 == 0)
                grandAir.Bar(Vector2.Lerp(innerA, curlA, .22f), curlA, .54f, "#cff8dc", opacity * .72f);
        }
    }

    /// <summary>取卷面在地上的投影。长翼从主折之后拖开，短翼反折回去。</summary>
    /// <param name="tip">实际锋线的主折点。</param>
    /// <param name="foot">该肋骨接入真实刃段的脚点。</param>
    /// <param name="progress">该肋骨在这一段上的相对位置。</param>
    /// <param name="segment">该肋骨所属的刃段。</param>
    /// <param name="size">当前外形的倍率。</param>
    /// <param name="unwind">当前脱开刃根的程度。</param>
    private Vector2 GrandBack(Vector2 tip, Vector2 foot, float progress, int segment, float size, float unwind)
    {
        float trail = segment == 0 ? Mathf.Lerp(2.85f, 1.56f, progress) :
            segment == 1 ? Mathf.Lerp(1.56f, .32f, progress) : Mathf.Lerp(.32f, 1.31f, progress);
        float flank = Vector2.Dot(foot - tip, side);
        return foot + side * (flank * (size - 1f) * .74f) -
            forward * ((trail + .65f * unwind) * size);
    }

    /// <summary>从投影抬起卷面，给主折留最高的棱线，两翼逐级压低。</summary>
    /// <param name="back">卷面在地上的投影。</param>
    /// <param name="progress">该处在刃段中的位置。</param>
    /// <param name="segment">从长翼到短翼的编号。</param>
    /// <param name="size">当前外形的倍率。</param>
    /// <param name="rise">当前向上打开的程度。</param>
    private Vector2 GrandCrest(Vector2 back, float progress, int segment, float size, float rise)
    {
        float ridge = segment == 0 ? Mathf.Lerp(.23f, .78f, progress) :
            segment == 1 ? Mathf.Lerp(.78f, 1.22f, progress) : Mathf.Lerp(1.22f, .31f, progress);
        return GrandPixel(back) + Vector2.up * ((height + size * ridge * rise * 1.22f) * GrandDensity);
    }

    /// <summary>只在真实扣血或护盾碰撞的坐标画横向断口。</summary>
    private void DrawGrandContacts()
    {
        double now = Map.getCurWorldTime();
        foreach (var fact in Facts)
        {
            float age = (float)(now - fact.WorldTime);
            if (age < 0f || age >= .26f || fact.HealthLost == 0 && fact.ShieldAbsorbed <= 0f) continue;
            Vector2 at = GrandPixel(fact.Point) + Vector2.up * (fact.Height * GrandDensity);
            float fade = 1f - age / .26f;
            for (int shard = -2; shard <= 2; shard++)
            {
                Vector2 head = at + side * (shard * (2f + 10f * age)) + Vector2.up * (8f * age);
                grandAir.Bar(head - forward * (3f + 5f * fade), head, 1f, "#f1ffca", fade);
            }
        }
    }

    /// <summary>用该套画布共用的世界角点换算像素坐标。</summary>
    /// <param name="point">待换算的地面位置。</param>
    private Vector2 GrandPixel(Vector2 point) => (point - grandCentre) * GrandDensity + Vector2.one * (GrandCanvas * .5f);
}
