using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>地影沿真实步线折叠，落脚后沿裂边翻起多片厚影，再向前倒伏。</summary>
internal sealed class VoidStepGrandDrawing : EffectInstance
{
    /// <summary>每格的像素数、画布宽高和翻影消退所需的世界秒数。</summary>
    private const int Density = 12, Size = 304;
    internal const float Lifetime = 1.94f;
    private const float MaxExtent = 6f;

    /// <summary>地影、折板截面、正面及裂缝的颜色。</summary>
    private const string Shadow = "#241c36", Edge = "#4e386d", Face = "#7750a1", Seam = "#dbb8fc";

    /// <summary>脚下折痕和独立翻起的立面。</summary>
    private readonly PixelWorldCanvas ground, folds;

    /// <summary>从真实起点建立地面画稿坐标。</summary>
    private readonly Vector2 origin, middle;

    /// <summary>外观宽度和展开时间。</summary>
    private readonly SpellAppearance appearance;

    /// <summary>瞄准线在落脚后由实际落点替换。</summary>
    private Vector2 landing;

    /// <summary>确认落脚的世界时点和此后经过的秒数。</summary>
    private double landedAt;
    private float age, drawnAt;

    /// <summary>让画布同时容纳脚下裂片和露出地面的折板。</summary>
    /// <param name="root">当前世界的特效节点。</param>
    /// <param name="origin">真实起点。</param>
    /// <param name="destination">计划落点。</param>
    /// <param name="appearance">生长设置。</param>
    internal VoidStepGrandDrawing(Transform root, Vector2 origin, Vector2 destination, SpellAppearance appearance)
    {
        this.origin = origin;
        this.appearance = appearance;
        landing = destination;
        middle = (origin + destination) * .5f + Vector2.up * 2f;
        ground = new PixelWorldCanvas(root, "虚步 · 折影地缝", RenderSortingLayerNames.Objects_4, -107, Size, Size, Density);
        folds = new PixelWorldCanvas(root, "虚步 · 折影立面", RenderSortingLayerNames.Objects_4, -54, Size, Size, Density);
        ground.Place(middle, false);
        folds.Place(middle, false);
    }

    /// <summary>起手只画压向脚下的影页，失败时不留下落点亮痕。</summary>
    /// <param name="load">收身进度。</param>
    internal void Gather(float load) => Render(load, false);

    /// <summary>落点由人物换位后的真实位置确定，此时才翻起影页。</summary>
    /// <param name="actual">实际脚点。</param>
    /// <param name="now">当前世界时间。</param>
    internal void Arrive(Vector2 actual, double now)
    {
        landing = actual;
        landedAt = now;
        Render(0f, true);
    }

