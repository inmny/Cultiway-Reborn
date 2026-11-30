using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Content.Combat.BasicSpells.WaterSurgeCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>沿真实波前画出受光水面、翻落的浪唇和贴地散开的余水。</summary>
internal sealed class WaterSurgeDrawing : IDisposable
{
    /// <summary>每格十个像素，画布只跟踪浪头周围的小块画面。</summary>
    private const int Density = 10, Samples = 33;
    /// <summary>巨浪的放大上限和远处浪脚与真实冲线的平面差。</summary>
    private const float MaximumVolume = 18f, SpillWidth = 14f;

    /// <summary>命中翻出的泡沫会在这一段世界时间内落回地面。</summary>
    private const float SplashLife = .17f;

    /// <summary>独立的地面、离地画层，以及重用的水面轮廓。</summary>
    private readonly PixelWorldCanvas ground, crest;
    private readonly Vector2[] outline = new Vector2[Samples * 2];
    private readonly List<(Vector2 Point, float Height, float Lane, float At)> splashes = new();

    /// <summary>固定的出手基准和实例种子。</summary>
    private Vector2 origin, direction, side;
    private readonly int seed;
    /// <summary>实际横扫半宽、可容纳整道浪的画布边长和本次外观增长。</summary>
    private float halfWidth;
    private readonly int canvasSide;
    private readonly SpellAppearance appearance;
    private readonly bool grand;

    /// <summary>随浪头移动的像素画布中心，吸附到世界像素网格。</summary>
    private Vector2 centre;
    private float baseHeight, crestScale = 1f;

    /// <summary>将浅水放在脚下，只把卷起的水和碎沫放在人物前层。</summary>
    /// <param name="parent">本世界的画层根。</param>
    /// <param name="origin">施放开始的地面位置。</param>
    /// <param name="direction">实际波前推进方向。</param>
    /// <param name="side">垂直于推进的横向。</param>
    /// <param name="seed">本次施放固定的碎沫种子。</param>
    /// <param name="halfWidth">这一份真实扫掠范围的半宽。</param>
    /// <param name="appearance">高处浪卷和后方余水的变化。</param>
    internal WaterSurgeDrawing(Transform parent, Vector2 origin, Vector2 direction, Vector2 side, int seed,
        float halfWidth, SpellAppearance appearance)
    {
        this.origin = origin;
        this.direction = direction;
        this.side = side;
        this.seed = seed;
        this.halfWidth = halfWidth;
        this.appearance = appearance;
        grand = appearance.Target >= 6f;
        canvasSide = grand ? 520 : appearance.Target > 1f || halfWidth > HalfWidth ? 284 : 116;
        ground = new PixelWorldCanvas(parent, "涌潮 · 贴地水层", RenderSortingLayerNames.Objects_4, -95,
            canvasSide, canvasSide, Density);
        crest = new PixelWorldCanvas(parent, "涌潮 · 翻卷浪唇", RenderSortingLayerNames.EffectsTop_5, 1,
            canvasSide, canvasSide, Density);
        crest.Publish();
    }

    /// <summary>用实际波前的位置和方向重定位旧画稿，保留后方余水的相对形状。</summary>
    internal void Follow(Vector3 front, Vector2 forward, float depth, float width, float heightScale)
    {
        direction = forward;
        side = new Vector2(-forward.y, forward.x);
        origin = (Vector2)front - forward * depth;
        halfWidth = width;
        baseHeight = front.z;
        crestScale = heightScale;
    }

