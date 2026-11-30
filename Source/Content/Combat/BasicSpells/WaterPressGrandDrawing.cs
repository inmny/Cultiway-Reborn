using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把水楔的巨相画成斜脊、厚水腹和伏地翻开的两面浪扇。</summary>
internal sealed class WaterPressGrandDrawing : IDisposable
{
    /// <summary>固定像素粒度，留出水体抬起和两翼展开的空间。</summary>
    private const int Size = 640, Density = 12;

    /// <summary>按画布内最远的泡沫与最高的水棱限制外观大小。</summary>
    private const float MaximumAppearance = 7f;

    /// <summary>地影和水楔底尖共用的画布中心。</summary>
    private static readonly Vector2 Centre = new(Size * .5f, Size * .5f);

    /// <summary>暗边、暗水腹、受光水面、水棱和白沫的颜色。</summary>
    private const string Rim = "#123749", Belly = "#236884", Face = "#369CAA",
        Edge = "#88DDD9", Foam = "#D7F6E8";

    /// <summary>地面指示与立体水楔分层，落点始终共用一个坐标。</summary>
    private readonly PixelWorldCanvas ground, air;
    private Vector2 aim, run, side;
    private float radius, mirror;
    private readonly SpellAppearance appearance;
    private readonly int seed;

    /// <summary>确认推抵以后才出现的实际脚点水纹。</summary>
    private Vector2? arrival;
    private float arrivalAge = -1f;

    /// <summary>创建以落点为中心、朝实际推向翻卷的水楔画层。</summary>
    /// <param name="root">此次施放的画层根。</param>
    /// <param name="aim">落点在地图上的位置。</param>
    /// <param name="direction">施术来向。</param>
    /// <param name="seed">此阵位的滴水种子。</param>
    /// <param name="radius">实际选敌范围。</param>
    /// <param name="appearance">目标外观和生长时间。</param>
    internal WaterPressGrandDrawing(Transform root, Vector2 aim, Vector2 direction, int seed,
        float radius, SpellAppearance appearance)
    {
        this.seed = seed;
        this.appearance = appearance;
        ground = new PixelWorldCanvas(root, "压浪巨相 · 地影", RenderSortingLayerNames.Objects_4, -104,
            Size, Size, Density);
        air = new PixelWorldCanvas(root, "压浪巨相 · 水脊", RenderSortingLayerNames.EffectsTop_5, 1,
            Size, Size, Density);
        Fit(aim, direction, radius);
    }

    /// <summary>按水脊的真实位置放置空中画层，并把地影留在水脊下方。</summary>
    /// <param name="tip">水脊尖端的位置，含离地高度。</param>
    /// <param name="direction">水沿翻开的水平来向。</param>
    /// <param name="radius">实际选敌半径。</param>
    internal void Fit(Vector3 tip, Vector2 direction, float radius)
    {
        aim = tip;
        this.radius = radius;
        run = new Vector2(direction.x, -direction.y);
        side = new Vector2(-run.y, run.x);
        mirror = direction.x < 0f ? -1f : 1f;
        ground.Place(aim, false);
        air.Place(aim + Vector2.up * (tip.z * .83f), false);
    }

    /// <summary>把真实作用区留在脚下。高处水脊先分片聚拢，厚水腹加速砸向同一落点。</summary>
    /// <param name="time">起势后经过的世界秒数。</param>
    internal void Fall(float time)
    {
        float phase = InverseLerp(.04f, WaterPressCast.LandAt, time);
        float scale = DrawScale(time);
        Fall(phase, scale, (28f + scale * 11f) * (1f - phase * phase));
    }

    /// <summary>按真实姿态绘制原有水脊，尺寸仍受画布大小限制。</summary>
    /// <param name="phase">从水片到厚楔的运动进度。</param>
    /// <param name="scale">水体显示大小。</param>
    /// <param name="lift">原式在固定画布内的额外高度。</param>
    internal void Fall(float phase, float scale, float lift = 0f)
    {
        ground.Clear();
        air.Clear();
        scale = Min(MaximumAppearance, scale);
        DrawShadow(scale, phase);
        float range = radius * Density;
        ground.Disc(Centre, range, range, Rim, Lerp(.42f, .86f, phase));
        Ring(Centre, range, range, 1.2f, Edge, .85f);

        if (phase > 0f)
        {
            float body = SmoothStep(0f, 1f, phase * 1.6f);
            float width = scale * Lerp(9f, 16.5f, body);
            float height = scale * Lerp(5f, 17.8f, body);
            DrawBody(lift, width, height, phase, Lerp(.68f, 1f, body));
        }
        ground.Publish();
        air.Publish();
    }

    /// <summary>按真实落水拍压扁楔体，先合水脊，再沿推向和两翼流散。</summary>
    /// <param name="age">实际落点确认后经过的时间。</param>
    /// <param name="duration">余浪总寿命。</param>
    internal void Splash(float age, float duration) => Splash(age, duration, DrawScale(WaterPressCast.LandAt));

