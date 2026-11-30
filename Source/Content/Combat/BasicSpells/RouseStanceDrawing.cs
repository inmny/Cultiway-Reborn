using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.RouseStanceCast;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>起势从暗折翻出冷金亮边，触耳时压短，再沿耳缘和上抬的肩侧错时收光。</summary>
internal sealed class RouseStanceDrawing : IDisposable
{
    /// <summary>用接近原版人物的像素间距绘制小幅面。</summary>
    private const int Density = 20, Extent = 64;

    /// <summary>远景折片使用独立画层，保留近身触耳的细节。</summary>
    private const int GrandDensity = 12, GrandExtent = 336;

    /// <summary>为放大配方保留原像素密度，并把最外轮廓约束在画布内。</summary>
    private const float GrandMaxSpread = 4.55f;

    /// <summary>冷金薄片的阴边、暗折、实色、短亮棱。</summary>
    private const string Edge = "#4E5145", Fold = "#82784F", Gold = "#C5B87D", Ridge = "#EAE3B3";

    /// <summary>远景金折的暗面、厚金面与抬起的亮面。</summary>
    private const string GrandShade = "#3D362C", GrandFace = "#C39846", GrandCrest = "#F1CC78";

    /// <summary>交给本次施放回收的局部画层。</summary>
    private readonly SpellAppearance appearance;
    private readonly PixelWorldCanvas canvas;
    private readonly PixelWorldCanvas grandCanvas;

    /// <summary>只在人物身边画薄片和余势。</summary>
    internal RouseStanceDrawing(Transform root, SpellAppearance appearance)
    {
        this.appearance = appearance;
        if (appearance.Target > 1f)
            grandCanvas = new PixelWorldCanvas(root, "挺身 · 听风金折",
                RenderSortingLayerNames.EffectsTop_5, 0, GrandExtent, GrandExtent, GrandDensity);
        canvas = new PixelWorldCanvas(root, "挺身 · 贴耳薄片",
            RenderSortingLayerNames.EffectsTop_5, 1, Extent, Extent, Density);
    }

    /// <summary>按实际飞行和触耳时点重画折面；成功后第二小段贴当前肩侧退光。</summary>
    internal void Draw(Vector3 tip, Vector3 shoulder, Vector2 incoming, float side, float bodyHeight, float time,
        float travel, float resultAge, bool roused, bool dropsPlate = false)
    {
        Vector2 point = Project(tip);
        canvas.Place(new Vector2(Round(point.x * Density), Round(point.y * Density)) / Density, false);
        canvas.Clear();

        float age = Max(0f, resultAge);
        float gather = SmoothStep(0f, 1f, time / GatherTime);
        float open = SmoothStep(0f, 1f, travel / .48f);
        float close = resultAge < 0f ? 0f : SmoothStep(0f, 1f, age / (roused ? .19f : EmptyTime));
        float taper = SmoothStep(0f, 1f, InverseLerp(.68f, 1f, travel));
        float size = Clamp(bodyHeight, .76f, 1.4f) * Density;
        Vector2 along = new Vector2(incoming.x, -incoming.y * .64f).normalized;
        Vector2 up = new(-.17f * side, -1f);
        Vector2 center = Vector2.one * (Extent * .5f);
        bool dropping = roused && dropsPlate && age >= DropStart;
        float length = Lerp(.25f, .77f, open) * Lerp(1f, .66f, taper) * Lerp(1f, .25f, close);
        float width = Lerp(.09f, .24f, open) * Lerp(1f, 1.24f, taper) * Lerp(1f, .22f, close);
        float opacity = gather * (1f - close);

        if (opacity > 0f && !dropping)
        {
            Vector2 front = center - (along * .10f + up * .025f) * size * close;
            DrawPlate(front, along, up, size * length, size * width, opacity, roused && age < .09f);
        }

        if (roused && age > .055f)
        {
            float fold = SmoothStep(0f, 1f, InverseLerp(.055f, FoldTime, age));
            Vector2 delta = Project(shoulder) - point;
            Vector2 front = center + new Vector2(delta.x, -delta.y) * Density;
            front -= along * (size * Lerp(.09f, .20f, fold));
            float opacityTail = (1f - fold) * SmoothStep(0f, 1f, (age - .055f) / .05f);
            DrawPlate(front, along, up, size * Lerp(.36f, .16f, fold), size * Lerp(.14f, .045f, fold),
                opacityTail, false);
        }

        if (dropping)
        {
            float fall = InverseLerp(DropStart, DropEnd, age);
            Vector2 falling = Vector2.Lerp(along, Vector2.up, fall).normalized;
            Vector2 across = new(-falling.y, falling.x);
            float fade = 1f - InverseLerp(DropEnd, FoldTime, age);
            DrawPlate(center, falling, across, size * Lerp(.44f, .25f, fall),
                size * Lerp(.14f, .24f, fall), fade, false);
        }
        canvas.Publish();
        if (grandCanvas != null) DrawGrand(tip, incoming, time, travel, resultAge, age, roused);
    }