    /// <summary>蓄势时只画近脚的浅水沿，两侧向前汇聚。</summary>
    /// <param name="progress">蓄势已经完成的比例。</param>
    internal void Prepare(float progress)
    {
        BeginFrame(0f);
        if (grand)
        {
            float draft = SmoothStep(0f, 1f, progress);
            float span = Lerp(1f, SpillWidth * .45f, draft);
            DrawSpillBand(1.7f, span, 0f, 2.8f, 0f, "#153444", draft * .73f);
            DrawSpillBand(1.8f, span, .12f, .48f, 0f, "#9edbd6", draft * .76f);
        }
        float reach = Lerp(.72f, .32f, progress);
        float width = Lerp(1f, .76f, progress);
        Ribbon(reach, width, 0f, .48f, 0f, "#21455b", .52f * progress);
        Ribbon(reach, width, .03f, .15f, 0f, "#589da8", .76f * progress);
        ground.Publish();
    }

    /// <summary>把这次水花固定在碰到敌人的地方。</summary>
    /// <param name="point">真实接触位置。</param>
    /// <param name="height">真实接触高度。</param>
    /// <param name="lane">在浪头横向上的位置。</param>
    /// <param name="time">接触发生的世界时刻相对施放起点的秒数。</param>
    internal void Splash(Vector2 point, float height, float lane, float time) =>
        splashes.Add((point, height, lane, time));

    /// <summary>先铺浅水和迎面反光，再画各段翻下的浪唇，最后叠上脱落或触敌的水花。</summary>
    /// <param name="time">施放经过的世界秒数。</param>
    /// <param name="front">这一帧真实波前推进距离。</param>
    internal void Draw(float time, float front)
    {
        BeginFrame(front);
        float clock = time - Windup;
        float travel = Clamp01(clock / Travel);
        float retreat = InverseLerp(Travel, Travel + Recovery, clock);
        float rise = SmoothStep(.18f, 1f, InverseLerp(0f, 1.18f, front));
        float water = rise * SmoothStep(1f, 0f, retreat);
        float back = retreat * .56f;
        float width = Spread(front);
        // 由涨幅控制高处翻浪和后方余水，脚下的接触线仍由真实波前给出。
        float volume = appearance.Target > 1f ? Clamp(appearance.At(clock, appearance.Seconds), 1f, MaximumVolume) : 1f;

        if (grand) DrawFloodwall(front, clock, travel, retreat, volume);
        Ribbon(front, width, back + .04f, back + Lerp(2.12f, 1.26f, retreat) * Sqrt(volume), clock, "#64b7bf", water * .47f);
        Ribbon(front, width, back + .02f, back + 1.06f * Sqrt(volume), clock, "#408da3", water * Lerp(.73f, .28f, retreat));
        Ribbon(front, width, back, back + ContactDepth, clock, "#23546c", water * Lerp(.93f, .19f, retreat));
        Ribbon(front, width, back, back + .25f, clock, "#56aebd", water * Lerp(.96f, .46f, retreat));
        DrawWake(front, width, back, clock, water, volume);
        if (!grand) DrawCrest(front, width, back, clock, travel, retreat, rise, water, Min(12f, volume));
        DrawFoam(clock);
        DrawSplashes(time);
        ground.Publish();
        crest.Publish();
    }

