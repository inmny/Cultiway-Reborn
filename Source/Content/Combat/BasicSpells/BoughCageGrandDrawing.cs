using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>四角拔出带根木柱，冠梁从两头咬成高笼，再按实际束缚时点拆开。</summary>
internal sealed class BoughCageGrandDrawing : IDisposable
{
    /// <summary>两层画布共用固定锁点，保留远枝和人物之间的遮挡。</summary>
    private const int Size = 160, GroveSize = 320, Density = 12;
    private readonly Vector2 centre;
    private readonly PixelWorldCanvas ground, crown;
    private readonly Vector2 half;
    private readonly bool primary;

    /// <summary>原锁点和实际锁区决定木柱从哪里扎根。</summary>
    /// <param name="parent">施放的画层根。</param>
    /// <param name="anchor">固定锁点。</param>
    /// <param name="widthScale">东西边所用的实际锁区倍率。</param>
    /// <param name="primary">主位用双翼架起宽冠，侧位各保留小木笼。</param>
    internal BoughCageGrandDrawing(Transform parent, Vector2 anchor, float widthScale, bool primary)
        : this(parent, anchor, new Vector2(widthScale, 1f / widthScale), primary)
    {
    }

    internal BoughCageGrandDrawing(Transform parent, Vector2 anchor, Vector2 groundScale, bool primary)
    {
        this.primary = primary;
        int size = primary ? GroveSize : Size;
        centre = Vector2.one * (size * .5f);
        half = new(BoughCageCast.HalfWidth * groundScale.x, BoughCageCast.HalfDepth * groundScale.y);
        ground = new PixelWorldCanvas(parent, "木笼 · 盘根", RenderSortingLayerNames.Objects_4, -66,
            size, size, Density);
        crown = new PixelWorldCanvas(parent, "木笼 · 交冠", RenderSortingLayerNames.EffectsTop_5, 2,
            size, size, Density);
        Place(anchor);
    }

    internal void Place(Vector2 anchor)
    {
        ground.Place(anchor, false);
        crown.Place(anchor, false);
    }

    /// <summary>先在地上推开根须，再拔木柱和错扣冠梁。命中才从触脚点弹响。</summary>
    /// <param name="form">当前画法大小。</param>
    /// <param name="slide">原术横插进度。</param>
    /// <param name="age">合拢后经过的秒数。</param>
    /// <param name="opening">松开进度，负数表示仍在闭合。</param>
    /// <param name="landed">真实束缚是否成功。</param>
    /// <param name="contact">实际触脚点相对锁点的位移。</param>
    internal void Draw(float form, float slide, float age, float opening, bool landed, Vector2 contact)
    {
        ground.Clear();
        crown.Clear();
        float retreat = Clamp01(opening);
        float sap = Max(0f, form - 1f);
        float roots = SmoothStep(0f, 1f, slide) * (1f - retreat);
        float rise = SmoothStep(0f, 1f, InverseLerp(.12f, 1f, slide)) * (1f - retreat * retreat);
        float lockIn = SmoothStep(0f, 1f, InverseLerp(.39f, 1f, slide)) * (1f - Clamp01(retreat * 2.2f));

        if (sap > .02f && roots > .01f)
        {
            if (primary)
                DrawGrove(sap, slide, retreat, landed && age is >= 0f and < .24f);
            var far = DrawSide(1f, sap, roots, rise, lockIn);
            var near = DrawSide(-1f, sap, roots, rise, lockIn);
            if (lockIn > .18f)
            {
                float reach = InverseLerp(.18f, 1f, lockIn);
                float width = (2.2f + .52f * sap) * roots;
                Beam(crown, far.Left, Vector2.Lerp(far.Left, near.Left, reach), width, "#8e5e35");
                Beam(crown, far.Right, Vector2.Lerp(far.Right, near.Right, reach), width, "#a87246");
            }
            if (landed && age is >= 0f and < .24f && retreat <= 0f)
            {
                Vector2 foot = At(contact);
                float spread = age / .24f;
                ground.Disc(foot, 3f + spread * 4f, 1.5f + spread * 2f, "#efca83", .85f * (1f - spread));
                for (int direction = -1; direction <= 1; direction += 2)
                {
                    Vector2 to = foot + new Vector2(direction * (2f + 7f * spread), -2f - 4f * spread);
                    crown.Bar(to, to + new Vector2(direction * 3f, -2f), 1.1f, "#ffe3a3", 1f - spread);
                }
            }
        }

        ground.Publish();
        crown.Publish();
    }

