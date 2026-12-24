using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>两片错拍的实色风翼压在起脚处，实际收步后从脚边沿原路散屑。</summary>
internal sealed class WindRetreatDrawing : EffectInstance
{
    /// <summary>画布尺寸、每格像素数及落脚后的余势秒数。</summary>
    private const int Size = 68, Density = 14;
    internal const float Tail = .32f;
    /// <summary>高翅离开人物后折回地面的时间。</summary>
    internal const float HighWingTail = 1.26f;
    /// <summary>高翅支持的最大外观倍率，画布按同一上限留足平面与抬高后的余地。</summary>
    private const float HighWingScaleLimit = 15f;

    /// <summary>薄翼的暗缘、翻面、亮边，以及力道最紧时的短亮块。</summary>
    private const string Rim = "#15384B", Fold = "#208B9E", Wind = "#53DBC9", Crest = "#DAFFE5";

    /// <summary>一张后置画层容纳原脚点的风翼和实际终点的碎屑。</summary>
    private readonly PixelWorldCanvas canvas;

    /// <summary>按步幅留出画布空间，中心固定在地图上。</summary>
    private readonly float canvasHalfSize;
    private readonly Vector2 canvasCenter;

    /// <summary>画布上起点、面朝方向及它的侧向。</summary>
    private readonly Vector2 origin, forward, side;

    /// <summary>本次施放的稳定碎屑种子。</summary>
    private readonly int seed;

    /// <summary>巨相从原脚点展开，在实际落脚后继续散尽。</summary>
    private readonly SpellAppearance appearance;
    private readonly bool highWings;
    private float wingTime;

    /// <summary>实际终点、收步时的风翼形变和余势计时。</summary>
    private Vector2 landing;
    private double landedAt;
    private float stoppedAt, age, drawnAge;

    /// <summary>以预定行程中点布置画布，实画仍以起脚和实际收步为准。</summary>
    /// <param name="root">原版招式当前世界的节点。</param>
    /// <param name="foot">真实起脚位置。</param>
    /// <param name="facing">实际面朝的地图方向。</param>
    /// <param name="distance">开放干地上的完整后退距离。</param>
    /// <param name="seed">本次施放的稳定种子。</param>
    /// <param name="appearance">高翅最终跨度和生长时长。</param>
    internal WindRetreatDrawing(Transform root, Vector2 foot, Vector2 facing, float distance, int seed,
        SpellAppearance appearance)
    {
        this.seed = seed;
        this.appearance = appearance;
        highWings = appearance.Target > 1f;
        forward = new Vector2(facing.x, -facing.y);
        side = new Vector2(-forward.y, forward.x);
        int size = Size + Mathf.CeilToInt(Mathf.Max(0f, distance - WindRetreatCast.RetreatDistance) * Density);
        if (highWings) size += Mathf.CeilToInt(4f * Mathf.Min(appearance.Target, HighWingScaleLimit) * Density);
        canvasHalfSize = size * .5f;
        origin = new Vector2(canvasHalfSize, canvasHalfSize) + forward * (distance * Density * .5f);
        canvasCenter = foot - facing * (distance * .5f);
        canvas = new PixelWorldCanvas(root, "风退 · 压翼与退屑", RenderSortingLayerNames.Objects_4,
            -108, size, size, Density);
        canvas.Place(canvasCenter, false);
    }

    /// <summary>原脚点附近先横向压实，离点后两侧各自向前折薄。</summary>
    /// <param name="load">起手收身的比例。</param>
    /// <param name="travel">真实后退阶段推进的比例。</param>
    /// <param name="elapsed">从人物收身开始经过的世界秒数。</param>
    internal void DrawWings(float load, float travel, float elapsed)
    {
        canvas.Clear();
        DrawWing(Mathf.SmoothStep(0f, 1f, load), travel, 1f, 1f, 0f);
        DrawWing(Mathf.SmoothStep(0f, 1f, (load - .20f) / .80f), travel, -1f, .64f, .11f);
        if (highWings) DrawHighWings(origin, elapsed, load, 0f);
        canvas.Publish();
    }

