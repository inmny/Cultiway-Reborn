using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Combat.BasicSpells;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Visuals.PixelFx
{
    public sealed partial class PixelFxPresentation
    {
        /// <summary>水帘用两层专属画布，接触形体沿用共同屏障发布。</summary>
        internal static void RegisterWaterVeilPainter()
        {
            if (runtime.Registry.TryPainter(WaterVeilDrawing.PainterId, out _)) return;
            runtime.Registry.AddPainter(WaterVeilDrawing.PainterId, static (in EffectPose pose, List<PixelDraw> output) => { });
            currentPainters = runtime.Registry.CapturePainters();
        }
    }
}

namespace Cultiway.Content.Combat.BasicSpells
{
    using Cultiway.Content.Visuals.PixelFx;

    /// <summary>内帘贴住挡面，巨相薄水在外侧回落，水沫从真实挡箭触点散开。</summary>
    internal sealed class WaterVeilDrawing : IDisposable
    {
        /// <summary>共同形体采用专属画布的画法编号。</summary>
        internal const string PainterId = "basic.water_veil.canvas";

        /// <summary>每格的像素数、普通水幕的画布边长和折水段数。</summary>
        private const int Density = 10, Side = 80, Folds = 6;

        /// <summary>限制巨相大小，给斜向幕脚和最高的水片一起留边。</summary>
        private const float OverflowLimit = 6f, OverflowCanvasWidth = 6.7f;

        /// <summary>巨相外帘的片数。</summary>
        private const int OuterSheets = 3;

        /// <summary>常规折水的暗影、水面、亮纹及两种水帘共用的触点亮芯。</summary>
        private const string Shade = "#183C53", Deep = "#165A85", Water = "#258DBC", Flow = "#51C5DD",
            Rim = "#9DE9EF", Glint = "#C4F4FA", Foam = "#F0FFF8";

        /// <summary>巨相薄水的暗影、本色、透水面和水纹。</summary>
        private const string GrandShade = "#245264", GrandDeep = "#236987", GrandWater = "#409BB1",
            GrandFlow = "#72CDDA", GrandRim = "#A4E7EB";

        /// <summary>巨相主帘翻脊的青白水光与紧贴它的青蓝水肩。</summary>
        private const string Crest = "#CAF8F1", Shoulder = "#278EAF";

        /// <summary>画布中心对应地面幕心。</summary>
        private readonly Vector2 origin;

        /// <summary>脚下和离地两层的位置、方向及同一次特效的稳定种子。</summary>
        private readonly PixelWorldCanvas ground, sheet;
        private Vector2 centre, along, across;
        private readonly int seed;
        private readonly float rise;
        private readonly SpellAppearance appearance;
        private readonly float wideTarget;

        /// <summary>合浪亮度在实际卸浪后短暂退去。</summary>
        private bool hadReinforcement;

        /// <summary>把地面投影和离地水片定位到实际幕心。</summary>
        /// <param name="parent">本次世界演出的画根。</param>
        /// <param name="centre">实际的幕心坐标。</param>
        /// <param name="normal">垂直水帘的水平出手方向。</param>
        /// <param name="seed">本片水帘不变的细节种子。</param>
        /// <param name="rise">该次屏障实际成幕的世界秒数。</param>
        /// <param name="appearance">巨相展开曲线。</param>
        internal WaterVeilDrawing(Transform parent, Vector2 centre, Vector2 normal, int seed, float rise,
            SpellAppearance appearance, float drawingExtent = 0f)
        {
            this.seed = seed;
            this.rise = rise;
            this.appearance = appearance;
            wideTarget = Mathf.Clamp(appearance.Target, 1f, OverflowLimit);
            int side = wideTarget > 1f
                ? Mathf.Max(Side, Mathf.CeilToInt(OverflowCanvasWidth * Density * wideTarget)) : Side;
            side = Mathf.Max(side, Mathf.CeilToInt(drawingExtent * 2f * Density));
            origin = Vector2.one * (side * .5f);
            ground = new PixelWorldCanvas(parent, "水帘 · 幕脚", RenderSortingLayerNames.Objects_4, -108, side, side, Density);
            sheet = new PixelWorldCanvas(parent, "水帘 · 水片", RenderSortingLayerNames.EffectsTop_5, 0, side, side, Density);
            SetPose(centre, normal);
        }