    /// <summary>把远景巨浪画成连贯的深色水墙。厚水向前压，高处卷边分节先后折下，底部铺开后沿原路退去。</summary>
    /// <param name="front">真实波前走过的距离。</param>
    /// <param name="clock">释放后经过的世界秒数。</param>
    /// <param name="travel">推进的比例。</param>
    /// <param name="retreat">退水的比例。</param>
    /// <param name="volume">当前浪体的体量。</param>
    private void DrawFloodwall(float front, float clock, float travel, float retreat, float volume)
    {
        float expansion = SmoothStep(0f, 1f, InverseLerp(0f, .43f, travel));
        float span = Lerp(halfWidth, SpillWidth * Sqrt(volume / MaximumVolume), expansion) *
                     Lerp(1f, .61f, retreat);
        float fade = 1f - SmoothStep(0f, 1f, retreat);
        float wash = (2.4f + volume * .47f) * fade;
        float drawBack = retreat * 2.1f;
        DrawSpillBand(front, span, drawBack, drawBack + wash, clock, "#185068", fade * .83f);
        DrawSpillBand(front, span * .91f, drawBack + .35f, drawBack + wash * .65f, clock, "#3b9ca9", fade * .78f);
        DrawSpillBand(front, span, drawBack, drawBack + .46f * fade, clock, "#82d5c9", fade * .78f);

        const int segments = 19;
        for (int segment = 0; segment < segments; segment++)
        {
            float left = Lerp(-1f, 1f, segment / (float)segments);
            float right = Lerp(-1f, 1f, (segment + 1f) / segments);
            float middle = (left + right) * .5f;
            float grain = PixelMotion.Noise(seed, 381 + segment);
            float grainNext = PixelMotion.Noise(seed, 382 + segment);
            float turn = SmoothStep(0f, 1f, InverseLerp(.30f + grain * .19f, .90f, travel));
            float standing = 1f - SmoothStep(0f, 1f, InverseLerp(0f, .77f, retreat));
            float height = volume * .68f * expansion * standing * Lerp(1f, .34f, Abs(middle) * Abs(middle));
            float shoulder = drawBack + Lerp(2.8f, .86f, turn) * expansion;
            float lip = drawBack + Lerp(1.85f, .16f, turn);
            Vector2 baseA = SpillPixel(front, left, span, drawBack, 0f, clock);
            Vector2 baseB = SpillPixel(front, right, span, drawBack, 0f, clock);
            Vector2 topA = SpillPixel(front, left, span, shoulder, height * Lerp(.80f, 1.04f, grain), clock);
            Vector2 topB = SpillPixel(front, right, span, shoulder, height * Lerp(.80f, 1.04f, grainNext), clock);
            Vector2 bend = SpillPixel(front, middle, span, lip, height * Lerp(.93f, .45f, turn), clock);
            Vector2 fall = SpillPixel(front, right, span, lip, height * Lerp(.79f, .27f, turn), clock);
            float alpha = expansion * fade * standing;
            crest.Poly("#133447", alpha, baseA, topA, topB, baseB);
            crest.Poly("#286a83", alpha * .96f, topA, topB, fall, bend, baseA);
            crest.Poly("#65bfca", alpha * .93f, topA, topB, fall, bend);
            crest.Poly("#e1fcf2", alpha * Lerp(.78f, 1f, grain), topA, topB, fall, bend,
                SpillPixel(front, middle, span, shoulder, height * .85f, clock));
            // 水痕由浪顶落到坡面上。落脚速度、条纹长度和亮暗在各段错开。
            float fallPhase = Repeat(clock * (1.5f + grain) + grain, 1f);
            float streak = height * (1f - fallPhase * fallPhase);
            crest.Bar(SpillPixel(front, middle, span, Lerp(shoulder, lip, fallPhase), streak, clock),
                SpillPixel(front, middle + .012f, span, lip, Max(0f, streak - .25f - grain * .88f), clock),
                1.7f + grain * 1.8f, "#a5e8dd", alpha * Sin(PI * fallPhase));
            ground.Bar(SpillPixel(front, middle, span, drawBack + wash * fallPhase, 0f, clock),
                SpillPixel(front, middle + .02f, span, drawBack + wash * fallPhase + 1.15f, 0f, clock),
                1.2f + grain, "#a5e8dd", fade * Sin(PI * fallPhase));
        }
    }

    /// <summary>画连贯的余水带，让浪脚、阴影和退水共享同一段弧。</summary>
    /// <param name="front">真实波前的推进距离。</param>
    /// <param name="span">浪带的半宽。</param>
    /// <param name="tip">浪带前边距波前的纵深。</param>
    /// <param name="tail">浪带后边距波前的纵深。</param>
    /// <param name="clock">已经释放的时长。</param>
    /// <param name="color">这一层水的颜色。</param>
    /// <param name="opacity">水层的显眼程度。</param>
    private void DrawSpillBand(float front, float span, float tip, float tail, float clock, string color, float opacity)
    {
        for (int sample = 0; sample < Samples; sample++)
        {
            float lane = Lerp(-1f, 1f, sample / (Samples - 1f));
            outline[sample] = SpillPixel(front, lane, span, tip, 0f, clock);
            outline[outline.Length - 1 - sample] = SpillPixel(front, lane, span,
                Lerp(tip, tail, .67f + .29f * Fold(lane, clock)), 0f, clock);
        }
        ground.Poly(color, opacity, outline);
    }

