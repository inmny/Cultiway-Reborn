using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用一片有暗底的低风和局部翻边画出扫履。</summary>
internal sealed partial class BrushStepDrawing : IDisposable
{
    /// <summary>按原版人物的像素大小画阶梯边缘。</summary>
    private const int Density = 12, Size = 48;

    /// <summary>由深冷底线逐级过渡到很短的浅色翻边。</summary>
    private const string Sole = "#29464D", Body = "#567E83", Sheet = "#8CB8B8", Turn = "#C7DECF";

    /// <summary>低风主体在人物后方，近脚折边在人物前方。</summary>
    private readonly PixelWorldCanvas far, near;
    private readonly int seed;
    private readonly SpellAppearance appearance;
    private Vector2 origin, direction;
    private Vector3 edge;
    private float footSize, progress;
    private bool removed;

    /// <summary>两张画布共用的中心和朝镜头一侧。</summary>
    private Vector2 centre, nearSide;

    /// <summary>创建与本次施放一起回收的两张画布。</summary>
    internal BrushStepDrawing(Transform root, int seed, SpellAppearance appearance)
    {
        this.seed = seed;
        this.appearance = appearance;
        far = new PixelWorldCanvas(root, "扫履·贴地风", RenderSortingLayerNames.Objects_4, -62, Size, Size, Density);
        near = new PixelWorldCanvas(root, "扫履·脚前风", RenderSortingLayerNames.EffectsTop_5, 1, Size, Size, Density);
        if (appearance.Target > 1f) CreateGrandDrawing(root);
    }

    /// <summary>先画走过地面的暗底和风面，再画成功才出现的折边及散苗。</summary>
    internal void Draw(Vector2 origin, Vector3 edge, Vector2 direction, float footSize, float progress,
        bool removed, float moment, float gather, float retreat)
    {
        this.origin = origin;
        this.edge = edge;
        this.direction = direction;
        this.footSize = footSize;
        this.progress = progress;
        this.removed = removed;
        Vector2 projected = new(edge.x, edge.y + edge.z);
        centre = new Vector2(Round(projected.x * Density), Round(projected.y * Density)) / Density;
        nearSide = new Vector2(-direction.y, direction.x) * (direction.x > 0f ? -1f : 1f);
        far.Place(centre, false);
        near.Place(centre, false);
        far.Clear();
        near.Clear();

        float fade = 1f - SmoothStep(0f, 1f, retreat);
        DrawSheet(gather, retreat, fade);
        if (removed)
        {
            DrawTurn(retreat);
            DrawSprigs(retreat);
        }

        far.Publish();
        near.Publish();
        if (grandGround != null) DrawGrand(moment, retreat);
    }

    /// <summary>尾端拖低，近侧首先铺开，末段压薄并留下两个错开的尖口。</summary>
    /// <param name="gather">起风进度。</param>
    /// <param name="retreat">收势进度。</param>
    /// <param name="fade">主体还保留的可见程度。</param>
    private void DrawSheet(float gather, float retreat, float fade)
    {
        float openness = SmoothStep(0f, 1f, progress);
        float length = Lerp(.28f, 1.28f, openness) * Lerp(.55f, 1f, gather) * Lerp(1f, .49f, retreat);
        float width = Lerp(.13f, .28f, Sin(progress * PI * .7f)) * Lerp(1f, .25f, retreat);
        float bank = Lerp(.18f, .07f, openness) * fade;
        float alpha = gather * fade;
        Vector2 tail = At(-length, width * .37f);
        Vector2 lowRidge = At(-length * .74f, -width * .52f, bank * .24f);
        Vector2 shoulder = At(-length * .35f, -width * .9f, bank);
        Vector2 nose = At(0f, -width * .24f, bank * .28f);
        Vector2 notch = At(-length * .22f, width * .13f);
        Vector2 frontLip = At(-length * .40f, width, bank * .28f);
        Vector2 seam = At(-length * .57f, width * .61f);

        far.Poly(Sole, alpha * .98f, tail, lowRidge, shoulder, nose, notch, frontLip, seam);
        far.Poly(Body, alpha, Vector2.Lerp(tail, lowRidge, .27f), lowRidge, shoulder, nose,
            Vector2.Lerp(notch, shoulder, .32f), Vector2.Lerp(frontLip, shoulder, .25f), seam);
        far.Poly(Sheet, alpha * (1f - retreat), Vector2.Lerp(lowRidge, shoulder, .22f), shoulder,
            Vector2.Lerp(shoulder, nose, .82f), Vector2.Lerp(shoulder, frontLip, .45f));
    }

