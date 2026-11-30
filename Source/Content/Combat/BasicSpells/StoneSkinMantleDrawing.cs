using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.StoneSkinCast;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class StoneSkinDrawing
{
    /// <summary>每位受术者脚下有完整的铺地岩面，宽边可以和相邻岩面相接。</summary>
    /// <param name="after">从实际结算开始的世界秒数。</param>
    /// <param name="lift">翘起岩层的进度。</param>
    private void DrawMantle(float after, float lift, float extent, Vector2 forward, bool settled, bool applied,
        float armorScale)
    {
        float growth = Mathf.InverseLerp(1f, 6f, extent);
        float width = Mathf.Lerp(1.65f, 5.85f, growth);
        float depth = Mathf.Lerp(.55f, 1.55f, growth);
        float fall = !settled ? 0f : applied
            ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.86f, MantleFinish, after))
            : Mathf.SmoothStep(0f, 1f, after / GrandDrop);
        float fold = lift * (1f - fall);
        float alpha = Mathf.Lerp(.38f, 1f, lift) * (1f - fall);
        float crown = Mathf.Lerp(2.8f, 4.6f, Mathf.InverseLerp(1f, 1.5f, armorScale));
        float slope = forward.y * .36f;

        // 先铺两条深色承重面，再从远侧到近侧画有厚度的岩肋。
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 Ground(float x, float y) => GrandPixel(side * x, y + x * side * slope);
            grandGround.Poly(Soil, alpha, Ground(.24f, -depth), Ground(width * .88f, -depth),
                Ground(width, -depth * .56f), Ground(width, depth * .64f),
                Ground(width * .86f, depth), Ground(.24f, depth));
            grandGround.Poly(Crumb, alpha, Ground(.37f, -depth * .86f), Ground(width * .9f, -depth * .64f),
                Ground(width * .94f, -depth * .35f), Ground(.38f, -depth * .49f));
        }

        for (int row = 2; row >= 0; row--)
        {
            float y = (row - 1) * depth * .64f;
            float height = crown * Mathf.Lerp(.62f, 1f, row * .5f) * fold;
            float span = width * Mathf.Lerp(1f, .72f, row * .5f);
            for (int side = -1; side <= 1; side += 2)
                DrawMantlePlate(side, span, y, depth * .64f, height, slope, alpha, row);
        }
    }

    /// <summary>铺地岩板的外沿宽厚，内沿朝脚点弯起，断面留出高低两层。</summary>
    /// <param name="side">人物左侧或右侧。</param>
    /// <param name="span">岩板横跨距离。</param>
    /// <param name="y">岩板在地面的纵向位置。</param>
    /// <param name="depth">岩板在地面的厚度。</param>
    /// <param name="height">折起的最高位置。</param>
    /// <param name="slope">顺着本阵位出砾方向扭转地面的角度。</param>
    /// <param name="alpha">当前不透明度。</param>
    /// <param name="row">岩板所在层。</param>
    private void DrawMantlePlate(int side, float span, float y, float depth, float height, float slope,
        float alpha, int row)
    {
        Vector2 Point(float x, float z) => GrandPixel(side * x, y + z + side * x * slope);
        float foot = Mathf.Lerp(1.12f, .45f, Mathf.Clamp01(height));
        float shelf = span * .62f;
        var root = Point(span, -.46f * depth);
        var lip = Point(span * .92f, .46f * depth);
        var fold = Point(shelf, height * .47f + .53f * depth);
        var crown = Point(foot + .20f, height + .46f * depth);
        var bevel = Point(foot - .14f, height + .26f * depth);
        var toe = Point(foot, height - .43f * depth);
        var heel = Point(shelf * 1.13f, height * .35f - .65f * depth);
        grandRibs.Poly(Edge, alpha, root, lip, fold, crown, bevel, toe, heel);
        grandRibs.Poly(row == 0 ? Crumb : Rock, alpha, root, lip, fold, crown, toe, heel);
        grandRibs.Poly(row == 2 ? Chalk : Face, alpha, lip, fold, crown, bevel,
            Point(foot + .44f, height - .25f * depth), Point(shelf, height * .38f + .09f * depth));
        grandRibs.Poly(Edge, alpha * .74f, Point(shelf, height * .39f + .12f * depth),
            Point(shelf * .86f, height * .55f), Point(shelf * .79f, height * .49f - .37f * depth),
            Point(shelf * .92f, height * .32f - .43f * depth));
    }
}
