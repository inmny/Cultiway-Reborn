using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using PixelFx;
using UnityEngine;
using Point = System.Numerics.Vector3;

namespace Cultiway.Content.Visuals.PixelFx
{
    public sealed partial class PixelFxPresentation
    {
        /// <summary>实体保留共同碰撞，外观只由冰屏的世界特效提交。</summary>
        internal static void RegisterIceScreenPainter()
        {
            if (runtime.Registry.TryPainter(IceScreenDrawing.PainterId, out _)) return;
            runtime.Registry.AddPainter(IceScreenDrawing.PainterId, static (in EffectPose pose, List<PixelDraw> output) => { });
            currentPainters = runtime.Registry.CapturePainters();
        }
    }
}

namespace Cultiway.Content.Combat.BasicSpells
{
    /// <summary>在原版场景深度中绘制厚冰、实际触点的裂纹和两种退场。</summary>
    internal sealed class IceScreenDrawing : EffectInstance, IDisposable
    {
        /// <summary>仅用于冰屏构造形体的画法编号。</summary>
        internal const string PainterId = "basic.ice_screen.surface";

        /// <summary>以同一个像素尺度画冰面、短亮芯和碎片。</summary>
        private const int Panels = 5, FaceWidth = 8, FaceHeight = 12;
        private const float PanelWidth = IceScreenCast.HalfLength * 2f / Panels, Pixel = .10f;
        private const float ImpactTail = .15f;

        /// <summary>蓝灰实色从暗边、冰腹过渡到短促的亮面。</summary>
        private static readonly Rgba32 Edge = new(34, 56, 75), Deep = new(59, 88, 109),
            Frost = new(87, 132, 155), Body = new(117, 165, 184), Facet = new(157, 201, 209),
            Rim = new(190, 225, 229), Core = new(232, 249, 246), White = new(255, 255, 255),
            Back = new(162, 196, 213), Shadow = new(29, 47, 59, 96);

        /// <summary>连续的几片冰面和可复用的顶面、端面与冰屑。</summary>
        private static readonly PixelImage[] Faces = [MakeFace(0), MakeFace(1), MakeFace(2), MakeFace(3), MakeFace(4)];
        private static readonly PixelImage Cap = MakeCap(), End = MakeEnd(), Chip = MakeChip(), Solid = MakeSolid();
        /// <summary>巨相外层的尖棱，底宽顶尖，亮边与暗腹随斜面一起生长。</summary>
        private static readonly PixelImage Ridge = MakeRidge();

        /// <summary>已经确认的一次触击及画面开始响应的世界秒数。</summary>
        /// <param name="point">实际撞点，采用离地高度。</param>
        /// <param name="time">确认事实时的世界时间。</param>
        private readonly struct Impact(Point point, double time)
        {
            /// <summary>实际撞点和收到确认的时刻。</summary>
            internal readonly Point Point = point;
            internal readonly double Time = time;
        }

        /// <summary>固定的幕心、屏面两轴和本次动画的起点。</summary>
        private readonly Point centre, normal, along;
        private readonly double started;
        private readonly int seed;
        /// <summary>可选的外层冰棱生长资料。</summary>
        private readonly SpellAppearance appearance;
        /// <summary>各面错开的冰脊长轴，与原屏面平行。</summary>
        private readonly Point wing;

        /// <summary>正在呈现的触点、真实退场时刻及耗尽时的最后受力点。</summary>
        private readonly List<Impact> impacts = new();
        private double now, withdrawn = -1d;
        private Point? breakingPoint;
        private bool disposed;

        /// <summary>锁定幕心和朝向，使画面与真实屏障相同。</summary>
        /// <param name="centre">实际幕心。</param>
        /// <param name="normal">实际水平出手方向。</param>
        /// <param name="started">起冰时的世界秒数。</param>
        /// <param name="seed">本次动画稳定的细节种子。</param>
        /// <param name="appearance">外层冰棱的目标倍率与生长时间。</param>
        /// <param name="wing">各面展翼的方向。</param>
        internal IceScreenDrawing(Vector2 centre, Vector2 normal, double started, int seed, SpellAppearance appearance, Vector2 wing)
        {
            this.centre = new Point(centre.x, centre.y, 0f);
            this.normal = new Point(normal.x, normal.y, 0f);
            along = new Point(-normal.y, normal.x, 0f);
            this.started = now = started;
            this.seed = seed;
            this.appearance = appearance;
            this.wing = new Point(wing.x, wing.y, 0f);
        }

