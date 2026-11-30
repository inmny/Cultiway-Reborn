using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.MetalNeedlesCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>三支真针各带一副金匣，匣脚沿已走的针路展开，匣叶向上翻立。</summary>
internal sealed partial class MetalNeedlesDrawing
{
    /// <summary>残匣短暂停留，再从根部错开收回的世界秒数。</summary>
    internal const float GrandHold = .34f, GrandFade = .62f;

    /// <summary>远景画层的尺寸及每格像素数。</summary>
    private const int GrandSize = 384, GrandDensity = 10;

    /// <summary>地面刻轨和空中匣叶分别绘制，地面位置仍能辨认。</summary>
    private PixelWorldCanvas grandGround, grandAir;

    /// <summary>用两层画布覆盖整个三针扇面和上翻的匣叶。</summary>
    private void CreateGrandDrawing(Transform root)
    {
        grandGround = new PixelWorldCanvas(root, "金针 · 匣底刻轨", RenderSortingLayerNames.EffectsBack_3,
            0, GrandSize, GrandSize, GrandDensity);
        grandAir = new PixelWorldCanvas(root, "金针 · 鳞匣", RenderSortingLayerNames.EffectsTop_5,
            0, GrandSize, GrandSize, GrandDensity);
    }

    /// <summary>蓄势先在掌边开短匣；离手后每支沿自己的轨迹翻起整排匣叶，最后在真实停点收拢。</summary>
    /// <param name="at">施放经过的世界秒数。</param>
    private void DrawGrand(float at, bool released, IReadOnlyList<Needle> needles, bool rack)
    {
        Vector2 centre = (Vector2)origin + forward * 3.4f;
        Vector2 airCentre = centre + Vector2.up * (origin.z + 2.5f);
        grandGround.Place(centre, false);
        grandAir.Place(airCentre, false);
        grandGround.Clear();
        grandAir.Clear();
        Vector2 Ground(Vector2 point) => Vector2.one * (GrandSize * .5f) + GrandDensity * PixelDirection(point - centre);
        Vector2 Air(Vector3 point) => Vector2.one * (GrandSize * .5f) +
            GrandDensity * PixelDirection((Vector2)point + Vector2.up * point.z - airCentre);
        float scale = Mathf.Min(13f, appearance.At(at, appearance.Seconds));
        Needle centreNeedle = needles[needles.Count / 2];
        float last = -1f;
        bool active = false;
        foreach (Needle needle in needles)
        {
            last = Mathf.Max(last, needle.EndAt);
            active |= needle.EndAt < 0f;
        }
        float rackFade = active ? 1f : 1f - Mathf.InverseLerp(GrandHold, GrandHold + GrandFade, at - last);
        float rackOpen = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.02f, ReleaseAt, at)) * rackFade;
        Vector2 rearAxis = forward * (.67f * scale * rackOpen);
        Vector2 crossAxis = new Vector2(-forward.y, forward.x) * (.32f * scale * rackOpen);
        Vector3 mouth = released ? TipAt(centreNeedle, ReleaseAt) : ChargeTip(centreNeedle, at);
        Vector2 heel = (Vector2)origin - rearAxis;
        if (rack && rackOpen > 0f)
        {
            grandGround.Poly(Rim, .85f * rackOpen, Ground(heel), Ground((Vector2)origin + crossAxis),
                Ground(mouth), Ground((Vector2)origin - crossAxis));
            for (int tooth = 0; tooth < 5; tooth++)
            {
                float progress = (tooth + .5f) / 5f;
                Vector2 joint = Vector2.Lerp(heel, origin, progress);
                Vector2 shoe = crossAxis * progress;
                Vector3 peak = (Vector3)joint + Vector3.forward * (scale * rackOpen * (.17f + .34f * progress));
                grandAir.Poly(Bronze, rackOpen, Air((Vector3)(joint - shoe)), Air(peak),
                    Air((Vector3)(joint + shoe)), Air((Vector3)(joint + rearAxis * .09f)));
                grandAir.Bar(Air((Vector3)(joint - shoe)), Air(peak), 1.9f, Edge, rackOpen);
                grandAir.Bar(Air(peak), Air((Vector3)(joint + shoe)), 1.5f, Brass, rackOpen);
            }
            grandGround.Bar(Ground(heel), Ground(mouth), 2.5f, Edge, rackOpen);
        }
        foreach (Needle needle in needles)
        {
            Vector3 tail = released ? TipAt(needle, ReleaseAt) : ChargeTip(needle, at) - (Vector3)needle.Direction * .8f;
            Vector3 tip = !released ? ChargeTip(needle, at) : needle.EndAt < 0f ? TipAt(needle, at) : needle.EndPoint;
            float collapse = needle.EndAt < 0f ? 0f : Mathf.InverseLerp(GrandHold, GrandHold + GrandFade, at - needle.EndAt);
            float exposure = released ? 1f : Mathf.SmoothStep(0f, .75f, at / ReleaseAt);
            float length = Vector2.Distance(tail, tip);
            Vector2 side = new(-needle.Direction.y, needle.Direction.x);
            float railOpen = exposure * (1f - collapse);
            Vector2 root = Vector2.Lerp(tail, tip, collapse * .85f);
            Vector2 rib = side * (.38f * scale * railOpen);
            Vector2 outside = rib * (needle.Lane * 1.4f);
            // 三条铜轨在扇面上分开。先铺暗底，再画亮边，让远景能读出针路与匣身之间的距离。
            if (length > .05f && railOpen > 0f)
            {
                Vector2 flank = Vector2.Lerp(root, tip, .68f) + outside;
                grandGround.Poly(Rim, .82f * railOpen, Ground(root), Ground(flank + rib),
                    Ground(tip), Ground(flank - rib));
                grandGround.Bar(Ground(root), Ground(tip), 2.6f, Glint, railOpen);
                grandGround.Bar(Ground(root), Ground(flank + rib), 2.25f, Edge, railOpen);
                grandGround.Bar(Ground(flank + rib), Ground(tip), 2.25f, Brass, railOpen);
                grandGround.Bar(Ground(root), Ground(flank - rib), 1.8f, Brass, railOpen);
                grandGround.Bar(Ground(flank - rib), Ground(tip), 1.8f, Edge, railOpen);
            }
            int leaves = Mathf.Clamp(Mathf.CeilToInt(length / 1.13f), 1, 6);
            for (int index = 0; index < leaves; index++)
            {
                float along = (index + .45f) / leaves;
                float close = Mathf.InverseLerp(along * .26f, .64f + along * .36f, collapse);
                float open = exposure * (1f - close);
                if (open <= 0f) continue;
                Vector3 foot = Vector3.Lerp(tail, tip, along);
                float width = (.20f + .20f * Mathf.Sin(along * Mathf.PI)) * scale * open;
                float height = (.25f + .72f * along) * scale * open;
                Vector2 advance = needle.Direction * Mathf.Min(.58f, length / (leaves * 1.6f));
                Vector2 left = (Vector2)foot + side * width;
                Vector2 right = (Vector2)foot - side * width;
                Vector2 toe = (Vector2)foot + advance;
                grandGround.Poly(Rim, .60f * open, Ground(left), Ground(toe), Ground(right), Ground((Vector2)foot - advance));
                grandGround.Bar(Ground(left), Ground(toe), 1.3f, Brass, .8f * open);
                grandGround.Bar(Ground(toe), Ground(right), 1.3f, Brass, .8f * open);

                for (int wing = -1; wing <= 1; wing += 2)
                {
                    float reach = width * wing * (wing == needle.Lane ? 2.25f : .64f);
                    Vector2 sweep = needle.Direction * (scale * open * along * .54f);
                    Vector3 outer = (Vector2)foot + side * reach + sweep;
                    grandGround.Bar(Ground(foot), Ground(outer), 1.25f, Bronze, .72f * open);
                    Vector3 shoulder = foot + (Vector3)(side * (reach * .63f) + sweep * .68f - advance * .63f) +
                        Vector3.forward * (height * (wing == 1 ? .7f : .53f));
                    Vector3 crest = foot + (Vector3)(advance * .72f) + Vector3.forward * height;
                    Vector3 inner = foot + (Vector3)advance;
                    grandAir.Poly(Rim, .94f * open, Air(outer), Air(shoulder), Air(crest), Air(inner));
                    grandAir.Poly(Bronze, .86f * open, Air(Vector3.Lerp(outer, shoulder, .18f)),
                        Air(Vector3.Lerp(shoulder, crest, .15f)), Air(crest), Air(Vector3.Lerp(inner, crest, .19f)));
                    grandAir.Poly(Brass, .92f * open, Air(shoulder), Air(crest), Air(Vector3.Lerp(inner, outer, .4f)));
                    grandAir.Bar(Air(outer), Air(shoulder), 1.25f, Bronze, open);
                    grandAir.Bar(Air(Vector3.Lerp(inner, outer, .33f)), Air(Vector3.Lerp(shoulder, crest, .48f)),
                        1.1f, Brass, open);
                    grandAir.Bar(Air(shoulder), Air(crest), 1.9f, Edge, open);
                    grandAir.Bar(Air(Vector3.Lerp(shoulder, crest, .45f)), Air(crest), 1.05f, Glint, open);
                }
            }
            if (needle.Target != 0 && at - needle.EndAt < GrandHold)
            {
                float flash = 1f - Mathf.InverseLerp(0f, GrandHold, at - needle.EndAt);
                Vector2 axis = PixelDirection(needle.Direction) * GrandDensity;
                PaintFlare(grandAir, Air(needle.EndPoint), axis, .24f * scale, flash, .12f * scale);
            }
        }
        grandGround.Publish();
        grandAir.Publish();
    }
}
