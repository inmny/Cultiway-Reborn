using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.StoneSkinCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>脚下的碎土与身体两侧的石片分层，画面中央留给原版人物。</summary>
internal sealed partial class StoneSkinDrawing : IDisposable
{
    /// <summary>贴身画布边长和每地块的像素数。</summary>
    private const int CanvasSize = 80, Density = 12;

    /// <summary>暗土、石片断面、灰石本色和新拼合时短亮的浅石面。</summary>
    private const string Soil = "#39312C", Crumb = "#6E5A46", Edge = "#3D3834",
        Rock = "#766C60", Face = "#A39987", Chalk = "#C7BDA8", Fresh = "#EEE3CA";

    /// <summary>两幅画布的中心像素。</summary>
    private static readonly Vector2 Center = new(CanvasSize * .5f, CanvasSize * .5f);

    /// <summary>各片的脚边起点、拼合位置和大小，以人物高度为单位。</summary>
    private static readonly StonePiece[] Pieces =
    [
        new(new(-.60f, -.095f), new(-.49f, -.49f), new(.18f, .16f), .012f),
        new(new(-.70f,  .035f), new(-.46f, -.30f), new(.12f, .11f), .046f),
        new(new( .63f,  .105f), new( .52f, -.38f), new(.16f, .19f), .034f),
        new(new( .31f,  .215f), new( .49f, -.19f), new(.14f, .10f), .063f)
    ];

    /// <summary>启动时的地面脚位，在人物走动时仍留在取砾的位置。</summary>
    private readonly Vector2 origin;

    /// <summary>按原版站姿换算的像素高度和本次固定的左右方向。</summary>
    private readonly float bodyPixels;
    private readonly bool mirror;

    /// <summary>远侧石片随地面画在人物后，近侧石片贴着身体外缘。</summary>
    private readonly PixelWorldCanvas back, front;
    private readonly Transform parent;
    private readonly int seed;

    /// <summary>准备短动作的画层，随共用施放一起回收。</summary>
    internal StoneSkinDrawing(Transform parent, Vector2 origin, float height, bool mirror, int seed)
    {
        this.parent = parent;
        this.origin = origin;
        this.mirror = mirror;
        this.seed = seed;
        bodyPixels = Mathf.Clamp(height * Density, 12f, 30f);
        back = new PixelWorldCanvas(parent, "石肤 · 暗土与远侧碎岩", RenderSortingLayerNames.Objects_4, -62,
            CanvasSize, CanvasSize, Density);
        front = new PixelWorldCanvas(parent, "石肤 · 近侧石片", RenderSortingLayerNames.EffectsTop_5, 1,
            CanvasSize, CanvasSize, Density);
    }

