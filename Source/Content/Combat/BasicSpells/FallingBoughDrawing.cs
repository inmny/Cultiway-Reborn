using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在真实落点分别绘制短影、翻转的折枝与贴地裂开的木屑。</summary>
internal sealed class FallingBoughDrawing : IDisposable
{
    /// <summary>画布的每格像素数、尺寸及空中画布向上的偏移。</summary>
    private const int Density = 16, Width = 112, GroundHeight = 56, AirHeight = 112;
    private const float AirLift = 1.9f;

    /// <summary>同一个地面落点在地面与空中画布内的坐标。</summary>
    private readonly Vector2 groundOrigin, airOrigin;

    /// <summary>落击倍率、枝身原有的厚度，以及巨相设定。</summary>
    private readonly float scale, baseDepth;
    private readonly SpellAppearance appearance;

    /// <summary>一帧内使用的枝长与厚度倍率。</summary>
    private float length, depth;

    /// <summary>本次起坠的高度与来向距离，单位为地块。</summary>
    internal readonly float FallHeight, FallDistance;

    /// <summary>巨木断裂后多留一拍，让宽木面先退出，再接后续法术。</summary>
    internal float SettleAfter => appearance.Target > 1f ? .72f : FallingBoughCast.ScatterFor;

    /// <summary>外缘、背光木皮、受光面、木纹和新断口的色板。</summary>
    private const string Shadow = "#292824", Edge = "#382520", BarkDark = "#63402D", Bark = "#925935",
        BarkLight = "#C18650", Grain = "#D59C61", CoreDark = "#B9844E", Core = "#EDCA87", Fibre = "#FFF0BA";

    /// <summary>只有枝梢和少数叶屑使用的叶色。</summary>
    private const string LeafDark = "#34472B", Leaf = "#657938", LeafLight = "#A5A358";

    /// <summary>地面画布在角色脚下，空中画布承载实际离地及压近脚边的部分。</summary>
    private readonly PixelWorldCanvas ground, air;

    /// <summary>换算成画布方向的落击来向、镜像符号和碎片的固定种子。</summary>
    private readonly Vector2 run;
    private readonly float side;
    private readonly int seed;
    private readonly float airLift;

    /// <summary>将两张画布都锚定在本次真实落点上。</summary>
    /// <param name="root">本次施放的画布父对象。</param>
    /// <param name="centre">玩家点选的地面位置。</param>
    /// <param name="direction">枝条触地前的地图平面方向。</param>
    /// <param name="seed">由施放编号产生的固定种子。</param>
    /// <param name="scale">落击半径的倍率，也决定枝身的大小和起坠高度。</param>
    /// <param name="look">可单独增大空中枝身并逐渐成形的巨相。</param>
    internal FallingBoughDrawing(Transform root, Vector2 centre, Vector2 direction, int seed, float scale,
        SpellAppearance? look)
    {
        this.seed = seed;
        this.scale = scale;
        appearance = look ?? new SpellAppearance(1f, 0f);
        baseDepth = 1f + (scale - 1f) * .55f;
        float tallest = baseDepth * Sqrt(appearance.Target);
        FallHeight = FallingBoughCast.StartHeight * tallest;
        FallDistance = FallingBoughCast.StartDistance * (1f + (scale - 1f) * .5f) *
            Pow(appearance.Target, .30f);
        side = Sign(direction.x);
        run = new Vector2(direction.x, -direction.y);
        float extent = Max(1f, scale * Pow(appearance.Target, .52f));
        int width = CeilToInt(Width * extent);
        int groundHeight = CeilToInt(GroundHeight * extent), airHeight = CeilToInt(AirHeight * extent);
        airLift = AirLift * tallest;
        groundOrigin = new Vector2(width / 2f, groundHeight / 2f);
        airOrigin = new Vector2(width / 2f, airHeight / 2f + airLift * Density);
        ground = new PixelWorldCanvas(root, "坠枝 · 地影", RenderSortingLayerNames.Objects_4, -104,
            width, groundHeight, Density);
        air = new PixelWorldCanvas(root, "坠枝 · 折枝", RenderSortingLayerNames.EffectsTop_5, 1,
            width, airHeight, Density);
        ground.Place(centre, false);
        air.Place(centre + Vector2.up * airLift, false);
    }

