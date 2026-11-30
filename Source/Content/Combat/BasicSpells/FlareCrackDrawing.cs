using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>画贴地的暗红裂缝、露出的内壁和错时倒回缝里的低火舌。</summary>
internal sealed class FlareCrackDrawing : IDisposable
{
    /// <summary>与人物同看的整像素画布，中心仍是实际落点。</summary>
    private const int Size = 72, Density = 12, GrandSize = 480;
    private const string BackFlame = "#842c2d", FlameRed = "#be3e27", FlameOrange = "#ee7029",
        FlameGold = "#ffae43", FlameCore = "#ffdb86";

    /// <summary>每束火舌的根离缝中心的距离，高低与翻起时间各自取样。</summary>
    private static readonly float[] Roots = [-1.94f, -1.10f, -.38f, .54f, 1.55f];

    /// <summary>地面和火舌分开绘制，以原版人物隔开远近两侧。</summary>
    private readonly PixelWorldCanvas ground, rear, front;

    /// <summary>同一次施放内固定的裂口变化。</summary>
    private readonly int seed, size;
    private readonly SpellAppearance appearance;

    /// <summary>用相同场地坐标对齐三层。</summary>
    /// <param name="parent">施放所属的原版画布根。</param>
    /// <param name="centre">地面选点。</param>
    /// <param name="seed">给单次施放的稳定变化。</param>
    /// <param name="scale">裂缝实际截面的大小。</param>
    /// <param name="appearance">火壁成形的高度与用时。</param>
    internal FlareCrackDrawing(Transform parent, Vector2 centre, int seed, float scale, SpellAppearance appearance)
    {
        this.seed = seed;
        this.appearance = appearance;
        int size = appearance.NeedsScaleDrawing ? GrandSize : CeilToInt(Size + Mathf.Max(0f, scale - 1f) * 192f);
        ground = new PixelWorldCanvas(parent, "火裂 · 缝口", RenderSortingLayerNames.Objects_4, -109, size, size, Density);
        rear = new PixelWorldCanvas(parent, "火裂 · 远焰", RenderSortingLayerNames.Objects_4, -108, size, size, Density);
        front = new PixelWorldCanvas(parent, "火裂 · 近焰", RenderSortingLayerNames.EffectsTop_5, 1, size, size, Density);
        this.size = size;
        Place(centre);
    }

    internal void Place(Vector3 point)
    {
        Vector2 centre = (Vector2)point + Vector2.up * point.z;
        ground.Place(centre, false);
        rear.Place(centre, false);
        front.Place(centre, false);
    }

    /// <summary>先画当前裂缝内壁，再让火舌从实际端点以内翻出和落下。</summary>
    /// <param name="band">这一拍实际存在的细带。</param>
    /// <param name="warning">暗红裂缝的成形进度。</param>
    /// <param name="rise">整条裂缝翻开的进度。</param>
    /// <param name="after">实际伤害拍之后已经过的世界秒数。</param>
    internal void Draw(FlareCrackBand band, float warning, float rise, float after,
        float closing = FlareCrackCast.CloseTime, SpellAppearance? look = null)
    {
        ground.Clear();
        rear.Clear();
        front.Clear();
        var current = look ?? appearance;
        if (current.NeedsScaleDrawing)
            DrawGrand(band, warning, rise, after / closing, current);
        else if (after < closing)
        {
            DrawGround(band, warning, rise, after);
            if (rise > 0f)
                for (int index = 0; index < Roots.Length; index++)
                    DrawTongue(band, index, rise, after);
        }
        ground.Publish();
        rear.Publish();
        front.Publish();
    }

    /// <summary>以实际细带裁画地面，张口时露出暗壁和断续暖芯。</summary>
    /// <param name="band">这拍的真实细带及端点。</param>
    /// <param name="warning">暗缝的成形进度。</param>
    /// <param name="rise">翻开进度。</param>
    /// <param name="after">实际结算之后的经过时间。</param>
    private void DrawGround(FlareCrackBand band, float warning, float rise, float after)
    {
        float fade = InverseLerp(FlareCrackCast.CloseTime, .062f, after);
        float open = SmoothStep(0f, 1f, rise) * InverseLerp(.135f, .012f, after);
        float nearSide = band.Facing.y > .001f ? -1f : 1f;
        float extent = Lerp(.79f, 1f, InverseLerp(0f, .55f, warning));
        float bandWidth = Lerp(Lerp(.093f, .13f, warning) * Lerp(.5f, 1f, fade), .385f, open) *
            (band.Width / FlareCrackBand.HalfWidth);
        byte alpha = (byte)RoundToInt(255f * fade * Lerp(.81f, 1f, warning));
        ground.SpellInk(PixelSpellInk.FlareCrack, new Rect(0, 0, size, size),
                new Vector4(band.Axis.x, band.Axis.y, band.Facing.x, band.Facing.y),
                new Vector4(band.NegativeEnd * extent, band.PositiveEnd * extent, band.Width, bandWidth),
                new Vector4(nearSide * open, warning, alpha, seed));
    }

