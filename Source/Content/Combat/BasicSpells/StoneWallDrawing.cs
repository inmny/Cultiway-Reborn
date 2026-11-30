using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.BasicSpells;
using PixelFx;
using UnityEngine;
using Point = System.Numerics.Vector3;
using PixelPoint = System.Numerics.Vector2;

namespace Cultiway.Content.Visuals.PixelFx
{
    public sealed partial class PixelFxPresentation
    {
        /// <summary>岩垒从共同确认的形体姿态取得自身画法。</summary>
        internal static void RegisterStoneWallPainter()
        {
            if (runtime.Registry.TryPainter(StoneWallDrawing.PainterId, out _)) return;
            runtime.Registry.AddPainter(StoneWallDrawing.PainterId, StoneWallDrawing.DrawWall);
            runtime.Registry.AddPainter(StoneWallDrawing.GrandPainterId, StoneWallDrawing.DrawGrandWall);
            runtime.Registry.AddPainter(StoneWallDrawing.TerracePainterId, StoneWallDrawing.DrawTerracedWall);
            runtime.Registry.AddPainter(StoneWallDrawing.RubblePainterId, StoneWallDrawing.DrawRubble);
            currentPainters = runtime.Registry.CapturePainters();
        }
    }
}

namespace Cultiway.Content.Combat.BasicSpells
{
    using Cultiway.Content.Visuals.PixelFx;

    /// <summary>绘制贴地预警、实体岩面和两次短促的碎屑。</summary>
    internal sealed class StoneWallDrawing : IDisposable
    {
        /// <summary>只在岩垒的共同形体上选用的实色画法。</summary>
        internal const string PainterId = "basic.stone_wall.rock", RubblePainterId = "basic.stone_wall.rubble";

        /// <summary>巨垒用逐层岩脊取代原尺寸立面。</summary>
        internal const string GrandPainterId = "basic.stone_wall.grand";

        /// <summary>山垒的坡面从墙心沿两侧崖脚铺开。</summary>
        internal const string TerracePainterId = "basic.stone_wall.terrace";

        /// <summary>地面画布的边长和每地块像素数。</summary>
        private const int Side = 56, Density = 8;

        /// <summary>用浅褐岩顶、深褐侧面和暖灰砂石在草地上分出层次。</summary>
        private static readonly Rgba32 White = new(255, 255, 255), FarSide = new(188, 175, 164);
        private static readonly PixelImage[] Faces = [MakeFace(0), MakeFace(1), MakeFace(2), MakeFace(3)];
        private static readonly PixelImage Cap = MakeCap();
        private static readonly PixelImage Rubble = MakeRubble();
        private static readonly PixelImage TerraceCrown = MakeTerraceCrown();
        private static readonly Rgba32 SunlitSlope = new(232, 226, 211), ShadedSlope = new(177, 153, 126);

        /// <summary>地面图层及其换算到画布的两个轴。</summary>
        private readonly PixelWorldCanvas ground;
        private Vector2 centre, along, across;
        private readonly int seed;
        private readonly float widthScale;

        /// <summary>将砂屑画层固定到实际墙心。</summary>
        /// <param name="parent">本次施放的世界画根。</param>
        /// <param name="centre">锁定的实际墙心。</param>
        /// <param name="normal">垂直于墙面的水平出手方向。</param>
        /// <param name="seed">本次砂屑的稳定种子。</param>
        internal StoneWallDrawing(Transform parent, Vector2 centre, Vector2 normal, int seed, float widthScale = 1f)
        {
            this.seed = seed;
            this.widthScale = widthScale;
            ground = new PixelWorldCanvas(parent, "岩垒 · 地面", RenderSortingLayerNames.Objects_4, -108, Side, Side, Density);
            Place(centre, normal);
            ground.SetWorldScale(widthScale);
        }

        internal void Place(Vector2 centre, Vector2 normal)
        {
            this.centre = centre;
            along = new Vector2(-normal.y, -normal.x) * Density;
            across = new Vector2(normal.x, -normal.y) * Density;
            ground.Place(centre, false);
        }

        /// <summary>贴着真实墙带从中心铺向两端，地面仍可通行。</summary>
        /// <param name="progress">预警已经过去的比例。</param>
        internal void DrawWarning(float progress)
        {
            ground.Clear();
            float half = StoneWallCast.HalfLength * Mathf.Lerp(.28f, 1f, progress);
            Vector2 from = GroundPoint(-half, 0f), to = GroundPoint(half, 0f);
            ground.Bar(from, to, 2f, "#574539", .65f);
            ground.Bar(from, to, .65f, "#c6a273", Mathf.Lerp(.3f, .85f, progress));
            ground.Publish();
        }