        /// <summary>把已经挡到的来袭加入冰面裂纹。</summary>
        /// <param name="point">确认的立体撞点。</param>
        /// <param name="time">收到确认时的世界秒数。</param>
        internal void Strike(Vector3 point, double time) =>
            impacts.Add(new Impact(new Point(point.x, point.y, point.z), time));

        /// <summary>实际屏障结束后才开始落冰或融散。</summary>
        /// <param name="time">确认结束时的世界秒数。</param>
        /// <param name="point">耗尽时的最后触点，自然到期时为空。</param>
        internal void Withdraw(double time, Vector3? point)
        {
            withdrawn = time;
            if (point is Vector3 hit) breakingPoint = new Point(hit.x, hit.y, hit.z);
        }

        /// <summary>画面按共同世界时钟推进，暂停时形状保持。</summary>
        /// <param name="time">共同特效的当前世界秒数。</param>
        public override void Update(double time) => now = time;

        /// <summary>施放回收或画面散尽时结束本实例。</summary>
        public override bool Completed => disposed || withdrawn >= 0d && now - withdrawn >= IceScreenCast.Tail;

        /// <summary>和实际施放一起退出，不再绘制本实例。</summary>
        public override void Dispose() => disposed = true;

        /// <summary>先落地面窄影，再画立体冰面，最后只在实际触点画裂纹与冰屑。</summary>
        /// <param name="output">本帧提交给原版场景的像素片。</param>
        public override void Draw(List<PixelDraw> output) => DrawAtAge(output, (float)(now - started));

        /// <summary>用施放给出的起冰进度绘图，裂纹和退场仍沿用共同世界时钟。</summary>
        /// <param name="output">本帧提交的像素片。</param>
        /// <param name="age">从起冰开始的画面秒数。</param>
        internal void DrawAtAge(List<PixelDraw> output, float age)
        {
            if (Completed) return;
            float tail = withdrawn >= 0d ? Mathf.Max(0f, (float)(now - withdrawn)) : 0f;
            float rise = PixelMotion.EaseOut(age / IceScreenCast.Rise);
            float shadow = rise * (1f - Mathf.Clamp01(tail / .17f));
            Place(output, Solid, centre, along * (IceScreenCast.HalfLength * (1f + .95f * rise)),
                normal * (IceScreenCast.HalfDepth * 2.7f), Fade(Shadow, shadow), PixelPlacement.Ground);

            if (appearance.Target > 1f) DrawCrown(output, age, tail);
            for (int index = 0; index < Panels; index++) DrawPanel(output, index, age, tail);

            for (int index = 0; index < impacts.Count; index++)
            {
                Impact impact = impacts[index];
                float sinceHit = Mathf.Max(0f, (float)(now - impact.Time));
                if (sinceHit < ImpactTail) DrawImpact(output, impact.Point, sinceHit, index, tail);
                else if (withdrawn < 0d) DrawCracks(output, impact.Point, 1f, .70f, 0f);
            }
        }

