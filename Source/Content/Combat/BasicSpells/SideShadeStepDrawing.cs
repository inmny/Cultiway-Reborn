using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>一片暗影顺着真实步幅摊开，随后贴地收薄，只剩两小截暗边。</summary>
internal sealed class SideShadeStepDrawing : EffectInstance
{
    /// <summary>原版地图上每格的像素数、画布的边长和收影秒数。</summary>
    private const int Density = 16, Size = 36;
    internal const float Tail = .35f;

    /// <summary>巨相画布覆盖三十四格乘二十六格，仍按每格八像素绘制。</summary>
    private const int GrandWidth = 272, GrandHeight = 208, GrandDensity = 8;
    internal const float GrandTail = 1.05f;

    /// <summary>脚边暗面和靠近原版人物一侧的翻折面。</summary>
    private const string Shade = "#211E32", Fold = "#4E4057";

    /// <summary>放在人物身后、贴着地面的透明画层。</summary>
    private readonly PixelWorldCanvas canvas;

    /// <summary>巨相的暗根留在地表，立起来的折面在高层单独绘制。</summary>
    private readonly PixelWorldCanvas grandGround, grandFolds;
    private readonly SpellAppearance appearance;

    /// <summary>地图上的真正起脚点，以及画布里的起脚点和步向。</summary>
    private readonly Vector2 origin, heel, along;
    private readonly float halfStep;

    /// <summary>最后脚点、归还控制的时刻与余形已播放的秒数。</summary>
    private Vector2 landing;
    private double landedAt;
    private float age, drawnAge;
    private float settledGrowth;

    /// <summary>画布以一步的中点固定摆放，影子只沿真正走过的部分展开。</summary>
    /// <param name="root">当前世界的招式画层节点。</param>
    /// <param name="origin">原版人物的实际起脚点。</param>
    /// <param name="direction">这次实际要迈步的一侧。</param>
    /// <param name="distance">本段从起脚到预计落脚的格数。</param>
    /// <param name="appearance">本次影幕的目标大小和展开速度。</param>
    internal SideShadeStepDrawing(Transform root, Vector2 origin, Vector2 direction, float distance,
        SpellAppearance appearance)
    {
        this.origin = origin;
        this.appearance = appearance;
        along = new Vector2(direction.x, -direction.y);
        halfStep = distance * .5f;
        int size = Size + Mathf.CeilToInt(Mathf.Max(0f, distance - SideShadeStepCast.StepDistance) * Density);
        heel = new Vector2(size * .5f, size * .5f) - along * (halfStep * Density);
        canvas = new PixelWorldCanvas(root, "斜影步 · 脚边余形", RenderSortingLayerNames.Objects_4,
            -108, size, size, Density);
        canvas.Place(origin + direction * halfStep, false);
        if (appearance.Target <= 1f) return;
        Vector2 centre = origin + direction * halfStep;
        grandGround = new PixelWorldCanvas(root, "斜影步 · 折幕暗根", RenderSortingLayerNames.Objects_4,
            -109, GrandWidth, GrandHeight, GrandDensity);
        grandFolds = new PixelWorldCanvas(root, "斜影步 · 九叠影面", RenderSortingLayerNames.EffectsTop_5,
            1, GrandWidth, GrandHeight, GrandDensity);
        grandGround.Place(centre, false);
        grandFolds.Place(centre, false);
    }

    /// <summary>脚边暗面随实际步长拉开。收步后两端依次收短，先失去翻折面再退成暗边。</summary>
    /// <param name="foot">已经确认的最后脚点。</param>
    /// <param name="growthTime">自踏步起经过的世界秒数。</param>
    internal void DrawTrail(Vector2 foot, float growthTime)
    {
        canvas.Clear();
        float length = Vector2.Distance(origin, foot) * Density;
        float fade = Mathf.SmoothStep(0f, 1f, age / Tail);
        float start = length * (.04f + .39f * fade);
        float end = length * (.94f - .14f * fade);
        float span = end - start;
        if (span >= 1f)
        {
            float width = Mathf.Min(9.2f, length * .62f) * (1f - .72f * fade);
            float ink = .90f * (1f - fade);
            Vector2 Edge(float step, float across) => heel + along * (start + step * span) + Vector2.Perpendicular(along) * across;

            canvas.Poly(Shade, ink, Edge(0f, -.32f * width), Edge(.24f, -width),
                Edge(.69f, -.8f * width), Edge(1f, -.22f * width), Edge(.82f, .68f * width),
                Edge(.46f, .72f * width), Edge(.32f, .27f * width));
            // 两片紫灰折面错开收回，亮边向落脚的一端合拢。
            if (fade < .78f)
            {
                float light = 1f - fade / .78f;
                canvas.Poly("#675288", light, Edge(.10f, -.42f * width), Edge(.31f, -.86f * width),
                    Edge(.72f, -.6f * width), Edge(.98f, -.19f * width), Edge(.48f, -.12f * width));
                canvas.Poly("#AF9AE2", light, Edge(.21f, -.59f * width), Edge(.35f, -.80f * width),
                    Edge(.83f, -.42f * width), Edge(.46f, -.51f * width));
                canvas.Poly("#9383BF", light, Edge(.29f, .36f * width), Edge(.56f, .57f * width),
                    Edge(.95f, -.1f * width), Edge(.62f, .12f * width));
            }
            if (length >= 7f)
                canvas.Poly(Shade, ink, Edge(.02f + .28f * fade, .87f * width),
                    Edge(.52f, 1.16f * width), Edge(.86f, .72f * width), Edge(.44f, .91f * width));
        }
        canvas.Publish();
        if (grandGround != null) DrawGrand(length / Density, growthTime);
    }

