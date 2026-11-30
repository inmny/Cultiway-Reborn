using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.RebuffTideCast;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>一片厚矮的水先压扁再散开，浅色翻沫从真实触点出发。</summary>
internal sealed class RebuffTideDrawing : IDisposable
{
    /// <summary>与原版人物接近的像素密度，画布容下角色前方的短浪及泡沫。</summary>
    private const int Density = 10;
    private readonly int pixels;

    /// <summary>真实横向宽度和巨相浪冠的生长设置。</summary>
    private readonly float halfWidth;
    private readonly SpellAppearance appearance;

    /// <summary>水底留在人物脚下，只有低矮的压浪和触身水花盖到人物前。</summary>
    private readonly PixelWorldCanvas ground, lip;

    /// <summary>从施术者脚底量起的世界方向、画布中心和稳定种子。</summary>
    private Vector2 origin, forward, side, centre;
    private readonly float size;
    private readonly int seed;

    /// <summary>蓄起与压下共用的外缘，以及每次重画时重用的水面轮廓。</summary>
    private readonly float[] fronts;
    private readonly Vector2[] outline = new Vector2[2 * Lanes];

    /// <summary>每个实际脚点只翻白一次，跟着实测停点拉出短泡沫。</summary>
    private readonly List<(Vector2 Start, Vector2 Stop, int Seed)> touches = new();

    /// <summary>把贴地水面和浪唇放在同一组世界像素上。</summary>
    /// <param name="parent">本次施放的世界画布根。</param>
    /// <param name="origin">施放开始时的真实脚点。</param>
    /// <param name="forward">压浪方向。</param>
    /// <param name="side">浪面的横向。</param>
    /// <param name="fronts">各道浪实际能到的外缘。</param>
    /// <param name="seed">本次施放的固定种子。</param>
    /// <param name="size">贴地波及范围的真实倍率。</param>
    /// <param name="appearance">浪冠翻卷的高度和生长时间。</param>
    internal RebuffTideDrawing(Transform parent, Vector2 origin, Vector2 forward, Vector2 side, float[] fronts, int seed,
        float size, SpellAppearance appearance)
    {
        this.size = size;
        this.fronts = fronts;
        this.seed = seed;
        this.appearance = appearance;
        halfWidth = HalfWidth * size;
        pixels = appearance.Target > 1f ? 496 : CeilToInt(76f * size);
        ground = new PixelWorldCanvas(parent, "斥潮 · 厚水", RenderSortingLayerNames.Objects_4, -95, pixels, pixels, Density);
        lip = new PixelWorldCanvas(parent, "斥潮 · 压浪", RenderSortingLayerNames.EffectsTop_5, 1, pixels, pixels, Density);
        Place(origin, forward, side);
    }

    internal void Place(Vector2 origin, Vector2 forward, Vector2 side)
    {
        this.origin = origin;
        this.forward = forward;
        this.side = side;
        Vector2 middle = origin + forward * (1.35f * size);
        centre = new Vector2(Round(middle.x * Density), Round(middle.y * Density)) / Density;
        ground.Place(centre, false);
        lip.Place(centre, false);
    }

    /// <summary>确认水确实碰到人的那一拍，在脚下固定翻沫。</summary>
    /// <param name="point">真正触到的脚点。</param>
    /// <param name="actorId">接触人物编号，用来错开泡沫。</param>
    internal int Touch(Vector2 point, long actorId)
    {
        touches.Add((point, point, unchecked(seed * 397 ^ (int)actorId)));
        return touches.Count - 1;
    }

    /// <summary>收尾读取真正停点，以此限制被挤开的泡沫。</summary>
    /// <param name="mark">先前登记的接触顺序。</param>
    /// <param name="point">共用受力结束后的脚点。</param>
    internal void Stop(int mark, Vector2 point)
    {
        var touch = touches[mark];
        touches[mark] = (touch.Start, point, touch.Seed);
    }

