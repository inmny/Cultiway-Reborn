using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.HailFallCast;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>雹落的所有画层和雹粒参数，接收实际地图位置与进度。</summary>
internal sealed partial class HailFallDrawing : IDisposable
{
    /// <summary>每地块的像素数，两张画布的宽与高，以及空中画布向上的地块偏移。</summary>
    private const int Density = 16, Width = 72, GroundHeight = 72, AirHeight = 112;
    private const float AirLift = 1.5f;

    /// <summary>同一个世界地面圆心在两张画布里的像素位置。</summary>
    private static readonly Vector2 GroundOrigin = new(Width * .5f, GroundHeight * .5f),
        AirOrigin = new(Width * .5f, AirHeight * .5f + AirLift * Density);

    /// <summary>分别用于地影、冰壳暗边、背面、透亮侧面、冰刃和触地反光。</summary>
    private const string Shadow = "#1D3444", Rim = "#203D58", Blue = "#447398",
        Ice = "#81BACD", Edge = "#BEE8ED", Gleam = "#F1FFFA";

    /// <summary>贴地画布放在人物脚下，离地冰粒放在人物前面。</summary>
    private PixelWorldCanvas ground, air;

    /// <summary>同一簇雹粒在预告、坠落和碎裂时共用的地面位置及画法参数。</summary>
    internal Pellet[] Pellets { get; private set; }
    private Pellet[] pellets => Pellets;
    private readonly int Seed;
    private readonly float ImpactRadius;
    private readonly SpellAppearance appearance;
    private float time, age, flightOffset;

    /// <summary>一枚雹粒的落点偏移、起坠高度、大小和翻面的起始角。</summary>
    /// <param name="offset">此粒的地影与实际触地共用的世界平面偏移。</param>
    /// <param name="height">冰粒起坠时离地面的高度。</param>
    /// <param name="size">用像素表示的冰壳半宽。</param>
    /// <param name="angle">决定冰壳翻面和碎片弹开方向的角度。</param>
    internal readonly struct Pellet(Vector2 offset, float height, float size, float angle)
    {
        /// <summary>离地冰壳与地影共用的世界平面偏移。</summary>
        internal readonly Vector2 Offset = offset;

        /// <summary>雹粒的起坠高度、像素半宽和初始角度。</summary>
        internal readonly float Height = height, Size = size, Angle = angle;
    }

    /// <summary>选用原雹粒或冰冠画法，根据原来的种子安排每粒冰。</summary>
    internal HailFallDrawing(Transform root, int seed, float impactRadius, SpellAppearance appearance)
    {
        Seed = seed;
        ImpactRadius = impactRadius;
        this.appearance = appearance;
        if (appearance.Target > 1f) CreateGrandDrawing(root);
        else CreateDrawing(root);
    }

    /// <summary>在圆心周围安排三到五枚小雹粒，地面分布与高度在本次施放中固定。</summary>
    private void CreateDrawing(Transform root)
    {
        Pellets = new Pellet[3 + FloorToInt(3f * PixelMotion.Noise(Seed, 0))];
        float rotation = 2f * PI * PixelMotion.Noise(Seed, 1);
        for (int index = 0; index < pellets.Length; index++)
        {
            int sample = 8 + index * 4;
            float angle = rotation + (index + Lerp(-.11f, .11f, PixelMotion.Noise(Seed, sample))) *
                (2f * PI / pellets.Length);
            Vector2 offset = Direction(angle) * Lerp(.62f, 1.08f, PixelMotion.Noise(Seed, sample + 1));
            pellets[index] = new Pellet(offset, Lerp(2.45f, 3.18f, PixelMotion.Noise(Seed, sample + 2)),
                Lerp(2.5f, 3.65f, PixelMotion.Noise(Seed, sample + 3)), angle);
        }

        ground = new PixelWorldCanvas(root, "雹落 · 地影", RenderSortingLayerNames.Objects_4, -104,
            Width, GroundHeight, Density);
        air = new PixelWorldCanvas(root, "雹落 · 冰粒", RenderSortingLayerNames.EffectsTop_5, 1,
            Width, AirHeight, Density);
    }