        private void SetPose(Vector2 groundPoint, Vector2 normal, float height = 0f)
        {
            centre = groundPoint + Vector2.up * height;
            along = new Vector2(-normal.y, -normal.x) * Density;
            across = new Vector2(normal.x, -normal.y) * Density;
            ground.Place(groundPoint, false);
            sheet.Place(centre, false);
        }

        /// <summary>沿实际挡面的尺寸、位置和方向画水，不持有屏障规则。</summary>
        internal void DrawFitted(Vector3 position, Vector2 normal, Vector3 half, float age, float falling,
            Vector3? contact, float sinceContact)
        {
            SetPose(position, normal, position.z);
            ground.Clear();
            sheet.Clear();
            DrawStandard(age, falling, PixelMotion.EaseOut(age / rise), half.x, half.y, half.z * 2f, false);
            if (contact.HasValue) DrawContact(contact.Value, sinceContact);
            ground.Publish();
            sheet.Publish();
        }

        /// <summary>按世界时间画落影和水片，收到挡弹事实后在实际触点添短闪和水珠。</summary>
        /// <param name="age">本次施放已经过的世界秒数。</param>
        /// <param name="drainingAt">真实的退幕时点，尚未退幕时为负。</param>
        /// <param name="contact">挡弹时的地图触点及离地高度。</param>
        /// <param name="struckAt">最近一次实际挡弹的时点。</param>
        /// <param name="reinforced">合浪仍保留未卸下的外层水。</param>
        internal void Draw(float age, float drainingAt, Vector3? contact, float struckAt, bool reinforced)
        {
            ground.Clear();
            sheet.Clear();
            float waterAge = drainingAt < 0f ? age : drainingAt;
            float falling = drainingAt < 0f ? -1f : Mathf.Max(0f, age - drainingAt);
            float opening = PixelMotion.EaseOut(waterAge / rise);
            float length = WaterVeilCast.HalfLength * Mathf.Lerp(.30f, 1f, opening);
            float depth = WaterVeilCast.HalfDepth * opening;
            if (wideTarget > 1f)
            {
                hadReinforcement |= reinforced;
                float scale = Mathf.Min(wideTarget, appearance.At(waterAge, appearance.Seconds));
                float reinforcement = reinforced ? 1f : hadReinforcement
                    ? 1f - PixelMotion.EaseOut((age - struckAt) / .12f) : 0f;
                float grandFall = Mathf.Max(0f, falling);
                DrawFoot(age, grandFall, opening, length, depth, scale);
                if (scale > 1f) DrawOverflow(age, grandFall, opening, scale, reinforcement);
                float innerDrain = Mathf.Clamp01(grandFall / .12f);
                if (opening > 0f && innerDrain < 1f)
                {
                    DrawSheet(OuterSheets, age, innerDrain, 0f, length, WaterVeilCast.Height * opening,
                        depth, 0f, depth, opening * (.69f + .12f * reinforcement));
                }
            }
            else DrawStandard(waterAge, falling, opening, length, depth, WaterVeilCast.Height * opening, reinforced);

            if (contact.HasValue && age >= struckAt) DrawContact(contact.Value, age - struckAt);
            ground.Publish();
            sheet.Publish();
        }