    /// <summary>用同一份折枝画稿，在编排给出的实际坐标上翻落。</summary>
    internal void DrawRoute(Vector2 aim, Vector3 point, float time, float progress, Vector3 size)
    {
        ground.Place(aim, false);
        air.Place((Vector2)point + Vector2.up * (point.z + airLift), false);
        ground.SetWorldScale(Max(size.x, size.y));
        ground.Clear();
        air.Clear();
        length = scale * size.x;
        depth = baseDepth * size.z;
        DrawShadow(time, Max(0f, progress));
        if (progress >= 0f) DrawBough(progress, airOrigin, 0f);
        ground.Publish();
        air.Publish();
    }

    /// <summary>在实际触地处沿用原木屑和断面收势。</summary>
    internal void DrawLand(Vector2 point, float age, Vector3 size)
    {
        ground.Place(point, false);
        air.Place(point + Vector2.up * airLift, false);
        ground.SetWorldScale(Max(size.x, size.y));
        air.SetWorldScale(size.x, size.z);
        Draw(FallingBoughCast.LandAt + age, age);
    }

    /// <summary>落地前短影留在地图原处，触地后改画断木和沿来向散开的碎屑。</summary>
    /// <param name="time">开始施放后经过的世界秒数。</param>
    /// <param name="age">从实际触地开始的秒数，负值表示还没触地。</param>
    internal void Draw(float time, float age)
    {
        ground.Clear();
        air.Clear();
        float form = appearance.At(Min(time, FallingBoughCast.LandAt), appearance.Seconds);
        length = scale * Pow(form, .52f);
        depth = baseDepth * Sqrt(form);
        if (age < 0f)
        {
            float progress = InverseLerp(FallingBoughCast.FallAt, FallingBoughCast.LandAt, time);
            DrawShadow(time, progress);
            if (time >= FallingBoughCast.FallAt) DrawBough(progress);
        }
        else
        {
            DrawBreak(age);
            DrawChips(age);
        }
        ground.Publish();
        air.Publish();
    }

    /// <summary>两层短影共用落点，枝条接近时影缘收紧。</summary>
    /// <param name="time">预告已持续的世界秒数。</param>
    /// <param name="progress">从起坠到触地的进度。</param>
    private void DrawShadow(float time, float progress)
    {
        float weight = Lerp(.57f, .86f, progress) * Lerp(.70f, 1f, InverseLerp(0f, .065f, time));
        float half = Lerp(11f, 9f, progress) * scale;
        Vector2 back = groundOrigin - run * half, front = groundOrigin + run * half;
        Vector2 across = new Vector2(-run.y, run.x) * baseDepth;
        ground.Poly(Shadow, weight * .50f, back - across, back + across * 2f,
            groundOrigin + across * 4f, front + across, front - across * 2f, groundOrigin - across * 4f);
        ground.Bar(back + run * 1.5f, front - run * 1.5f, 1.5f, Shadow, weight);
        ground.Bar(groundOrigin - run * 2f, groundOrigin + run * 3f, .55f, Core, .43f + progress * .22f);
        if (scale == 1f) return;

        // 放大时用分段贴地边线交代真实圆形落区，中央仍保留沿来向收窄的枝影。
        float rim = FallingBoughCast.Radius * scale * Density;
        for (int segment = 0; segment < 16; segment++)
        {
            float angle = segment * (2f * PI / 16f);
            float end = angle + .24f;
            Vector2 a = groundOrigin + new Vector2(Cos(angle), Sin(angle)) * rim;
            Vector2 b = groundOrigin + new Vector2(Cos(end), Sin(end)) * rim;
            ground.Bar(a, b, .72f, Edge, weight);
        }
        if (appearance.Target > 1f)
        {
            // 保留空心边界。影子先在来向内侧铺成木楔，临触地再压向圆心。
            float dark = Lerp(.28f, .58f, progress) * weight;
            Vector2 sideAxis = new(-run.y, run.x);
            ground.Poly(Shadow, dark,
                groundOrigin - run * rim * .94f - sideAxis * rim * .16f,
                groundOrigin - run * rim * .61f - sideAxis * rim * .56f,
                groundOrigin + run * rim * .54f - sideAxis * rim * .46f,
                groundOrigin + run * rim * .79f + sideAxis * rim * .16f,
                groundOrigin - run * rim * .23f + sideAxis * rim * .57f,
                groundOrigin - run * rim * .76f + sideAxis * rim * .34f);
            ground.Bar(groundOrigin - run * rim * .73f, groundOrigin + run * rim * .70f,
                1.8f, Shadow, weight * .83f);
            ground.Bar(groundOrigin - run * rim * .55f, groundOrigin - across * rim * .42f,
                1.15f, Edge, weight);
            ground.Bar(groundOrigin - run * rim * .30f, groundOrigin + across * rim * .53f,
                1.35f, Edge, weight);
        }
    }

