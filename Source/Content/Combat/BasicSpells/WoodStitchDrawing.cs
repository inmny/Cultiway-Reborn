using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.WoodStitchCast;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>以原版人物为尺度绘制折向受术者的叶丝，以及接触脚点的小瓣。</summary>
internal sealed partial class WoodStitchDrawing : IDisposable
{
    /// <summary>每格像素数和本次透明画布的边长。</summary>
    private const int Density = 12, Size = 96;

    /// <summary>叶丝的暗绿边、浅黄绿叶肉和受光叶脉。</summary>
    private const string LeafEdge = "#3A4A2D", LeafFace = "#A3B850", LeafLight = "#DCEB9A";

    /// <summary>实收小瓣的暗面、暖橙折面和短促的亮边。</summary>
    private const string PetalEdge = "#72513D", PetalFace = "#D99159", PetalLight = "#F5BE78", PetalTip = "#FFE9AC";

    /// <summary>人物身后的主体和脚前少量花瓣，以及当前画布的世界中心。</summary>
    private readonly PixelWorldCanvas back, front;
    private Vector2 centre;
    private readonly int seed;
    private readonly SpellAppearance appearance;
    private Vector3 hand, foot, tip;
    private Vector2 forward;
    private float time, settledAt, releasedAt, footScale, visualSize;
    private int restored;
    private Func<float, Vector3> readThread;

    /// <summary>巨相为高拱和外展花瓣留出额外画布空间。</summary>
    private int CanvasSize => appearance.Target > 1f ? 768 : Size;

    /// <summary>为叶丝和近侧脚瓣建立与本次施放同时回收的画层。</summary>
    internal WoodStitchDrawing(Transform root, int seed, SpellAppearance appearance)
    {
        this.seed = seed;
        this.appearance = appearance;
        back = new PixelWorldCanvas(root, "缝春 · 叶丝", RenderSortingLayerNames.Objects_4, -62,
            CanvasSize, CanvasSize, Density);
        front = new PixelWorldCanvas(root, "缝春 · 脚前花瓣", RenderSortingLayerNames.EffectsTop_5, 1,
            CanvasSize, CanvasSize, Density);
    }

    /// <summary>每帧只画当前阶段，结算后把画面留在实际止点。</summary>
    internal void Draw(Vector3 hand, Vector3 foot, Vector3 tip, Vector2 forward, float time, float releasedAt,
        float settledAt, int restored, float footScale, Func<float, Vector3> readThread, float visualSize = 1f)
    {
        this.hand = hand;
        this.foot = foot;
        this.tip = tip;
        this.forward = forward;
        this.time = time;
        this.releasedAt = releasedAt;
        this.settledAt = settledAt;
        this.restored = restored;
        this.footScale = footScale * visualSize;
        this.readThread = readThread;
        this.visualSize = visualSize;
        centre = settledAt < 0f ? (Project(hand) + Project(foot)) * .5f : Project(tip);
        centre = new Vector2(Round(centre.x * Density), Round(centre.y * Density)) / Density;
        back.Place(centre, false);
        front.Place(centre, false);
        back.Clear();
        front.Clear();

        if (appearance.Target > 1f)
        {
            DrawGrand();
        }
        else if (settledAt >= 0f)
        {
            float age = time - settledAt;
            if (restored > 0) DrawPetals(age);
            else DrawScatter(age);
        }
        else if (releasedAt < 0f || time == releasedAt)
        {
            float gather = Clamp01(time / Windup);
            Vector2 root = PixelAt(hand - (Vector3)forward * .12f);
            Vector2 end = PixelAt(hand + (Vector3)forward * Lerp(.03f, .22f, gather) +
                Vector3.forward * (.15f * gather));
            DrawLeaf(root, end, Lerp(1.05f, 2.15f, gather) * visualSize, .65f + .35f * gather, true);
        }
        else
        {
            float head = Clamp01((time - releasedAt) / Travel);
            float tail = Max(0f, head - .65f);
            DrawStitch(0f, FirstBendAt, head, tail, 1f);
            DrawStitch(FirstBendAt, SecondBendAt, head, tail, -1f);
            DrawStitch(SecondBendAt, 1f, head, tail, 1f);
        }

        back.Publish();
        front.Publish();
    }

    /// <summary>从旧三段曲线或替换后的四代路线取画布代表点。</summary>
    private Vector3 ThreadPoint(float progress) => readThread(progress);

    /// <summary>绘制当前走过的一段折线，经过的后段收细，领先的一段露出亮脉。</summary>
    /// <param name="start">此段的初始路径进度。</param>
    /// <param name="end">此段的末端路径进度。</param>
    /// <param name="head">丝尖的当前进度。</param>
    /// <param name="tail">仍然可见的丝尾进度。</param>
    /// <param name="lean">叶肉偏向折线的哪一侧。</param>
    private void DrawStitch(float start, float end, float head, float tail, float lean)
    {
        float from = Max(start, tail), to = Min(end, head);
        if (from >= to) return;
        float age = Clamp01((head - to) / .49f);
        float slim = Lerp(1f, .51f, age);
        DrawLeaf(PixelAt(ThreadPoint(from)), PixelAt(ThreadPoint(to)), lean * 2.40f * slim * visualSize, slim, head <= end);
    }