    /// <summary>两片宽根同时压向锁点，沿根掀起厚木冠。解绑后冠从中缝裂回两翼。</summary>
    /// <param name="sap">主位的当前生长量。</param>
    /// <param name="slide">木笼横插的进度。</param>
    /// <param name="retreat">撤枝的进度。</param>
    /// <param name="impact">是否处于确认束缚后的短促压梁拍。</param>
    private void DrawGrove(float sap, float slide, float retreat, bool impact)
    {
        float spread = Lerp(.43f, 1f, InverseLerp(0f, 5.5f, sap));
        float inward = SmoothStep(0f, 1f, InverseLerp(0f, .58f, slide));
        float lift = SmoothStep(0f, 1f, InverseLerp(.12f, .96f, slide));
        float split = SmoothStep(0f, 1f, InverseLerp(0f, .72f, retreat));
        for (int side = -1; side <= 1; side += 2)
        {
            float retraction = InverseLerp(side < 0 ? .22f : .36f, 1f, retreat);
            float mass = (1f - retraction) * SmoothStep(0f, 1f, InverseLerp(0f, .4f, slide));
            float edge = side * (side < 0 ? 9.3f : 7.5f) * spread;
            for (int depth = -1; depth <= 1; depth++)
            {
                float row = depth * 2.25f * spread;
                float stagger = .65f * Abs(depth);
                Vector2 heel = At(new(edge + side * stagger, row));
                Vector2 knee = At(new(edge * .58f, row * .88f));
                Vector2 rootTip = At(new(side * (.45f + (4.7f - stagger) * (1f - inward * (1f - split))), row * .38f));
                Beam(ground, heel, knee, 17f * mass, "#a77243");
                Beam(ground, knee, rootTip, 12f * mass, "#c19056");
                Vector2 fork = At(new(edge * .79f, row + (depth < 0 ? -1f : 1f) * mass));
                Beam(ground, knee, fork, 6.5f * mass, "#905638");
            }

            if (lift <= .02f) continue;
            float crownHeight = 7.4f * spread * lift * (1f - retraction) - (impact ? .36f : 0f);
            for (int rib = 1; rib >= -1; rib--)
            {
                float row = rib * 1.88f * spread;
                float height = Max(.12f, crownHeight - Abs(rib) * .95f);
                var heel = At(new Vector2(edge * .96f, row), .18f);
                var elbow = At(new Vector2(edge * .68f, row * .90f), height * .45f);
                var shoulder = At(new Vector2(edge * .37f, row * .77f), height * .87f);
                float tipX = side * (3.35f * (1f - lift) + 4.9f * split);
                var tip = At(new Vector2(tipX, row * .68f), height);
                PixelWorldCanvas layer = rib > 0 ? ground : crown;
                Beam(layer, heel, elbow, 15f * mass, "#97603b");
                Beam(layer, elbow, shoulder, 14f * mass, "#bc844e");
                Beam(layer, shoulder, tip, 12f * mass, "#d9a56a");
                Vector2 tooth = At(new Vector2(Lerp(tipX, edge, .19f), row * .76f), height * .68f);
                Beam(layer, Vector2.Lerp(shoulder, tip, .64f), tooth, 5.7f * mass, "#a36740");
                if (impact)
                    layer.Bar(Vector2.Lerp(shoulder, tip, .55f), tip, 2.2f * mass, "#efc88a");
            }
        }
    }