        /// <summary>沿四面错开的翼铺开分段冰壁。幕心的原厚冰保留真实挡面。</summary>
        /// <param name="output">当前画面的像素片。</param>
        /// <param name="age">起冰后的世界秒数。</param>
        /// <param name="tail">真实退场后的世界秒数。</param>
        private void DrawCrown(List<PixelDraw> output, float age, float tail)
        {
            const int segments = 9;
            float maximum = Mathf.Clamp(appearance.Target - 1f, 0f, 3f);
            for (int index = 0; index < segments; index++)
            {
                float grow = Mathf.Min(maximum, appearance.At(Mathf.Max(0f, age - .032f * index), appearance.Seconds) - 1f);
                float dissolve = Mathf.Clamp01((tail - .006f * (segments - index)) / .19f);
                if (grow <= .025f || dissolve >= 1f) continue;

                float segmentWidth = .39f * grow;
                float distance = (index - .75f) * segmentWidth;
                float crest = .79f + .20f * Mathf.Sin(index * 1.10f + .4f);
                float height = (1.15f + 2.65f * grow * crest) * (1f - dissolve * dissolve);
                float thickness = .26f + .34f * grow * (1f - dissolve);
                Point root = centre + wing * distance;
                Point width = wing * (segmentWidth * 1.06f);
                Point depth = normal * thickness;
                Point rise = Point.UnitZ * height;
                float fade = 1f - dissolve;
                Place(output, Solid, root, width * 1.12f, depth * 2.1f, Fade(Shadow, fade), PixelPlacement.Ground);
                Place(output, Ridge, root + (rise + depth) * .5f, width, rise, Fade(White, .89f * fade));
                Place(output, Ridge, root + (rise - depth) * .5f, width, rise, Fade(Back, .74f * fade));
                Place(output, Ridge, root + rise * .5f + width * .48f, depth, rise, Fade(Back, .87f * fade));
                Place(output, Cap, root + rise * .92f, width * .68f, depth * .87f,
                    Fade(Rim, .86f * fade), PixelPlacement.Ground);
            }

            if (tail > .14f) return;
            foreach (Impact impact in impacts)
            {
                float sinceHit = (float)(now - impact.Time);
                float fracture = PixelMotion.EaseOut(sinceHit / .12f);
                float fade = (1f - Mathf.Clamp01((sinceHit - .13f) / .33f)) * (1f - tail / .14f);
                if (fade <= 0f) continue;
                float side = Point.Dot(impact.Point - centre, normal) >= 0f ? 1f : -1f;
                Point face = normal * (side * (.15f + .17f * maximum));
                Point seam = centre + wing * Point.Dot(impact.Point - centre, wing) + face + Point.UnitZ * (impact.Point.Z + .22f);
                Point notch = seam + (wing * .71f + Point.UnitZ * 1.42f) * fracture;
                Point ridge = notch + (wing * 1.18f + Point.UnitZ * 1.73f) * fracture;
                if (sinceHit < .16f)
                    Place(output, Chip, impact.Point, Point.UnitX * .54f, Point.UnitZ * .64f,
                        Fade(Core, 1f - sinceHit / .16f), PixelPlacement.Billboard);
                DrawLine(output, impact.Point, seam, Core, fade, .18f);
                DrawLine(output, seam, notch, Core, fade, .19f);
                DrawLine(output, notch, ridge, Rim, fade, .16f);
                DrawLine(output, notch, notch + (wing * 1.76f + Point.UnitZ * .25f) * fracture, Rim, fade, .10f);
            }
        }

        /// <summary>画宽底、尖脊和不规则的深冰夹层。连续板片沿同一像素尺度拼接。</summary>
        private static PixelImage MakeRidge()
        {
            const int width = 12, height = 36;
            var ridge = new PixelSurface(width, height);
            ridge.Shade(new PixelRect(0, 0, width, height), (x, y) =>
            {
                int edge = Mathf.Max(0, (y - 22) / 4);
                int top = height - 1 - Mathf.Abs(x - 5) * 2;
                if (x < edge || x > width - 1 - edge || y > top) return default;
                if (y == top || x == edge) return y > 17 ? Rim : Frost;
                if (x > width - 3 || y < 4) return Edge;
                if (x > 6 || (y + 2 * x) % 17 < 3) return Deep;
                return x is 2 or 3 || y > 23 ? Facet : Body;
            });
            return ridge.Capture();
        }