    /// <summary>分别更新地影和离地冰粒，触地后的画面以实际结算时点为起点。</summary>
    internal void Draw(Vector2 centre, float time, float age, float flightOffset = 0f,
        float widthScale = 1f, float heightScale = 1f)
    {
        this.time = time;
        this.age = age;
        this.flightOffset = flightOffset;
        ground.Place(centre, false);
        ground.SetWorldScale(widthScale);
        air.SetWorldScale(widthScale, heightScale);
        if (appearance.Target > 1f)
        {
            air.Place(centre + Vector2.up * grandAirLift, false);
            grandCloud.Place(centre + Vector2.up * grandAirLift, false);
            DrawGrand();
            return;
        }

        air.Place(centre + Vector2.up * (AirLift * heightScale), false);
        ground.Clear();
        air.Clear();
        for (int index = 0; index < pellets.Length; index++)
        {
            Pellet pellet = pellets[index];
            Vector2 foot = PixelsAt(GroundOrigin, pellet.Offset);
            Vector2 overhead = PixelsAt(AirOrigin, pellet.Offset);
            if (age < 0f)
                DrawFall(pellet, index, foot, overhead);
            else
                DrawImpact(pellet, index, foot, overhead, age);
        }
        ground.Publish();
        air.Publish();
    }

    /// <summary>暗影留在地面原点，冰壳向该点加速下落，短亮边随翻面改变宽度。</summary>
    /// <param name="pellet">当前雹粒的固定参数。</param>
    /// <param name="index">决定地标及起坠先后的顺序。</param>
    /// <param name="foot">地影在贴地画布内的位置。</param>
    /// <param name="overhead">离地画布内的同一地面位置。</param>
    private void DrawFall(Pellet pellet, int index, Vector2 foot, Vector2 overhead)
    {
        if (time < index * .016f) return;

        float start = FallAt + index * .014f;
        float fall = InverseLerp(start, LandAt, time);
        ground.Disc(foot, Lerp(3.6f, 2.7f, fall), Lerp(1.95f, 1.35f, fall),
            Shadow, Lerp(.48f, .86f, fall));
        ground.Box(foot.x - 1f, foot.y - .5f, fall < .78f ? 2f : 1f, 1f,
            fall < .78f ? Edge : Ice, Lerp(.93f, .55f, fall));
        if (time < start) return;

        float height = Max(0f, pellet.Height * (1f - fall * fall) + flightOffset);
        float roll = Sin(pellet.Angle + fall * 4.6f);
        float wide = pellet.Size * Lerp(.77f, 1f, Abs(roll));
        float tall = pellet.Size * Lerp(.90f, 1.21f, fall);
        Vector2 bottom = overhead - new Vector2(0f, height * Density);
        Vector2 Point(float across, float up) => bottom + new Vector2(across * wide + up * roll, -up * tall);

        if (fall > .30f)
        {
            Vector2 trail = Point(.38f, 2.0f + 1.25f * fall);
            air.Bar(Point(.17f, 1.82f), trail, .6f, Ice, .45f + .26f * fall);
            air.Box(trail.x - 1f, trail.y - 2f, 1f, 1f, Edge, .54f * fall);
        }

        Vector2 tip = Point(.05f, 0f), lower = Point(-.85f, .47f), left = Point(-.94f, 1.38f),
            crown = Point(-.36f, 2.06f), ridge = Point(.44f, 1.91f), right = Point(.96f, 1.21f),
            heel = Point(.72f, .43f);
        Vector2 seam = Point(Lerp(-.25f, .46f, .5f + .5f * roll), 1.07f);
        air.Poly(Rim, 1f, tip, lower, left, crown, ridge, right, heel);
        air.Poly(Blue, 1f, Point(.11f, .17f), seam, ridge, Point(.76f, 1.20f), Point(.57f, .49f));
        air.Poly(Ice, 1f, Point(-.67f, .55f), Point(-.74f, 1.32f), crown, seam, Point(.11f, .17f));
        air.Poly(Edge, 1f, Point(-.65f, 1.30f), crown, Point(.31f, 1.82f), seam);
        Vector2 glint = Point(-.34f, 1.61f);
        air.Box(glint.x, glint.y, 1f, 1f, Gleam);
    }