    /// <summary>把叶片画成偏向一侧的厚暗缘与浅色折面，亮脉只走前缘的一小段。</summary>
    /// <param name="root">叶片根部的画布坐标。</param>
    /// <param name="end">叶片尖端的画布坐标。</param>
    /// <param name="width">叶片半宽，正负值决定偏向。</param>
    /// <param name="alpha">叶片的可见程度。</param>
    /// <param name="lit">当前是否为最靠前的叶片。</param>
    private void DrawLeaf(Vector2 root, Vector2 end, float width, float alpha, bool lit)
    {
        Vector2 chord = end - root;
        float length = chord.magnitude;
        if (length < .65f) return;
        Vector2 rim = new Vector2(-chord.y, chord.x) * (width / length);
        Vector2 shoulder = Vector2.Lerp(root, end, .42f);
        Vector2 crease = Vector2.Lerp(root, end, .70f);
        back.Poly(LeafEdge, alpha, root, shoulder + rim, end, crease - rim * .38f, shoulder - rim * .70f);
        back.Poly(LeafFace, alpha, Vector2.Lerp(root, shoulder, .52f), shoulder + rim * .61f,
            Vector2.Lerp(crease, end, .77f), crease - rim * .19f, shoulder - rim * .33f);
        if (lit)
            back.Bar(shoulder + rim * .28f, Vector2.Lerp(crease, end, .50f), .55f, LeafLight, alpha);
    }

    /// <summary>三片短瓣先在实际脚点合住，再错时打开、贴回和退去。</summary>
    /// <param name="age">确认回复后经过的世界秒数。</param>
    private void DrawPetals(float age)
    {
        Vector2 side = new(-forward.y, forward.x);
        DrawPetal(forward * .82f + side * .36f, age, .56f);
        DrawPetal(-forward * .16f - side, age - .023f, .44f);
        DrawPetal(-forward * .50f + side * .72f, age - .047f, .39f);
    }

    /// <summary>从脚点向地面展开一片带暖色折面的短瓣。</summary>
    /// <param name="direction">瓣尖在地面上的展开方向。</param>
    /// <param name="age">此片开始展开后经过的世界秒数。</param>
    /// <param name="size">以正常人物为基准的瓣长。</param>
    private void DrawPetal(Vector2 direction, float age, float size)
    {
        if (age < 0f) return;
        float spread = PixelMotion.EaseOut(age / .10f);
        float close = InverseLerp(.095f, .21f, age);
        float fade = 1f - InverseLerp(.115f, .22f, age);
        if (fade <= 0f) return;
        float length = size * footScale * Lerp(.28f, 1f, spread) * Lerp(1f, .56f, close);
        Vector2 edge = new Vector2(-direction.y, direction.x) * (.20f * footScale * Lerp(.55f, 1f, spread));
        Vector3 groundTip = foot + (Vector3)(direction * length);
        Vector3 shoulder = Vector3.Lerp(foot, groundTip, .58f);
        float lift = Lerp(.10f, .19f, spread) * (1f - close);

        Vector2 root = PixelAt(foot), point = PixelAt(groundTip + Vector3.forward * lift);
        Vector2 dark = PixelAt(shoulder - (Vector3)edge);
        Vector2 bright = PixelAt(shoulder + (Vector3)edge * .70f + Vector3.forward * (lift * .75f));
        Vector2 fold = PixelAt(shoulder + Vector3.forward * (lift * .34f));
        PixelWorldCanvas layer = direction.y < -.08f ? front : back;
        layer.Poly(PetalEdge, fade, root, dark, point, bright);
        layer.Poly(PetalFace, fade, Vector2.Lerp(root, fold, .25f), Vector2.Lerp(dark, fold, .20f),
            Vector2.Lerp(point, fold, .14f), fold);
        layer.Poly(PetalLight, fade, root, fold, Vector2.Lerp(point, fold, .16f), Vector2.Lerp(bright, fold, .44f));
        if (age < .080f)
            layer.Bar(fold, Vector2.Lerp(fold, point, .52f), .56f, PetalTip, fade * Lerp(.60f, 1f, restored / (float)Heal));
    }

    /// <summary>失效时几片叶屑从最后画出的丝尖松开，短距离回落。</summary>
    /// <param name="age">施法失效后经过的世界秒数。</param>
    private void DrawScatter(float age)
    {
        float progress = Clamp01(age / ScatterTime);
        float fade = 1f - progress;
        Vector2 side = new(-forward.y, forward.x);
        for (int fleck = 0; fleck < 3; fleck++)
        {
            float variation = PixelMotion.Noise(seed, fleck);
            Vector2 drift = side * ((fleck - 1) * .32f) - forward * Lerp(.06f, .23f, variation);
            Vector2 pixel = PixelAt(tip + (Vector3)(drift * (.25f + PixelMotion.EaseOut(progress))) -
                Vector3.forward * (Min(.18f, tip.z) * progress));
            back.Box(pixel.x - 1f, pixel.y - .5f, 2f, 2f, LeafEdge, fade);
            back.Box(pixel.x, pixel.y - .5f, 1f, 1f, LeafFace, fade);
        }
    }

    /// <summary>沿原版的屏幕纵向投影离地高度。</summary>
    /// <param name="point">地图坐标和当前离地高度。</param>
    private static Vector2 Project(Vector3 point) => new(point.x, point.y + point.z);

    /// <summary>把投影位置换算为从上往下计行的画布坐标。</summary>
    /// <param name="point">本次特效的真实世界点。</param>
    private Vector2 PixelAt(Vector3 point)
    {
        Vector2 offset = Project(point) - centre;
        return new Vector2(CanvasSize * .5f + offset.x * Density, CanvasSize * .5f - offset.y * Density);
    }

    /// <summary>回收叶丝层和脚前花瓣层。</summary>
    public void Dispose()
    {
        back.Dispose();
        front.Dispose();
    }
}