        /// <summary>画起岩时从墙脚向外落下的土屑。</summary>
        /// <param name="age">实际起岩后经过的世界秒数。</param>
        internal void DrawDust(float age)
        {
            ground.Clear();
            for (int index = 0; index < 16; index++)
            {
                float position = PixelMotion.Noise(seed, index * 4) * 2f - 1f;
                float time = age - Mathf.Abs(position) * .075f;
                if (time < 0f) continue;
                float fade = 1f - Mathf.Clamp01(time / .28f);
                float move = .12f + .55f * (1f - fade);
                float side = index % 2 == 0 ? move : -move;
                Vector2 point = GroundPoint(position * StoneWallCast.HalfLength, side);
                float lift = Mathf.Max(0f, time * (4.2f - time * 15f)) * Density / widthScale;
                float size = PixelMotion.Noise(seed, index * 4 + 1);
                ground.Disc(point, 1.2f + size * 2f, .8f + size, "#816c55", fade * .53f);
                ground.Box(point.x, point.y - lift, 1f + size, 1f,
                    index % 3 == 0 ? "#d5b894" : "#a18365", fade);
            }
            ground.Publish();
        }

        /// <summary>分别摆放墙的两面、顶面和窄端，从同一实体尺寸取样。</summary>
        /// <param name="pose">共同画面已确认的位置、方向和成形尺寸。</param>
        /// <param name="output">本帧绘制片。</param>
        internal static void DrawWall(in EffectPose pose, List<PixelDraw> output)
        {
            Point normal = pose.Forward;
            Point tangent = new(-normal.Y, normal.X, 0f);
            Point width = tangent * (pose.Size.X / Faces.Length);
            Point depth = normal * pose.Size.Y;
            for (int index = 0; index < Faces.Length; index++)
            {
                float height = pose.Size.Z * (index is 0 or 3 ? .84f : 1f);
                Point up = Point.UnitZ * height;
                Point centre = pose.Center + width * (index - (Faces.Length - 1) * .5f) -
                               Point.UnitZ * ((pose.Size.Z - height) * .5f);
                output.Add(new PixelDraw(Faces[index], centre + depth * .5f, width, up, PixelPlacement.Oriented,
                    White, relativeHeight: pose.RelativeHeight));
                output.Add(new PixelDraw(Faces[index], centre - depth * .5f, -width, up, PixelPlacement.Oriented,
                    FarSide, relativeHeight: pose.RelativeHeight));
                output.Add(new PixelDraw(Cap, centre + up * .43f, width, depth, PixelPlacement.Ground,
                    White, relativeHeight: pose.RelativeHeight));
                if (index is 0 or 3)
                    output.Add(new PixelDraw(Faces[index], centre + width * (index == 0 ? -.5f : .5f), depth, up,
                        PixelPlacement.Oriented, FarSide, relativeHeight: pose.RelativeHeight));
            }
        }

        /// <summary>实际撞点飞出一簇短命碎岩，朝来袭的一面弹开。</summary>
        /// <param name="hit">已经确认的触点，含离地高度。</param>
        /// <param name="direction">由墙向撞击来侧的方向。</param>
        /// <param name="age">撞点已持续的世界秒数。</param>
        /// <param name="terraced">是否画山垒崩出的大片岩块。</param>
        internal void DrawClash(Vector3 hit, Vector2 direction, float age, bool terraced)
        {
            ground.Clear();
            Vector2 delta = (Vector2)hit - centre;
            float pixels = Density / widthScale;
            Vector2 touch = GroundPoint(0f, 0f) + new Vector2(delta.x, -delta.y - hit.z) * pixels;
            Vector2 scatter = new Vector2(direction.x, -direction.y) * pixels;
            Vector2 side = new(-scatter.y, scatter.x);
            float fade = 1f - Mathf.Clamp01(age / StoneWallCast.DustTime);
            if (terraced && age < .18f)
            {
                float opacity = 1f - age / .18f;
                Vector2 elbow = touch + side * .35f - Vector2.up * 3f;
                Vector2 tip = touch + side * .68f - Vector2.up * 6f;
                ground.Bar(touch, elbow, 2.4f, "#3f2925", opacity);
                ground.Bar(elbow, tip, 1.6f, "#f4cc91", opacity);
            }
            for (int index = 0; index < 10; index++)
            {
                float reach = PixelMotion.Noise(seed, index * 3);
                float spread = PixelMotion.Noise(seed, index * 3 + 1) - .5f;
                Vector2 point = touch + (scatter * (1f + reach) + side * spread) * (age * 3f);
                point.y += pixels * age * (age * (8f + reach) - 1.5f);
                float width = terraced && index < 5 ? 3.4f : 1.4f;
                float height = terraced && index < 5 ? 2.7f : 1f;
                ground.Box(point.x, point.y, width + reach, height + reach,
                    index % 3 == 0 ? "#e5be85" : "#98795c", fade);
            }
            ground.Publish();
        }