    /// <summary>九道折褶依次从暗根竖起，再从两翼向实际脚路收拢。</summary>
    /// <param name="distance">已经走过的距离，单位为格。</param>
    /// <param name="growthTime">自踏步起经过的世界秒数。</param>
    private void DrawGrand(float distance, float growthTime)
    {
        grandGround.Clear();
        grandFolds.Clear();
        float form = Mathf.Clamp01((appearance.At(growthTime, appearance.Seconds) - 1f) / 5f);
        float retreat = age / GrandTail;
        Vector2 root = new Vector2(GrandWidth, GrandHeight) * .5f - along * (GrandDensity * halfStep);
        Vector2 Axis(float advance, float across) => root + GrandDensity * (along * advance + Vector2.Perpendicular(along) * across);

        // 收身时先从起脚点压出地纹，踏步后才有离地的折面。
        float charge = Mathf.InverseLerp(-SideShadeStepCast.Windup, 0f, growthTime);
        float spread = Mathf.Lerp(3.8f, 10.8f, form) * charge * (1f - Mathf.SmoothStep(0f, 1f, retreat));
        if (spread > .12f)
        {
            grandGround.Poly(Shade, .78f * charge, Axis(0f, -spread), Axis(-.48f, -.62f * spread),
                Axis(-.66f, 0f), Axis(-.35f, .71f * spread), Axis(0f, spread),
                Axis(.29f + .31f * distance, .55f * spread), Axis(.42f + .50f * distance, 0f),
                Axis(.19f + .44f * distance, -.68f * spread));
            grandGround.Bar(Axis(.17f, -.47f * spread), Axis(.31f + .32f * distance, .36f * spread),
                1.4f, Fold, .82f * charge * (1f - retreat));
        }

        for (int fold = -4; fold <= 4; fold++)
        {
            float outer = Mathf.Abs(fold) / 4f;
            float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.28f * outer, 1f, form));
            float hold = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.30f - .16f * outer, .96f, retreat));
            if (rise * hold < .02f) continue;

            float across = fold * 2.6f * rise * hold;
            float width = Mathf.Lerp(.31f, 1.92f, rise) * hold;
            float advance = distance * (1f - .61f * outer);
            float crest = distance * (1f - .45f * outer) * rise * hold;
            float height = (7.1f + .65f * (fold % 2 == 0 ? 1f : -1f)) * crest;
            Vector2 toe = Axis(advance, across);
            Vector2 heel = Axis(advance - (2.45f + outer * .85f) * crest, across - width * .65f);
            Vector2 edge = toe + Vector2.right * (width * 8f);
            Vector2 peak = toe + new Vector2(-width * 2.3f, -height * 8f);
            Vector2 shoulder = edge + new Vector2(width * 1.2f, -height * 4.8f);
            float ink = rise * hold;
            grandGround.Poly(Shade, .72f * ink, heel, toe, edge, heel + Vector2.right * (width * 7f));
            Vector2 crease = Vector2.Lerp(peak, shoulder, .55f);
            Vector2 hem = toe + Vector2.right * (width * 3.6f);
            Vector2 shoulderInset = Vector2.Lerp(shoulder, edge, .34f) - Vector2.right * (width * 1.6f);
            grandFolds.Poly(Shade, .94f * ink, toe, peak, crease, shoulder, shoulderInset, edge);
            grandFolds.Poly(Fold, .98f * ink, toe, peak, crease, hem);
            grandFolds.Poly("#63546b", .82f * ink, Vector2.Lerp(toe, peak, .31f),
                Vector2.Lerp(peak, crease, .22f), Vector2.Lerp(crease, hem, .34f), hem);
            if (height > 1.1f)
                grandFolds.Bar(Vector2.Lerp(toe, peak, .18f), Vector2.Lerp(toe, peak, .84f),
                    1.18f, "#b095b3", .73f * ink);
        }
        grandGround.Publish();
        grandFolds.Publish();
    }

    /// <summary>从实际收步点开始独立收影，人物可以立刻离开。</summary>
    /// <param name="point">最后一个真实脚点。</param>
    /// <param name="now">归还控制时的世界时间。</param>
    /// <param name="growthTime">收步时已经经过的展开时间。</param>
    internal void Settle(Vector2 point, double now, float growthTime)
    {
        landing = point;
        landedAt = now;
        settledGrowth = growthTime;
        DrawTrail(landing, settledGrowth);
    }

    /// <summary>跟随原版世界时间推进，暂停时保持当前画格。</summary>
    /// <param name="time">原版世界当前时间。</param>
    public override void Update(double time) => age = Mathf.Max(0f, (float)(time - landedAt));

    /// <summary>暗边退尽，交给共用时钟回收。</summary>
    public override bool Completed => age >= (grandGround == null ? Tail : GrandTail);

    /// <summary>只重画原版地面层。</summary>
    /// <param name="output">共用图元列表，此处直接绘制地面画布。</param>
    public override void Draw(List<PixelDraw> output)
    {
        if (drawnAge == age) return;
        DrawTrail(landing, settledGrowth);
        drawnAge = age;
    }

    /// <summary>收影、取消或换世界时释放地面画布。</summary>
    public override void Dispose()
    {
        canvas.Dispose();
        grandGround?.Dispose();
        grandFolds?.Dispose();
    }
}