    /// <summary>落点当拍压出两块相连的冰面，随后冰面分开缩暗，小碎片错时弹起和落回。</summary>
    /// <param name="pellet">这处触地的固定参数。</param>
    /// <param name="index">给碎片取可重现方向和寿命的雹粒序号。</param>
    /// <param name="foot">触点在贴地画布内的位置。</param>
    /// <param name="overhead">离地画布内的同一地面位置。</param>
    /// <param name="age">从实际触地起经过的世界秒数。</param>
    private void DrawImpact(Pellet pellet, int index, Vector2 foot, Vector2 overhead, float age)
    {
        if (age < FlashFor)
        {
            float split = PixelMotion.EaseOut(InverseLerp(.018f, FlashFor, age));
            float opacity = 1f - InverseLerp(.052f, FlashFor, age);
            float width = pellet.Size * Lerp(.94f, .40f, split);
            Vector2 axis = Direction(pellet.Angle);
            DrawFace(foot, axis, 3.8f * split, pellet.Size * Lerp(1.46f, .82f, split), width, Edge, opacity);
            DrawFace(foot, -axis, 2.6f * split, pellet.Size * Lerp(1.12f, .62f, split), width, Ice, opacity);
            ground.Box(foot.x - 1f, foot.y, 2f, 1f, Gleam, 1f - InverseLerp(0f, .036f, age));
        }

        for (int chip = 0; chip < 3; chip++)
        {
            int sample = 40 + index * 12 + chip * 4;
            float variation = PixelMotion.Noise(Seed, sample);
            float delay = chip * .017f + variation * .018f;
            float life = Lerp(.24f, .38f, PixelMotion.Noise(Seed, sample + 1));
            float travel = (age - delay) / life;
            if (travel < 0f || travel >= 1f) continue;

            float angle = pellet.Angle + chip * (2f * PI / 3f) + Lerp(-.48f, .48f, variation);
            Vector2 slide = Direction(angle) * (Lerp(5f, 13f, PixelMotion.Noise(Seed, sample + 2)) *
                PixelMotion.EaseOut(travel));
            float hop = InverseLerp(0f, .64f, travel);
            float rise = Lerp(2.2f, 5.6f, PixelMotion.Noise(Seed, sample + 3)) * (4f * hop * (1f - hop));
            float opacity = 1f - InverseLerp(.58f, 1f, travel);
            if (rise >= .5f)
            {
                ground.Box(foot.x + slide.x, foot.y + slide.y, 1f, 1f, Shadow, .45f * opacity);
                Vector2 point = overhead + slide - new Vector2(0f, rise);
                Vector2 turn = Direction(angle + travel * 9f) * Lerp(1.8f, .65f, travel);
                air.Poly(Rim, opacity, point + turn, point + new Vector2(-turn.y, turn.x),
                    point - turn, point + new Vector2(turn.y, -turn.x) * .65f);
                air.Box(point.x, point.y, 1f, 1f, travel < .28f ? Gleam : Ice, opacity);
            }
            else
            {
                Vector2 point = foot + slide;
                ground.Box(point.x, point.y, travel < .73f ? 2f : 1f, 1f, Ice, opacity);
            }
        }
    }

    /// <summary>在脚下画一块有暗缘和侧面的矮冰片，断口朝向原触点。</summary>
    /// <param name="foot">此粒实际触地的像素。</param>
    /// <param name="axis">破面沿贴地画布张开的方向。</param>
    /// <param name="gap">断口从触点滑开的距离。</param>
    /// <param name="reach">冰片从断口向外的长度。</param>
    /// <param name="width">冰片的半宽。</param>
    /// <param name="faceColor">朝上的冰面颜色。</param>
    /// <param name="opacity">冰面剩下的不透明度。</param>
    private void DrawFace(Vector2 foot, Vector2 axis, float gap, float reach, float width, string faceColor,
        float opacity)
    {
        Vector2 spread = new(axis.x, axis.y * .68f);
        Vector2 cross = new Vector2(-axis.y, axis.x * .68f) * width;
        Vector2 root = foot + spread * gap;
        Vector2 near = root - cross * .66f, heel = root + cross * .66f;
        Vector2 shoulder = root + spread * (reach * .35f) - cross;
        Vector2 tip = root + spread * reach - cross * .22f;
        Vector2 corner = root + spread * (reach * .70f) + cross * .91f;
        Vector2 crease = root + spread * (reach * .55f) + cross * .21f;
        ground.Poly(Rim, opacity, near, shoulder, tip, corner, heel);
        ground.Poly(Blue, opacity, root, crease, Vector2.Lerp(tip, corner, .2f),
            Vector2.Lerp(corner, crease, .23f), Vector2.Lerp(heel, root, .25f));
        ground.Poly(faceColor, opacity, Vector2.Lerp(near, root, .2f), Vector2.Lerp(shoulder, crease, .18f),
            Vector2.Lerp(tip, crease, .22f), crease, root);
    }

    /// <summary>把世界地面偏移转换为向下为正的画布坐标。</summary>
    /// <param name="origin">该画布内的施放圆心。</param>
    /// <param name="offset">相对世界圆心的地面偏移。</param>
    private static Vector2 PixelsAt(Vector2 origin, Vector2 offset) =>
        origin + new Vector2(offset.x, -offset.y) * Density;

    /// <summary>由角度得到平面上的单位方向。</summary>
    /// <param name="angle">以弧度表示的角度。</param>
    private static Vector2 Direction(float angle) => new(Cos(angle), Sin(angle));

    /// <summary>释放这一簇雹落的地面和空中画层。</summary>
    public void Dispose()
    {
        ground.Dispose();
        air.Dispose();
        grandCloud?.Dispose();
    }
}