        /// <summary>画常规水帘的幕脚暗影和依次覆盖的六段折水。</summary>
        /// <param name="age">流动的世界秒数，退幕时锁住形状。</param>
        /// <param name="falling">退幕后经过的秒数，尚未退幕时为负。</param>
        /// <param name="opening">当下的成幕比例。</param>
        /// <param name="length">幕身半宽。</param>
        /// <param name="depth">幕身半厚。</param>
        /// <param name="height">幕身当前高度。</param>
        /// <param name="reinforced">合浪是否仍保有外层水。</param>
        private void DrawStandard(float age, float falling, float opening, float length, float depth, float height,
            bool reinforced)
        {
            if (opening <= 0f) return;
            float shade = opening * (1f - Mathf.Clamp01(falling / .08f));
            ground.Poly(Shade, shade * .38f, Project(-length, -depth, 0f), Project(length, -depth, 0f),
                Project(length, depth, 0f), Project(-length, depth, 0f));

            for (int step = 0; step < Folds; step++)
            {
                int fold = along.y > 0f ? step : Folds - 1 - step;
                DrawFold(fold, age, falling, length, depth, height / opening, reinforced);
            }
        }

        /// <summary>先画水片的两个面，再让亮纹加速下滑，最后在各自的幕脚散出薄沫。</summary>
        /// <param name="fold">沿幕身的实际分段。</param>
        /// <param name="age">流动的世界秒数，在退幕时锁住开始下落的形状。</param>
        /// <param name="falling">退幕后的秒数。</param>
        /// <param name="length">当前幕身半宽。</param>
        /// <param name="depth">当前幕身半厚。</param>
        /// <param name="fullHeight">用于计算各折水片落差的成幕高度。</param>
        /// <param name="reinforced">水帘外侧还有一层向下折落的浪。</param>
        private void DrawFold(int fold, float age, float falling, float length, float depth, float fullHeight, bool reinforced)
        {
            float width = 2f * length / Folds;
            float middle = (fold + .5f) * width - length;
            float ragged = PixelMotion.Noise(seed, fold * 3);
            float end = Mathf.Abs(middle / length);
            float foldDelay = end * rise * .4f;
            float gathering = PixelMotion.EaseOut((age - foldDelay) / (rise - foldDelay));
            if (gathering <= 0f) return;

            float delay = (fold % 3) * .019f + ragged * .014f;
            float drain = Mathf.Clamp01((falling - delay) / .15f);
            float wave = age * 13f + fold * 1.72f;
            float height = fullHeight * gathering * (.91f - .10f * end + .08f * Mathf.Sin(wave));
            float sink = height * drain * drain;
            float fade = 1f - drain * .68f;
            float nearAlong = along.y > 0f ? 1f : -1f;
            float nearAcross = across.y >= 0f ? 1f : -1f;
            float offset = (fold % 3 - 1) * .29f + .09f * Mathf.Sin(wave);

            /// <summary>取水片某个高度的折角与两边，位置压在真实半厚内。</summary>
            /// <param name="drop">从水顶到幕脚的位置比例。</param>
            (Vector2 Corner, Vector2 Face, Vector2 Edge) Slice(float drop)
            {
                float flare = Mathf.Sin(drop * Mathf.PI);
                float halfWidth = width * (.43f + .08f * flare - .08f * drop - .23f * drain);
                float curl = offset + .17f * Mathf.Sin(wave - drop * 2.9f);
                float halfDepth = depth * (.55f + .28f * flare - .12f * drop - .23f * drain);
                float near = Mathf.Clamp(depth * curl + nearAcross * halfDepth, -depth, depth);
                float far = Mathf.Clamp(depth * curl - nearAcross * halfDepth, -depth, depth);
                float level = Mathf.Max(0f, height * (1f - drop) - sink);
                float nearEnd = middle + nearAlong * halfWidth;
                return (Project(nearEnd, near, level),
                    Project(middle - nearAlong * halfWidth, near, Mathf.Max(0f, level - .075f * (1f - drop))),
                    Project(nearEnd, far, Mathf.Max(0f, level - .045f * (1f - drop))));
            }

            float phase = Mathf.Repeat(age * (3.15f + ragged * .65f) + fold * .37f, 1f);
            if (drain < 1f)
            {
                var top = Slice(0f);
                var bend = Slice(.48f);
                var foot = Slice(1f);
                sheet.Poly(Deep, .87f * fade, top.Face, top.Corner, bend.Corner, foot.Corner, foot.Face, bend.Face);
                sheet.Poly(Water, .89f * fade, top.Corner, top.Edge, bend.Edge, foot.Edge, foot.Corner, bend.Corner);

                var lip = Slice(.16f + .06f * ragged);
                sheet.Poly(Flow, .89f * fade, top.Face, top.Corner, top.Edge, lip.Edge, lip.Corner, lip.Face);
                sheet.Poly(Rim, .82f * fade, top.Corner, top.Edge, Vector2.Lerp(lip.Edge, lip.Corner, .36f),
                    Vector2.Lerp(top.Corner, lip.Corner, .80f));

                float run = phase * phase;
                var tail = Slice(Mathf.Max(.10f, run - .23f));
                var head = Slice(Mathf.Min(.98f, run + .19f));
                float gleam = Mathf.Sin(phase * Mathf.PI) * fade;
                sheet.Poly(Flow, gleam, Vector2.Lerp(tail.Corner, tail.Face, .25f),
                    Vector2.Lerp(tail.Corner, tail.Face, .62f), Vector2.Lerp(head.Corner, head.Face, .85f),
                    Vector2.Lerp(head.Corner, head.Face, .14f));
                sheet.Poly(Rim, gleam, Vector2.Lerp(tail.Corner, tail.Edge, .28f),
                    Vector2.Lerp(tail.Corner, tail.Edge, .65f), Vector2.Lerp(head.Corner, head.Edge, .83f),
                    Vector2.Lerp(head.Corner, head.Edge, .18f));

                if (reinforced)
                {
                    float bandTop = .27f + .15f * Mathf.Sin(wave);
                    var crest = Slice(bandTop);
                    var inner = Slice(bandTop + .21f);
                    sheet.Poly(Deep, .94f * fade, crest.Face, crest.Corner, crest.Edge,
                        inner.Edge, inner.Corner, inner.Face);
                    sheet.Poly(Rim, .89f * fade, crest.Face, crest.Corner, crest.Edge,
                        Vector2.Lerp(crest.Edge, inner.Edge, .28f), Vector2.Lerp(crest.Corner, inner.Corner, .30f),
                        Vector2.Lerp(crest.Face, inner.Face, .25f));
                }
            }

            if (age >= rise * .72f)
                DrawFoam(middle, width, depth, falling < 0f ? phase : (falling - delay - .085f) / .11f);
        }