    /// <summary>两扇风翼从地面展开，分片拔高，收势时从实际落脚边依次垂落。</summary>
    /// <param name="foot">画布上的翼根位置。</param>
    /// <param name="elapsed">自收身起经过的世界秒数。</param>
    /// <param name="load">人物收身进度。</param>
    /// <param name="settle">风翼独立回落的进度。</param>
    private void DrawHighWings(Vector2 foot, float elapsed, float load, float settle)
    {
        float spread = Mathf.Min(appearance.At(elapsed, appearance.Seconds), HighWingScaleLimit) * Density;
        for (int wing = 0; wing < 2; wing++)
        {
            float sign = wing == 0 ? 1f : -1f;
            float span = spread * (wing == 0 ? 1.02f : .83f);
            const int FeatherCount = 9;
            for (int feather = 0; feather < FeatherCount; feather++)
            {
                float step = feather / (FeatherCount - 1f);
                float open = Mathf.SmoothStep(0f, 1f, load * (elapsed * 5.5f - step * .43f - wing * .15f));
                float fold = Mathf.SmoothStep(0f, 1f, (settle - .22f - (1f - step) * .24f - wing * .08f) / .46f);
                if (open <= .01f || fold >= 1f) continue;

                float sweep = open * (1f - .75f * fold);
                Vector2 inner = foot + (sign * side * span * (.10f + .53f * step) +
                    forward * spread * (.46f - .42f * step)) * sweep;
                Vector2 outer = foot + (sign * side * span * (.34f + .68f * step) +
                    forward * spread * (.14f - 1.05f * step)) * sweep;
                Vector2 width = forward * spread * (.38f - .17f * step) * sweep;
                float elevation = spread * (.21f + Mathf.Sin(step * Mathf.PI * .88f) * .41f) * open *
                    (1f - fold);
                Vector2 crest = outer - Vector2.up * elevation;
                Vector2 ridge = Vector2.Lerp(inner, crest, .57f);
                Vector2 back = crest - width * .54f;
                float opacity = 1f - fold;
                canvas.Poly(Rim, opacity * .53f, inner, outer, outer - width, inner - width * .55f);
                canvas.Poly(Rim, opacity, inner, ridge - width * .72f, back, crest, outer, inner - width * .48f);
                canvas.Poly(Fold, opacity, inner, ridge - width * .64f, back, crest, outer - width * .26f);
                canvas.Poly(Fold, opacity * .84f, back, outer - width * .68f, outer, crest);
                canvas.Poly(Wind, opacity, ridge - width * .33f, crest, Vector2.Lerp(crest, outer, .37f));
                canvas.Poly(Wind, opacity * .7f, inner - width * .34f, ridge - width * .47f, ridge - width * .30f);
                canvas.Bar(ridge - width * .37f, crest, .58f + .03f * Mathf.Sqrt(spread), Crest, opacity);
            }
        }
    }

