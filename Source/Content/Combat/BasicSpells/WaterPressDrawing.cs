using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把暗实地影、垂落水楔和折向低侧的水花放在同一个地面点上。</summary>
internal sealed class WaterPressDrawing : IDisposable
{
    /// <summary>每格十六像素，空中画布向上留足水楔成形的位置。</summary>
    private const int Density = 16, Width = 64, GroundHeight = 48, AirHeight = 72;
    private const float AirLift = 1.25f;

    /// <summary>原画法中三十三像素的下落高度，换成四代使用的世界高度。</summary>
    internal const float FallHeight = 33f / (Density * .83f);

    /// <summary>同一个点选在两张画布里的像素坐标。</summary>
    private static readonly Vector2 GroundOrigin = new(Width * .5f, GroundHeight * .5f);
    private static readonly Vector2 AirOrigin = new(Width * .5f, AirHeight * .5f + AirLift * Density);

    /// <summary>从影、暗侧到亮水面和白沫的实色色板。</summary>
    private const string Shadow = "#20343D", Rim = "#16394F", Dark = "#245C79", Mid = "#307C98",
        Face = "#47A9BD", Light = "#70CCD5", Crest = "#A3E3E5", Foam = "#E4F6ED";

    /// <summary>地影留在脚下，垂落体与水花可以盖住触点前的一小段身体。</summary>
    private readonly PixelWorldCanvas ground, air;

    /// <summary>低侧水沿的地图来向、横向、楔的翻转方向及飞滴种子。</summary>
    private Vector2 run, side;
    private float mirror;
    private readonly int seed;

    /// <summary>这一阵位预告的实际选敌半径。</summary>
    private float radius;

    /// <summary>把两层固定到实际落点，落下时只改变屏幕高度。</summary>
    /// <param name="root">本次施放共用的世界画布根。</param>
    /// <param name="aim">点选地面的位置。</param>
    /// <param name="direction">从施术者到点选的水平来向。</param>
    /// <param name="seed">本次施放稳定的种子。</param>
    /// <param name="radius">这一阵位实际选敌的半径。</param>
    internal WaterPressDrawing(Transform root, Vector2 aim, Vector2 direction, int seed, float radius)
    {
        this.seed = seed;
        ground = new PixelWorldCanvas(root, "压浪 · 地影", RenderSortingLayerNames.Objects_4, -104,
            Width, GroundHeight, Density);
        air = new PixelWorldCanvas(root, "压浪 · 水楔", RenderSortingLayerNames.EffectsTop_5, 1,
            Width, AirHeight, Density);
        Fit(aim, direction, radius);
    }

    /// <summary>用水楔的实际位置和朝向放置两层，地影始终留在地面。</summary>
    /// <param name="tip">水楔尖端的位置，含离地高度。</param>
    /// <param name="direction">水沿翻开的水平来向。</param>
    /// <param name="radius">实际选敌半径。</param>
    /// <param name="widthScale">水体的横向绘制倍率。</param>
    /// <param name="heightScale">水体的竖向绘制倍率。</param>
    internal void Fit(Vector3 tip, Vector2 direction, float radius, float widthScale = 1f, float heightScale = 1f)
    {
        this.radius = radius;
        run = new Vector2(direction.x, -direction.y);
        side = new Vector2(-run.y, run.x);
        mirror = direction.x < 0f ? -1f : 1f;
        ground.Place(tip, false);
        air.Place((Vector2)tip + Vector2.up * (AirLift * heightScale + tip.z * .83f), false);
        air.SetWorldScale(widthScale, heightScale);
    }

    /// <summary>影子先落定，薄水面收成厚楔，再加速压到同一个点。</summary>
    /// <param name="time">施放以来经过的实际世界秒数。</param>
    internal void Fall(float time)
    {
        float progress = InverseLerp(WaterPressCast.GatherAt, WaterPressCast.LandAt, time);
        Fall(progress, time >= WaterPressCast.GatherAt, 33f * (1f - progress * progress));
    }

