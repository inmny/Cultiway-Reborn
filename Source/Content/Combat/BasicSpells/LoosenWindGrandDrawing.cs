using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Content.Combat.BasicSpells.LoosenWindCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>巨相沿脚下低风长出连续折帆，实际解缓后从触点压折并撕开两翼。</summary>
internal sealed partial class LoosenWindDrawing
{
    /// <summary>巨相画布边长和每格的像素数。</summary>
    private const int GrandSide = 384, GrandDensity = 10;

    /// <summary>远景帆面画在人物身后，原术的小风折仍保留在近脚处。</summary>
    private readonly PixelWorldCanvas grand;

    /// <summary>建立跟随本次施放回收的远景画布。</summary>
    private static PixelWorldCanvas CreateGrandDrawing(Transform root) => new(root, "疏风 · 解结长帆",
        RenderSortingLayerNames.Objects_4, -63, GrandSide, GrandSide, GrandDensity);

    /// <summary>按真实放风、触脚、解缓或空收的阶段画出折帆。</summary>
    private void DrawGrand()
    {
        grand.Clear();
        grand.Place(centre, false);
        float size = Clamp(appearance.At(time, appearance.Seconds), 1f, 11f);
        if (after < 0f)
        {
            float opening = !released ? .22f * Clamp01(time / GatherTime) : Lerp(.22f, 1f, travelProgress);
            DrawLeadingFold(size, opening, SmoothStep(0f, 1f, Clamp01(time / GatherTime)));
            DrawSails(size, opening, .92f, 0f);
        }
        else if (cleared)
        {
            float age = after / GrandRecovery;
            float split = SmoothStep(0f, 1f, InverseLerp(.17f, .80f, age));
            float fade = 1f - SmoothStep(0f, 1f, InverseLerp(.44f, 1f, age));
            DrawSails(size, Lerp(1f, .56f, split), fade, split);
            DrawLeadingFold(size, 1f - .75f * Clamp01(age / .23f), fade * (1f - InverseLerp(.18f, .35f, age)));
        }
        else
        {
            float close = 1f - Clamp01(after / EmptyTime);
            DrawSails(size, .55f * close, .72f * close, 0f);
        }
        grand.Publish();
    }

    /// <summary>把两条受力的前缘收向实际脚点，保留跨过远景时可读的亮面与低处折线。</summary>
    /// <param name="size">当前长成的大小。</param>
    /// <param name="opening">前缘已经展开的程度。</param>
    /// <param name="opacity">起风或压折时的可见程度。</param>
    private void DrawLeadingFold(float size, float opening, float opacity)
    {
        float span = Max(size * opening, Min(appearance.Target, 11f) * .29f);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 toe = GrandPoint(0f, 0f, 0f);
            Vector2 edge = GrandPoint(-span * .38f, side * span * .60f, span * .15f);
            Vector2 crest = GrandPoint(-span * .71f, side * span * .43f, span * .66f);
            Vector2 root = GrandPoint(-span * .91f, side * span * .26f, span * .21f);
            grand.Poly(Edge, opacity, toe, edge, crest, root);
            grand.Poly(Face, opacity, toe, Vector2.Lerp(edge, crest, .47f), crest,
                Vector2.Lerp(root, crest, .48f));
            grand.Bar(toe, Vector2.Lerp(edge, crest, .35f), 1.5f, Rim, opacity);
        }
    }

    /// <summary>主帆沿来路伏地，侧帆连成有缝的斜脊。解缓后从中心腾出一条空路。</summary>
    /// <param name="size">当前长成的大小。</param>
    /// <param name="opening">受风张开程度。</param>
    /// <param name="opacity">当前可见程度。</param>
    /// <param name="split">真实解缓后两翼离开触点的程度。</param>
    private void DrawSails(float size, float opening, float opacity, float split)
    {
        float span = size * opening;
        int folds = Clamp(CeilToInt(span * .58f), 1, 5);
        for (int row = folds; row >= -folds; row--)
        {
            float cross = (float)row / folds;
            float flank = Abs(cross);
            float bleed = row == 0 ? 1f - split : 1f;
            float width = span * (.76f + flank * .32f) / (folds + 1);
            float offset = cross * span * .60f + Sign(cross) * size * split * .43f;
            float trail = span * (1.12f + flank * .24f);
            float sweep = flank * span * (.44f + split * .36f);
            float lift = span * (.72f - .39f * flank) * (1f - split * .54f);
            Vector2 root = GrandPoint(-trail, offset + width, 0f);
            Vector2 folded = GrandPoint(-trail * .71f, offset - width * .29f, lift * .70f);
            Vector2 crest = GrandPoint(-trail * .38f + sweep * .34f, offset - width, lift);
            Vector2 tip = GrandPoint(sweep, offset, lift * .10f);
            Vector2 hem = GrandPoint(-trail * .33f + sweep * .65f, offset + width, 0f);
            float alpha = opacity * bleed * (1f - flank * .28f);
            grand.Poly(Edge, alpha, root, folded, crest, tip, hem);
            grand.Poly(Face, alpha, folded, crest, tip, Vector2.Lerp(hem, folded, .56f));
            grand.Poly(Rim, alpha, Vector2.Lerp(folded, crest, .40f), crest,
                Vector2.Lerp(crest, tip, .78f), Vector2.Lerp(crest, hem, .32f));
            for (int vein = 1; vein <= folds; vein++)
            {
                float step = vein / (folds + 1f);
                grand.Bar(Vector2.Lerp(folded, crest, step), Vector2.Lerp(hem, tip, step),
                    .85f, Shade, alpha * .82f);
            }
        }
    }

    /// <summary>把触点旁的地面距离和离地高度合成画布坐标。</summary>
    /// <param name="along">顺低风来向的距离。</param>
    /// <param name="across">沿两翼的地面偏移。</param>
    /// <param name="height">超过当前触点的高度。</param>
    private Vector2 GrandPoint(float along, float across, float height)
    {
        Vector2 offset = (Project(head) - centre + incoming * along + lateral * across + Vector2.up * height) * GrandDensity;
        return new Vector2(GrandSide * .5f + offset.x, GrandSide * .5f - offset.y);
    }
}