    /// <summary>先铺宽面，再落下矮浪唇，最后留下几颗断开的泡沫。</summary>
    /// <param name="load">蓄水已完成的比例。</param>
    /// <param name="after">压浪后经过的世界秒数，负值表示蓄水。</param>
    /// <param name="elapsed">用于驱动浪冠成长的世界时间。</param>
    internal void Draw(float load, float after, float elapsed)
    {
        ground.Clear();
        lip.Clear();

        float pressure = after < 0f ? 0f : InverseLerp(0f, .14f, after);
        float spread = SmoothStep(.35f, 1f, load);
        float nose = SmoothStep(.22f, .77f, load);
        float opacity = SmoothStep(.20f, .93f, load);
        if (after >= 0f)
        {
            nose = 1f;
            opacity = SmoothStep(.98f, 0f, InverseLerp(.025f, .29f, after));
        }

        float heel = SmoothStep(0f, .60f, pressure);
        float clock = after < 0f ? load * .20f : .20f + after;
        if (appearance.Target > 1f && after < 0f)
        {
            float gather = SmoothStep(0f, 1f, load);
            float pooling = Sqrt(gather);
            Ribbon(ground, Lerp(.22f, 1f, pooling), 0f, Lerp(.08f, 1f, pooling), 0f,
                clock, "#174455", pooling * .94f, footprint: true);
            Ribbon(ground, Lerp(.17f, .8f, pooling), 0f, Lerp(.05f, .68f, pooling), 0f,
                clock, "#54a2a9", pooling * .93f);
        }
        if (opacity > 0f)
        {
            Ribbon(ground, spread, heel, nose, 0f, clock, "#204b61", opacity, footprint: after >= 0f);
            Ribbon(ground, spread, Lerp(heel, nose, .16f), Lerp(heel, nose, .94f), 0f, clock, "#38798c", opacity);
            Ribbon(ground, spread, Lerp(heel, nose, .40f), Lerp(heel, nose, .68f), 0f, clock, "#59a7ad", opacity * .85f);
            float lift = after < 0f ? SmoothStep(.025f, .25f, load) : Lerp(.21f, .027f, pressure);
            Ribbon(lip, spread, Lerp(heel, nose, .70f), nose, lift, clock, "#3f8da3", opacity);
            Ribbon(lip, spread, Lerp(heel, nose, .76f), Lerp(heel, nose, .90f), lift * 1.15f,
                clock, "#73bdc3", opacity * .96f);
            if (appearance.Target > 1f)
                DrawBreaker(spread, heel, nose, load, after, elapsed, clock);
        }

        if (after >= 0f)
        {
            if (appearance.Target > 1f) DrawWhitewater(after);
            DrawBubbles(after);
        }
        ground.Publish();
        lip.Publish();
    }

    /// <summary>厚水在挡点前翻成深水墙，断续亮棱卷过暗面，压落后逐道贴回地表。</summary>
    /// <param name="spread">当前展开的横向比例。</param>
    /// <param name="heel">水墙向前收起的尾缘。</param>
    /// <param name="nose">水墙在当前前缘内的位置。</param>
    /// <param name="load">起手进度。</param>
    /// <param name="after">压浪后经过的秒数，负值表示仍在起势。</param>
    /// <param name="elapsed">长成巨相已用的世界时间。</param>
    /// <param name="clock">带动局部褶皱流动的时钟。</param>
    private void DrawBreaker(float spread, float heel, float nose, float load, float after, float elapsed, float clock)
    {
        float crest = Clamp((appearance.At(elapsed, appearance.Seconds) - 1f) * 2.6f, 0f, 11.5f);
        float rise = after < 0f ? SmoothStep(0f, 1f, load) :
            1f - SmoothStep(0f, 1f, InverseLerp(.025f, .26f, after));
        if (crest * rise < .1f) return;
        float crown = crest * rise;
        float bend = after < 0f ? Lerp(.49f, .85f, load) : Lerp(.85f, .98f, 1f - rise);
        float body = Lerp(heel, nose, bend);
        BreakerFace(spread, heel, body, crown, clock, 0f, 1f, "#113c53", .98f);
        BreakerFace(spread, heel, body, crown, clock, .19f, .90f, "#24687f", .98f);
        BreakerFace(spread, heel, body, crown, clock, .48f, .94f, "#3f9eae", .96f);
        BreakerFace(spread, heel, body, crown, clock, .78f, .99f, "#81c9cd", .97f);
        for (int index = 1; index < Lanes; index += 2)
        {
            float shape = Lerp(-1f, 1f, index / (Lanes - 1f));
            float lane = shape * spread;
            float front = Front(lane);
            float height = BreakerHeight(shape, front, crown, clock);
            if (height < .15f) continue;
            float ridge = Lerp(Near, front, body);
            float grain = PixelMotion.Noise(seed, index + 50);
            float tip = Min(front, ridge + .18f + .32f * grain);
            lip.Poly("#e8f9f1", .96f, BreakerPoint(lane - .048f, ridge, height * .95f),
                BreakerPoint(lane, ridge, height), BreakerPoint(lane + .057f, tip, height * .83f),
                BreakerPoint(lane + .035f, tip, height * .67f));
            lip.Bar(BreakerPoint(lane + .026f, ridge, height * .69f),
                BreakerPoint(lane + .052f, tip, height * .36f), 2.1f, "#a4dcde", .9f);
        }
    }