    /// <summary>斜移与离地高度分别推进，沿枝条长轴翻滚使亮木面和暗木面交替变宽。</summary>
    /// <param name="progress">从起坠到触地的进度。</param>
    private void DrawBough(float progress)
    {
        float travel = progress * (.42f + .58f * progress);
        float height = FallHeight * (1f - progress * progress);
        Vector2 foot = airOrigin - run * (FallDistance * Density * (1f - travel));
        DrawBough(progress, foot, height);
    }

    /// <summary>从给定的屏幕脚点绘制原枝体和翻滚纹理。</summary>
    private void DrawBough(float progress, Vector2 foot, float height)
    {
        Vector2 middle = foot - Vector2.up * (height * Density + 3f * depth);
        float turn = -.86f + progress * 1.14f;
        Vector2 axis = new(side * Cos(turn), Sin(turn));
        Vector2 across = new(-side * Sin(turn), Cos(turn));
        float roll = .80f + progress * 5.45f;
        float width = Lerp(.79f, 1.08f, Abs(Cos(roll)));
        float seam = Sin(roll) * 2.75f;
        float opacity = Lerp(.5f, 1f, InverseLerp(0f, .095f, progress));
        if (appearance.Target > 1f)
        {
            DrawFallingTrunk(middle, axis, across, progress, roll, opacity);
            return;
        }
        Vector2 Point(float along, float cross) =>
            middle + axis * (along * length) + across * (cross * width * depth);

        Vector2 fork = Point(3f, -2.7f), elbow = Point(7f, -7f), twig = Point(12f, -9.7f);
        if (scale > 1f)
        {
            // 第二杈从背光侧伸出，翻滚时和原来的叶杈分开读。
            Vector2 tip = Point(-3f, 11.5f);
            air.Poly(Edge, opacity, Point(-8f, 2.5f), Point(-6.4f, 7f), tip, Point(-2.6f, 10f),
                Point(-4.5f, 6.4f), Point(-4.2f, 2f));
            air.Bar(Point(-6.4f, 5f), Point(-3.4f, 9.5f), .7f, BarkLight, opacity);
            DrawLeaf(tip, (across + axis * .3f).normalized, 6f, 1.5f, opacity);
        }
        air.Poly(Edge, opacity, Point(1f, -1.1f), Point(5f, -7f), twig, Point(12f, -8f),
            Point(8.6f, -5.6f), Point(5.8f, -.4f));
        air.Bar(fork, elbow, .75f, Bark, opacity);
        air.Bar(elbow, twig - axis, .55f, BarkLight, opacity);
        DrawLeaf(twig, (axis - across * .57f).normalized, 4.5f, Lerp(.78f, 1.65f, Abs(Sin(roll))), opacity);
        DrawLeaf(elbow, (-axis * .19f - across).normalized, 3.7f, 1.3f, opacity);
        DrawLeaf(twig - axis * 2.1f, (axis * .48f + across).normalized, 3.6f, 1.2f, opacity);

        air.Poly(Edge, opacity, Point(-11f, -2f), Point(-8.7f, -4.4f), Point(-2f, -4f),
            Point(3f, -3f), Point(8f, -2.9f), Point(12.3f, -.55f), Point(10.8f, 1.7f),
            Point(4.5f, 2.7f), Point(-3.1f, 4.6f), Point(-9.8f, 4f), Point(-11.8f, 1f));
        air.Poly(BarkDark, opacity, Point(-10.6f, -.8f), Point(-8f, seam), Point(-2.2f, seam + .55f),
            Point(5f, seam * .55f), Point(11f, .1f), Point(9.2f, 1.5f), Point(0f, 2.8f),
            Point(-3.8f, 3.6f), Point(-9.5f, 3f));
        air.Poly(BarkLight, opacity, Point(-9.7f, -2.8f), Point(-8.1f, -3.6f), Point(-1.9f, -3.1f),
            Point(4.4f, -2.1f), Point(9.8f, -1.4f), Point(11f, .1f), Point(5f, seam * .55f),
            Point(-2.2f, seam + .55f), Point(-8f, seam), Point(-10.6f, -.8f));
        air.Bar(Point(-8.2f, Lerp(-2.9f, 1.05f, .52f + .40f * Sin(roll))), Point(-1.2f, seam * .63f - 1.1f),
            .68f, Grain, opacity);
        air.Bar(Point(.5f, 1f + seam * .35f), Point(7.2f, .58f + seam * .31f), .57f, Bark, opacity);
        air.Poly(CoreDark, opacity, Point(-11.1f, -1.7f), Point(-9.4f, -2.7f), Point(-8.45f, -.2f),
            Point(-9.75f, 2.6f), Point(-11f, 1.6f));
        air.Bar(Point(-10.6f, -.95f), Point(-9.7f, .6f), .58f, Core, opacity);
        if (scale > 1f)
        {
            air.Bar(Point(-7.7f, -2.1f), Point(-3.8f, -2.4f), .56f, Grain, opacity);
            air.Bar(Point(1.5f, 1.6f), Point(8.2f, 1.2f), .63f, BarkDark, opacity);
        }
    }