    /// <summary>一边先画分岔贴地的根，再以逐节木料和交错斜梢画出整副侧梁。</summary>
    /// <param name="side">远边为正，近边为负。</param>
    /// <param name="sap">当前生长量。</param>
    /// <param name="roots">地面根系的展开程度。</param>
    /// <param name="rise">离地木柱的拔升程度。</param>
    /// <param name="lockIn">冠梁的交扣程度。</param>
    /// <returns>左右木柱的高处接榫位置。</returns>
    private (Vector2 Left, Vector2 Right) DrawSide(float side, float sap, float roots, float rise, float lockIn)
    {
        PixelWorldCanvas layer = side > 0f ? ground : crown;
        Vector2 leftTop = default, rightTop = default;
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector2 foot = new(sign * half.x, side * half.y);
            Vector2 outward = new(sign * (.30f + .31f * sap), side * (.18f + .15f * sap));
            Vector2 root = At(foot + outward * roots);
            Vector2 rootJoint = At(foot + outward * (roots * .47f));
            Vector2 heel = At(foot);
            Beam(ground, heel, rootJoint, 2.8f + .75f * sap, "#a56c3d");
            Beam(ground, rootJoint, root, 1.6f + .46f * sap, "#bd8550");
            Beam(ground, rootJoint, root + new Vector2(-sign * 5f, -side * (5f + sap)) * roots,
                1.2f + .23f * sap, "#805338");

            float height = (.30f + sap * (side > 0f ? .55f : .33f)) * rise;
            Vector2 knee = At(foot + outward * (.45f * rise), height * .48f);
            Vector2 top = At(foot + outward * (.64f * rise), height);
            float girth = (2.5f + .78f * sap) * roots;
            Beam(layer, heel, knee, girth, "#a26938");
            Beam(layer, knee, top, girth * .84f, "#d29a5c");
            Vector2 tine = top + new Vector2(sign * (3f + sap), -2f - 2f * sap) * rise;
            Beam(layer, Vector2.Lerp(knee, top, .57f), tine, girth * .47f, "#d29a5c");
            if (sign < 0) leftTop = top;
            else rightTop = top;
        }

        if (lockIn <= .01f) return (leftTop, rightTop);
        float sweep = .55f * lockIn;
        float halfBeam = (2.35f + .59f * sap) * roots;
        Vector2 leftTip = Vector2.Lerp(leftTop, rightTop, sweep) + Vector2.up * (5f * lockIn);
        Vector2 rightTip = Vector2.Lerp(rightTop, leftTop, sweep) - Vector2.up * (3f * lockIn);
        Beam(layer, leftTop, leftTip, halfBeam, "#9e6b3c");
        Beam(layer, rightTop, rightTip, halfBeam, "#ae7946");
        Beam(layer, leftTop + Vector2.down * 5f, leftTip + Vector2.down * 12f, halfBeam * .56f, "#ba8148");
        Beam(layer, rightTop + Vector2.down * 5f, rightTip + Vector2.down * 12f, halfBeam * .56f, "#c98b51");
        if (lockIn > .89f)
        {
            Vector2 seam = (leftTip + rightTip) * .5f;
            layer.Bar(seam + Vector2.down * (2f + halfBeam), seam + Vector2.up * (2f + halfBeam),
                halfBeam * .6f, "#e2b678");
        }
        return (leftTop, rightTop);
    }

    /// <summary>木料用深缘、厚侧面、受光面以及短木纹分出体积。</summary>
    /// <param name="layer">所处画层。</param>
    /// <param name="heel">梁根的画面像素。</param>
    /// <param name="tip">梁梢的画面像素。</param>
    /// <param name="halfWidth">厚度。</param>
    /// <param name="bark">这段木料的亮面颜色。</param>
    private static void Beam(PixelWorldCanvas layer, Vector2 heel, Vector2 tip, float halfWidth, string bark)
    {
        if ((tip - heel).sqrMagnitude < .25f) return;
        Vector2 along = (tip - heel).normalized;
        Vector2 edge = new Vector2(along.y, -along.x) * halfWidth;
        Vector2 endEdge = edge * .39f;
        layer.Poly("#32261f", 1f, heel - edge, heel + edge, tip + endEdge, tip - endEdge);
        layer.Poly(bark, 1f, heel - edge * .6f, heel + edge * .88f, tip + endEdge * .74f, tip);
        layer.Bar(Vector2.Lerp(heel, tip, .20f) - edge * .22f, Vector2.Lerp(heel, tip, .73f),
            .52f, "#4e3625", .94f);
    }

    /// <summary>把平面位置和离地高度转换成画布像素。</summary>
    /// <param name="point">相对锁点的平面位置。</param>
    /// <param name="height">离地高度。</param>
    private Vector2 At(Vector2 point, float height = 0f) =>
        centre + new Vector2(point.x, -point.y - height) * Density;

    /// <summary>随木笼结束归还两个画层。</summary>
    public void Dispose()
    {
        crown.Dispose();
        ground.Dispose();
    }
}
