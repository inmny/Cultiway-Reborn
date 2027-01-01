using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>以深蓝水侧托住白浪，按真实入岸那一拍压扁，再从实际停点退掉碎泡。</summary>
internal sealed class FoamTideDrawing : IDisposable
{
    /// <summary>原版镜头下的每格像素数、随浪画布尺寸以及分段数。</summary>
    private const int Density = 16, Size = 56, Slices = 10;

    /// <summary>从暗侧、翻折面、泡沫底到最厚白沫的实色色板。</summary>
    private const string Shade = "#173553", Blue = "#20517B", Pool = "#347CA3", Fold = "#55ABC4",
        Pale = "#94D8DB", Milk = "#D0EDE4", White = "#FFF9E4";

    /// <summary>原版角色脚下的水面和能遮到脚边的低浪。</summary>
    private readonly PixelWorldCanvas ground, crest;

    /// <summary>实际行进方向、泡沫种子和当前画布中心。</summary>
    private FoamTidePath path;
    private readonly int seed;
    private Vector2 centre;
    private float height;

    /// <summary>水面、浮起的浪背、白沫顶部和下卷的前唇。</summary>
    /// <param name="heel">下方水面的后端。</param>
    /// <param name="toe">下方水面的前端。</param>
    /// <param name="back">浪背的像素点。</param>
    /// <param name="crown">白沫顶部的像素点。</param>
    /// <param name="lip">泡沫前唇的像素点。</param>
    private readonly struct Rib(Vector2 heel, Vector2 toe, Vector2 back, Vector2 crown, Vector2 lip)
    {
        /// <summary>下方水面的两端，使用地图坐标。</summary>
        internal readonly Vector2 Heel = heel, Toe = toe;
        /// <summary>浪背、白沫顶部和前唇，使用画布坐标。</summary>
        internal readonly Vector2 Back = back, Crown = crown, Lip = lip;
    }

    /// <summary>建立两张对齐原版像素的透明画层。</summary>
    /// <param name="root">同次施放的画层根。</param>
    /// <param name="path">画面共用的实际水路。</param>
    /// <param name="seed">每次施放的泡沫变化种子。</param>
    internal FoamTideDrawing(Transform root, FoamTidePath path, int seed)
    {
        this.path = path;
        this.seed = seed;
        ground = new PixelWorldCanvas(root, "沫汐 · 水脚", RenderSortingLayerNames.Objects_4, -104, Size, Size, Density);
        crest = new PixelWorldCanvas(root, "沫汐 · 厚沫", RenderSortingLayerNames.Objects_4, -62, Size, Size, Density);
    }

    /// <summary>用实际时点决定起浪、压岸、挡面回卷以及窄泡边的寿命。</summary>
    /// <param name="time">自开始以来的世界时间。</param>
    /// <param name="distance">真实浪头前沿走过的距离。</param>
    /// <param name="bankAt">真实压岸时点，尚未触岸时为负数。</param>
    /// <param name="stoppedAt">检测到实际停止的时点。</param>
    /// <param name="stop">实际停点或挡面点。</param>
    /// <param name="away">实际挡面朝向来路的方向。</param>
    internal void Draw(float time, float distance, float bankAt, float stoppedAt, Vector2 stop, Vector2 away,
        FoamTidePath route = null, float lift = 0f)
    {
        path = route ?? path;
        height = lift;
        Vector2 nose = path.At(distance);
        centre = new Vector2(Round(nose.x * Density), Round(nose.y * Density)) / Density;
        ground.Place(centre + Vector2.up * lift, false);
        crest.Place(centre + Vector2.up * lift, false);
        ground.Clear();
        crest.Clear();

        bool wet = bankAt < 0f;
        float build = SmoothStep(0f, 1f, time / FoamTideCast.Gather);
        float bankFold = wet ? 0f : SmoothStep(.42f, 1f, (time - bankAt) / FoamTideCast.Fold);
        float age = stoppedAt < 0f ? 0f : time - stoppedAt;
        float retire = SmoothStep(0f, 1f, age / FoamTideCast.Fade);
        float crush = Max(bankFold, SmoothStep(0f, 1f, age / .072f));
        Vector2 retreat = away == Vector2.zero ? -path.Forward : away;
        nose += retreat * (.34f * retire);
        if (build > .02f && retire < .83f)
            Roll(nose, time, build, crush, retire, wet, stop, away);

        if (age > 0f) BreakFoam(stop, retreat, away, wet, age);
        ground.Publish();
        crest.Publish();
    }