        /// <summary>冰面逐片升起，耗尽后从触点向两端错开，空场到期逐片向地面收扁。</summary>
        /// <param name="output">当前画面的像素片。</param>
        /// <param name="index">沿幕面的板片编号。</param>
        /// <param name="age">起冰后的秒数。</param>
        /// <param name="tail">真实退场后的秒数，冰屏在场时为零。</param>
        private void DrawPanel(List<PixelDraw> output, int index, float age, float tail)
        {
            float across = (index + .5f - Panels * .5f) * PanelWidth;
            float delay = Mathf.Abs(index - 2) * .016f;
            float rising = PixelMotion.EaseOut((age - delay) / (IceScreenCast.Rise - delay));
            float height = PanelHeight(index) * rising;
            Point foot = centre + along * across;
            float angle = 0f, opacity = 1f, width = PanelWidth, depth = IceScreenCast.HalfDepth * 2f;
            bool separated = false;

            if (tail > 0f && breakingPoint is Point hit)
            {
                float distance = across - Point.Dot(hit - centre, along);
                float fracture = Mathf.Max(0f, tail - .035f - Mathf.Abs(distance) * .027f);
                float split = Mathf.Clamp01(fracture / .13f);
                float away = distance < 0f ? -1f : 1f;
                float pressure = Point.Dot(hit - centre, normal) >= 0f ? -1f : 1f;
                foot += along * (away * .27f * split) + normal * (pressure * (.16f + .33f * Noise(index)) * split);
                foot += Point.UnitZ * Mathf.Max(0f, fracture * (1.65f - 10f * fracture));
                angle = away * .65f * split;
                opacity = 1f - Mathf.Clamp01((fracture - .05f) / .15f);
                width *= 1f - .33f * split;
                height *= 1f - .77f * split;
                separated = split > .12f;
            }
            else if (tail > 0f)
            {
                float melt = Mathf.Clamp01((tail - .038f * Noise(index)) / .18f);
                height *= 1f - melt * melt;
                opacity = 1f - Mathf.Clamp01((melt - .50f) * 2f);
                depth *= 1f - .58f * melt;
                DrawMelt(output, foot, tail, index);
            }

            if (height <= .018f || opacity <= 0f) return;
            Point right = (along * Mathf.Cos(angle) + Point.UnitZ * Mathf.Sin(angle)) * width;
            Point up = (Point.UnitZ * Mathf.Cos(angle) - along * Mathf.Sin(angle)) * height;
            Point thickness = normal * depth;
            Point middle = foot + up * .5f;
            Place(output, Faces[index], middle + thickness * .5f, right, up, Fade(White, opacity));
            Place(output, Faces[index], middle - thickness * .5f, right, up, Fade(Back, opacity));
            Place(output, Cap, foot + up, right, thickness, Fade(White, opacity), PixelPlacement.Ground);
            if (index == 0 || separated)
                Place(output, End, middle - right * .5f, thickness, up, Fade(White, opacity));
            if (index == Panels - 1 || separated)
                Place(output, End, middle + right * .5f, thickness, up, Fade(Back, opacity));
        }

        /// <summary>从实际撞点向外走裂缝，短亮芯先退，少量碎冰再落下。</summary>
        /// <param name="output">当前画面的像素片。</param>
        /// <param name="hit">确认的真实撞点。</param>
        /// <param name="age">收到触击后的秒数。</param>
        /// <param name="sequence">本次撞点在施放中的顺序。</param>
        /// <param name="tail">屏障结束后的秒数。</param>
        private void DrawImpact(List<PixelDraw> output, Point hit, float age, int sequence, float tail)
        {
            float progress = Mathf.Clamp01(age / ImpactTail);
            float flash = 1f - Mathf.Clamp01(age / .073f);
            if (tail < .10f) DrawCracks(output, hit, PixelMotion.EaseOut(age / .075f), 1f - .30f * progress, flash);
            if (flash > 0f)
                Place(output, Chip, hit, Point.UnitX * (.18f + .14f * flash),
                    Point.UnitZ * (.18f + .12f * flash), Fade(Core, flash), PixelPlacement.Billboard);

            float side = Point.Dot(hit - centre, normal) < 0f ? -1f : 1f;
            for (int index = 0; index < 6; index++)
            {
                int key = 30 + sequence * 37 + index * 4;
                float flight = age - .007f * index;
                if (flight < 0f) continue;
                Point velocity = along * (3.6f * Noise(key) - 1.8f) +
                                 normal * (side * (.8f + 2.1f * Noise(key + 1))) +
                                 Point.UnitZ * (.8f + 2.2f * Noise(key + 2));
                Point point = PixelMotion.Ballistic(hit, velocity, -17f, flight);
                point.Z = Mathf.Max(.05f, point.Z);
                float size = Pixel * (.70f + Noise(key + 3)) * (1f - .41f * progress);
                Place(output, Chip, point, Point.UnitX * size, Point.UnitZ * (size * 1.3f),
                    Fade(index % 2 == 0 ? Rim : Frost, 1f - progress), PixelPlacement.Billboard);
            }
        }

