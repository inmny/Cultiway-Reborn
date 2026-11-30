using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>让同一火根先铺开暗焰，再把三片错拍卷边挑向高处。</summary>
internal sealed class FlareLiftGrandDrawing : IDisposable
{
    /// <summary>最后一片火缘收回地下的时间。</summary>
    internal const float RetreatTime = .73f;

    /// <summary>每格的像素数、画布边长和火根的画布位置。</summary>
    private const int Density = 8, Width = 640, Height = 320;
    private static readonly Vector2 RootPixel = new(Width * .5f, 192f);

    /// <summary>真实火根、弯尖方向与原术的火舌高宽比例。</summary>
    private Vector2 root;
    private readonly Vector2 facing, side;
    private readonly float shape, turn;

    /// <summary>长成曲线、贴地图的暗根和人物背后的卷边。</summary>
    private readonly SpellAppearance appearance;
    private readonly PixelWorldCanvas embers, flames;

    /// <summary>画布以实际阵位为支点，各片卷边共用它。</summary>
    /// <param name="parent">本次施放的场景根。</param><param name="root">实际阵位。</param>
    /// <param name="facing">上挑方向。</param><param name="side">横向。</param>
    /// <param name="shape">实际火舌高宽比例。</param><param name="appearance">可见形体与长成时间。</param>
    internal FlareLiftGrandDrawing(Transform parent, Vector2 root, Vector2 facing, Vector2 side,
        float shape, SpellAppearance appearance)
    {
        this.facing = facing;
        this.side = side;
        this.shape = shape;
        this.appearance = appearance;
        turn = Sign(facing.x);
        embers = new PixelWorldCanvas(parent, "挑焰巨相 · 暗根", RenderSortingLayerNames.Objects_4, -110,
            Width, Height, Density);
        flames = new PixelWorldCanvas(parent, "挑焰巨相 · 翻冠", RenderSortingLayerNames.Objects_4, -70,
            Width, Height, Density);
        Place(root);
    }

    internal void Place(Vector2 point, float height = 0f)
    {
        root = point;
        Vector2 centre = point + Vector2.up * ((RootPixel.y - Height * .5f) / Density + height);
        embers.Place(centre, false);
        flames.Place(centre, false);
    }

    /// <summary>保留高挑形态的卷尖和余缘，避免高处裁到画布之外。</summary>
    private float FrameLimit => 8f / Max(1f, shape);

    /// <summary>从真火根向两侧摊开预警暗纹。</summary>
    /// <param name="windup">起势进度。</param>
    internal void Gather(float windup)
    {
        embers.Clear();
        float spread = Lerp(.3f, Min(appearance.Target, FrameLimit) * .78f, SmoothStep(0f, 1f, windup));
        DrawRoot(spread, Lerp(.46f, .94f, windup));
        embers.Publish();
    }

    /// <summary>三片依次折开，各自从真火根起并按实际到达的弧段收束。</summary>
    /// <param name="reach">实际火尖完成的比例。</param><param name="age">离地后的世界秒数。</param>
    /// <param name="after">实际弧段停住后的世界秒数。</param>
    internal Vector2 Draw(float reach, float age, float after)
    {
        embers.Clear();
        flames.Clear();
        float growth = Min(FrameLimit, appearance.At(age, appearance.Seconds));
        float spread = Max(Min(appearance.Target, FrameLimit) * .78f, growth * 1.23f);
        float groundRetreat = SmoothStep(0f, 1f, InverseLerp(.25f, RetreatTime, after));
        spread *= Lerp(1f, .24f, groundRetreat);
        DrawRoot(spread, 1f - groundRetreat);
        float centre = DrawLobe(reach, age, after, growth, 0f, 1f, .05f);
        // 外侧阵位各让一面翻得更远，中央仍以高冠为主。
        float lean = facing.y * .31f;
        float left = DrawLobe(reach, age, after, growth, -1.19f + lean, .57f - lean * .44f, .075f);
        float right = DrawLobe(reach, age, after, growth, 1.16f + lean, .54f + lean * .44f, .13f);
        embers.Publish();
        flames.Publish();
        return new Vector2(spread, Max(centre, Max(left, right)));
    }