        /// <summary>两小绺水沫贴地向前后散开，越靠边越短。</summary>
        /// <param name="middle">这片幕脚沿幕的位置。</param>
        /// <param name="width">这片幕脚所在分段的宽度。</param>
        /// <param name="depth">当前幕身半厚。</param>
        /// <param name="phase">从落地到散尽的比例。</param>
        private void DrawFoam(float middle, float width, float depth, float phase)
        {
            if (phase < 0f || phase >= 1f) return;
            float spread = PixelMotion.EaseOut(phase);
            float alpha = Mathf.Sin(phase * Mathf.PI) * .74f;
            for (int side = -1; side <= 1; side += 2)
            {
                float at = middle + side * width * .19f;
                float inner = side * depth * (.12f + .61f * spread);
                float outer = side * depth * (.47f + .53f * spread);
                sheet.Poly(Foam, alpha, Project(at - width * .17f, inner, 0f),
                    Project(at + width * .17f, inner, 0f), Project(at + width * .12f, outer, 0f),
                    Project(at - width * .07f, outer, 0f));
            }
        }

        /// <summary>用实际幕脚连住两边散开的薄水，在地面上逐渐变宽、变淡。</summary>
        /// <param name="age">本次施放经过的世界秒数。</param>
        /// <param name="falling">退幕后经过的秒数。</param>
        /// <param name="opening">内帘的成形比例。</param>
        /// <param name="length">实际幕脚的半长。</param>
        /// <param name="depth">实际幕脚的半厚。</param>
        /// <param name="scale">当下巨相的显示倍率。</param>
        private void DrawFoot(float age, float falling, float opening, float length, float depth, float scale)
        {
            float opacity = opening * (1f - Mathf.Clamp01(falling / .18f));
            if (opacity <= 0f) return;

            for (int side = -1; side <= 1; side += 2)
            {
                float wave = .92f + .08f * Mathf.Sin(age * 7f + side * 1.6f);
                float fanLength = length * (1f + (scale - 1f) * .40f);
                float fanDepth = side * (depth + opening * (.15f + (scale - 1f) * .90f)) * wave;
                Vector2 left = Project(-length, side * depth * .65f, 0f);
                Vector2 right = Project(length, side * depth * .65f, 0f);
                ground.Poly(GrandWater, opacity * .23f, left, Project(-fanLength, fanDepth * .42f, 0f),
                    Project(-fanLength * .34f, fanDepth, 0f), Project(fanLength * .46f, fanDepth * .84f, 0f),
                    Project(fanLength, fanDepth * .25f, 0f), right);
            }
            ground.Poly(GrandShade, opacity * .45f, Project(-length, -depth, 0f), Project(length, -depth, 0f),
                Project(length, depth, 0f), Project(-length, depth, 0f));
        }