        /// <summary>从同一个受力处向两面透出冰缝，背面透出的亮芯更弱。</summary>
        /// <param name="output">当前画面的像素片。</param>
        /// <param name="hit">实际撞点。</param>
        /// <param name="progress">裂纹从触点展开的比例。</param>
        /// <param name="opacity">裂纹当前浓淡。</param>
        /// <param name="flash">起裂瞬间透出来的短亮芯。</param>
        private void DrawCracks(List<PixelDraw> output, Point hit, float progress, float opacity, float flash)
        {
            float across = Mathf.Clamp(Point.Dot(hit - centre, along), -.96f * IceScreenCast.HalfLength,
                .96f * IceScreenCast.HalfLength);
            float hitSide = Point.Dot(hit - centre, normal) >= 0f ? 1f : -1f;
            for (int face = 0; face < 2; face++)
            {
                float side = face == 0 ? hitSide : -hitSide;
                Point surface = centre + normal * (side * (IceScreenCast.HalfDepth + .012f));
                Point At(float span, float lift)
                {
                    float offset = Mathf.Clamp(across + span, -.98f * IceScreenCast.HalfLength,
                        .98f * IceScreenCast.HalfLength);
                    int panel = Mathf.FloorToInt((offset + IceScreenCast.HalfLength) / PanelWidth);
                    return surface + along * offset + Point.UnitZ * Mathf.Clamp(hit.Z + lift, .05f, PanelHeight(panel) - .06f);
                }

                Point start = At(0f, 0f);
                for (int branch = 0; branch < 4; branch++)
                {
                    float direction = (branch & 1) == 0 ? -1f : 1f;
                    float rise = branch < 2 ? .34f : -.36f;
                    Point kink = At(direction * (.23f + .10f * Noise(branch + 50)), rise * .34f);
                    Point tip = At(direction * (.52f + .25f * Noise(branch + 60)), rise);
                    DrawLine(output, start, Point.Lerp(start, kink, Mathf.Min(1f, progress * 2f)), Edge, opacity);
                    if (progress > .5f)
                        DrawLine(output, kink, Point.Lerp(kink, tip, progress * 2f - 1f), Deep, opacity);
                }

                if (flash > 0f)
                    Place(output, Chip, start + normal * (side * .012f), along * (.22f + .08f * flash),
                        Point.UnitZ * (.28f + .08f * flash), Fade(face == 0 ? Core : Rim, flash));
            }
        }

        /// <summary>短台阶勾出一整块薄冰的上边，也限制裂纹的最高处。</summary>
        /// <param name="index">沿冰面排列的板片编号。</param>
        private static float PanelHeight(int index) =>
            IceScreenCast.Height * (index switch { 0 => .80f, 1 => .94f, 2 => 1f, 3 => .91f, _ => .83f });

        /// <summary>融开的冰向下流平，只在画面上留下短暂的滴水。</summary>
        /// <param name="output">当前画面的像素片。</param>
        /// <param name="foot">板片的实际脚点。</param>
        /// <param name="tail">冰屏自然结束后的世界秒数。</param>
        /// <param name="index">这一股滴水的板片编号。</param>
        private void DrawMelt(List<PixelDraw> output, Point foot, float tail, int index)
        {
            float fall = Mathf.Clamp01((tail - .018f * index) / .13f);
            if (fall <= 0f) return;
            float fade = 1f - Mathf.Clamp01((tail - .13f) / .13f);
            float side = index % 2 == 0 ? -1f : 1f;
            Point point = foot + normal * (side * (.14f + .21f * fall)) + along * (.13f * (Noise(70 + index) - .5f));
            point.Z = .04f + .48f * (1f - fall * fall);
            Place(output, Chip, point, Point.UnitX * Pixel, Point.UnitZ * (Pixel * (1.8f - .81f * fall)),
                Fade(Facet, fade), PixelPlacement.Billboard);
        }

        /// <summary>提交一小段位于冰面上的实色裂纹。</summary>
        /// <param name="output">当前画面的像素片。</param>
        /// <param name="from">裂纹起点。</param>
        /// <param name="to">裂纹末端。</param>
        /// <param name="color">冰缝色。</param>
        /// <param name="opacity">可见浓淡。</param>
        /// <param name="width">裂纹宽度。远景巨相使用更清楚的亮边。</param>
        private void DrawLine(List<PixelDraw> output, Point from, Point to, Rgba32 color, float opacity, float width = .082f)
        {
            Point right = to - from;
            float length = right.Length();
            if (length <= .012f) return;
            Point up = Point.Cross(normal, right) * (width / length);
            Place(output, Solid, (from + to) * .5f, right, up, Fade(color, opacity));
        }