    /// <summary>地面暗根是两段火屑纹和一截折尖，中央保留能辨认真实小火根的缺口。</summary>
    /// <param name="spread">暗根横展的半宽。</param><param name="alpha">本拍亮度。</param>
    private void DrawRoot(float spread, float alpha)
    {
        // 两片贴地火床总有前后厚度。中央的小口留给实际窄焰的起点。
        Vector2 back = Vector2.up * spread * .14f;
        Vector2 front = Vector2.down * spread * .19f;
        for (int wing = -1; wing <= 1; wing += 2)
        {
            Vector2 reach = Vector2.right * (wing * spread);
            Vector2 flick = facing * (spread * .10f);
            Vector2 rootGap = reach * .08f;
            embers.Poly("#3D1B20", alpha, Project(rootGap + back * .45f, 0f),
                Project(reach * .50f + back, 0f), Project(reach + flick, 0f),
                Project(reach * .78f + front * .75f, 0f), Project(reach * .40f + front, 0f),
                Project(rootGap + front * .62f, 0f));
            embers.Poly("#BC4425", alpha, Project(rootGap + front * .25f, 0f),
                Project(reach * .48f + back * .59f, 0f), Project(reach * .91f + flick * .7f, 0f),
                Project(reach * .48f + front * .68f, 0f), Project(reach * .20f + front * .36f, 0f));
            embers.Poly("#FF9A42", alpha, Project(reach * .17f + front * .07f, 0f),
                Project(reach * .53f + back * .44f, 0f), Project(reach * .81f + flick * .46f, 0f),
                Project(reach * .48f + front * .22f, 0f));
        }
        for (int index = 1; index <= 5; index++)
        {
            float along = index * .16f;
            for (int wing = -1; wing <= 1; wing += 2)
            {
                float stagger = index % 2 == 0 ? -.10f : .15f;
                Vector2 position = (Vector2.right * (wing * along) + Vector2.down * stagger +
                    facing * (.025f + .06f * along)) * spread;
                Vector2 at = Project(position, 0f);
                Vector2 edge = Vector2.right * (wing * spread * Density * (.09f + .07f * along));
                float depth = spread * Density * (.025f + .025f * along);
                Vector2 tip = at + edge + Vector2.up * (stagger * depth * 4f);
                embers.Poly("#652426", alpha, at - Vector2.up * depth, tip,
                    at + edge * .36f + Vector2.up * depth, at - edge * .18f);
                embers.Poly(index % 2 == 0 ? "#E45E31" : "#FFB353", alpha, at,
                    tip, at + edge * .38f + Vector2.up * (depth * .64f));
            }
        }
    }