        /// <summary>三片外帘沿幕身错开起落，两侧更薄，中间留下一条较亮的落水。</summary>
        /// <param name="age">本次施放经过的世界秒数。</param>
        /// <param name="falling">退幕后的秒数。</param>
        /// <param name="opening">内帘的成形比例。</param>
        /// <param name="scale">当下巨相的显示倍率。</param>
        /// <param name="reinforcement">实际卸浪前后保有的亮度。</param>
        private void DrawOverflow(float age, float falling, float opening, float scale, float reinforcement)
        {
            float reach = WaterVeilCast.HalfLength * scale;
            float spacing = reach * Mathf.Lerp(.55f, .86f, Mathf.Abs(along.y) / Density);
            for (int step = 0; step < OuterSheets; step++)
            {
                int index = along.y > 0f ? step : OuterSheets - 1 - step;
                float offset = index - 1f;
                float variation = PixelMotion.Noise(seed, index);
                float start = Mathf.Abs(offset) * (.16f + .19f * variation);
                float spread = Mathf.InverseLerp(start, 1f, opening);
                float drain = Mathf.Clamp01((falling - index * .033f - variation * .017f) / .153f);
                if (spread <= 0f || drain >= 1f) continue;

                float height = WaterVeilCast.Height * scale * spread * (.96f - Mathf.Abs(offset) * .22f + .07f * variation);
                float opacity = spread * Mathf.Clamp01((scale - 1f) * 1.8f)
                    * (.42f - .07f * offset + .10f * reinforcement);
                DrawSheet(index, age, drain, spacing * offset, reach * .44f, height,
                    scale * spread * (.40f + .05f * variation), scale * spread * offset * .64f,
                    WaterVeilCast.HalfDepth * .64f * opening, opacity);
            }
        }