    /// <summary>给缝线留几个不齐的折点，时间变化时各折点留在原地。</summary>
    /// <param name="along">从落点沿裂缝量出的距离。</param>
    private float SeamAt(float along)
    {
        float step = along * 2.9f;
        int joint = FloorToInt(step);
        return Lerp(PixelMotion.Noise(seed, joint), PixelMotion.Noise(seed, joint + 1), step - joint) * .19f - .095f;
    }

    /// <summary>让单束火舌先拉出暗面与暖芯，随后弯折、变短并退回自己的缝口。</summary>
    /// <param name="band">约束火舌根脚的实际细带。</param>
    /// <param name="index">本次缝内的火舌序号。</param>
    /// <param name="rise">整条裂缝的翻开进度。</param>
    /// <param name="after">实际结算后的时间。</param>
    private void DrawTongue(FlareCrackBand band, int index, float rise, float after)
    {
        float root = Roots[index] * (band.Length / FlareCrackBand.HalfLength);
        float spread = Min(.42f, Min(root - band.NegativeEnd, band.PositiveEnd - root));
        if (spread < .105f) return;

        float timing = PixelMotion.Noise(seed, 20 + index);
        float shape = PixelMotion.Noise(seed, 31 + index);
        float up = SmoothStep(0f, 1f, InverseLerp(.13f + .35f * timing, .78f + .20f * timing, rise));
        float fall = SmoothStep(0f, 1f, InverseLerp(.014f + .04f * timing, .124f + .034f * timing, after));
        float height = up * Lerp(.58f, 1.04f, shape) * (.35f + .65f * spread / .42f) * (1f - .94f * fall);
        if (height < .085f) return;

        float side = index % 2 == 0 ? 1f : -1f;
        bool near = side * band.Facing.y < 0f;
        PixelWorldCanvas canvas = near ? front : rear;
        float alpha = InverseLerp(1f, .59f, fall);
        float roll = (shape > .5f ? 1f : -1f) * Lerp(.24f, .67f, fall);
        float lean = Lerp(.23f, .37f, shape) * up;
        float seam = SeamAt(root) * .38f;
        Vector2 Point(float along, float across, float level)
        {
            float distance = root + spread * Clamp(along + roll * level * level, -1f, 1f);
            float lip = seam + side * (across + lean * level * level) * (1f - .9f * fall);
            Vector2 offset = band.Axis * distance + band.Facing * lip;
            return new Vector2(size * .5f + offset.x * Density,
                size * .5f - (offset.y + height * level * .88f) * Density);
        }

        canvas.Poly(BackFlame, alpha, Point(-1f, .18f, 0f), Point(-.71f, .15f, .32f),
            Point(-.50f, .04f, .53f), Point(-.31f, .09f, .25f), Point(-.14f, .04f, .72f),
            Point(.16f, -.06f, 1f), Point(.12f, .12f, .74f), Point(.45f, .16f, .45f),
            Point(.86f, .14f, .21f), Point(1f, .16f, 0f));
        canvas.Poly(fall > .54f ? FlameRed : FlameOrange, alpha, Point(-.82f, .22f, .02f),
            Point(-.54f, .14f, .40f), Point(-.29f, .16f, .22f), Point(-.04f, .09f, .66f),
            Point(.15f, -.02f, .94f), Point(.10f, .10f, .61f), Point(.49f, .19f, .30f), Point(.79f, .19f, .04f));
        if (fall < .67f)
            canvas.Poly(fall < .27f ? FlameGold : FlameOrange, alpha, Point(-.58f, .22f, .05f),
                Point(-.29f, .18f, .17f), Point(.04f, .10f, .55f), Point(.26f, .17f, .27f), Point(.56f, .18f, .06f));
        if (near && up > .75f && fall < .26f)
            canvas.Poly(FlameCore, alpha, Point(-.26f, .20f, .07f), Point(.02f, .13f, .34f),
                Point(.29f, .19f, .08f));
    }