    /// <summary>沿横宽错时翻卷。暗蓝侧保持连贯，厚白前唇翻过暗面，压岸后缩成低矮泡边。</summary>
    /// <param name="nose">当前前缘或停止后实际回卷的位置。</param>
    /// <param name="time">推动浪面纹理的世界时间。</param>
    /// <param name="build">从短碎纹汇成厚浪的程度。</param>
    /// <param name="crush">碰岸或挡面后压低的程度。</param>
    /// <param name="retire">停下后缩回和断开的程度。</param>
    /// <param name="wet">还在浅水阶段时只能贴水作画。</param>
    /// <param name="stop">挡面上已确认的接触点。</param>
    /// <param name="away">已确认的挡面朝外方向。</param>
    private void Roll(Vector2 nose, float time, float build, float crush, float retire, bool wet,
        Vector2 stop, Vector2 away)
    {
        float width = Lerp(.17f, wet ? .49f : .55f, build) * (1f - .36f * retire);
        float depth = Lerp(.17f, Lerp(.70f, .33f, crush), build) * (1f - .55f * retire);
        float high = Lerp(.045f, Lerp(.39f, .055f, crush), build) * (1f - .50f * retire);
        float opacity = Lerp(.60f, 1f, build) * (1f - InverseLerp(.32f, .83f, retire));

        Rib CrossSection(float across)
        {
            float belly = 1f - across * across;
            float roll = Sin(time * 18f + across * 5.2f + seed * .07f);
            float near = depth * (.13f * across * across + .10f * roll * belly * (1f - crush));
            Vector2 toe = nose + path.Side * (across * width) - path.Forward * near;
            Vector2 heel = toe - path.Forward * (depth * Lerp(.12f, 1f, belly));
            float top = high * Lerp(.08f, 1f, belly) * (.89f + .11f * roll);
            Vector2 crown = toe - path.Forward * (depth * Lerp(.37f, .14f, crush));
            Vector2 curl = toe - path.Forward * (depth * (.02f + .055f * (1f - roll)));
            return new Rib(heel, toe, Pixel(Vector2.Lerp(heel, crown, .41f), top * .35f),
                Pixel(crown, top), Pixel(curl, top * Lerp(.56f, .15f, crush)));
        }

        Rib left = CrossSection(-1f);
        for (int slice = 1; slice <= Slices; slice++)
        {
            Rib right = CrossSection(2f * slice / Slices - 1f);
            Vector2 toe = (left.Toe + right.Toe) * .5f;
            if (Open(toe - path.Forward * .02f, wet, stop, away))
            {
                Vector2 leftHeel = Pixel(left.Heel), rightHeel = Pixel(right.Heel);
                Vector2 leftToe = Pixel(left.Toe), rightToe = Pixel(right.Toe);
                ground.Poly(Shade, opacity * .72f, leftHeel, rightHeel, rightToe, leftToe);
                crest.Poly(Blue, opacity, leftHeel, rightHeel, right.Back, left.Back);
                crest.Poly(slice % 3 == 1 ? Blue : Pool, opacity, left.Back, right.Back, right.Crown, left.Crown);
                crest.Poly(Shade, opacity, left.Crown, right.Crown, rightToe, leftToe);
                crest.Poly(Pale, opacity, left.Lip, right.Lip, rightToe, leftToe);

                bool loose = retire > .24f && PixelMotion.Noise(seed, slice) < retire * .83f;
                if (!loose)
                {
                    float thickness = .35f + .11f * Sin(slice * 2.7f + time * 18f);
                    Vector2 leftFoam = Vector2.Lerp(left.Crown, left.Back, thickness);
                    Vector2 rightFoam = Vector2.Lerp(right.Crown, right.Back, thickness);
                    crest.Poly(Milk, opacity, leftFoam, rightFoam, right.Lip, left.Lip);
                    crest.Poly(White, opacity, left.Crown, right.Crown, right.Lip, left.Lip);
                    if (slice % 3 == 1)
                        crest.Between(ArtTiles.Spume, left.Back, right.Crown, 4.9f*(1-retire), opacity);
                    if (slice % 3 == 2 && crush < .9f)
                        crest.Bar(Vector2.Lerp(left.Back, left.Crown, .28f),
                            Vector2.Lerp(right.Back, right.Crown, .52f), .55f, Fold, opacity);
                }
            }
            left = right;
        }
    }

