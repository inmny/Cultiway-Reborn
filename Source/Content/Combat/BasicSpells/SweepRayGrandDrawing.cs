using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.SweepRayCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>多道折叠的日轮刃面自真实扫线抬起，由光脚到高刃依次熄灭。</summary>
internal sealed partial class SweepRayDrawing
{
    /// <summary>巨相画布可容纳完整高刃和向扫过一侧弯曲的刃脊。</summary>
    private const int GrandCanvasSize = 512;
    private const float GrandDensity = 8f;
    private PixelWorldCanvas canopy;

    /// <summary>每次起刃只开一张高层画布，随转辉一同回收。</summary>
    private void CreateGrandDrawing(Transform root)
    {
        canopy = new PixelWorldCanvas(root, "转辉 · 日轮高刃", RenderSortingLayerNames.EffectsTop_5, 1,
            GrandCanvasSize, GrandCanvasSize, GrandDensity);
        canopy.Place(foot, false);
    }

    /// <summary>先画已经扫过的余刃，再从本拍仍通行的刃线抬起明亮切面。</summary>
    /// <param name="age">本阵位起手后经过的世界秒数。</param>
    private void DrawGrand(float age, Edge finalEdge)
    {
        canopy.Clear();
        if (age < ReleaseAt) DrawGrandWarning(age);
        for (int index = 0; index < wakeCount; index++)
        {
            var trace = wake[index];
            float life = Mathf.InverseLerp(.026f, .27f, age - trace.At);
            if (age - trace.At <= .026f || life >= 1f) continue;
            DrawGrandFace(trace.Edge, trace.Pivot, trace.At, life, false);
        }
        if (age >= ReleaseAt && age < recovery) DrawGrandFace(finalEdge, pivot, age, 0f, true);
        canopy.Publish();
    }

    /// <summary>三束曙光依次收向刃根。每束脚线沿有通路的真实扇位布置。</summary>
    /// <param name="age">这一阵位蓄光的世界秒数。</param>
    private void DrawGrandWarning(float age)
    {
        float charge = Mathf.InverseLerp(0f, ReleaseAt, age);
        for (int index = 0; index < 3; index++)
        {
            Vector2 axis = Axis(Mathf.Lerp(-sweepHalfAngle, sweepHalfAngle, index / 2f));
            var edge = new Edge(axis, clip(pivot, axis, fullReach));
            if (edge.Reach <= StartAt) continue;
            float light = Mathf.Clamp01(charge * 1.6f - index * .22f);
            Vector2 heel = GrandPixel(edge.Direction * StartAt, pivot.z);
            Vector2 toe = GrandPixel(edge.Direction * edge.Reach, pivot.z);
            Vector2 tip = GrandPixel(edge.Direction * (.7f * edge.Reach),
                pivot.z + edge.Reach * .92f * light);
            canopy.Poly("#9d5938", light * .72f, heel, tip, toe);
            canopy.Bar(heel, toe, 2.7f, "#ffe097", light);
            Vector2 lift = GrandPixel(edge.Direction * (.52f * edge.Reach),
                pivot.z + edge.Reach * (1.8f + index * .22f) * light);
            canopy.Poly("#e79849", light * .80f, heel, lift, tip, toe);
            canopy.Bar(heel, lift, 3.5f, "#fff1b2", light * .90f);
        }
    }

    /// <summary>把脚下相对偏移与高度转换到固定远景使用的画布。</summary>
    /// <param name="offset">距施术者脚下的平面偏移。</param>
    /// <param name="height">距底面的高度。</param>
    private static Vector2 GrandPixel(Vector2 offset, float height) =>
        Vector2.one * (.5f * GrandCanvasSize) + ScreenAxis(offset + Vector2.up * height) * GrandDensity;