    /// <summary>地缝先从中线伸向两端，再逐段掀起锯口火幕，最后由外向内伏回火床。</summary>
    /// <param name="band">经过实际遮挡裁切的裂口。</param>
    /// <param name="warning">地面预警的生长进度。</param>
    /// <param name="rise">火幕抬升的进度。</param>
    /// <param name="close">结算以后地缝闭合的进度。</param>
    private void DrawGrand(FlareCrackBand band, float warning, float rise, float close, SpellAppearance current)
    {
        Vector2 Point(float along, float lip, float height)
        {
            Vector2 world = band.Axis * along + band.Facing * lip;
            return new Vector2(size * .5f + world.x * Density,
                size * .5f - (world.y + height) * Density);
        }

        float extension = Lerp(.14f, 1f, warning);
        float seamWidth = band.Width * Lerp(.38f, 1f, rise) * (1f - .85f * close);
        float ceiling = current.At(rise, 1f);
        int count = CeilToInt(band.Length / 1.1f);
        for (int side = -1; side <= 1; side += 2)
        for (int index = 0; index < count; index++)
        {
            float end = (side < 0 ? -band.NegativeEnd : band.PositiveEnd) * extension;
            float first = index * 1.1f;
            float last = Min(end, first + 1.1f);
            if (last - first < .07f) break;

            float start = side * first, tip = side * last, middle = Lerp(start, tip, .52f);
            float fold = PixelMotion.Noise(seed, index * 2 + (side > 0 ? 19 : 20));
            float lip = seamWidth * Lerp(.7f, 1f, fold);
            float alpha = InverseLerp(1f, .22f, close);
            ground.Poly("#43202a", alpha, Point(start, -seamWidth, 0), Point(middle, -lip, 0),
                Point(tip, -seamWidth, 0), Point(tip, seamWidth, 0), Point(middle, lip, 0), Point(start, seamWidth, 0));
            ground.Poly(FlameRed, alpha, Point(start, 0, 0), Point(middle, -lip * .45f, 0),
                Point(tip, 0, 0), Point(middle, lip * .68f, 0));

            // 每段火床露出两块断口。亮芯留在原地，最后随裂口收窄熄灭。
            float notch = Lerp(start, tip, .23f);
            ground.Poly(FlameOrange, alpha * Lerp(.42f, .94f, rise), Point(start, 0, 0),
                Point(notch, -lip * .74f, 0), Point(middle, -lip * .17f, 0),
                Point(tip, lip * .12f, 0), Point(middle, lip * .3f, 0), Point(notch, -lip * .38f, 0));
            ground.Poly(BackFlame, alpha, Point(notch, lip * .11f, 0), Point(middle, lip * .81f, 0),
                Point(tip, lip * .48f, 0), Point(middle, lip * .98f, 0));

            float distance = first / band.Length;
            float up = SmoothStep(0f, 1f, InverseLerp(.12f + .52f * distance, 1f, rise));
            float down = SmoothStep(0f, 1f, InverseLerp(.13f + .28f * (1f - distance), .94f, close));
            float summit = ceiling * Lerp(.48f, .87f, fold) * up * (1f - down);
            if (summit < .1f) continue;

            // 暗背火立在后壁，厚亮的前壁向前卷出，顶面从两层火唇之间露出来。
            float shoulder = Lerp(start, tip, .24f), crown = Lerp(start, tip, .68f);
            float back = -lip * .92f, face = lip * .84f;
            float curl = lip * Lerp(.3f, .95f, fold) * (1f - down);
            Vector2 backShoulder = Point(shoulder, back, summit * .78f);
            Vector2 backCrown = Point(crown, back, summit);
            Vector2 frontShoulder = Point(shoulder, face + curl, summit * .59f);
            Vector2 frontCrown = Point(crown, face + curl, summit * .86f);
            rear.Poly(BackFlame, alpha, Point(start, back, 0), backShoulder,
                Point(middle, back, summit * .63f), backCrown, Point(tip, back, summit * .46f),
                Point(tip, back, 0));
            front.Poly(FlameRed, alpha, backShoulder, Point(middle, back, summit * .63f), backCrown,
                frontCrown, Point(middle, face, summit * .43f), frontShoulder);
            front.Poly(FlameOrange, alpha, Point(start, face, 0), frontShoulder,
                Point(middle, face, summit * .43f), frontCrown, Point(tip, face, summit * .29f),
                Point(tip, face, 0));
            front.Poly(FlameGold, alpha, Point(shoulder, face, 0), Point(middle, face, summit * .24f),
                Point(crown, face + curl * .7f, summit * .68f), Point(Lerp(crown, tip, .48f), face, summit * .28f),
                Point(tip, face, 0));
            front.Poly(FlameCore, alpha, Point(middle, face, 0),
                Point(crown, face + curl * .45f, summit * .39f), Point(Lerp(crown, tip, .52f), face, 0));
        }
    }

    /// <summary>随本次伤害拍回收地面和两层火舌。</summary>
    public void Dispose()
    {
        ground.Dispose();
        rear.Dispose();
        front.Dispose();
    }
}
