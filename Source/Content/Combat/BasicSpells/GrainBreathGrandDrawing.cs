using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把叶风画成贴田合拢的叶翼，成功触穗后从实际麦根画起一束拱穗。</summary>
internal sealed class GrainBreathGrandDrawing : IDisposable
{
    /// <summary>像素大小与画布的中央锚点。</summary>
    private const int Density = 6;
    private static readonly Vector2 Centre = new(112f, 96f);

    /// <summary>叶缘、暗叶、浅叶与熟穗颜色。</summary>
    private const string Edge = "#203e27", Green = "#60813e", Leaf = "#a5c764", Gold = "#e4b745", Light = "#ffed9b";

    /// <summary>巨相画布及来向在画布上的投影。</summary>
    private readonly PixelWorldCanvas canvas;
    private readonly Vector2 along, across;

    /// <summary>在本次施放的地图画层分配一块巨相画布。</summary>
    /// <param name="root">施放根节点。</param>
    /// <param name="direction">施术者朝向麦根的地面方向。</param>
    internal GrainBreathGrandDrawing(Transform root, Vector2 direction)
    {
        canvas = new PixelWorldCanvas(root, "催穗 · 翻垄穗浪", RenderSortingLayerNames.EffectsTop_5, 1, 224, 192, Density);
        along = new Vector2(direction.x, -direction.y);
        across = new Vector2(-along.y, along.x);
    }

    /// <summary>沿实际风尖推进三片前后错层的长叶，叶翼临到穗根逐片合拢。</summary>
    /// <param name="point">风尖的地图位置。</param>
    /// <param name="height">风尖离地高度。</param>
    /// <param name="travel">送风进度。</param>
    /// <param name="gather">手边聚风进度。</param>
    /// <param name="size">当前巨相大小。</param>
    internal void Wind(Vector2 point, float height, float travel, float gather, float size)
    {
        canvas.Clear();
        canvas.Place(point, false);
        Vector2 tip = Centre + Vector2.down * (height * Density);
        float fan = Mathf.Lerp(5f, 1.7f, travel) * (size + 2.4f);
        for (int wing = -1; wing <= 1; wing++)
        {
            Vector2 flank = across * (wing * fan);
            Vector2 tail = tip - along * ((size + 2.4f) * (wing == 0 ? 9f : 7f)) + flank;
            Vector2 heel = Vector2.Lerp(tail, tip, .24f) + flank * .2f;
            Vector2 chine = Vector2.Lerp(tail, tip, .66f) + Vector2.down * (Mathf.Sin(travel * Mathf.PI) * fan * .5f);
            Vector2 rim = across * (fan * (wing == 0 ? .52f : .38f));
            canvas.Poly(Edge, gather * .93f, tail, heel - rim, chine - rim * .78f, tip, chine + rim * .63f, heel + rim * .3f);
            canvas.Poly(wing == 0 ? Leaf : Green, gather * .95f, tail, heel - rim * .69f, chine - rim * .52f,
                tip, chine + rim * .41f, heel + rim * .2f);
            canvas.Bar(heel, chine, 1.34f, Leaf, gather * .85f);
            canvas.Bar(chine, tip, 1.43f, Light, gather * .87f);
        }
        canvas.Publish();
    }

    /// <summary>成功时麦根旁生出成束高穗，从中心向两侧依次弯伏并脱粒。</summary>
    /// <param name="foot">实际触及的麦根位置。</param>
    /// <param name="age">收势进度。</param>
    /// <param name="grew">原株是否实际推进。</param>
    /// <param name="size">当前巨相大小。</param>
    internal void Settle(Vector2 foot, float age, bool grew, float size)
    {
        canvas.Clear();
        canvas.Place(foot, false);
        float ground = 1f - Mathf.InverseLerp(.22f, .91f, age);
        float spread = (size + 3.1f) * Mathf.SmoothStep(.38f, 1f, age * 3.8f);
        for (int index = -2; index <= 2; index++)
        {
            Vector2 stitch = Centre + across * (index * spread * 1.65f);
            float reach = spread * (4.8f - .61f * Mathf.Abs(index));
            Vector2 bend = stitch + along * (reach * .27f);
            canvas.Poly(Edge, ground * .81f, stitch - along * reach, bend + across * spread * 1.02f,
                stitch + along * reach, bend - across * spread * 1.02f);
            canvas.Poly(index % 2 == 0 ? Leaf : Green, ground * .84f, stitch - along * (reach * .93f),
                bend + across * spread * .76f, stitch + along * (reach * .91f), bend - across * spread * .64f);
        }
        if (grew)
        {
            // 后排先出，再画近侧。相邻穗列彼此咬合，连成宽冠。
            for (int tier = 0; tier < 3; tier++)
            for (int column = -3; column <= 3; column++)
                Crown(column, tier, age, spread);
            DrawFallingGrains(age, spread);
        }
        canvas.Publish();
    }