        /// <summary>用一片透水和相连的亮面定形，卷边及一道下滑水纹共用它的形状。</summary>
        /// <param name="index">同次施放中这片水的序号。</param>
        /// <param name="age">水纹流动所用的世界秒数。</param>
        /// <param name="drain">水片从顶端逐步落空的比例。</param>
        /// <param name="middle">沿幕身的中心位置。</param>
        /// <param name="span">沿幕身的半长。</param>
        /// <param name="height">离地高度。</param>
        /// <param name="depth">悬空处的半厚。</param>
        /// <param name="bend">这片水向幕前或幕后卷出的距离。</param>
        /// <param name="footDepth">幕脚留在真实挡面内的半厚。</param>
        /// <param name="opacity">整片水的透明度权重。</param>
        private void DrawSheet(int index, float age, float drain, float middle, float span, float height,
            float depth, float bend, float footDepth, float opacity)
        {
            float variation = PixelMotion.Noise(seed, index);
            float wave = age * 6.8f + index * 2.1f + variation;
            bool inner = index == OuterSheets;
            bool main = index == OuterSheets / 2;
            float face = along.x * across.x < 0f ? -1f : 1f;
            float width = Mathf.Abs(along.x) * span + Mathf.Abs(across.x) * depth;
            Vector2 side = inner ? along * span + across * face * footDepth
                : new Vector2(1f, .14f * Mathf.Sin(wave)) * width;
            Vector2 curlDirection = side.normalized;
            float atFoot = inner ? 1f : Mathf.Abs(across.x) * footDepth / width;
            float first = drain * drain;
            float alpha = opacity * (1f - drain * .84f);

            /// <summary>沿同一横向取各段宽度，卷曲向幕脚收回，俯视时水片两边也顺着水流。</summary>
            /// <param name="drop">沿落水方向离幕顶的比例。</param>
            (Vector2 Left, Vector2 Right) Slice(float drop)
            {
                float aboveFoot = 1f - drop * drop * drop;
                float ripple = Mathf.Sin(wave - drop * 4.2f);
                float flare = .78f + .19f * Mathf.Sin(drop * Mathf.PI) + .03f * ripple;
                Vector2 edge = side * Mathf.Lerp(atFoot, flare, aboveFoot);
                float curl = inner ? 0f : (bend + depth * .22f * ripple) * across.x * aboveFoot;
                Vector2 centre = Project(middle, 0f, height * (1f - drop)) + curlDirection * curl;
                return (centre - edge, centre + edge);
            }

            var top = Slice(first);
            var upper = Slice(Mathf.Lerp(first, 1f, .29f));
            var lower = Slice(Mathf.Lerp(first, 1f, .69f));
            var foot = Slice(1f);
            sheet.Poly(GrandDeep, alpha * .67f, top.Left, top.Right, upper.Right, lower.Right, foot.Right,
                foot.Left, lower.Left, upper.Left);

            float light = .38f + .23f * variation + .10f * Mathf.Sin(wave);
            sheet.Poly(GrandWater, alpha * .68f, Vector2.Lerp(top.Left, top.Right, light - .17f),
                Vector2.Lerp(top.Left, top.Right, light + .12f), Vector2.Lerp(upper.Left, upper.Right, light + .26f),
                Vector2.Lerp(lower.Left, lower.Right, light + .18f), Vector2.Lerp(foot.Left, foot.Right, light + .04f),
                Vector2.Lerp(lower.Left, lower.Right, light - .22f), Vector2.Lerp(upper.Left, upper.Right, light - .25f));

            float roll = .14f + .12f * variation;
            if (main)
            {
                var lip = Slice(Mathf.Lerp(first, 1f, .075f + .020f * Mathf.Sin(wave)));
                var fold = Slice(Mathf.Lerp(first, 1f, .13f + .025f * Mathf.Sin(wave - 1.4f)));
                var shoulderEnd = Slice(Mathf.Lerp(first, 1f, .36f));
                Vector2 lipLeft = Vector2.Lerp(lip.Left, lip.Right, .08f);
                Vector2 lipRight = Vector2.Lerp(lip.Left, lip.Right, .94f);
                Vector2 lipBend = Vector2.Lerp(fold.Left, fold.Right, .48f + .10f * Mathf.Sin(wave));
                sheet.Poly(Shoulder, alpha * 1.72f, lipLeft, lipBend, lipRight,
                    Vector2.Lerp(upper.Left, upper.Right, .75f),
                    Vector2.Lerp(shoulderEnd.Left, shoulderEnd.Right, .48f),
                    Vector2.Lerp(upper.Left, upper.Right, .22f));
                sheet.Poly(Crest, alpha * 1.92f, Vector2.Lerp(top.Left, top.Right, .035f),
                    Vector2.Lerp(top.Left, top.Right, .97f), lipRight, lipBend, lipLeft);
            }
            else if (first < roll)
            {
                var lip = Slice(roll);
                float lipSide = index % 2 == 0 ? .24f : .76f;
                sheet.Poly(GrandFlow, alpha * .56f, Vector2.Lerp(top.Left, top.Right, lipSide - .13f),
                    Vector2.Lerp(top.Left, top.Right, lipSide + .13f),
                    Vector2.Lerp(lip.Left, lip.Right, lipSide));
            }

            float phase = Mathf.Repeat(age * (1.35f + .39f * variation) + index * .27f, 1f);
            float head = Mathf.Min(1f, phase * (.43f + .79f * phase));
            float tail = Mathf.Max(first, head - phase * (.24f + .28f * variation));
            if (head > tail)
            {
                var start = Slice(tail);
                var end = Slice(head);
                float line = light + .12f * Mathf.Sin(wave - head * 4.2f);
                float gleam = main ? 1.40f - .51f * head : .71f;
                sheet.Poly(GrandRim, alpha * Mathf.Sin(phase * Mathf.PI) * gleam,
                    Vector2.Lerp(start.Left, start.Right, line),
                    Vector2.Lerp(start.Left, start.Right, line + (main ? .075f : .045f)),
                    Vector2.Lerp(end.Left, end.Right, line + (main ? .139f : .085f)),
                    Vector2.Lerp(end.Left, end.Right, line - .018f));
            }
        }