        /// <summary>撤去起岩飞尘，实体墙和落尘仍由构造接管。</summary>
        internal void ClearDust()
        {
            ground.Clear();
            ground.Publish();
        }

        /// <summary>沿真实墙带铺石基，从中间向两端升起斜肩和错落的竖岩。</summary>
        /// <param name="pose">真实墙的尺寸、位置与成长进度。</param>
        /// <param name="output">这一帧的石基和竖岩面。</param>
        internal static void DrawGrandWall(in EffectPose pose, List<PixelDraw> output)
        {
            Point normal = pose.Forward;
            Point tangent = new(-normal.Y, normal.X, 0f);
            Point foot = pose.Center - Point.UnitZ * (pose.Size.Z * .5f);
            const int ribs = 8;
            Point slice = tangent * (pose.Size.X / ribs);
            for (int index = 0; index < ribs; index++)
            {
                float offset = index - (ribs - 1) * .5f;
                Point basePoint = foot + slice * offset;
                Point depth = normal * (pose.Size.Y * (index % 2 == 0 ? 1f : .84f));
                float crest = index is 0 or 7 ? .55f : index % 3 == 0 ? .85f : 1f;
                float advance = Mathf.InverseLerp(Mathf.Abs(offset) * .1f, 1f, pose.Build);
                float height = pose.Size.Z * Mathf.Lerp(.27f, crest, advance);
                DrawStoneCourse(pose, output, basePoint, slice, depth, height * .30f, index);
                DrawStoneCourse(pose, output, basePoint + Point.UnitZ * (height * .26f),
                    slice, depth * .72f, height * .74f, index + 1);
            }
        }

        /// <summary>沿真实墙的长轴筑起亮顶和宽崖脚，斜面只是渲染，碰撞仍来自墙身。</summary>
        /// <param name="pose">真实墙心、长度和高度。</param>
        /// <param name="output">分段坡面、背阴和岩顶的绘制片。</param>
        internal static void DrawTerracedWall(in EffectPose pose, List<PixelDraw> output)
        {
            Point normal = pose.Forward;
            Point tangent = new(-normal.Y, normal.X, 0f);
            Point foot = pose.Center - Point.UnitZ * (pose.Size.Z * .5f);
            const int sections = 8;
            Point segment = tangent * (pose.Size.X / sections);
            for (int index = 0; index < sections; index++)
            {
                float offset = index - (sections - 1) * .5f;
                float rise = Mathf.InverseLerp(Mathf.Abs(offset) * .11f, 1f, pose.Build);
                float peak = index is 0 or 7 ? .57f : index % 3 == 0 ? .83f : 1f;
                Point centre = foot + segment * offset;
                Point toe = normal * (pose.Size.Y * Mathf.Lerp(.5f, index is 0 or 7 ? 1.27f : 1.85f, rise));
                Point rim = normal * (pose.Size.Y * .55f);
                Point crest = Point.UnitZ * (pose.Size.Z * Mathf.Lerp(.31f, peak, rise));
                Point walk = segment * 1.03f;
                PixelImage strata = Faces[index % Faces.Length];
                output.Add(new PixelDraw(strata, centre + (toe + rim + crest) * .5f,
                    walk, rim + crest - toe, PixelPlacement.Oriented, SunlitSlope, relativeHeight: pose.RelativeHeight));
                output.Add(new PixelDraw(strata, centre + (-toe - rim + crest) * .5f,
                    -walk, toe - rim + crest, PixelPlacement.Oriented, ShadedSlope, relativeHeight: pose.RelativeHeight));
                output.Add(new PixelDraw(TerraceCrown, centre + crest, walk, rim * 2f,
                    PixelPlacement.Ground, White, relativeHeight: pose.RelativeHeight));
            }
        }

        /// <summary>在宽岩顶上画出折断的浅色岩脊和错开的深缝。</summary>
        private static PixelImage MakeTerraceCrown()
        {
            var surface = new PixelSurface(10, 8);
            surface.Polygon(new Rgba32(118, 87, 63), new PixelPoint(0, 0), new(10, 0), new(10, 8), new(0, 8));
            surface.Polygon(new Rgba32(216, 180, 125), new PixelPoint(0, 2), new(3, 1), new(6, 3), new(10, 3),
                new(10, 7), new(5, 8), new(2, 6), new(0, 7));
            surface.Polygon(new Rgba32(246, 212, 153), new PixelPoint(0, 6), new(3, 5), new(5, 7), new(8, 6),
                new(10, 7), new(5, 8), new(2, 6), new(0, 7));
            return surface.Capture();
        }