        /// <summary>同一施放和细节序号始终给出相同变化。</summary>
        /// <param name="index">细节序号。</param>
        private float Noise(int index) => PixelMotion.Noise(seed, index);

        /// <summary>保留材质的原色，只调整当前透明度。</summary>
        /// <param name="color">原色。</param>
        /// <param name="opacity">相对不透明度。</param>
        private static Rgba32 Fade(Rgba32 color, float opacity) => color.WithAlpha((byte)(color.A * Mathf.Clamp01(opacity)));

        /// <summary>提交原版场景可遮挡的一片像素表面。</summary>
        /// <param name="output">本帧绘制片。</param>
        /// <param name="image">已经定稿的像素。</param>
        /// <param name="point">离地坐标。</param>
        /// <param name="right">像素片左右方向及宽度。</param>
        /// <param name="up">像素片上下方向及高度。</param>
        /// <param name="color">颜色和浓淡。</param>
        /// <param name="placement">贴地、沿冰面或朝向镜头。</param>
        private static void Place(List<PixelDraw> output, PixelImage image, Point point, Point right, Point up, Rgba32 color,
            PixelPlacement placement = PixelPlacement.Oriented) =>
            output.Add(new PixelDraw(image, point, right, up, placement, color, relativeHeight: true));

        /// <summary>画连续的蓝灰腹面、暗底和几道斜向的断续透光。</summary>
        /// <param name="panel">沿幕面的位置，决定端边与亮面纹路。</param>
        private static PixelImage MakeFace(int panel)
        {
            var face = new PixelSurface(FaceWidth, FaceHeight);
            face.Shade(new PixelRect(0, 0, FaceWidth, FaceHeight), (column, row) =>
            {
                if (row == 0 || panel == 0 && column == 0 || panel == Panels - 1 && column == FaceWidth - 1) return Edge;
                if (row < 3) return Deep;
                if (row == FaceHeight - 1) return panel is 0 or 3 ? Frost : Rim;
                int diagonal = column + panel * FaceWidth - row;
                if (diagonal is >= 7 and <= 10 or >= 24 and <= 27) return row > 5 ? Facet : Frost;
                if (row is 8 or 9 && diagonal is >= 16 and <= 19) return Rim;
                return row + (column + panel) % 4 < 7 ? Frost : Body;
            });
            return face.Capture();
        }

        /// <summary>顶面是有暗背和亮脊的薄片，从上方看仍有厚度。</summary>
        private static PixelImage MakeCap()
        {
            var cap = new PixelSurface(FaceWidth, 4);
            cap.Fill(new PixelRect(0, 0, FaceWidth, 4), Deep);
            cap.Fill(new PixelRect(0, 1, FaceWidth, 2), Facet);
            cap.Fill(new PixelRect(2, 2, 5, 1), Rim);
            cap.Fill(new PixelRect(0, 3, FaceWidth, 1), Frost);
            return cap.Capture();
        }

        /// <summary>从端头看到的冰厚，边缘透亮，内侧保持深蓝灰。</summary>
        private static PixelImage MakeEnd()
        {
            var end = new PixelSurface(4, FaceHeight);
            end.Fill(new PixelRect(0, 0, 4, FaceHeight), Edge);
            end.Fill(new PixelRect(1, 1, 2, FaceHeight - 2), Deep);
            end.Fill(new PixelRect(2, 4, 1, FaceHeight - 5), Frost);
            return end.Capture();
        }

        /// <summary>用少量不对称像素画碎冰和短亮芯。</summary>
        private static PixelImage MakeChip()
        {
            var chip = new PixelSurface(3, 4);
            chip.Set(1, 3, White);
            chip.Set(0, 2, White);
            chip.Set(1, 2, White);
            chip.Set(1, 1, White);
            chip.Set(2, 1, White);
            chip.Set(1, 0, White);
            return chip.Capture();
        }

        /// <summary>给脚下窄影和裂纹提供一块可染色的实面。</summary>
        private static PixelImage MakeSolid()
        {
            var solid = new PixelSurface(1, 1);
            solid.Set(0, 0, White);
            return solid.Capture();
        }
    }
}