    /// <summary>绘制原来由薄到厚的水楔。四代已经把画布放在实际高度。</summary>
    /// <param name="progress">这一段运动的进度。</param>
    /// <param name="formed">水面是否已经开始成形。</param>
    /// <param name="lift">原式在固定画布内的额外高度。</param>
    internal void Fall(float progress, bool formed, float lift = 0f)
    {
        ground.Clear();
        air.Clear();
        float size = radius * Density * Lerp(.68f, .98f, progress);
        ground.Poly(Shadow, Lerp(.66f, .91f, progress), GroundOrigin + new Vector2(-size, 0f),
            GroundOrigin + new Vector2(-size * .57f, -2.9f), GroundOrigin + new Vector2(size * .45f, -2.5f),
            GroundOrigin + new Vector2(size, -.1f), GroundOrigin + new Vector2(size * .58f, 2.8f),
            GroundOrigin + new Vector2(-size * .45f, 3.1f));
        if (formed)
        {
            float shape = SmoothStep(0f, 1f, progress / .46f);
            float fall = progress * progress;
            float width = Lerp(12f, 8.4f, shape) + 1.4f * fall;
            float height = Lerp(3.8f, 23f, shape) - 7f * fall;
            Wedge(lift, width, height, shape, 0f);
        }
        ground.Publish();
        air.Publish();
    }

    /// <summary>碰地时先压扁主体，水沿从楔尖接过去，末端散成离体的小水滴。</summary>
    /// <param name="age">实际碰地以来经过的世界秒数。</param>
    /// <param name="duration">水花总寿命。</param>
    internal void Splash(float age, float duration)
    {
        ground.Clear();
        air.Clear();
        float crush = SmoothStep(0f, 1f, age / .115f);
        if (crush < 1f)
        {
            ground.Disc(GroundOrigin, 8.5f, 2.5f, Shadow, .82f * (1f - crush));
            Wedge(0f, Lerp(9.8f, 11.8f, crush), Lerp(12f, 2f, crush), 1f, crush);
        }
        Spill(age);
        Drops(age, duration);
        ground.Publish();
        air.Publish();
    }

    /// <summary>用闭合的暗侧托住斜亮面，亮纹随水楔收拢与触地而改变。</summary>
    /// <param name="lift">楔尖离真实落点的像素高度。</param>
    /// <param name="width">水楔半宽，按像素计。</param>
    /// <param name="height">水楔厚度，按像素计。</param>
    /// <param name="shape">由薄水面汇成厚楔的进度。</param>
    /// <param name="crush">触地后的压扁进度。</param>
    private void Wedge(float lift, float width, float height, float shape, float crush)
    {
        Vector2 At(float across, float up) =>
            AirOrigin + new Vector2(across * width * mirror, -lift - up * height);

        float tail = Lerp(-.9f, -.63f, shape);
        float opacity = 1f - InverseLerp(.75f, 1f, crush);
        air.Poly(Rim, opacity, At(tail, .64f), At(-.72f, .88f), At(-.37f, 1f), At(.17f, .93f),
            At(.61f, .79f), At(.94f, .56f), At(.79f, .37f), At(.53f, .22f), At(.19f, .01f),
            At(-.14f, 0f), At(-.52f, .18f), At(-.80f, .37f), At(-1f, .52f));
        air.Poly(Dark, opacity, At(tail, .64f), At(-.31f, .75f), At(.20f, .69f), At(.85f, .55f),
            At(.73f, .41f), At(.50f, .25f), At(.15f, .045f), At(-.12f, .04f), At(-.50f, .25f), At(-.78f, .43f));
        air.Poly(Mid, opacity, At(-.47f, .63f), At(-.63f, .47f), At(-.30f, .30f), At(-.03f, .11f),
            At(.17f, .05f), At(.47f, .31f), At(.74f, .51f), At(.43f, .66f));
        air.Poly(Face, opacity, At(tail, .65f), At(-.63f, .87f), At(-.36f, .97f), At(.14f, .90f),
            At(.60f, .75f), At(.89f, .56f), At(.51f, .52f), At(.14f, .53f), At(-.26f, .66f), At(-.66f, .58f));
        air.Poly(Light, opacity, At(-.60f, .85f), At(-.36f, .95f), At(.12f, .88f), At(.46f, .79f),
            At(.59f, .68f), At(.14f, .72f), At(-.24f, .74f), At(-.54f, .69f), At(-.76f, .67f));
        air.Poly(Crest, opacity, At(-.51f, .86f), At(-.34f, .96f), At(.11f, .89f),
            At(.34f, .82f), At(-.04f, .83f), At(-.36f, .82f), At(-.59f, .74f));
        air.Poly(Light, opacity, At(.05f, .68f), At(.31f, .59f), At(.43f, .44f), At(.33f, .28f),
            At(.15f, .08f), At(.19f, .33f), At(.13f, .49f), At(-.11f, .58f));
        air.Bar(At(-.62f, .52f), At(-.34f + .26f * shape, .32f), .52f, Face, opacity);
        air.Bar(At(-.31f, .89f), At(.05f, .86f), .61f, Foam, opacity);
    }