    /// <summary>用真实波前作中心，两翼向后卷。离地部分从实际脚点向上投影。</summary>
    /// <param name="front">真实波前的推进距离。</param>
    /// <param name="lane">横向位置在浪体中的比例。</param>
    /// <param name="span">浪体的半宽。</param>
    /// <param name="depth">向后收进的距离。</param>
    /// <param name="height">该点离地高度。</param>
    /// <param name="clock">已经释放的时长。</param>
    private Vector2 SpillPixel(float front, float lane, float span, float depth, float height, float clock)
    {
        float bow = lane * lane * Min(front, 5.2f);
        float chop = Min(front, 1f) * .28f * Abs(lane) * Sin(lane * 11f - clock * 7f);
        return Pixel(origin + direction * (front - bow - chop - depth) + side * (lane * span),
            baseHeight + height * crestScale);
    }

    /// <summary>把图层吸附到世界像素网格，挪动画布时水纹依然连续。</summary>
    /// <param name="front">当前波前中央到起点的距离。</param>
    private void BeginFrame(float front)
    {
        Vector2 ahead = origin + direction * front + Vector2.up * baseHeight;
        centre = new Vector2(Round(ahead.x * Density), Round(ahead.y * Density)) / Density;
        ground.Place(centre, false);
        crest.Place(centre, false);
        ground.Clear();
        crest.Clear();
    }

    /// <summary>沿同一条波前画一层水面，尾边随时间长短错开。</summary>
    /// <param name="front">真实推进距离。</param>
    /// <param name="width">当前已成形的半宽比例。</param>
    /// <param name="tip">迎水侧距波前的纵深。</param>
    /// <param name="tail">背水侧距波前的纵深。</param>
    /// <param name="clock">出手后经过的世界秒数。</param>
    /// <param name="color">本层像素色。</param>
    /// <param name="opacity">本层可见程度。</param>
    private void Ribbon(float front, float width, float tip, float tail, float clock, string color, float opacity)
    {
        for (int sample = 0; sample < Samples; sample++)
        {
            float lane = Lerp(-width, width, sample / (Samples - 1f));
            float fold = Fold(lane, clock);
            float tailDepth = tip + (tail - tip) * (.77f + .44f * fold - .28f * lane * lane);
            outline[sample] = WavePixel(front, lane, tip);
            outline[outline.Length - 1 - sample] = WavePixel(front, lane, tailDepth);
        }
        ground.Poly(color, opacity, outline);
    }

    /// <summary>波后浅水留下顺着来向拉长的亮纹，明暗和长短随水流变化。</summary>
    /// <param name="front">当前真实波前。</param>
    /// <param name="width">当前已成形的半宽比例。</param>
    /// <param name="back">退水时离开波前的距离。</param>
    /// <param name="clock">出手后经过的世界秒数。</param>
    /// <param name="water">浅水的可见程度。</param>
    /// <param name="volume">后方水铺的体量倍率。</param>
    private void DrawWake(float front, float width, float back, float clock, float water, float volume)
    {
        int marks = 15 + RoundToInt((Sqrt(volume) - 1f) * 18f);
        for (int mark = 0; mark < marks; mark++)
        {
            float grain = PixelMotion.Noise(seed, 90 + mark);
            float flow = Repeat(clock * (.95f + .55f * grain) + mark * .618f, 1f);
            float lane = Lerp(-.91f, .91f, PixelMotion.Noise(seed, 105 + mark)) * width;
            float depth = back + Lerp(.19f, 1.63f * Sqrt(volume), flow);
            float drift = (grain - .5f) * .18f * width;
            float length = Lerp(.13f, .49f, grain) * (1f - .42f * flow);
            ground.Bar(WavePixel(front, lane, depth), WavePixel(front, lane + drift, depth + length),
                .57f + .37f * grain, flow < .47f ? "#ade2dd" : "#84c9cd", water * Sin(PI * flow) * .75f);
        }
    }