    /// <summary>巨木迎着落向露出厚侧面，根兜、树冠和断口连成同一整块。</summary>
    /// <param name="middle">枝身当前在空中画布上的位置。</param>
    /// <param name="axis">枝身的长轴。</param>
    /// <param name="across">枝身横向。</param>
    /// <param name="progress">从起坠到触地的进度。</param>
    /// <param name="roll">枝身翻滚角。</param>
    /// <param name="opacity">当前枝身不透明度。</param>
    private void DrawFallingTrunk(Vector2 middle, Vector2 axis, Vector2 across, float progress, float roll, float opacity)
    {
        float breadth = depth * Lerp(.96f, 1.72f, SmoothStep(0f, 1f, progress));
        float shoulder = Sin(roll) * 2.6f;
        Vector2 Point(float x, float y) => middle + axis * (x * length) + across * (y * breadth);

        // 两边短粗的杈扎进主干，叶冠集中在前端，落向后方留出一整个宽木面。
        air.Poly(Edge, opacity, Point(2f, 1f), Point(8f, 11f), Point(17f, 16f), Point(15f, 11f),
            Point(10f, 8f), Point(8f, 3f));
        air.Poly(Bark, opacity, Point(5f, 3f), Point(9f, 10f), Point(15f, 14f), Point(9f, 8f), Point(7f, 3f));
        air.Poly(Edge, opacity, Point(4f, -3f), Point(6f, -11f), Point(15f, -15f),
            Point(12f, -9f), Point(9f, -8f), Point(8f, -2f));
        air.Poly(LeafDark, opacity, Point(10f, -10f), Point(13f, -15f), Point(20f, -16f), Point(18f, -10f),
            Point(23f, -7f), Point(18f, -5f), Point(13f, -6f));
        air.Poly(Leaf, opacity, Point(12f, -11f), Point(15f, -14f), Point(19f, -15f),
            Point(17f, -10f), Point(20f, -8f), Point(14f, -8f));
        DrawLeaf(Point(15f, 13f), (axis + across).normalized, 4.6f * depth, 2.2f * breadth, opacity);
        DrawLeaf(Point(15.5f, 12f), (axis - across * .65f).normalized, 4f * depth, 1.75f * breadth, opacity);

        air.Poly(Edge, opacity, Point(-22f, -4f), Point(-18f, -10f), Point(-14f, -9f), Point(-6f, -7f),
            Point(5f, -6f), Point(14f, -4f), Point(23f, -2f), Point(21f, 3f), Point(12f, 5f),
            Point(2f, 7f), Point(-12f, 9f), Point(-20f, 8f), Point(-23f, 3f));
        air.Poly(Bark, opacity, Point(-22f, 1f), Point(-18f, 5f), Point(-9f, 5.5f),
            Point(5f, 2.8f), Point(21f, -.25f), Point(18f, 5f), Point(4f, 8.3f),
            Point(-11f, 10.2f), Point(-19f, 9.5f), Point(-22.4f, 5.1f));
        air.Poly(BarkDark, opacity, Point(-21f, -1f), Point(-14f, shoulder), Point(5f, shoulder * .65f),
            Point(21f, 0f), Point(19f, 2.5f), Point(-11f, 6.4f), Point(-19f, 5.4f));
        air.Poly(BarkLight, opacity, Point(-18f, -8f), Point(-12f, -7.7f), Point(2f, -5.6f), Point(21f, -1.8f),
            Point(16f, .6f), Point(5f, shoulder * .65f), Point(-14f, shoulder), Point(-19f, -1f));
        air.Poly(Bark, opacity, Point(-16f, -5f), Point(-7f, -4.3f), Point(8f, -3f), Point(5f, -.8f),
            Point(-7f, -1.2f), Point(-16f, -.1f));
        air.Bar(Point(-14f, -5.9f), Point(7f, -3.65f), 1.7f, Grain, opacity);
        air.Bar(Point(-11f, 8.6f), Point(11f, 4.34f), 1.45f, BarkLight, opacity);
        air.Poly(CoreDark, opacity, Point(-21.9f, -3f), Point(-18.5f, -7.8f), Point(-15.7f, -5f),
            Point(-15.4f, .55f), Point(-18.3f, 6.7f), Point(-21f, 6f), Point(-22f, 2.5f));
        air.Poly(Core, opacity, Point(-21f, -2.6f), Point(-18.8f, -5.5f), Point(-17.2f, -3.5f),
            Point(-17.1f, 1.1f), Point(-18.7f, 4.5f), Point(-21f, 3.8f));
        air.Bar(Point(-20.3f, 2.3f), Point(-18.3f, -2.8f), .85f, Fibre, opacity);
    }