        /// <summary>从真正的立体接触点压亮一次，余下的少量水珠先飞开再落回去。</summary>
        /// <param name="point">真实接触的地图坐标及离地高度。</param>
        /// <param name="age">实际挡弹后经过的世界秒数。</param>
        private void DrawContact(Vector3 point, float age)
        {
            float flash = 1f - Mathf.Clamp01(age / .072f);
            Vector2 at = origin + new Vector2(point.x - centre.x, centre.y - point.y - point.z) * Density;
            if (flash > 0f)
            {
                Vector2 wing = along.normalized * (2f + flash * 3f);
                sheet.Bar(at - wing, at + wing, 1.2f + flash, Glint, flash);
                sheet.Disc(at, 1f + flash * 1.6f, 1f + flash, Foam, flash);
            }

            string sprayColor = wideTarget > 1f ? GrandRim : Rim;
            for (int index = 0; index < 10; index++)
            {
                float variation = PixelMotion.Noise(seed, 40 + index);
                float time = age - variation * .027f;
                if (time < 0f) continue;
                float fade = 1f - Mathf.Clamp01(time / (.13f + variation * .08f));
                if (fade <= 0f) continue;
                float spread = (index % 2 == 0 ? -1f : 1f) * time * (3.5f + variation * 3.5f);
                float depth = time * (PixelMotion.Noise(seed, 60 + index) - .5f) * 5.5f;
                float lift = Mathf.Max(-point.z, time * (3f + variation * 4.1f - time * 41f));
                Vector2 drop = at + along * spread + across * depth - Vector2.up * (lift * Density);
                sheet.Box(drop.x, drop.y, 1f + variation, 1f, index % 3 == 0 ? Glint : sprayColor, fade * .90f);
            }
        }

        /// <summary>把沿幕、横幕及离地距离换为俯视画布像素。</summary>
        /// <param name="length">从幕心沿幕的距离。</param>
        /// <param name="depth">从幕心向正面或背面的距离。</param>
        /// <param name="height">离地高度。</param>
        private Vector2 Project(float length, float depth, float height) =>
            origin + along * length + across * depth - Vector2.up * (height * Density);

        /// <summary>结束后立即回收本次的地面和水片图层。</summary>
        public void Dispose()
        {
            ground.Dispose();
            sheet.Dispose();
        }
    }
}