    /// <summary>各段浪唇先抬起亮面，再把前缘甩下；先翻完的地方收窄，让浪脊逐段断开。</summary>
    /// <param name="front">当前真实波前。</param>
    /// <param name="width">当前已成形的半宽比例。</param>
    /// <param name="back">退水时离开波前的距离。</param>
    /// <param name="clock">出手后经过的世界秒数。</param>
    /// <param name="travel">已推进的比例。</param>
    /// <param name="retreat">已退水的比例。</param>
    /// <param name="rise">水浪已抬起的比例。</param>
    /// <param name="water">水层的整体可见程度。</param>
    /// <param name="volume">离地浪唇的增长倍率。</param>
    private void DrawCrest(float front, float width, float back, float clock, float travel, float retreat,
        float rise, float water, float volume)
    {
        float collapse = SmoothStep(1f, 0f, InverseLerp(.04f, .70f, retreat));
        if (collapse <= 0f) return;

        int lobes = appearance.Target > 1f ? 9 : 5;
        for (int lobe = 0; lobe < lobes; lobe++)
        {
            float edgeA = CrestEdge(lobe, lobes);
            float edgeB = CrestEdge(lobe + 1, lobes);
            float middle = (edgeA + edgeB) * .5f;
            float start = .11f + .24f * PixelMotion.Noise(seed, 72 + lobe);
            float fold = SmoothStep(0f, 1f, InverseLerp(start, start + .43f, travel));
            float scatter = SmoothStep(0f, 1f, InverseLerp(start + .38f, start + .78f, travel + retreat * .46f));
            float gap = .07f + .43f * scatter;
            float laneA = Lerp(edgeA, middle, gap) * width;
            float laneB = Lerp(edgeB, middle, gap) * width;
            float centreLane = middle * width;
            float peak = back + Lerp(.64f, .36f, fold);
            float lip = back + Lerp(.34f, .035f, fold);
            float height = CrestHeight * volume * rise * collapse * (.64f + .36f * Fold(middle, clock)) *
                           (1f - .28f * middle * middle) * (1f - .42f * scatter);
            float lipHeight = height * Lerp(.84f, .11f, fold);
            float opacity = water * collapse * (1f - .29f * scatter);

            Vector2 shoulder = WavePixel(front, laneA, peak + .17f, height * .48f);
            Vector2 crownA = WavePixel(front, Lerp(laneA, centreLane, .48f), peak + .03f, height * .93f);
            Vector2 crownB = WavePixel(front, Lerp(centreLane, laneB, .40f), peak - .055f, height);
            Vector2 rimB = WavePixel(front, laneB, lip + .14f, lipHeight + height * .18f);
            Vector2 curlB = WavePixel(front, Lerp(centreLane, laneB, .65f), lip + .04f, lipHeight * .61f);
            Vector2 curlA = WavePixel(front, Lerp(laneA, centreLane, .43f), lip, lipHeight);
            Vector2 rimA = WavePixel(front, laneA, lip + .15f, lipHeight + height * .09f);
            Vector2 hollow = WavePixel(front, centreLane, Lerp(lip, peak, .53f), height * Lerp(.67f, .35f, fold));

            crest.Poly("#3c8ca7", opacity, shoulder, crownA, crownB, rimB,
                WavePixel(front, laneB, back + .11f), WavePixel(front, laneA, back + .14f));
            crest.Poly("#80d2d7", opacity, shoulder, crownA, crownB, rimB, curlB, curlA, rimA);
            float white = SmoothStep(.10f, 1f, InverseLerp(start - .07f, start + .18f, travel));
            crest.Poly("#e7fff4", opacity * white, crownA, crownB, rimB, curlB, curlA, hollow);

            if (volume <= 1f) continue;
            // 折下的水片从高处的浪卷沿面下滑，再缩成脚边的短泡沫。
            float sheet = Sin(PI * fold);
            float skid = Lerp(peak, lip, fold);
            Vector2 neck = WavePixel(front, centreLane, skid, height * Lerp(.88f, .25f, fold));
            Vector2 foot = WavePixel(front, Lerp(centreLane, laneB, .38f), skid * .65f, height * .12f);
            crest.Poly("#bdf4ee", opacity * sheet, neck,
                WavePixel(front, Lerp(centreLane, laneB, .36f), skid + .16f, height * Lerp(.76f, .12f, fold)),
                foot, WavePixel(front, centreLane, skid * .74f, height * .07f));
            ground.Bar(WavePixel(front, laneA, lip), WavePixel(front, laneB, lip + .13f),
                1.4f, "#d8fff3", opacity * sheet);
        }
    }