    /// <summary>从主根向两翼依次长出一段冠面，顺来风折伏并用落下的穗粒收尾。</summary>
    /// <param name="column">冠面横向的位置。</param>
    /// <param name="tier">从远到近的穗列。</param>
    /// <param name="age">收势进度。</param>
    /// <param name="spread">展开后的地面尺度。</param>
    private void Crown(int column, int tier, float age, float spread)
    {
        float stagger = (column + 3f) * .022f + tier * .034f;
        float beat = Mathf.InverseLerp(stagger, .98f, age);
        float alpha = 1f - Mathf.InverseLerp(.78f, 1f, beat);
        if (beat <= 0f || alpha <= 0f) return;

        float rise = Mathf.SmoothStep(0f, 1f, beat / .29f);
        float fold = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.38f, .87f, beat));
        Vector2 shelf = Centre + new Vector2(column * spread * 1.36f, (tier - 1) * spread * 1.42f);
        Vector2 root = Vector2.Lerp(Centre, shelf, rise);
        float height = spread * (7.4f - .7f * tier - .59f * Mathf.Abs(column)) * rise;
        Vector2 knot = root + Vector2.down * (height * .47f) + along * (height * fold * .42f);
        Vector2 head = root + Vector2.down * (height * (1f - fold * .29f)) + along * (height * fold * .89f);
        float width = spread * (1.05f - tier * .11f) * rise;
        Vector2 left = Vector2.left * width;
        Vector2 up = Vector2.down * (spread * 1.44f * rise);

        canvas.Poly(Edge, alpha, root, knot + left * .82f, head + left * .74f, head, knot - left * .82f);
        canvas.Poly(tier == 2 ? Leaf : Green, alpha, root, knot + left * .6f, head + left * .46f, head, knot - left * .59f);
        Vector2 tip = head + up + along * (width * fold * .75f);
        Vector2 leftLip = head + left - up * .37f;
        Vector2 rightLip = head - left + up * .22f;
        canvas.Poly(Edge, alpha, head - up * .52f, leftLip + up, tip, rightLip, head - left * .38f - up * .33f);
        canvas.Poly(tier == 0 ? Leaf : Gold, alpha, head - up * .35f, leftLip + up * .87f,
            tip - up * .09f, rightLip + left * .18f, head - left * .28f - up * .21f);
        for (int grain = -1; grain <= 1; grain++)
        {
            Vector2 seed = Vector2.Lerp(head, tip, .48f) + left * (grain * .42f);
            canvas.Poly(tier == 0 ? Gold : Light, alpha, seed + left * .22f, seed + up * .41f,
                seed - left * .22f + up * .24f, seed - up * .17f);
        }
    }

    /// <summary>顺风倒下的前排穗冠先抖掉大粒，冠面退去后仍能看清穗粒落回地面。</summary>
    /// <param name="age">收势进度。</param>
    /// <param name="spread">穗冠展开后的地面宽度。</param>
    private void DrawFallingGrains(float age, float spread)
    {
        for (int column = -3; column <= 3; column++)
        {
            float onset = .67f + (column + 3f) * .014f;
            float fall = Mathf.InverseLerp(onset, .98f, age);
            if (fall <= 0f || fall >= 1f) continue;
            Vector2 root = Centre + new Vector2(column * spread * 1.36f, spread * 1.42f);
            float height = spread * (6f - .59f * Mathf.Abs(column));
            Vector2 begin = root + Vector2.down * (height * .8f) + along * (height * .55f);
            Vector2 land = root + along * (height * .9f + spread * 1.7f);
            Vector2 grain = Vector2.Lerp(begin, land, fall * fall);
            float alpha = Mathf.InverseLerp(0f, .1f, fall) * (1f - Mathf.InverseLerp(.84f, 1f, fall));
            Vector2 axis = new(along.x * .48f, .88f);
            canvas.Bar(grain - axis * (spread * .47f), grain + axis * (spread * .37f), spread * .23f, Edge, alpha);
            canvas.Bar(grain - axis * (spread * .39f), grain + axis * (spread * .25f), spread * .14f, Gold, alpha);
            canvas.Bar(grain - axis * (spread * .23f), grain, spread * .09f, Light, alpha);
        }
    }

    /// <summary>释放施放专用画布。</summary>
    public void Dispose() => canvas.Dispose();
}