    /// <summary>从固定的脚边地面向实际身体侧面抬升，结算后拼合或掉回地面。</summary>
    /// <param name="after">从实际结算经过的世界秒数。</param>
    internal void Draw(Vector3 foot, Vector2 bodyOffset, float time, float after, float gatherFor,
        bool settled, bool applied, bool reinforced)
    {
        Vector2 anchor = (Vector2)foot + bodyOffset + Vector2.up * foot.z;
        Vector2 toOrigin = origin - anchor;
        if (mirror) toOrigin.x = -toOrigin.x;
        Vector2 ground = Center + new Vector2(toOrigin.x, -toOrigin.y) * Density;
        back.Place(anchor, mirror);
        front.Place(anchor, mirror);
        back.Clear();
        front.Clear();

        float lockIn = applied ? Mathf.SmoothStep(0f, 1f, after / .044f) : 0f;
        float soften = applied ? Mathf.InverseLerp(.055f, FinishTime, after) : 0f;
        float drop = settled && !applied ? Mathf.Clamp01(after / DropTime) : 0f;
        float soilAlpha = .76f * (1f - soften) * (1f - drop);
        float pale = applied ? 1f - Mathf.InverseLerp(.046f, .105f, after) : 0f;

        DrawGrit(ground, after, soilAlpha, applied);
        foreach (StonePiece piece in Pieces)
        {
            Vector2 start = ground + piece.Start * bodyPixels;
            Vector2 seat = Center + piece.Seat * bodyPixels;
            float lift = PixelMotion.EaseOut(Mathf.InverseLerp(piece.Delay, gatherFor, time));
            Vector2 loose = Vector2.Lerp(start, seat, lift * .70f) +
                new Vector2(Mathf.Sign(piece.Seat.x) * .12f, .01f) * (lift * bodyPixels);
            Vector2 at = Vector2.Lerp(loose, seat, lockIn);
            at = Vector2.Lerp(at, start, drop * drop);
            at += new Vector2(Mathf.Sign(piece.Seat.x) * .09f, .17f) * (soften * soften * bodyPixels);

            Vector2 polygon = piece.Size * bodyPixels;
            polygon.x *= Mathf.Lerp(1.13f, 1f, lift);
            polygon.y *= Mathf.Lerp(.45f, 1f, lift) * (1f - .28f * soften);
            float tilt = Mathf.Sign(piece.Seat.x) * Mathf.Lerp(.52f, -.10f, lockIn) * lift;
            float opacity = Mathf.Lerp(.84f, 1f, lift) * (1f - soften) * (1f - drop);
            PixelWorldCanvas layer = piece.Seat.x < 0f ? back : front;
            DrawStone(layer, at, polygon, tilt, opacity, pale);
        }

        if (reinforced)
        {
            // 旧护甲补强时，左右各有一块向上扣合的石楔。
            DrawReinforcement(back, -1f, lockIn, soften, pale);
            DrawReinforcement(front, 1f, lockIn, soften, pale);
        }

        back.Publish();
        front.Publish();
    }

    /// <summary>在石片外缘画出补甲的楔扣，接缝只在真实加固后出现。</summary>
    /// <param name="layer">对应人物侧面的画层。</param>
    /// <param name="side">左侧为负，右侧为正。</param>
    /// <param name="lockIn">石楔合拢的进度。</param>
    /// <param name="soften">收势进度。</param>
    /// <param name="pale">石楔合拢时的亮度。</param>
    private void DrawReinforcement(PixelWorldCanvas layer, float side, float lockIn, float soften, float pale)
    {
        Vector2 at = Center + new Vector2(side * Mathf.Lerp(.81f, .57f, lockIn),
            Mathf.Lerp(-.18f, -.52f, lockIn)) * bodyPixels;
        Vector2 Point(float x, float y) => at + new Vector2(side * x, y) * bodyPixels;
        float opacity = (1f - soften) * lockIn;
        layer.Poly(Edge, opacity, Point(-.15f, .12f), Point(-.12f, -.18f), Point(.07f, -.24f),
            Point(.18f, -.15f), Point(.14f, .04f), Point(.02f, .17f));
        layer.Poly(Face, opacity, Point(-.09f, .07f), Point(-.06f, -.15f), Point(.08f, -.18f),
            Point(.12f, -.12f), Point(.05f, .01f));
        layer.Poly(Chalk, opacity * pale, Point(-.06f, -.04f), Point(-.05f, -.15f),
            Point(.08f, -.18f), Point(.09f, -.13f));
    }