    /// <summary>把一道高低不同的水层接回同一片地面。越高的卷头越向两边翻开。</summary>
    /// <param name="spread">贴地浪宽已展开的比例。</param>
    /// <param name="heel">水墙根部沿地面的相对距离。</param>
    /// <param name="body">卷头沿地面的相对距离。</param>
    /// <param name="crown">此时最高的水墙高度。</param>
    /// <param name="clock">浪脊错时起落的时钟。</param>
    /// <param name="low">这块水层的下边在水墙中的高度比例。</param>
    /// <param name="high">这块水层的上边在水墙中的高度比例。</param>
    /// <param name="color">水层的颜色。</param>
    /// <param name="alpha">水层的可见程度。</param>
    private void BreakerFace(float spread, float heel, float body, float crown, float clock,
        float low, float high, string color, float alpha)
    {
        for (int index = 0; index < Lanes; index++)
        {
            float shape = Lerp(-1f, 1f, index / (Lanes - 1f));
            float lane = shape * spread;
            float front = Front(lane);
            float height = BreakerHeight(shape, front, crown, clock);
            float foot = Lerp(Near, front, Lerp(heel, body, .30f));
            float head = Lerp(Near, front, body);
            float swell = 1f + .08f * Sin(shape * 17f - clock * 24f);
            outline[index] = BreakerPoint(lane, Lerp(foot, head, high), height * high);
            outline[outline.Length - 1 - index] = BreakerPoint(lane,
                Lerp(foot, head, low), height * low * swell);
        }
        lip.Poly(color, alpha, outline);
    }

    /// <summary>抬高的水被撑向两边，水墙根部始终保持在真实浪道内。</summary>
    /// <param name="lane">当前横向位置。</param>
    /// <param name="depth">水层离施术者的纵深。</param>
    /// <param name="height">水层离地的高度。</param>
    private Vector2 BreakerPoint(float lane, float depth, float height)
    {
        // 涌起的水沿浪壁两肩翻开。越近地面越窄，脚下仍与实际推区对齐。
        float flare = height * lane;
        Vector2 shoulder = side * .70f + Vector2.right * (.83f * (side.x < 0f ? -1f : 1f));
        return Pixel(origin + forward * depth + side * (lane * halfWidth) + shoulder * flare, height);
    }

    /// <summary>压落后白水从挡点前倒卷回去，逐条断成低矮的余沫。</summary>
    /// <param name="after">真实压浪后经过的世界秒数。</param>
    private void DrawWhitewater(float after)
    {
        float wash = InverseLerp(.015f, .21f, after);
        float foam = InverseLerp(0f, .045f, after) * (1f - wash);
        if (foam > 0f)
            Ribbon(ground, 1f, Lerp(.68f, .19f, wash), Lerp(1f, .62f, wash), 0f,
                after + .2f, "#b9e9db", foam * .94f);
        for (int index = 0; index < Lanes; index++)
        {
            float lane = Lerp(-.94f, .94f, index / (Lanes - 1f));
            float front = Front(lane);
            float grit = PixelMotion.Noise(seed, 104 + index);
            float melt = InverseLerp(.04f + grit * .06f, .29f + grit * .09f, after);
            if (front - Near < .2f || melt >= 1f) continue;
            float nose = Lerp(front, Near, melt * (.50f + grit * .27f));
            float tail = Max(Near, nose - Lerp(1.18f, .18f, melt));
            float width = Lerp(.062f, .017f, melt);
            float fade = (1f - melt) * InverseLerp(.005f, .045f, after);
            ground.Poly(index % 3 == 0 ? "#e0f8ed" : "#8fc9cb", fade,
                Point(lane - width, tail, 0f), Point(lane - width, nose, 0f),
                Point(lane + width, nose, 0f), Point(lane + .02f, tail, 0f));
        }
    }

    /// <summary>卷头错时隆起，碰到挡点的部分按已经走过的距离缩矮。</summary>
    /// <param name="shape">横向位置。</param>
    /// <param name="front">真实外缘。</param>
    /// <param name="crown">目标浪冠高度。</param>
    /// <param name="clock">波峰沿横边游走的时钟。</param>
    private static float BreakerHeight(float shape, float front, float crown, float clock) =>
        crown * Clamp01((front - Near) / 1.7f) * (1f - .48f * Pow(Abs(shape), 6f)) *
        (.80f + .14f * Sin(shape * 10f - clock * 16f) + .06f * Sin(shape * 23f + clock * 7f));