    /// <summary>枝身压矮并从触点错开成两片，锯齿状浅木芯在断口上停留一拍。</summary>
    /// <param name="age">自实际触地后的世界秒数。</param>
    private void DrawBreak(float age)
    {
        bool giant = appearance.Target > 1f;
        float fade = giant ? 1f - InverseLerp(.36f, .68f, age) : 1f - InverseLerp(.11f, .23f, age);
        if (fade <= 0f) return;
        float split = PixelMotion.EaseOut(InverseLerp(giant ? .10f : .012f, giant ? .31f : .18f, age));
        ground.Disc(groundOrigin, (11f + split * 4f) * length, (giant ? 7f : 3.4f) * depth, Shadow, .63f * fade);
        DrawHalf(ground, groundOrigin - run * ((1f + split * 3f) * length), -run,
            (giant ? 19f : 9.5f) * length, (giant ? 7f : 3.7f) * depth, split, fade);
        DrawHalf(air, airOrigin + run * ((1f + split * 6f) * length), run,
            (giant ? 17f : 10.4f) * length, (giant ? 5.4f : 3.05f) * depth, split, fade);
        ground.Bar(groundOrigin - run * (2.8f * scale), groundOrigin + run * (3.6f * scale), .9f, Fibre,
            .92f * (1f - InverseLerp(.012f, .067f, age)));
        if (giant)
        {
            Vector2 across = new(-run.y, run.x);
            DrawHalf(air, airOrigin + across * (1.7f + split * 4f) * depth,
                (run * .65f + across).normalized, 7f * length, 3.6f * depth, split, fade);
            float crush = 1f - InverseLerp(.07f, .34f, age);
            float rim = FallingBoughCast.Radius * scale * Density;
            ground.Poly(CoreDark, crush * .72f, groundOrigin - run * rim * .33f,
                groundOrigin - across * rim * .67f + run * rim * .39f,
                groundOrigin + run * rim * .87f,
                groundOrigin + across * rim * .53f + run * rim * .25f);
        }
    }

    /// <summary>画一片带暗树皮、斜纹及崩裂端面的扁断木。</summary>
    /// <param name="canvas">断木所属的前层或脚下画层。</param>
    /// <param name="root">断口位置。</param>
    /// <param name="axis">从断口到枝尖的方向。</param>
    /// <param name="length">断木长度，单位为像素。</param>
    /// <param name="width">断木最宽处的像素半宽。</param>
    /// <param name="split">断木分离的进度。</param>
    /// <param name="opacity">断木剩余的不透明度。</param>
    private static void DrawHalf(PixelWorldCanvas canvas, Vector2 root, Vector2 axis, float length,
        float width, float split, float opacity)
    {
        Vector2 across = new(-axis.y * Sign(axis.x), Abs(axis.x) * .72f);
        Vector2 Point(float along, float cross) => root + axis * (along * length) + across * (cross * width);
        canvas.Poly(Edge, opacity, Point(-.18f, -.72f), Point(.34f, -1f), Point(.77f, -.52f),
            Point(1f, -.14f), Point(.78f, .48f), Point(.32f, .7f), Point(-.11f, .61f), Point(.03f, .12f));
        canvas.Poly(BarkDark, opacity, Point(.02f, .08f), Point(.43f, -.27f), Point(.95f, -.14f),
            Point(.74f, .34f), Point(.34f, .52f), Point(-.09f, .42f));
        canvas.Poly(BarkLight, opacity, Point(-.11f, -.59f), Point(.34f, -.78f), Point(.75f, -.40f),
            Point(.85f, -.18f), Point(.43f, -.27f), Point(.04f, .1f));
        canvas.Poly(Core, opacity, Point(-.14f, -.61f), Point(.19f, -.65f), Point(.12f, -.2f),
            Point(.31f, .09f), Point(.14f, .23f), Point(.04f, .43f), Point(-.08f, .43f), Point(.02f, .11f));
        canvas.Bar(Point(-.02f, -.31f), Point(.19f, .04f), .68f, Fibre, opacity * (1f - split * .62f));
        canvas.Bar(Point(.37f, -.51f), Point(.68f, -.33f), .5f, Grain, opacity);
    }