    /// <summary>沿脚点来向排列裂片，地面逐次露底，立面按厚薄依次抬起和折回。</summary>
    /// <param name="phase">收身比例或落脚后经过的秒数。</param>
    /// <param name="arrived">人物是否已真实换位。</param>
    private void Render(float phase, bool arrived)
    {
        ground.Clear();
        folds.Clear();
        Vector2 forward = (landing - origin).normalized;
        Vector2 side = new(-forward.y, forward.x);
        float extent = Mathf.Min(MaxExtent, appearance.At(arrived ? phase + .1f : .1f * phase, appearance.Seconds));
        int leaves = Mathf.CeilToInt(Mathf.Min(MaxExtent, appearance.Target)) + 3;
        if (arrived)
        {
            // 伏地的影页保持宽面，最早落下的一页在末段翻起时开始收窄。
            float close = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((phase - 1.25f) / .65f));
            float flank = extent * (.56f - .48f * close);
            Vector2 ridge = Vector2.Lerp(origin, landing, .52f);
            Vector2 heel = origin - forward * (.62f - .45f * close);
            Vector2 toe = landing + forward * (.73f - .51f * close);
            ground.Poly(Shadow, .94f * (1f - close), Pixel(heel), Pixel(origin - side * flank * .78f),
                Pixel(ridge - side * flank), Pixel(toe - side * flank * .45f), Pixel(toe),
                Pixel(landing + side * flank * .78f), Pixel(ridge + side * flank * .68f), Pixel(origin + side * flank));
            ground.Poly(Face, .90f * (1f - close), Pixel(heel), Pixel(ridge - side * flank * .46f),
                Pixel(toe), Pixel(landing + side * flank * .27f), Pixel(ridge + side * flank * .25f));
            ground.Poly(Seam, .57f * (1f - close), Pixel(heel), Pixel(ridge - side * flank * .16f),
                Pixel(toe), Pixel(ridge + side * flank * .02f));
        }
        for (int index = 0; index < leaves; index++)
        {
            float along = index / (float)(leaves - 1);
            float turn = index % 2 == 0 ? -1f : 1f;
            float beat = arrived ? Mathf.Clamp01((phase - .15f * along) / .85f) : 0f;
            float opacity = (arrived ? 1f - beat * beat : .62f + .29f * phase) *
                Mathf.Clamp01(3f + extent - index + .25f);
            float span = (.45f + .40f * Mathf.Sin(Mathf.PI * along)) * extent * (1f - .65f * beat);
            Vector2 hinge = arrived ? Vector2.Lerp(origin, landing, along) : origin - forward * (.26f * index * (1f - .55f * phase));
            Vector2 toe = hinge + side * (turn * span);
            Vector2 heel = hinge - forward * (.26f + .1f * extent);
            Vector2 edge = toe - forward * (.74f + .16f * extent);
            ground.Poly(Shadow, opacity * .84f, Pixel(heel), Pixel(edge), Pixel(toe), Pixel(hinge + forward * .36f));
            ground.Poly(Edge, opacity, Pixel(heel), Pixel(Vector2.Lerp(edge, toe, .42f)), Pixel(toe), Pixel(hinge));
            if (!arrived || phase < .15f * along || beat >= 1f) continue;

            float height = Mathf.Sin(Mathf.PI * beat) * extent * (.53f + .50f * along);
            Vector2 crest = toe + Vector2.up * height + forward * (1.2f * beat - .38f);
            Vector2 shoulder = Vector2.Lerp(hinge, toe, .38f) + Vector2.up * height * .66f;
            Vector2 split = Vector2.Lerp(shoulder, crest, .57f) - Vector2.up * height * .19f;
            folds.Poly(Shadow, opacity, Pixel(heel), Pixel(edge), Pixel(crest), Pixel(split), Pixel(shoulder));
            folds.Poly(Face, opacity, Pixel(hinge), Pixel(toe), Pixel(crest), Pixel(split), Pixel(shoulder));
            folds.Poly(Edge, opacity, Pixel(hinge), Pixel(toe), Pixel(Vector2.Lerp(toe, crest, .38f)),
                Pixel(Vector2.Lerp(hinge, shoulder, .64f)));
            folds.Poly(Seam, opacity, Pixel(shoulder), Pixel(split), Pixel(crest),
                Pixel(Vector2.Lerp(crest, toe, .16f)), Pixel(Vector2.Lerp(split, toe, .15f)));
        }

        ground.Publish();
        folds.Publish();
    }

    /// <summary>按画布的原版投影方向把地图坐标换成像素坐标。</summary>
    /// <param name="point">世界点。</param>
    private Vector2 Pixel(Vector2 point) => Vector2.one * (Size * .5f) +
        new Vector2(point.x - middle.x, middle.y - point.y) * Density;

    /// <summary>用世界时钟推进余势，暂停游戏时画面停在当前位置。</summary>
    /// <param name="time">当前世界时间。</param>
    public override void Update(double time) => age = Mathf.Max(0f, (float)(time - landedAt));

    /// <summary>最后一片折影已经倒伏。</summary>
    public override bool Completed => age >= Lifetime;

    /// <summary>重绘随世界时间变化的地面和立面。</summary>
    /// <param name="output">共用图元列表，本招直接提交像素画层。</param>
    public override void Draw(List<PixelDraw> output)
    {
        if (age == drawnAt) return;
        drawnAt = age;
        Render(age, true);
    }

    /// <summary>施放中断、余势结束或换世界时释放画层。</summary>
    public override void Dispose()
    {
        ground.Dispose();
        folds.Dispose();
    }
}