    /// <summary>按各道浪的实际边缘变形，近处较厚，前沿压低，底边留在脚下。</summary>
    /// <param name="canvas">贴地或翻卷画层。</param>
    /// <param name="width">已经展开的横向比例。</param>
    /// <param name="back">这一层尾缘在有效长度中的比例。</param>
    /// <param name="nose">这一层前缘在有效长度中的比例。</param>
    /// <param name="lift">水面当前隆起的高度。</param>
    /// <param name="clock">用来连续改变厚薄的世界时间。</param>
    /// <param name="color">当前水层的颜色。</param>
    /// <param name="opacity">这一层的可见程度。</param>
    /// <param name="footprint">是否铺满当前真实的贴地范围。</param>
    private void Ribbon(PixelWorldCanvas canvas, float width, float back, float nose, float lift, float clock,
        string color, float opacity, bool footprint = false)
    {
        for (int index = 0; index < Lanes; index++)
        {
            float shape = Lerp(-1f, 1f, index / (Lanes - 1f));
            float lane = shape * width;
            float front = Front(lane);
            float fold = .50f + .28f * Sin(shape * 8f - clock * 14f) + .15f * Sin(shape * 19f + clock * 9f);
            float taper = 1f - SmoothStep(0f, .62f, Pow(Abs(shape), 5f));
            float bottom = footprint ? back : Lerp(back, nose, (1f - taper) * .67f + .077f * fold);
            float top = footprint ? nose : Lerp(nose, bottom, (1f - taper) * .41f);
            float height = lift * taper * (.50f + .50f * fold) * Clamp01((front - Near) * 4f);
            outline[index] = Point(lane, Lerp(Near, front, top), height * .22f);
            outline[outline.Length - 1 - index] = Point(lane, Lerp(Near, front, bottom), height);
        }
        canvas.Poly(color, opacity, outline);
    }

    /// <summary>浅色只从真实接触处翻出，尾端沿已经走过的路径散成小泡。</summary>
    /// <param name="after">离压浪那一拍的实际世界秒数。</param>
    private void DrawBubbles(float after)
    {
        float flash = 1f - SmoothStep(0f, 1f, InverseLerp(.045f, .13f, after));
        foreach (var touch in touches)
        {
            if (flash > 0f)
            {
                float drop = SmoothStep(.21f, .015f, InverseLerp(0f, .10f, after));
                Vector2 where = touch.Start + (touch.Stop - touch.Start) * .12f;
                lip.Poly("#80c8cc", flash, Pixel(where - side * .26f),
                    Pixel(where - side * .13f - forward * .12f, drop),
                    Pixel(where + side * .12f - forward * .07f, drop * .84f),
                    Pixel(where + side * .25f), Pixel(where + forward * .08f));
                lip.Poly("#d4f5ec", flash, Pixel(where - side * .18f, .014f),
                    Pixel(where - side * .10f - forward * .11f, drop),
                    Pixel(where + side * .12f - forward * .07f, drop * .84f), Pixel(where + side * .10f));
            }

            for (int index = 0; index < 3; index++)
            {
                float grain = PixelMotion.Noise(touch.Seed, index);
                float life = InverseLerp(.045f + index * .023f, .24f + .09f * grain, after);
                if (life <= 0f || life >= 1f) continue;
                Vector2 point = Vector2.Lerp(touch.Start, touch.Stop, life * (.48f + .50f * grain)) +
                    side * ((index - 1) * (.055f + .07f * life));
                ground.Disc(Pixel(point), 1.06f + .46f * grain, 1.06f, "#aad8d6", 1f - life);
            }
        }

        for (int index = 0; index < 6; index++)
        {
            float grain = PixelMotion.Noise(seed, 34 + index);
            float lane = Lerp(-.87f, .87f, (index + grain * .9f) / 6f);
            float front = Front(lane);
            float life = InverseLerp(.085f + grain * .05f, .27f + grain * .12f, after);
            if (front - Near < .13f || life <= 0f || life >= 1f) continue;
            ground.Disc(Point(lane, Lerp(Near, front, Lerp(.67f, .95f, life)), 0f),
                1.1f + .45f * grain, 1.08f, "#85bec0", (1f - life) * .8f);
        }
    }

    /// <summary>从有挡点记录的相邻两道浪取当前前缘。</summary>
    /// <param name="lane">从左到右的横向比例。</param>
    private float Front(float lane)
    {
        float sample = (lane + 1f) * .5f * (Lanes - 1);
        int left = Min(Lanes - 2, FloorToInt(sample));
        return Lerp(fronts[left], fronts[left + 1], sample - left);
    }

    /// <summary>把沿浪方向的坐标放到实际地面上。</summary>
    /// <param name="lane">横向比例。</param>
    /// <param name="depth">沿压浪方向走过的距离。</param>
    /// <param name="height">只影响画面投影的水面高度。</param>
    private Vector2 Point(float lane, float depth, float height) =>
        Pixel(origin + forward * depth + side * (lane * halfWidth), height);

    /// <summary>把世界位置与高度换成同一画布上的像素。</summary>
    /// <param name="point">地面坐标。</param>
    /// <param name="height">向画面上方偏移的水面高度。</param>
    private Vector2 Pixel(Vector2 point, float height = 0f)
    {
        Vector2 offset = point - centre;
        return new Vector2(pixels * .5f + Density * offset.x, pixels * .5f - Density * (offset.y + height));
    }

    /// <summary>施放结束及换世界时归还两层原版画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        lip.Dispose();
    }
}