    /// <summary>按来路画腹、肩和卷尖，折回的一小截表现火缘向内翻落。</summary>
    /// <param name="reach">实际可达弧段。</param><param name="age">出焰年龄。</param>
    /// <param name="after">实际停止后的时间。</param><param name="growth">长成倍率。</param>
    /// <param name="skew">这一片向侧面卷出的幅度。</param><param name="loft">这一片的抬高比例。</param>
    /// <param name="lag">这一片赶上主焰的时间。</param>
    private float DrawLobe(float reach, float age, float after, float growth, float skew, float loft, float lag)
    {
        float rise = reach * SmoothStep(0f, 1f, InverseLerp(lag * .4f, lag + .06f, age));
        float drop = SmoothStep(0f, 1f, InverseLerp(.11f + lag, RetreatTime - .07f, after));
        float alpha = (1f - drop) * (skew == 0f ? .91f : .82f);
        if (rise < .025f || alpha < .02f) return 0f;

        Vector2 bend = Slice(rise * .29f, growth, skew, loft, drop, out _);
        Vector2 belly = Slice(rise * .55f, growth, skew, loft, drop, out _);
        Vector2 shoulder = Slice(rise * .78f, growth, skew, loft, drop, out _);
        Vector2 ridge = Slice(rise * .92f, growth, skew, loft, drop, out _);
        Vector2 tip = Slice(rise, growth, skew, loft, drop, out float height);
        float width = growth * Density * (.36f + .18f * loft) * (.28f + .72f * rise) * (1f - .72f * drop);
        float fold = skew == 0f ? turn : Sign(skew);
        Vector2 edge = Vector2.right * (fold * width);
        Vector2 heel = RootPixel - edge * .25f + Vector2.up * (growth * .24f);
        Vector2 brim = belly + edge * .95f;
        Vector2 hook = Vector2.Lerp(tip, shoulder, .24f + .45f * drop) + edge * .57f;
        Vector2 fork = Vector2.Lerp(hook, shoulder, .62f) + edge * .29f;
        Vector2 hotSplit = Vector2.Lerp(ridge, tip, .46f) - edge * .34f;
        Vector2 splitRoot = Vector2.Lerp(shoulder, ridge, .20f) - edge * .15f;
        flames.Poly("#4C1C2B", alpha, heel, bend - edge * .78f, belly - edge * .98f, shoulder - edge * .48f,
            hotSplit, splitRoot, tip, hook, fork, brim, bend + edge * .64f, RootPixel + edge * .30f);
        flames.Poly(skew == 0f ? "#E9592B" : "#C84A2A", alpha, Vector2.Lerp(heel, bend, .56f),
            belly - edge * .74f, shoulder - edge * .35f, hotSplit, splitRoot, tip, hook, fork, brim - edge * .12f,
            bend + edge * .40f);
        flames.Poly("#923022", alpha, bend + edge * .29f, belly + edge * .13f, shoulder + edge * .09f,
            fork, brim - edge * .10f, bend + edge * .53f);
        flames.Poly(skew == 0f ? "#FFBE61" : "#FF8F3E", alpha, bend - edge * .15f,
            belly - edge * .67f, shoulder - edge * .35f, Vector2.Lerp(shoulder, hotSplit, .85f),
            splitRoot, Vector2.Lerp(splitRoot, tip, .72f), hook, fork - edge * .23f,
            shoulder + edge * .10f, belly - edge * .32f);
        flames.Poly("#FFDD83", alpha, belly - edge * .49f, shoulder - edge * .19f,
            Vector2.Lerp(shoulder, hotSplit, .73f), splitRoot, belly - edge * .28f);
        return height;
    }

    /// <summary>从原术弧段取得侧向和前伸，巨相单独加宽暗缘并挑高卷尖。</summary>
    /// <param name="step">这一截离火根的进度。</param><param name="growth">长成倍率。</param>
    /// <param name="skew">卷向侧面的幅度。</param><param name="loft">卷尖抬升比例。</param>
    /// <param name="drop">卷尖塌落的进度。</param><param name="height">实际画出的离地高度。</param>
    private Vector2 Slice(float step, float growth, float skew, float loft, float drop, out float height)
    {
        Vector3 path = FlareLiftCast.Path(root, facing, side, step, shape);
        Vector2 travel = (Vector2)path - root;
        Vector2 flat = travel * (1f + (growth - 1f) * .39f) +
            side * (skew * growth * step * .23f) +
            Vector2.right * (growth * step * (skew * (1f + .31f * step) + facing.y * 2.02f * step) *
                (1f - .67f * drop));
        height = path.z * growth * loft * (1f - drop * step);
        return Project(flat, height);
    }

    /// <summary>把世界平面偏移和离地高度投到斜俯视画布。</summary>
    /// <param name="offset">相对真实火根的地图坐标。</param><param name="height">离地高度。</param>
    private static Vector2 Project(Vector2 offset, float height) =>
        RootPixel + new Vector2(offset.x, -offset.y - height) * Density;

    /// <summary>结束或中断时回收两个画层。</summary>
    public void Dispose()
    {
        embers.Dispose();
        flames.Dispose();
    }
}