    /// <summary>压低暗边，沿真实刃长分出外脊、折面和缺口。高处回弯，脚线仍停在真实扫边内。</summary>
    /// <param name="edge">已经按挡墙和屏障裁短的刃线。</param>
    /// <param name="at">这一段扫边实际存在的时点。</param>
    /// <param name="fade">旧刃从完整到散去的进度。</param>
    /// <param name="live">是否是当前正在造成作用的刃线。</param>
    private void DrawGrandFace(Edge edge, Vector3 trace, float at, float fade, bool live)
    {
        float length = edge.Reach - StartAt;
        if (length <= .18f) return;
        float growth = GrandGrowth(at);
        float progress = Mathf.InverseLerp(ReleaseAt, recovery, at);
        float lift = Mathf.Min(23f, length * growth * 1.17f) *
            Mathf.Lerp(.68f, 1f, Mathf.Sin(Mathf.PI * progress)) * (1f - .73f * fade);
        float bow = Mathf.Min(length * growth * .52f, 10f) * (1f - fade);
        float opacity = live ? 1f : .80f * (1f - fade);
        Vector2 side = Tangent(edge.Direction);
        Vector2 Point(float along, float high, float curl = 0f) =>
            GrandPixel((Vector2)(trace - foot) + edge.Direction * (StartAt + length * along) - side * (bow * curl),
                trace.z + lift * high);

        // 刃脚铺成两道横纹，旧刃从足下散开，仍能看清真正抵达的外沿。
        Vector2 root = Point(0f, 0f), outer = Point(1f, 0f);
        canopy.Bar(root, outer, live ? 6.2f : 3.8f, live ? "#9d542e" : "#9c5832", opacity);
        canopy.Bar(Point(.44f, .02f), outer, 3.6f, "#ffe790", opacity);

        // 高刃顺扫势弯成有分叉的弧肩。每层之间露出地图，远处也能分辨起刃和折回。
        canopy.Poly("#55303b", opacity, root, Point(.27f, .14f), Point(.45f, .47f, .28f),
            Point(.55f, .74f, .54f), Point(.46f, .91f, .90f), Point(.74f, 1f, .88f),
            Point(.98f, .81f, .57f), Point(.95f, .61f, .28f), outer, Point(.66f, .20f));
        canopy.Poly(live ? "#e99a49" : "#a45635", opacity, Point(.20f, .045f), Point(.44f, .39f, .22f),
            Point(.66f, .86f, .66f), Point(.52f, .88f, .88f), Point(.76f, .96f, .83f),
            Point(.95f, .79f, .51f), Point(.90f, .59f, .26f), Point(.92f, .13f), outer, Point(.61f, .20f));
        // 另一扇折回的长刃撑住上部宽度，断脊和暗部让远景仍能读到前后两面。
        canopy.Poly(live ? "#bd693d" : "#904539", opacity, Point(.66f, .23f), Point(1.25f, .52f, -.30f),
            Point(2.28f, .89f, -.56f), Point(1.92f, .97f, -.31f), Point(1.35f, .84f, -.17f),
            Point(.94f, .64f, .08f), Point(1.36f, .56f, -.26f), Point(.86f, .34f));
        DrawGrandCrown(edge, trace, length, growth, lift, fade, opacity, live);
        if (!live) return;
        canopy.Poly("#ffe290", 1f, Point(.52f, .17f), Point(.69f, .66f, .37f), Point(.86f, .85f, .60f),
            Point(.69f, .91f, .80f), Point(.80f, .93f, .77f), Point(.94f, .79f, .51f),
            Point(.89f, .65f, .34f), Point(.80f, .30f), outer);
        canopy.Bar(Point(.65f, .20f), Point(.78f, .63f, .34f), 2.2f, "#fff7d6", 1f);
        canopy.Bar(Point(.81f, .72f, .43f), Point(.9f, .81f, .54f), 2.3f, "#fff7d6", 1f);
        canopy.Bar(Point(1.33f, .61f, -.26f), Point(2.18f, .88f, -.53f), 5.4f, "#ffc66e", 1f);
        canopy.Bar(Point(1.66f, .86f, -.31f), Point(1.89f, .94f, -.32f), 3.7f, "#fff7d6", 1f);
    }

    /// <summary>空中的主刃横展过草场，两条亮脊之间保留折痕和断口。收势时先缩回刃尖，再压低整片余刃。</summary>
    /// <param name="edge">这一拍实际通过的刃线。</param>
    /// <param name="length">这一拍从刃根量起的有效长度。</param>
    /// <param name="growth">本拍的成形程度。</param>
    /// <param name="lift">按挡光与收势折减后的高度。</param>
    /// <param name="fade">余刃散去的进度。</param>
    /// <param name="opacity">刃面的明暗程度。</param>
    /// <param name="live">是否是当下的主刃。</param>
    private void DrawGrandCrown(Edge edge, Vector3 trace, float length, float growth, float lift, float fade, float opacity, bool live)
    {
        float span = Mathf.Min(24f, length * growth * 1.25f) * (1f - .58f * fade);
        Vector2 axis = new(edge.Direction.x, .22f * edge.Direction.y);
        Vector2 spine = (Vector2)(trace - foot) + edge.Direction * (StartAt + .53f * length);
        Vector2 side = Tangent(edge.Direction);
        Vector2 Crown(float along, float rise, float turn = 0f) =>
            GrandPixel(spine + axis * (along * span) + side * (turn * length), trace.z + rise * lift);

        Vector2 peak = Crown(.99f, .84f, .32f), shoulder = Crown(.56f, .88f, .22f);
        canopy.Poly("#63353a", opacity, Crown(-.22f, .46f, -.52f), Crown(-.16f, .71f, -.4f),
            Crown(.16f, .89f), shoulder, peak, Crown(.76f, .59f, .15f), Crown(.45f, .52f, .12f),
            Crown(.36f, .45f), Crown(.12f, .52f), Crown(-.10f, .38f));
        canopy.Poly(live ? "#ed9b48" : "#aa5636", opacity, Crown(-.16f, .52f, -.38f),
            Crown(.15f, .84f), shoulder, peak, Crown(.69f, .66f, .10f), Crown(.39f, .56f),
            Crown(.21f, .65f), Crown(.03f, .58f));
        if (!live) return;
        canopy.Poly("#ffd980", opacity, Crown(.04f, .69f), Crown(.24f, .83f), shoulder,
            peak, Crown(.70f, .74f, .12f), Crown(.40f, .72f), Crown(.23f, .68f));
        canopy.Bar(Crown(.23f, .79f), Crown(.48f, .84f, .17f), 4.1f, "#ffefc5", opacity);
        canopy.Bar(Crown(.59f, .85f, .20f), Crown(.89f, .84f, .29f), 3.5f, "#ffefc5", opacity);
    }
}