    /// <summary>以薄片当前脚下为基准，打开贴地的折线，再把两层金折从折线上掀起。</summary>
    /// <param name="age">触耳或空收后已经经过的世界秒数。</param>
    private void DrawGrand(Vector3 tip, Vector2 incoming, float time, float travel, float resultAge, float age, bool roused)
    {
        Vector2 floor = new(tip.x, tip.y);
        grandCanvas.Place(new Vector2(Round(floor.x * GrandDensity), Round(floor.y * GrandDensity)) /
            GrandDensity, false);
        grandCanvas.Clear();

        float growth = appearance.At(time, appearance.Seconds);
        float opening = SmoothStep(0f, 1f, (time + .02f) / (GatherTime + .12f));
        float fade = resultAge < 0f ? 1f : 1f - SmoothStep(0f, 1f, age / (roused ? FoldTime : EmptyTime));
        float spread = Min(growth - 1f, GrandMaxSpread) * opening * Lerp(.30f, 1f, fade) * GrandDensity;
        float height = spread * Lerp(.58f, 1.32f, travel);
        float strike = roused ? 1f - InverseLerp(0f, .12f, age) : 0f;
        float opacity = fade * opening;
        Vector2 foot = Vector2.one * (GrandExtent * .5f);
        Vector2 axial = new(incoming.x, -incoming.y);
        Vector2 lateral = new(-axial.y, axial.x);
        Vector2 up = Vector2.down;
        Vector2 raisedTip = foot + up * (tip.z * GrandDensity);

        // 每侧先张开贴地的宽折面，再从三条折线掀起与收拢立面。
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector2 wing = lateral * sign;
            Vector2 heel = foot + (-axial * 1.35f + wing * .76f) * spread;
            Vector2 toe = foot + (-axial * .44f + wing * 1.12f) * spread;
            Vector2 knee = foot + (-axial * .77f + wing * .36f) * spread;
            Vector2 back = foot + (-axial * 1.95f + wing * .27f) * spread;
            Vector2 crown = heel + up * height;
            Vector2 upright = toe + up * (height * .38f);
            Vector2 hinge = knee + up * (height * .56f);
            Vector2 shoulderFold = back + up * (height * .68f);

            // 前掀的一折和后背分占场地两端，触耳处保留两侧金片之间的空隙。
            Vector2 frontHeel = foot + (axial * .32f + wing * .27f) * spread;
            Vector2 frontKnee = foot + (axial * .91f + wing * .73f) * spread;
            Vector2 frontToe = foot + (axial * 1.70f + wing * .93f) * spread;
            Vector2 frontCrest = frontKnee + up * (height * .63f);
            Vector2 frontFold = frontHeel + up * (height * .40f);
            grandCanvas.Poly(GrandShade, opacity * .80f, foot, frontHeel, frontToe, frontKnee);
            grandCanvas.Poly(GrandFace, opacity * .76f, foot, frontKnee, frontToe);
            grandCanvas.Poly(GrandShade, opacity * .94f, frontHeel, frontFold, frontCrest, frontToe, frontKnee);
            grandCanvas.Poly(GrandFace, opacity * .95f, frontFold, frontCrest, frontToe);
            grandCanvas.Poly(GrandCrest, opacity * .82f, frontFold, frontCrest,
                Vector2.Lerp(frontCrest, frontToe, .47f));
            grandCanvas.Bar(frontFold, frontToe, 1.05f, Ridge, opacity * .88f);
            grandCanvas.Bar(frontToe, frontKnee, .94f, Gold, opacity * .90f);

            grandCanvas.Poly(GrandShade, opacity * .80f, foot, toe, heel, back, knee);
            grandCanvas.Poly(GrandFace, opacity * .74f, foot, toe, heel, knee);
            grandCanvas.Bar(foot, toe, 1.3f + strike, GrandCrest, opacity * .93f);
            grandCanvas.Bar(heel, back, 1.1f, Gold, opacity);
            grandCanvas.Poly(GrandShade, opacity * .98f, raisedTip, toe, upright, crown, shoulderFold, back, hinge);
            grandCanvas.Poly(Fold, opacity, hinge, shoulderFold, crown, heel);
            grandCanvas.Poly(GrandFace, opacity * .94f, raisedTip, upright, crown, hinge);
            grandCanvas.Poly(GrandCrest, opacity * .82f, raisedTip, upright, Vector2.Lerp(upright, crown, .40f), hinge);
            grandCanvas.Bar(raisedTip, crown, 1.2f + strike, Ridge, opacity);
            grandCanvas.Bar(shoulderFold, crown, 1.1f, GrandCrest, opacity);
            grandCanvas.Bar(knee, hinge, .85f, Gold, opacity * .82f);

            // 每道短棱随折面展开，远景仍看得出一片片叠起的金面。
            int ribs = Clamp(CeilToInt(spread / 5f), 1, 10);
            for (int index = 1; index <= ribs; index++)
            {
                float along = index / (ribs + 1f);
                Vector2 lineStart = Vector2.Lerp(raisedTip, upright, along);
                Vector2 lineEnd = Vector2.Lerp(hinge, crown, along);
                grandCanvas.Bar(lineStart, lineEnd, .65f, index % 3 == 0 ? GrandShade : Fold, opacity * .79f);
                Vector2 frontRib = Vector2.Lerp(frontCrest, frontToe, along);
                Vector2 frontEdge = Vector2.Lerp(frontFold, frontToe, along);
                grandCanvas.Bar(frontEdge, frontRib, .63f, Fold, opacity * .77f);
            }
        }
        grandCanvas.Publish();
    }

    /// <summary>以缺角暗边和两块厚度不同的实色画冷金薄片。</summary>
    /// <param name="tipPixel">画布上的前沿。</param>
    /// <param name="along">飞片来向的画布投影。</param>
    /// <param name="up">薄片的上折方向。</param>
    /// <param name="length">薄片长度，单位为像素。</param>
    /// <param name="width">薄片半宽，单位为像素。</param>
    /// <param name="opacity">本次折面的显色程度。</param>
    /// <param name="contact">是否正处于成功触耳的短亮拍。</param>
    private void DrawPlate(Vector2 tipPixel, Vector2 along, Vector2 up, float length, float width,
        float opacity, bool contact)
    {
        Vector2 At(float back, float rise) => tipPixel - along * (back * length) + up * (rise * width);
        Vector2 top = At(.24f, 1f), heel = At(.76f, .51f), tail = At(1f, -.14f);
        Vector2 notch = At(.53f, -.22f), lower = At(.40f, -.70f), crease = At(.37f, .13f);
        canvas.Poly(Edge, opacity, tipPixel, top, heel, tail, notch, lower);
        canvas.Poly(Fold, opacity, tipPixel, crease, heel, tail, notch, lower);
        canvas.Poly(Gold, opacity, tipPixel, top, heel, crease, At(.12f, -.12f));
        canvas.Bar(tipPixel, Vector2.Lerp(top, heel, .38f), contact ? 1.1f : .78f,
            Ridge, opacity * (contact ? 1f : .79f));
    }

    /// <summary>将身位的地图高度送到原版画布投影坐标。</summary>
    /// <param name="position">地图位置和显示高度。</param>
    private static Vector2 Project(Vector3 position) => new(position.x, position.y + position.z);

    public void Dispose()
    {
        canvas.Dispose();
        grandCanvas?.Dispose();
    }
}