    /// <summary>以固定种子错开浪块宽度，让横向接缝在前进时保持连贯。</summary>
    /// <param name="edge">接缝的横向顺序。</param>
    /// <param name="count">浪块数量。</param>
    private float CrestEdge(int edge, int count)
    {
        float lane = Lerp(-1f, 1f, edge / (float)count);
        return edge == 0 || edge == count ? lane : lane + (PixelMotion.Noise(seed, 80 + edge) - .5f) * .16f;
    }

    /// <summary>碎沫从先前经过的位置出发，向前飞一小截，落地后挤成细长的余水。</summary>
    /// <param name="clock">出手后经过的世界秒数。</param>
    private void DrawFoam(float clock)
    {
        const int trailing = 28;
        for (int flake = 0; flake < trailing + 9; flake++)
        {
            float phase = PixelMotion.Noise(seed, 130 + flake * 3);
            float grain = PixelMotion.Noise(seed, 131 + flake * 3);
            float life = Lerp(.16f, .27f, grain);
            float age = flake < trailing ? Repeat(clock + phase * life, life) : clock - (Travel - .045f * phase);
            float born = clock - age;
            float lane = Lerp(-.93f, .93f, PixelMotion.Noise(seed, 132 + flake * 3));
            if (age < 0f || age >= life || born < Travel * (.19f + .18f * Abs(lane)) || born > Travel) continue;

            float past = FrontAt(Windup + born);
            float flight = age / life;
            float air = InverseLerp(0f, Lerp(.39f, .71f, grain), flight);
            float ahead = SmoothStep(0f, 1f, flight);
            float lift = (1f - air) * Lerp(.11f, .25f, grain) + Sin(PI * air) * Lerp(.11f, .28f, grain);
            float depth = Lerp(.36f + .21f * phase, .025f, ahead);
            float spread = Spread(past);
            float drift = (phase - .50f) * .13f * ahead;
            float headLane = Clamp(lane + drift, -.98f, .98f) * spread;
            float tailLength = Lerp(.09f, .24f, grain) + air * .15f;
            float alpha = SmoothStep(0f, 1f, InverseLerp(0f, .13f, flight)) * (1f - flight);
            bool airborne = air < 1f;
            PixelWorldCanvas plane = airborne ? crest : ground;
            plane.Bar(WavePixel(past, headLane, depth, lift),
                WavePixel(past, headLane - drift * .38f, depth + tailLength, lift * .87f),
                .63f + .39f * grain, airborne ? "#d9f8ed" : "#9dd9d8", alpha);
        }
    }

