using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>掌前的冰面压碎后，沿出力方向翻起层层冰脊，再逐片崩回原地。</summary>
/// <param name="root">本次施放的原版绘制节点。</param>
/// <param name="origin">施术者的起脚点。</param>
/// <param name="forward">实际压碎时的朝向。</param>
/// <param name="reach">原碎面的纵向倍率。</param>
/// <param name="spread">原碎面的横向倍率。</param>
/// <param name="allowsGround">冰脚所用的原术地面许可。</param>
/// <param name="appearance">巨相的目标大小和增长节奏。</param>
internal sealed class ShatterFrostGrandDrawing(Transform root, Vector2 origin, Vector2 forward,
    float reach, float spread, Func<Vector2, bool> allowsGround, SpellAppearance appearance) : IDisposable
{
    /// <summary>最后两排大冰片也需要落地并收尽。</summary>
    internal const float FinishAfter = 1.20f;
    /// <summary>远景像素画布的边长和每格像素数。</summary>
    private const int Size = 400, Density = 8;
    /// <summary>把任意配方的巨相限制在画布可容纳的范围。</summary>
    private const float MaxSize = 10f, MaxDepth = 19f, MaxHalfWidth = 11.5f;
    /// <summary>冰脚、折面和亮断边使用同一组冰色。</summary>
    private const string Deep = "#173f64", Blue = "#347c9b", Ice = "#67bccf", Pale = "#a0e2e8", Glint = "#e4fbef";

    /// <summary>把低处冰纹和高处折面分到各自的原版画层。</summary>
    private readonly PixelWorldCanvas floor = new(root, "碎霜 · 冰脊根纹", RenderSortingLayerNames.Objects_4,
        -95, Size, Size, Density);
    private readonly PixelWorldCanvas air = new(root, "碎霜 · 翻脊冰片", RenderSortingLayerNames.EffectsTop_5,
        1, Size, Size, Density);

    /// <summary>本次碎面的横向。</summary>
    private readonly Vector2 side = new(-forward.y, forward.x);
    /// <summary>高低画层共用的中心。</summary>
    private Vector2 centre;

    /// <summary>先从掌前夹出承力的冰板，压碎后沿出手方向逐排翻起断冰。</summary>
    /// <param name="elapsed">本次起手以来的世界时间。</param>
    /// <param name="age">从真正压碎冰面起过了多少世界秒。</param>
    internal void Draw(float elapsed, float age)
    {
        float target = Mathf.Min(MaxSize, appearance.Target);
        float grow = new SpellAppearance(target, appearance.Seconds).At(age, appearance.Seconds);
        float length = Mathf.Min(MaxDepth, 2.28f * reach * target);
        float width = Mathf.Min(MaxHalfWidth, spread * target * 1.21f);
        centre = origin + forward * (length * .48f) + Vector2.up * 5.5f;
        floor.Place(centre, false);
        air.Place(centre, false);
        floor.Clear();
        air.Clear();
        if (age < 0f)
        {
            DrawOpening(elapsed, target);
            floor.CutTiles(centre, allowsGround);
            floor.Publish();
            air.Publish();
            return;
        }

        const int rows = 5;
        for (int row = rows - 1; row >= 0; row--)
        {
            float localTime = age - .047f * row;
            if (localTime <= 0f) continue;
            float unfold = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .23f, localTime));
            float collapse = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.35f, .89f, localTime));
            float fade = 1f - Mathf.InverseLerp(.74f, 1.00f, localTime);
            if (fade <= 0f) continue;

            float rank = (row + .5f) / rows;
            float extent = grow / target;
            float advance = length * extent / rows;
            float rowDepth = advance * (row + .55f);
            float rowWidth = width * Mathf.Lerp(.36f, 1f, rank) * extent * Mathf.Lerp(.48f, 1f, unfold);
            int plates = row < 2 ? 3 : target > 6f ? 7 : 5;
            float span = rowWidth / plates;
            for (int index = 0; index < plates; index++)
            {
                float lane = (2f * index + 1f) / plates - 1f;
                float grain = Mathf.Repeat(row * .37f + index * .61f, 1f);
                float slide = collapse * (.34f + .39f * grain);
                Vector2 foot = origin + forward * (rowDepth - Mathf.Abs(lane) * rowWidth * .22f + slide) +
                    side * (lane * (rowWidth + slide));
                if (!allowsGround(foot)) continue;

                float halfSpan = span * Mathf.Lerp(1.10f, 1.24f, grain);
                float slabDepth = advance * Mathf.Lerp(.47f, .62f, grain);
                float height = grow * Mathf.Lerp(.58f, 1.08f, rank) * Mathf.Lerp(.66f, 1.10f, grain) *
                    unfold * (1f - collapse);
                DrawPlate(foot, halfSpan, slabDepth, height, grain, collapse, fade);
            }
        }
        floor.CutTiles(centre, allowsGround);
        floor.Publish();
        air.Publish();
    }

    /// <summary>两扇宽冰板向中间扣拢，真实开裂时才露出中缝。</summary>
    /// <param name="elapsed">本次起手以来的世界时间。</param>
    /// <param name="target">本次巨相的目标大小。</param>
    private void DrawOpening(float elapsed, float target)
    {
        float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, ShatterFrostCast.FormAt, elapsed));
        float crack = Mathf.InverseLerp(ShatterFrostCast.CrackAt, ShatterFrostCast.BreakAt, elapsed);
        if (rise <= .01f) return;
        Vector2 foot = origin + forward * (1.3f + .10f * target);
        for (int wing = -1; wing <= 1; wing += 2)
        {
            Vector2 across = side * wing;
            Vector2 inner = foot + across * (.70f * (1f - rise) + .27f * crack);
            Vector2 outer = inner + across * (target * .51f * rise);
            Vector2 toe = inner + forward * (target * .35f * rise);
            Vector2 heel = inner - forward * (.62f * rise);
            Vector2 corner = outer + forward * (target * .20f * rise);
            if (!allowsGround(Vector2.Lerp(inner, outer, .5f))) continue;
            float height = target * .40f * rise * (1f - .26f * crack);
            Vector2 lip = At(heel, height), edge = At(outer, height * .72f), crown = At(corner, height * .81f);
            Vector2 seam = At(toe, height * .48f);
            floor.Poly(Deep, .76f * rise, At(heel), At(outer), At(corner), At(toe));
            air.Poly(Deep, rise, At(outer), edge, crown, seam, At(toe), At(corner));
            air.Poly(Ice, rise, lip, edge, crown, seam);
            air.Poly(Pale, rise, lip, Vector2.Lerp(edge, crown, .36f), seam);
            air.Bar(lip, seam, 2.2f, Glint, rise);
            if (crack <= 0f) continue;
            Vector2 notch = Vector2.Lerp(lip, seam, .42f);
            Vector2 bend = Vector2.Lerp(notch, edge, .49f);
            air.Bar(notch, bend, 2f, Deep, crack);
            air.Bar(bend, Vector2.Lerp(bend, crown, crack * .75f), 1.6f, Deep, crack);
        }
    }

    /// <summary>每片冰先露出带厚边的大片断面，翻倒时向外滑开，最后伏成碎块。</summary>
    /// <param name="foot">冰块接触原版地块的位置。</param>
    /// <param name="span">冰块的横向半宽。</param>
    /// <param name="depth">冰块的前后半长。</param>
    /// <param name="height">这一拍的可见高度。</param>
    /// <param name="grain">错开断角和裂纹的位置。</param>
    /// <param name="collapse">翻倒进度。</param>
    /// <param name="fade">剩余可见程度。</param>
    private void DrawPlate(Vector2 foot, float span, float depth, float height, float grain, float collapse, float fade)
    {
        Vector2 breadth = side * span;
        Vector2 advance = forward * depth;
        Vector2 backLeft = foot - advance * .81f - breadth * .88f;
        Vector2 left = foot - advance * .24f - breadth;
        Vector2 frontLeft = foot + advance * .77f - breadth * .68f;
        Vector2 point = foot + advance - breadth * (.25f - .42f * grain);
        Vector2 frontRight = foot + advance * .67f + breadth * .85f;
        Vector2 right = foot - advance * .19f + breadth;
        Vector2 backRight = foot - advance * .86f + breadth * .59f;
        floor.Poly(Deep, .96f * fade, At(backLeft), At(left), At(frontLeft), At(point), At(frontRight), At(right), At(backRight));
        floor.Poly(Blue, fade, At(backLeft), At(left), At(frontLeft), At(point), At(foot));
        floor.Poly(Ice, .91f * fade, At(foot), At(point), At(frontRight), At(right), At(backRight));
        floor.Poly(Pale, .80f * fade, At(frontLeft), At(point), At(frontRight), At(foot + advance * .55f));

        // 冰脊由同一块冰的后沿翻起。顶面、断面和暗边各自占一块实色。
        if (height <= .08f) return;
        Vector2 lean = forward * (depth * Mathf.Lerp(.14f, .88f, collapse));
        Vector2 lowLeft = At(frontLeft), lowRight = At(frontRight), lowTip = At(point);
        Vector2 peakLeft = At(left + lean, height * Mathf.Lerp(.66f, .91f, grain));
        Vector2 peak = At(foot - advance * .28f + breadth * (grain - .48f) + lean, height);
        Vector2 peakRight = At(right + lean, height * Mathf.Lerp(.83f, .61f, grain));
        Vector2 back = At(backRight + lean * .4f, height * .28f);
        air.Poly(Deep, fade, At(left), peakLeft, peak, peakRight, back, At(right), lowRight, lowTip, lowLeft);
        air.Poly(Blue, fade, At(left), peakLeft, lowTip, lowLeft);
        air.Poly(Ice, fade, peakLeft, peak, lowTip, lowLeft);
        air.Poly(Pale, fade, peak, peakRight, lowRight, lowTip);
        air.Poly(Blue, fade, peakRight, back, At(right), lowRight);
        Vector2 split = Vector2.Lerp(peak, lowTip, .53f);
        air.Poly(Glint, .92f * fade, peak, Vector2.Lerp(peak, peakRight, .72f),
            Vector2.Lerp(lowRight, split, .78f), Vector2.Lerp(split, peak, .38f));
        air.Bar(peakLeft, peak, 2.2f, Glint, fade);
        air.Bar(Vector2.Lerp(peakLeft, peak, .40f), split, 1.5f, Deep, .92f * fade);
        air.Bar(split, Vector2.Lerp(lowTip, lowRight, .16f), 1.2f, Deep, .88f * fade);
    }

    /// <summary>原版的镜头只把高度移到屏幕上方，地面位置始终取冰脚。</summary>
    /// <param name="point">地面位置。</param><param name="height">可见高度。</param>
    private Vector2 At(Vector2 point, float height = 0f) =>
        new(Size * .5f + (point.x - centre.x) * Density, Size * .5f - (point.y - centre.y + height) * Density);

    /// <summary>结束或换世界时回收两层冰面。</summary>
    public void Dispose()
    {
        floor.Dispose();
        air.Dispose();
    }
}