    /// <summary>白沫沿回退方向和两侧错时裂开，挡面处沿真正的外向退回。</summary>
    /// <param name="point">实际触足、挡面或前缘的停点。</param>
    /// <param name="retreat">可见泡沫退回的平面方向。</param>
    /// <param name="away">挡面外向，普通收浪时为空。</param>
    /// <param name="wet">停浪发生时是否仍在浅水。</param>
    /// <param name="age">停止后经过的世界时间。</param>
    private void BreakFoam(Vector2 point, Vector2 retreat, Vector2 away, bool wet, float age)
    {
        Vector2 tangent = new(-retreat.y, retreat.x);
        for (int fleck = 0; fleck < 10; fleck++)
        {
            float random = PixelMotion.Noise(seed, fleck * 3);
            float delay = .032f * PixelMotion.Noise(seed, fleck * 3 + 1);
            float lifetime = Lerp(.105f, .22f, PixelMotion.Noise(seed, fleck * 3 + 2));
            float life = (age - delay) / lifetime;
            if (life <= 0f || life >= 1f) continue;

            float slide = 1f - (1f - life) * (1f - life);
            float across = (fleck / 9f - .5f) * Lerp(.79f, 1.07f, slide);
            Vector2 foot = point + tangent * across + retreat * (.035f + slide * Lerp(.18f, .41f, random));
            if (!Open(foot, wet, point, away)) continue;
            float lift = (away == Vector2.zero ? .18f : .32f) * random * 4f * life * (1f - life);
            Vector2 pixel = Pixel(foot, lift);
            float size = Lerp(1.75f, .58f, life);
            crest.Disc(pixel, size, Max(.53f, size * .61f), random > .26f ? Milk : Pale, 1f - life * .78f);
            if (life < .4f && random > .5f) crest.Box(pixel.x, pixel.y - 1f, 1f, 1f, White, 1f - life);
        }
    }

    /// <summary>不把水铺进墙、深水、许可外或挡面的远侧。</summary>
    /// <param name="foot">要作画的真实地面点。</param>
    /// <param name="wet">当前是否仍在浅水阶段。</param>
    /// <param name="stop">实际挡面上的点。</param>
    /// <param name="away">实际挡面外向。</param>
    private bool Open(Vector2 foot, bool wet, Vector2 stop, Vector2 away) =>
        height > 0f || (away == Vector2.zero || Vector2.Dot(foot - stop, away) >= -.005f) && path.CanDraw(foot, wet);

    /// <summary>把原版地面坐标和离地高度投到像素画布上。</summary>
    /// <param name="point">实际平面位置。</param>
    /// <param name="lift">这一部分显示在脚下地面以上的高度。</param>
    private Vector2 Pixel(Vector2 point, float lift = 0f) =>
        new(Size * .5f + (point.x - centre.x) * Density, Size * .5f - (point.y - centre.y + lift) * Density);

    /// <summary>随施放回收两张画层。</summary>
    public void Dispose()
    {
        ground.Dispose();
        crest.Dispose();
    }
}