    /// <summary>让落下的一整面水在楔尖转向，切成低矮的水沿再分开。</summary>
    /// <param name="age">实际碰地后经过的秒数。</param>
    private void Spill(float age)
    {
        const float splitAt = .19f;
        if (age >= splitAt) return;
        float spread = 1f - Pow(1f - Clamp01(age / splitAt), 2.5f);
        float fade = 1f - InverseLerp(.105f, splitAt, age);
        float end = Lerp(4.5f, 14f, spread);
        float neck = Lerp(0f, 5.5f, InverseLerp(.06f, splitAt, age));
        float width = Lerp(4.4f, 7.2f, spread);
        float fold = Lerp(4.2f, .5f, InverseLerp(0f, .15f, age));
        air.Poly(Rim, fade, Flow(neck - 3f, -2f, fold), Flow(end * .52f, -width, fold * .45f),
            Flow(end, -width * .48f, .65f), Flow(end - 1.7f, 1.5f, 0f), Flow(end - 3.4f, width, .2f),
            Flow(neck + .5f, width * .52f, .2f), Flow(neck - 3.1f, 1.8f, .5f));
        air.Poly(Face, fade, Flow(neck - 2f, -1.7f, fold), Flow(end * .52f, -width * .84f, fold * .46f),
            Flow(end - .7f, -width * .37f, .7f), Flow(end - 2.4f, 1.2f, .35f),
            Flow(end - 4.5f, width * .86f, .2f), Flow(neck, width * .42f, .9f));
        air.Poly(Crest, fade, Flow(neck - 2f, -1.2f, fold), Flow(end * .54f, -width * .67f, fold * .47f),
            Flow(end - .8f, -width * .37f, .8f), Flow(end - 3.2f, -width * .23f, 1.1f),
            Flow(end * .47f, -width * .36f, fold * .44f), Flow(neck - 1.1f, .85f, fold * .6f));
        air.Bar(Flow(end * .54f, -width * .62f, fold * .48f), Flow(end - .8f, -width * .35f, 1f),
            .65f, Foam, fade);
        air.Bar(Flow(end - 4f, width * .10f, .6f), Flow(end - 4.5f, width * .75f, .4f),
            .54f, Light, fade);
    }

    /// <summary>近处的水沫先扬起，再各自贴回地面并回暗。</summary>
    /// <param name="age">实际碰地后经过的秒数。</param>
    /// <param name="duration">水花总寿命。</param>
    private void Drops(float age, float duration)
    {
        for (int index = 0; index < 9; index++)
        {
            float variation = PixelMotion.Noise(seed, index);
            float start = .012f + index * .011f;
            float life = Lerp(.20f, .30f, variation);
            float flight = (age - start) / life;
            if (flight < 0f || flight >= 1f) continue;
            float along = 2f + 3.5f * variation + flight * (7f + 10f * variation);
            float across = (index - 4) * (.68f + flight * 1.25f);
            float lift = 4f * flight * (1f - flight) * Lerp(2.2f, 7f, variation);
            float opacity = 1f - InverseLerp(start + life * .64f, Min(start + life, duration), age);
            Vector2 tip = Flow(along, across, lift);
            air.Bar(tip - run * (1.2f + variation) + Vector2.up * (flight < .5f ? 1f : -.6f),
                tip, index % 3 == 0 ? .84f : .6f, index % 3 == 0 ? Foam : Light, opacity);
        }
    }

    /// <summary>把低侧水沿的行进、横向和高度换成画布坐标。</summary>
    /// <param name="along">向实际推移来向走过的像素数。</param>
    /// <param name="across">朝这个方向两侧分开的像素数。</param>
    /// <param name="lift">高出地面的像素数。</param>
    private Vector2 Flow(float along, float across, float lift) =>
        AirOrigin + run * along + side * across - Vector2.up * lift;

    /// <summary>归还本次施放使用的两张画布。</summary>
    public void Dispose()
    {
        air.Dispose();
        ground.Dispose();
    }
}