    /// <summary>木片沿落击斜向弹开回地，少数叶片较慢翻落并在枝片之后退出。</summary>
    /// <param name="age">自实际触地后的世界秒数。</param>
    private void DrawChips(float age)
    {
        Vector2 cross = new(-run.y, run.x);
        int count = appearance.Target > 1f ? 20 : scale > 1f ? 14 : 9;
        for (int index = 0; index < count; index++)
        {
            int sample = 4 * index;
            bool leaf = index is 6 or 7 or 8 or 12 or 16 or 18, backward = index % 3 == 1;
            float variation = PixelMotion.Noise(seed, sample);
            float start = (leaf ? .045f : .018f) + variation * .028f;
            float life = leaf ? .30f : Lerp(.19f, .29f, PixelMotion.Noise(seed, sample + 1));
            float progress = (age - start) / life;
            if (progress < 0f || progress >= 1f) continue;
            Vector2 heading = (run * (backward ? -.68f : 1f) + cross * Lerp(-.55f, .55f, variation)).normalized;
            float distance = Lerp(9f, 18f, PixelMotion.Noise(seed, sample + 2)) * length;
            Vector2 offset = heading * (2f + distance * PixelMotion.EaseOut(progress));
            float hop = Clamp01(progress / (leaf ? .88f : .65f));
            float height = (leaf ? 8f : 5f) * (4f * hop * (1f - hop)) * depth;
            float opacity = 1f - InverseLerp(.62f, 1f, progress);
            Vector2 point = airOrigin + offset - Vector2.up * height;
            float roll = variation * 5f + progress * (leaf ? 7f : 4.5f);
            Vector2 axis = new(Cos(roll), Sin(roll));
            if (leaf)
            {
                DrawLeaf(point, axis, 3.8f, .6f + Abs(Sin(roll * 1.5f)) * 1.15f, opacity);
                continue;
            }
            Vector2 width = new(-axis.y, axis.x);
            float size = index < 3 ? Lerp(3f, 1.8f, progress) : Lerp(2f, 1.15f, progress);
            PixelWorldCanvas canvas = height > 1f || offset.y > 0f ? air : ground;
            if (canvas == ground) point = groundOrigin + offset;
            canvas.Poly(Edge, opacity, point - axis * size, point - width, point + axis * size, point + width * 1.25f);
            canvas.Bar(point - axis * (size * .7f), point + axis * (size * .58f), .57f,
                index < 3 && Cos(roll) >= 0f ? Core : BarkLight, opacity);
        }
    }

    /// <summary>以深边、橄榄色侧面和短叶脉画单片翻转小叶。</summary>
    /// <param name="root">叶柄位置。</param>
    /// <param name="axis">叶柄到叶尖的方向。</param>
    /// <param name="length">叶片的像素长度。</param>
    /// <param name="width">翻面后的像素半宽。</param>
    /// <param name="opacity">叶片的不透明度。</param>
    private void DrawLeaf(Vector2 root, Vector2 axis, float length, float width, float opacity)
    {
        Vector2 broad = root + axis * (length * .52f), tip = root + axis * length;
        Vector2 cross = new Vector2(-axis.y, axis.x) * width;
        air.Poly(LeafDark, opacity, root, broad - cross, tip, broad + cross);
        air.Poly(Leaf, opacity, root + axis * .7f, broad - cross * .68f, tip - axis * .55f, broad + cross * .52f);
        air.Bar(root + axis * 1.1f, tip - axis * .8f, .51f, LeafLight, opacity);
    }

    /// <summary>施放结束或换世界时归还地面和空中的图片。</summary>
    public void Dispose()
    {
        ground.Dispose();
        air.Dispose();
    }
}