    /// <summary>让扫到脚边的短边翻向镜头，贴脚出亮，随后沿来向掠走。</summary>
    /// <param name="retreat">成功后收势进度。</param>
    private void DrawTurn(float retreat)
    {
        float slide = PixelMotion.EaseOut(retreat);
        float flatten = 1f - SmoothStep(0f, 1f, InverseLerp(.16f, .72f, retreat));
        if (flatten <= 0f) return;

        float pass = footSize * slide * .43f;
        float lift = footSize * (.07f + .15f * Sin(PI * Clamp01(retreat * 2.6f))) * flatten;
        Vector2 tip = At(pass + .25f, .18f, lift, -.09f);
        Vector2 ridge = At(pass - .05f, .24f, lift, -.15f);
        Vector2 fold = At(pass - .27f, .26f, lift * .25f, -.16f);
        Vector2 hem = At(pass + .01f, .35f, 0f, -.16f);
        tip.y = Max(tip.y, Size * .5f);
        ridge.y = Max(ridge.y, Size * .5f);
        near.Poly(Sole, flatten, fold, ridge, tip, hem);
        near.Poly(Sheet, flatten, fold, ridge, tip, Vector2.Lerp(hem, ridge, .55f));
        near.Poly(Turn, flatten * (1f - retreat), Vector2.Lerp(fold, ridge, .60f), ridge,
            Vector2.Lerp(ridge, tip, .68f), Vector2.Lerp(ridge, hem, .26f));
    }

    /// <summary>少量尖短风屑从实际折边错时离开，彼此保留空隙。</summary>
    /// <param name="retreat">成功后收势进度。</param>
    private void DrawSprigs(float retreat)
    {
        for (int index = 0; index < 5; index++)
        {
            float delay = index * .038f;
            if (retreat <= delay) continue;
            float age = InverseLerp(delay, 1f, retreat);
            float drift = PixelMotion.EaseOut(age);
            float spread = PixelMotion.Noise(seed, index);
            float side = index < 3 ? 1f : -1f;
            float along = -.22f + (.47f + index * .09f) * drift;
            float across = side * (.24f + (.16f + .30f * spread) * drift);
            float height = Sin(PI * age) * (.04f + .08f * spread);
            float alpha = SmoothStep(0f, 1f, age * 7f) * (1f - age);
            Vector2 at = At(along, across, height, -.08f);
            Vector2 tip = At(along + .14f - .07f * age, across + side * .035f, height + .045f, -.08f);
            far.Bar(at, tip, .56f, index < 2 ? Sheet : Body, alpha);
        }
    }

    /// <summary>把沿风、横风和高度换成朝下的画布像素。</summary>
    /// <param name="along">沿风来向的位置。</param>
    /// <param name="across">朝镜头方向的横向位置。</param>
    /// <param name="lift">这一小块风离地的高度。</param>
    /// <param name="screenY">用于脚前小片的地图纵向偏移。</param>
    private Vector2 At(float along, float across, float lift = 0f, float screenY = 0f)
    {
        Vector2 at = new Vector2(edge.x, edge.y + edge.z) + direction * along + nearSide * across - centre;
        return new Vector2(Size * .5f + at.x * Density, Size * .5f - (at.y + lift + screenY) * Density);
    }

    public void Dispose()
    {
        far.Dispose();
        near.Dispose();
        grandGround?.Dispose();
        grandRidge?.Dispose();
    }
}