        /// <summary>厚石脚和较窄的立岩各有可见顶面、亮面与背阴。</summary>
        /// <param name="pose">确定图层高度基准的实际姿态。</param>
        /// <param name="output">本帧绘制片。</param>
        /// <param name="foot">本层岩块底面中心。</param>
        /// <param name="width">沿墙的宽度向量。</param>
        /// <param name="depth">垂直于墙的厚度向量。</param>
        /// <param name="height">本层岩块高度。</param>
        /// <param name="index">选择不同岩纹的片段序号。</param>
        private static void DrawStoneCourse(in EffectPose pose, List<PixelDraw> output,
            Point foot, Point width, Point depth, float height, int index)
        {
            Point up = Point.UnitZ * height;
            Point centre = foot + up * .5f;
            PixelImage face = Faces[index % Faces.Length];
            output.Add(new PixelDraw(face, centre + depth * .5f, width, up, PixelPlacement.Oriented,
                White, relativeHeight: pose.RelativeHeight));
            output.Add(new PixelDraw(face, centre - depth * .5f, -width, up, PixelPlacement.Oriented,
                FarSide, relativeHeight: pose.RelativeHeight));
            output.Add(new PixelDraw(Cap, foot + up * .93f, width, depth, PixelPlacement.Ground,
                White, relativeHeight: pose.RelativeHeight));
        }

        /// <summary>墙身实际退出后，随共用散落动作摊开并淡去低矮的碎岩。</summary>
        /// <param name="pose">已经实际触发的散落姿态。</param>
        /// <param name="output">本帧绘制片。</param>
        internal static void DrawRubble(in EffectPose pose, List<PixelDraw> output)
        {
            Point normal = pose.Forward;
            Point tangent = new(-normal.Y, normal.X, 0f);
            Point ground = pose.Center - Point.UnitZ * (pose.Size.Z * .5f);
            output.Add(new PixelDraw(Rubble, ground, tangent * pose.Size.X, normal * pose.Size.Y,
                PixelPlacement.Ground, White.WithAlpha(pose.Tint.A), relativeHeight: pose.RelativeHeight));
        }

        /// <summary>在同一块岩面上用折线分亮面、暗面和底部，保留各块不同的岩脊。</summary>
        /// <param name="index">在墙上的岩块序号。</param>
        private static PixelImage MakeFace(int index)
        {
            var surface = new PixelSurface(10, 18);
            int ridge = 3 + index;
            surface.Polygon(new Rgba32(72, 56, 49), new PixelPoint(0, 0), new(10, 0), new(10, 14),
                new(ridge, 18), new(0, 15));
            surface.Polygon(new Rgba32(135, 106, 84), new PixelPoint(0, 14), new(ridge, 17), new(7, 14),
                new(5, 7), new(0, 5));
            surface.Polygon(new Rgba32(96, 74, 62), new PixelPoint(7, 14), new(10, 13), new(10, 3),
                new(5, 5), new(5, 7));
            surface.Polygon(new Rgba32(186, 154, 117), new PixelPoint(0, 14), new(ridge, 17), new(8, 15),
                new(ridge, 15), new(1, 13));
            surface.Polygon(new Rgba32(113, 87, 69), new PixelPoint(0, 6), new(3, 8), new(7, 7),
                new(5, 6), new(0, 4));
            return surface.Capture();
        }

        /// <summary>给俯视方向留足岩顶的实色面积。</summary>
        private static PixelImage MakeCap()
        {
            var surface = new PixelSurface(10, 5);
            surface.Polygon(new Rgba32(126, 101, 81), new PixelPoint(0, 0), new(10, 0), new(10, 4),
                new(3, 5), new(0, 4));
            surface.Polygon(new Rgba32(165, 136, 102), new PixelPoint(0, 1), new(2, 4), new(8, 4), new(10, 2),
                new(6, 2), new(4, 1));
            surface.Fill(new PixelRect(2, 3, 3, 1), new Rgba32(197, 166, 125));
            return surface.Capture();
        }

        /// <summary>用稀疏的大小断片做贴地收尾。</summary>
        private static PixelImage MakeRubble()
        {
            var surface = new PixelSurface(32, 10);
            for (int index = 0; index < 11; index++)
            {
                int x = 1 + index * 3 % 29;
                int y = 1 + (int)(PixelMotion.Noise(203, index) * 7f);
                surface.Fill(new PixelRect(x, y, index % 3 == 0 ? 3 : 2, 2), new Rgba32(103, 80, 64));
                surface.Set(x, y + 1, new Rgba32(172, 144, 112));
            }
            return surface.Capture();
        }

        /// <summary>把墙自身的地面纵横距离换成画布里的像素位置。</summary>
        /// <param name="length">向墙端的距离。</param>
        /// <param name="depth">垂直墙面的距离。</param>
        private Vector2 GroundPoint(float length, float depth) =>
            new Vector2(Side * .5f, Side * .5f) + along * length + across * depth;

        /// <summary>随施放释放预警和砂屑画层。</summary>
        public void Dispose() => ground.Dispose();
    }
}
