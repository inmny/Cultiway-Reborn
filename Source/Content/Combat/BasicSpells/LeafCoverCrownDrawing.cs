using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从真实落格长出三片相扣的大卷叶。叶尖展向地面两翼，竖冠沿叶脊起伏。</summary>
internal sealed class LeafCoverCrownDrawing : IDisposable
{
    /// <summary>以每格八像素表现冠幅和一格宽的实际落点。</summary>
    private const int Density = 8, Size = 288;
    private static readonly Vector2 Root = Vector2.one * (Size * .5f);

    /// <summary>叶背、左右叶面、折面和叶脉的颜色。</summary>
    private const string Edge = "#203E26", Back = "#34582C", Shade = "#52723B",
        Face = "#83A948", Lip = "#B7D15F", Vein = "#DAE98C";

    /// <summary>当前阵位的地图画布和展叶朝向。</summary>
    private readonly PixelWorldCanvas canvas;
    private readonly Vector2 forward;

    /// <summary>按格号稍微错开邻格的叶冠，保留各处的轮廓。</summary>
    private readonly float twist;

    /// <summary>落点跟着结算格固定，叶冠采用来向在地图上的投影。</summary>
    /// <param name="parent">本次施放的根节点。</param>
    /// <param name="centre">真正规定改地的格心。</param>
    /// <param name="direction">从施术者指向该格的方向。</param>
    /// <param name="cell">格子的地图坐标。</param>
    internal LeafCoverCrownDrawing(Transform parent, Vector2 centre, Vector2 direction, Vector2Int cell)
    {
        forward = direction.sqrMagnitude > .001f ? new Vector2(direction.x, -direction.y) : Vector2.right;
        twist = ((cell.x + cell.y * 3) & 3) * .13f - .20f;
        canvas = new PixelWorldCanvas(parent, "铺叶 · 翻卷叶冠", RenderSortingLayerNames.Objects_4, -94,
            Size, Size, Density);
        canvas.Place(centre, false);
    }

    /// <summary>由实际格心起卷，铺开地面的两翼和竖起的叶冠。落地后叶脊压低，最终露出原版草皮。</summary>
    /// <param name="size">这拍由词条给出的冠幅倍率。</param>
    /// <param name="unfurl">从起卷到触地的进度。</param>
    /// <param name="settle">确认触地后伏低的进度。</param>
    /// <param name="opacity">空收或伏低时逐渐降低的可见度。</param>
    internal void Draw(float size, float unfurl, float settle, float opacity)
    {
        float fade = opacity * SmoothStep(0f, 1f, InverseLerp(0f, .20f, unfurl));
        canvas.Clear();
        canvas.Box(Root.x - 4f, Root.y - 4f, 8f, 8f, Edge, .87f * fade);
        canvas.Disc(Root, 2.8f, 2.8f, Vein, fade);
        DrawLeaf(Rotate(forward, 2.04f + twist), size, .94f, .63f, unfurl, settle, fade);
        DrawLeaf(Rotate(forward, -2.04f + twist), size, .87f, .70f,
            InverseLerp(.07f, .93f, unfurl), settle, fade);
        DrawLeaf(Rotate(forward, twist), size, .66f, 1.23f,
            InverseLerp(.16f, 1f, unfurl), settle, fade);
        canvas.Publish();
    }

    /// <summary>从叶根依次铺出折边片，叶尖最后翻出。宽叶面随冠幅增长增加叶脉和锯齿。</summary>
    /// <param name="axis">这片叶在地面的朝向。</param>
    /// <param name="size">这拍的冠幅倍率。</param>
    /// <param name="reach">叶片在地面方向的伸展比例。</param>
    /// <param name="rise">叶脊升高的比例。</param>
    /// <param name="open">这片叶从根展开的进度。</param>
    /// <param name="settle">触地后压低并缩向格心的进度。</param>
    /// <param name="alpha">这一片叶的可见度。</param>
    private void DrawLeaf(Vector2 axis, float size, float reach, float rise, float open, float settle, float alpha)
    {
        if (open <= 0f) return;

        float flatten = SmoothStep(0f, 1f, settle);
        float length = (4f + 7f * size) * reach * SmoothStep(.17f, 1f, open) * Lerp(1f, .42f, flatten);
        float height = (1f + 6.3f * size) * rise * SmoothStep(.2f, 1f, open) * (1f - flatten);
        float breadth = (2f + 2.1f * size) * SmoothStep(.28f, 1f, open) * Lerp(1f, .44f, flatten);
        float exposed = SmoothStep(.09f, 1f, open);
        int segments = Clamp(CeilToInt(4f + size), 5, 14);
        Vector2 side = new(-axis.y, axis.x);
        Vector2 spine = Root;
        Vector2 rimA = Root - side, rimB = Root + side;
        for (int index = 1; index <= segments; index++)
        {
            float along = index / (float)segments;
            float arch = along * exposed;
            float curl = SmoothStep(0f, 1f, InverseLerp(.67f, 1f, along)) * (1f - open);
            Vector2 next = Root + axis * (length * along * (1f - .52f * curl)) -
                Vector2.up * (height * (Sin(arch * 2.30f) + .26f * curl));
            float tooth = index % 2 == 0 ? 1f : .79f;
            float width = breadth * Sin(along * PI) * tooth;
            Vector2 left = next - side * width;
            Vector2 right = next + side * (width * .78f);
            canvas.Poly(Edge, alpha, rimA, left, right + Vector2.up * 1.8f, rimB + Vector2.up * 1.8f);
            canvas.Poly(arch < .22f ? Back : Shade, alpha, rimA, left, next, spine);
            canvas.Poly(curl > .13f ? Lip : Face, alpha, spine, next, right, rimB);
            canvas.Bar(spine, next, size >= 4f ? 1.25f : .65f, Vein, alpha * .82f);
            if (width >= 3.5f && index % 2 == 0)
            {
                canvas.Bar(spine, Vector2.Lerp(next, left, .82f), .80f, Lip, alpha);
                canvas.Bar(spine, Vector2.Lerp(next, right, .79f), .72f, Vein, alpha * .79f);
            }
            spine = next;
            rimA = left;
            rimB = right;
        }
    }

    /// <summary>在地图投影上转开卷叶的地面朝向。</summary>
    /// <param name="axis">转动前的方向。</param>
    /// <param name="angle">需要转开的弧度。</param>
    private static Vector2 Rotate(Vector2 axis, float angle) =>
        new(axis.x * Cos(angle) - axis.y * Sin(angle), axis.x * Sin(angle) + axis.y * Cos(angle));

    /// <summary>施放结束时回收临时画层。</summary>
    public void Dispose() => canvas.Dispose();
}