    /// <summary>在真实触点用落地时的尺寸播放余浪。</summary>
    /// <param name="age">实际触地后的时间。</param>
    /// <param name="duration">余浪寿命。</param>
    /// <param name="scale">触地时的水体大小。</param>
    internal void Splash(float age, float duration, float scale)
    {
        ground.Clear();
        air.Clear();
        scale = Min(MaximumAppearance, scale);
        float crush = SmoothStep(0f, 1f, age / .18f);
        if (crush < 1f)
        {
            ground.Disc(Centre, radius * Density, radius * Density, Rim, .85f * (1f - crush));
            DrawBody(0f, scale * Lerp(16.5f, 21f, crush), scale * Lerp(17.8f, 1.8f, crush), 1f, 1f - crush);
        }
        float spread = 1f - Pow(1f - Clamp01(age / duration), 3f);
        DrawFan(-1, scale, spread, age, duration);
        DrawFan(1, scale, spread, age, duration);
        if (arrival.HasValue)
        {
            if (arrivalAge < 0f) arrivalAge = age;
            float ripple = InverseLerp(arrivalAge, duration, age);
            Ring(arrival.Value, Lerp(4f, 11f, ripple), Lerp(3f, 7f, ripple), 1.6f, Foam, 1f - ripple);
        }
        ground.Publish();
        air.Publish();
    }

    /// <summary>在已确认推抵的人物脚下加一拍水纹。</summary>
    /// <param name="foot">实际结束时的人物地图脚点。</param>
    internal void MarkArrival(Vector2 foot)
    {
        Vector2 offset = foot - aim;
        arrival = Centre + new Vector2(offset.x, -offset.y) * Density;
    }

    /// <summary>画一块曲折水脊、分成近远两面的水腹，以及从高棱滑下的短水纹。</summary>
    /// <param name="lift">水楔底尖离地像素。</param>
    /// <param name="width">水楔最宽处横向半径。</param>
    /// <param name="height">水楔最高水棱离底尖的像素数。</param>
    /// <param name="phase">水片汇成厚楔的进度。</param>
    /// <param name="opacity">主体透明度。</param>
    private void DrawBody(float lift, float width, float height, float phase, float opacity)
    {
        Vector2 At(float x, float y)
        {
            float curl = 1f + .09f * Sin((x + phase * 2f) * 5f);
            Vector2 crest = run * (y * width * .48f);
            return Centre + crest + new Vector2(x * width * mirror, -lift - y * height * curl);
        }
        air.Poly(Rim, opacity, At(-1.06f, .62f), At(-.89f, .87f), At(-.61f, .81f), At(-.37f, 1f),
            At(-.11f, .93f), At(.02f, .75f), At(.24f, .85f), At(.68f, .61f), At(1.07f, .52f),
            At(.92f, .38f), At(.65f, .27f), At(.48f, .31f), At(.29f, .13f), At(.03f, 0f),
            At(-.21f, .08f), At(-.46f, .23f), At(-.68f, .26f), At(-.84f, .44f));
        air.Poly(Belly, opacity, At(-.97f, .62f), At(-.45f, .65f), At(-.16f, .58f), At(.31f, .60f),
            At(.70f, .48f), At(.97f, .51f), At(.63f, .29f), At(.46f, .34f), At(.04f, .045f),
            At(-.20f, .13f), At(-.43f, .29f), At(-.64f, .30f));
        air.Poly(Face, opacity, At(-.89f, .85f), At(-.63f, .77f), At(-.37f, .97f), At(-.12f, .89f),
            At(.03f, .71f), At(.24f, .81f), At(.70f, .58f), At(.96f, .52f), At(.63f, .46f),
            At(.25f, .58f), At(.02f, .44f), At(-.32f, .57f), At(-.68f, .50f), At(-.99f, .62f));
        air.Poly(Edge, opacity, At(-.59f, .78f), At(-.37f, .96f), At(-.14f, .88f), At(.02f, .67f),
            At(-.24f, .80f), At(-.39f, .85f), At(-.76f, .62f));
        air.Poly(Edge, opacity, At(.07f, .68f), At(.25f, .80f), At(.64f, .60f), At(.89f, .53f),
            At(.59f, .53f), At(.24f, .70f), At(.04f, .60f));
        for (int stripe = 0; stripe < 15; stripe++)
        {
            float noise = PixelMotion.Noise(seed, stripe);
            float x = -.83f + stripe * .122f;
            float top = .57f - PingPong(phase * (.31f + noise * .28f) + noise * .14f, .25f);
            air.Bar(At(x, top), At(x * .72f + .05f, top - Lerp(.07f, .24f, noise)),
                1.7f + noise, stripe % 3 == 0 ? Edge : Face, opacity * .78f);
        }
    }

