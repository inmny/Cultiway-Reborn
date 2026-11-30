using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.BasicSpells;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Visuals.PixelFx
{
    public sealed partial class PixelFxPresentation
    {
    }
}

namespace Cultiway.Content.Combat.BasicSpells
{
    using Cultiway.Content.Visuals.PixelFx;

    /// <summary>内帘贴住挡面，巨相薄水在外侧回落，水沫从真实挡箭触点散开。</summary>
    internal sealed class WaterVeilDrawing : IDisposable
    {

        /// <summary>每格的像素数、普通水幕的画布边长和折水段数。</summary>
        private const int Density = 10, Side = 80, Folds = 6;

        /// <summary>限制巨相大小，给斜向幕脚和最高的水片一起留边。</summary>
        private const float OverflowLimit = 6f, OverflowCanvasWidth = 6.7f;

        /// <summary>常规折水的暗影、水面、亮纹及两种水帘共用的触点亮芯。</summary>
        private const string Shade = "#183C53", Deep = "#165A85", Water = "#258DBC", Flow = "#51C5DD",
            Rim = "#9DE9EF", Glint = "#C4F4FA", Foam = "#F0FFF8";

        /// <summary>巨相薄水的暗影、本色、透水面和水纹。</summary>
        private const string GrandShade = "#245264", GrandDeep = "#236987", GrandWater = "#409BB1",
            GrandFlow = "#72CDDA", GrandRim = "#A4E7EB";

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