    /// <summary>在真实接触处先压亮一小团水，再沿来向甩开并落地。</summary>
    /// <param name="time">从施放起算的世界秒数。</param>
    private void DrawSplashes(float time)
    {
        foreach (var splash in splashes)
        {
            float age = time - splash.At;
            if (age < 0f || age >= SplashLife) continue;
            float life = age / SplashLife;
            float push = SmoothStep(0f, 1f, life);
            float flash = 1f - InverseLerp(0f, .062f, age);
            crest.Disc(Pixel(splash.Point, splash.Height), 1.8f + 2f * life, 1.35f, "#ecfff2", flash);
            if (grand)
            {
                Vector2 contact = Pixel(splash.Point, splash.Height);
                ground.Disc(Pixel(splash.Point, 0f), 6f + 5f * life, 3f + 3f * life, "#114352", 1f - life);
                for (int ray = -2; ray <= 2; ray++)
                {
                    Vector2 offset = direction * (.30f + .72f * push) + side * (ray * .28f * push);
                    float throwHeight = splash.Height + Sin(PI * life) * (1.42f - .19f * Abs(ray));
                    crest.Bar(Pixel(splash.Point + offset * .45f, splash.Height), Pixel(splash.Point + offset, throwHeight),
                        1.15f, "#e7fff2", .91f * (1f - life));
                }
                crest.Disc(contact, 4f + 1.4f * life, 2.2f, "#ecfff2", flash);
            }

            for (int flake = -2; flake <= 2; flake++)
            {
                float grain = PixelMotion.Noise(seed, 245 + flake);
                float lane = Clamp(splash.Lane + flake * push * .14f, -1f, 1f);
                Vector2 offset = direction * (Lerp(.26f, .65f, grain) * push) +
                                 side * ((lane - splash.Lane) * halfWidth);
                float lift = splash.Height * (1f - life) +
                             Sin(PI * life) * (Lerp(.26f, .45f, grain) - .045f * Abs(flake));
                bool airborne = lift > .08f;
                PixelWorldCanvas plane = airborne ? crest : ground;
                plane.Bar(Pixel(splash.Point + offset, lift),
                    Pixel(splash.Point + offset * .58f, lift * .78f),
                    .74f + .36f * grain, airborne ? "#ddf8f0" : "#a0dedb", 1f - life);
            }
        }
    }

    /// <summary>水纹和碎沫都在波前的同一条弧线上取点，抬起的部分只改变屏幕高度。</summary>
    /// <param name="front">浪头中央的推进距离。</param>
    /// <param name="lane">从左缘负一到右缘一的横向比例。</param>
    /// <param name="depth">向波前后方退多少地块。</param>
    /// <param name="height">离地的高度，地面水纹为零。</param>
    private Vector2 WavePixel(float front, float lane, float depth, float height = 0f) =>
        Pixel(origin + direction * Max(0f, front - FrontInset(lane) - depth) + side * (lane * halfWidth),
            baseHeight + height * crestScale);

    /// <summary>保留原先的起浪宽度，波前越过两侧的后掠距离后便达到全宽。</summary>
    /// <param name="front">浪头中央的推进距离。</param>
    private static float Spread(float front) => Clamp01(Sqrt(front / FrontInset(1f)));

    /// <summary>低矮的几片浪峰沿横向翻动。</summary>
    /// <param name="lane">横向比例。</param>
    /// <param name="clock">出手后经过的世界秒数。</param>
    private static float Fold(float lane, float clock) =>
        .5f + .30f * Sin(lane * 9f - clock * 15f) + .17f * Sin(lane * 19f + clock * 9f);

    /// <summary>转到画布，离地量只提高屏幕投影，不移动脚下地块。</summary>
    /// <param name="point">真实地面位置。</param>
    /// <param name="height">到地面的实际高度。</param>
    private Vector2 Pixel(Vector2 point, float height)
    {
        Vector2 offset = point - centre;
        return new Vector2(canvasSide * .5f + Density * offset.x, canvasSide * .5f - Density * (offset.y + height));
    }

    /// <summary>随本次施放一起释放两张世界画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        crest.Dispose();
    }
}