    /// <summary>让每面浪扇从底尖分开，外缘撕成有错拍飞行的短水沫。</summary>
    /// <param name="wing">浪扇在行进方向左边或右边。</param>
    /// <param name="scale">落地时已经成形的大小。</param>
    /// <param name="spread">水面铺开的进度。</param>
    /// <param name="age">落地后经过的时间。</param>
    /// <param name="duration">余浪的总寿命。</param>
    private void DrawFan(int wing, float scale, float spread, float age, float duration)
    {
        Vector2 At(float along, float across, float height) =>
            Centre + (run * along + side * (wing * across) - Vector2.up * height) * scale;
        float life = Clamp01(age / duration);
        float opacity = 1f - SmoothStep(0f, 1f, InverseLerp(.23f, 1f, life));
        float tip = Lerp(2f, 31f, spread), width = Lerp(1f, 10.6f, spread);
        float fold = 4.2f * (1f - life) * Sin(spread * PI * .74f);
        air.Poly(Rim, opacity, At(-1.8f, 0f, 0f), At(tip * .35f, width, fold), At(tip * .73f, width * .86f, fold),
            At(tip, width * .45f, fold * .5f), At(tip * .81f, width * .22f, 0f), At(1f, 0f, 0f));
        air.Poly(Face, opacity, At(-.9f, 0f, 0f), At(tip * .38f, width * .89f, fold),
            At(tip * .73f, width * .81f, fold), At(tip * .96f, width * .43f, fold * .5f),
            At(tip * .60f, width * .47f, .05f), At(1f, .18f, 0f));
        air.Poly(Belly, opacity, At(tip * .38f, width * .73f, fold * .7f),
            At(tip * .69f, width * .75f, fold), At(tip * .99f, width * .43f, fold * .5f),
            At(tip * .79f, width * .32f, .1f), At(tip * .53f, width * .48f, .1f));
        for (int crease = 0; crease < 6; crease++)
        {
            float at = .42f + crease * .083f;
            float edge = width * Lerp(.85f, .44f, InverseLerp(.64f, 1f, at));
            float weight = Sin(PI * Clamp01(spread * .8f + crease * .055f));
            air.Bar(At(tip * (at - .035f), edge * .73f, fold * .64f),
                At(tip * (at + .036f), edge * .96f, fold), 2.1f + weight, Edge, opacity * weight);
        }
        for (int drop = 0; drop < 12; drop++)
        {
            float noise = PixelMotion.Noise(seed + wing, drop);
            float flight = (life - .12f - drop * .023f) / .65f;
            if (flight <= 0f || flight >= 1f) continue;
            float drift = flight * (2f + noise * 2.8f);
            Vector2 point = At(tip * (.4f + .48f * noise) + drift, width * (.55f + noise * .34f) + drift * .5f,
                4f * flight * (1f - flight) * (1.1f + noise));
            air.Bar(point - run * 2.1f, point, 1f + noise, Foam, (1f - flight) * .9f);
        }
    }

    /// <summary>限制画法倍率，使任意朝向的泡沫末端也落在画布内。</summary>
    /// <param name="time">起势后经过的世界秒数。</param>
    private float DrawScale(float time) => Min(MaximumAppearance, appearance.At(time, appearance.Seconds));

    /// <summary>画出水腹的长投影；实际作用区的亮圈仍单独贴地。</summary>
    /// <param name="scale">这一拍的外观大小。</param>
    /// <param name="phase">水楔落下的进度。</param>
    private void DrawShadow(float scale, float phase)
    {
        float length = scale * Lerp(8f, 19f, phase);
        float width = scale * Lerp(2.4f, 5.2f, phase);
        Vector2 At(float x, float y) => Centre + run * (x * length) + side * (y * width);
        ground.Poly(Rim, Lerp(.19f, .35f, phase), At(-.32f, 0f), At(-.12f, -.68f),
            At(.52f, -1f), At(1f, -.36f), At(.93f, .45f), At(.56f, .82f), At(-.11f, .52f));
    }

    /// <summary>用短水线画出地面指示和脚点涟漪。</summary>
    /// <param name="centre">环的画布位置。</param>
    /// <param name="wide">横向半径。</param>
    /// <param name="deep">纵向半径。</param>
    /// <param name="thickness">短水线的半宽。</param>
    /// <param name="color">水线颜色。</param>
    /// <param name="opacity">当前透明度。</param>
    private void Ring(Vector2 centre, float wide, float deep, float thickness, string color, float opacity)
    {
        const int segments = 16;
        Vector2 previous = centre + Vector2.right * wide;
        for (int segment = 1; segment <= segments; segment++)
        {
            float angle = segment * (2f * PI / segments);
            Vector2 next = centre + new Vector2(Cos(angle) * wide, Sin(angle) * deep);
            ground.Bar(previous, next, thickness, color, opacity);
            previous = next;
        }
    }

    /// <summary>收回地面和空中两张画层。</summary>
    public void Dispose()
    {
        air.Dispose();
        ground.Dispose();
    }
}