    /// <summary>实色的折面横向展开，根部与外尖分开移动，亮块先于轮廓退去。</summary>
    /// <param name="load">这侧风翼已压实的比例。</param>
    /// <param name="travel">人物后退阶段的进度。</param>
    /// <param name="sign">风翼所在的侧面。</param>
    /// <param name="size">该侧相对主翼的伸展幅度。</param>
    /// <param name="delay">这侧折薄相对主翼的时差。</param>
    private void DrawWing(float load, float travel, float sign, float size, float delay)
    {
        // 先压实再折起，避免短步刚离地就只剩两道细边。
        float fold = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.24f + delay, 1.94f + delay, travel));
        if (load < .18f || fold >= 1f) return;

        float span = (7f + 16f * load + 4f * fold) * size;
        float rootGap = 4f + 4.5f * fold;
        float depth = (2.1f + 8.4f * load) * size * (1f - .84f * fold);
        float sweep = 7.5f * fold + (sign > 0f ? 2.4f : -.8f);
        Vector2 Edge(float along, float across) => origin + forward * along + side * (sign * across);

        Vector2 root = Edge(-1.6f + sweep * .2f, rootGap);
        Vector2 foldBack = Edge(sweep * .32f - depth, span * .47f);
        Vector2 tip = Edge(sweep + depth * .25f, span);
        Vector2 foldFront = Edge(sweep * .72f + depth * .70f, span * .65f);
        Vector2 notch = Edge(sweep * .2f + depth * .46f, span * .42f);
        canvas.Poly(Rim, 1f, root, foldBack, tip, foldFront, notch, Edge(depth * .24f, rootGap + .7f));
        canvas.Poly(Fold, 1f, Vector2.Lerp(root, notch, .18f), Vector2.Lerp(foldBack, notch, .23f),
            tip, Vector2.Lerp(foldFront, foldBack, .26f), notch);
        if (fold < .64f)
            canvas.Poly(Wind, 1f, Vector2.Lerp(root, notch, .46f), Vector2.Lerp(foldBack, notch, .42f),
                Vector2.Lerp(foldBack, tip, .84f), Vector2.Lerp(foldFront, foldBack, .44f), notch);
        if (load > .72f && fold < .58f)
            canvas.Bar(Vector2.Lerp(foldBack, notch, .65f), Vector2.Lerp(foldFront, foldBack, .58f), 1.08f, Crest);
    }

    /// <summary>抓住真实收步的位置，随后人物可以自由离开。</summary>
    /// <param name="point">原版实际写入的最后脚点。</param>
    /// <param name="now">收步时的世界时间。</param>
    /// <param name="progress">收步时风翼已经画到的阶段。</param>
    /// <param name="elapsed">本次实际行进结束时经过的世界秒数。</param>
    internal void Settle(Vector2 point, double now, float progress, float elapsed)
    {
        landing = new Vector2(canvasHalfSize + (point.x - canvasCenter.x) * Density,
            canvasHalfSize - (point.y - canvasCenter.y) * Density);
        landedAt = now;
        stoppedAt = progress;
        wingTime = elapsed;
        RedrawTail();
    }

    /// <summary>余势和原版世界共用时间，暂停时停在当前一帧。</summary>
    /// <param name="time">当前世界秒数。</param>
    public override void Update(double time) => age = Mathf.Max(0f, (float)(time - landedAt));

    /// <summary>碎屑退尽后释放画层。</summary>
    public override bool Completed => age >= (highWings ? HighWingTail : Tail);

    /// <summary>只更新独立地面画层。</summary>
    /// <param name="output">共用图元列表，本招直接绘制原版地面画层。</param>
    public override void Draw(List<PixelDraw> output)
    {
        if (drawnAge != age) RedrawTail();
    }

    /// <summary>实色小片错拍从落脚两侧松开，顺着来路变短和回暗。</summary>
    private void RedrawTail()
    {
        drawnAge = age;
        canvas.Clear();
        float time = age / Tail;
        if (highWings)
        {
            float settle = age / HighWingTail;
            Vector2 wingRoot = Vector2.Lerp(origin, landing, Mathf.SmoothStep(0f, 1f, settle * 2f));
            DrawHighWings(wingRoot, wingTime + age * stoppedAt, 1f, settle);
        }
        DrawWing(1f, stoppedAt + time * 2f, 1f, 1f, 0f);
        DrawWing(1f, stoppedAt + time * 2f, -1f, .64f, .11f);
        for (int shard = 0; shard < 7; shard++)
        {
            float phase = (time - shard * .043f) / (.94f - .045f * shard);
            if (phase < 0f || phase >= 1f) continue;
            float speed = PixelMotion.EaseOut(phase);
            float drift = PixelMotion.Noise(seed, shard);
            float across = (shard % 2 == 0 ? 1f : -1f) * (5.5f + drift * (3.4f + 2.7f * speed));
            Vector2 tip = landing + forward * (.8f + speed * (6.5f + drift * 7f)) + side * across;
            float length = 5.8f - 4.6f * phase;
            canvas.Poly(phase < .25f ? Wind : phase < .68f ? Fold : Rim, 1f,
                tip, tip - forward * (length * .65f) + side * 1.65f, tip - forward * length - side);
        }
        canvas.Publish();
    }

    /// <summary>同世界余势到期、换世界或出手取消时收走画布。</summary>
    public override void Dispose() => canvas.Dispose();
}