    /// <summary>贴地画两撮压扁的暗土，轻小碎渣按不同高度散落。</summary>
    /// <param name="ground">取砾位置在画布上的坐标。</param>
    /// <param name="after">从实际结算经过的世界秒数。</param>
    /// <param name="alpha">脚下土屑当前的不透明度。</param>
    private void DrawGrit(Vector2 ground, float after, float alpha, bool applied)
    {
        Vector2 Point(float x, float y) => ground + new Vector2(x, y) * bodyPixels;
        back.Poly(Soil, alpha, Point(-.97f, .035f), Point(-.70f, -.13f), Point(-.41f, -.10f),
            Point(-.28f, -.01f), Point(-.46f, .13f), Point(-.78f, .155f));
        back.Poly(Soil, alpha, Point(.26f, .22f), Point(.51f, .065f), Point(.76f, .08f),
            Point(.88f, .19f), Point(.67f, .29f), Point(.42f, .29f));

        for (int index = 0; index < 8; index++)
        {
            float outward = index < 4 ? -1f : 1f;
            float spread = PixelMotion.Noise(seed, index);
            float speed = PixelMotion.Noise(seed + 31, index);
            float scatter = applied ? Mathf.Clamp01(after / (.105f + .075f * speed)) : 0f;
            float jump = 4f * scatter * (1f - scatter) * (.04f + .13f * speed);
            Vector2 at = Point(outward * (.35f + .50f * spread + .32f * scatter), .20f * speed - jump);
            back.Box(at.x, at.y, index % 3 == 0 ? 2f : 1f, 1f, index % 2 == 0 ? Crumb : Rock, alpha);
        }
    }

    public void Dispose()
    {
        back.Dispose();
        front.Dispose();
        grandGround?.Dispose();
        grandRibs?.Dispose();
    }

    /// <summary>一片石头有暗断口、斜切面和顶面，最浅的石色只随成功拼合出现。</summary>
    /// <param name="layer">人物前侧或后侧的画层。</param>
    /// <param name="at">石片中心像素。</param>
    /// <param name="size">石片的横向和纵向尺度。</param>
    /// <param name="tilt">当前翻起的斜度。</param>
    /// <param name="alpha">实色面的不透明度。</param>
    /// <param name="pale">成功拼合后浅石面的亮度。</param>
    private static void DrawStone(PixelWorldCanvas layer, Vector2 at, Vector2 size, float tilt, float alpha, float pale)
    {
        Vector2 Point(float x, float y) => at + new Vector2((x + y * tilt) * size.x, y * size.y);
        layer.Poly(Edge, alpha, Point(-1f, -.21f), Point(-.48f, -.86f), Point(.33f, -.99f),
            Point(.91f, -.46f), Point(.88f, .36f), Point(.21f, .93f), Point(-.63f, .65f));
        layer.Poly(Rock, alpha, Point(-.84f, -.15f), Point(-.46f, -.71f), Point(.35f, -.85f),
            Point(.73f, -.38f), Point(.60f, .22f), Point(.13f, .72f), Point(-.48f, .54f));
        layer.Poly(Face, alpha, Point(-.81f, -.15f), Point(-.46f, -.71f), Point(.35f, -.85f),
            Point(.73f, -.38f), Point(.14f, -.06f), Point(-.42f, .14f));
        if (pale <= 0f) return;

        layer.Poly(Chalk, alpha * pale, Point(-.57f, -.25f), Point(-.37f, -.65f), Point(.31f, -.78f),
            Point(.61f, -.40f), Point(.09f, -.15f));
        layer.Poly(Fresh, alpha * pale, Point(-.38f, -.59f), Point(.29f, -.76f), Point(.46f, -.52f),
            Point(-.30f, -.39f));
    }

    /// <summary>从地面抬起的一片独立石料。</summary>
    /// <param name="start">脚边的起点。</param>
    /// <param name="seat">人物侧面的拼合位置。</param>
    /// <param name="size">相对人物高度的横向和纵向尺度。</param>
    /// <param name="delay">从施放到开始抬升的世界秒数。</param>
    private readonly struct StonePiece(Vector2 start, Vector2 seat, Vector2 size, float delay)
    {
        /// <summary>脚边起点、身侧终点和石片大小。</summary>
        internal readonly Vector2 Start = start, Seat = seat, Size = size;

        /// <summary>这片碎石起跳前稍作停留的世界秒数。</summary>
        internal readonly float Delay = delay;
    }
}
