using System.Collections.Generic;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.ChaosSplintersCast;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class ChaosSplintersDrawing
{
    /// <summary>最后一列晶片收回后，脚下的晶床才完全退去。</summary>
    internal const float GrandWake = 1.38f;
    private const string CrystalViolet = "#685183", CrystalFace = "#A68BD1", CrystalCut = "#DEC9F2";

    /// <summary>先描出已飞过的三路晶床，再让两翼外翻，最后让中轴立成高脊。</summary>
    /// <param name="at">从本阵位受理起的世界秒数。</param>
    private void DrawGrand(float at, IReadOnlyList<Flight> flights, Meeting? grandWingContact)
    {
        float scale = Mathf.Clamp01((appearance.At(at, appearance.Seconds) - 1f) / 6.25f);
        if (scale <= .03f) return;
        if (flights[0].Index == 0) DrawGrandRow(flights[0], at, scale, false);
        if (seekPrimaryTarget && flights.Count > 2) DrawGrandRow(flights[2], at, scale, true);
        if (grandWingContact is { } contact) DrawContactFan(contact, at, scale);
    }

    /// <summary>在真实触点翻开五块厚晶，向中脊的两侧铺开扇面。</summary>
    /// <param name="contact">这一路碎晶实际碰到敌人的位置和时点。</param>
    /// <param name="at">当前施放时点。</param>
    /// <param name="size">当前巨相比例。</param>
    private void DrawContactFan(Meeting contact, float at, float size)
    {
        float age = at - contact.At;
        float fade = 1f - Mathf.InverseLerp(1.05f, GrandWake, age);
        if (age < 0f || fade <= 0f) return;
        Vector2 root = contact.Point;
        // 沿各阵位的朝向分出两侧，压短纵深，使展开的外缘在远景里留出横向间隔。
        Vector2 outward = new Vector2(forward.x, forward.y * .32f).normalized * wingSide;
        Vector2 side = new(-outward.y, outward.x);
        for (int blade = 0; blade < 5; blade++)
        {
            float lane = blade - 2;
            float openAt = (2f - Mathf.Abs(lane)) * .055f;
            float spread = PixelMotion.EaseOut(Mathf.InverseLerp(openAt, openAt + .17f, age));
            float tilt = PixelMotion.EaseOut(Mathf.InverseLerp(openAt + .06f, openAt + .34f, age)) *
                (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.82f + openAt, 1.20f + openAt, age)));
            if (spread <= 0f) continue;

            Vector2 edge = root + (outward * (19.3f - Mathf.Abs(lane) * 1.7f) + side * (lane * 4.5f)) *
                (size * spread);
            Vector2 waist = Vector2.Lerp(root, edge, .62f);
            float half = size * spread * (1.9f + .2f * Mathf.Abs(lane));
            Vector2 fold = waist + side * half;
            Vector2 back = waist - side * half;
            Vector2 foot = root + side * (lane * .47f);
            float lift = (9.7f - Mathf.Abs(lane) * 1.6f) * size * tilt;
            ground.Poly(GroundShade, .62f * fade, GroundPixel(foot), GroundPixel(back),
                GroundPixel(edge), GroundPixel(fold));

            Vector2 basePoint = AirPixel(new Vector3(foot.x, foot.y, .1f));
            Vector2 toe = AirPixel(new Vector3(edge.x, edge.y, lift * .83f));
            Vector2 top = AirPixel(new Vector3(fold.x, fold.y, lift));
            Vector2 heel = AirPixel(new Vector3(back.x, back.y, lift * .30f));
            Vector2 crease = Vector2.Lerp(toe, basePoint, .38f);
            front.Poly(Rim, .98f * fade, basePoint, heel, toe, top);
            front.Poly(CrystalViolet, .95f * fade, basePoint, heel, toe, crease);
            front.Poly(CrystalFace, .98f * fade, basePoint, crease, toe, top);
            front.Poly(CrystalCut, .94f * fade, top, toe, Vector2.Lerp(toe, crease, .44f),
                Vector2.Lerp(top, basePoint, .37f));
        }
    }

    /// <summary>每片晶体钉在飞行经过的一个固定位置，飞止后仍依原顺序逐片伏下。</summary>
    /// <param name="flight">确定这一列的实际位置、朝向与挡点。</param>
    /// <param name="at">从本阵位受理起的世界秒数。</param>
    /// <param name="scale">本阵位当前已长成的巨相比例。</param>
    /// <param name="crown">子晶能从晶床立起整列断面，母晶只留下低伏的起势。</param>
    private void DrawGrandRow(Flight flight, float at, float scale, bool crown)
    {
        const int pieces = 5;
        float stoppedAt = Mathf.Min(flight.EndAt, flight.ReachAt);
        for (int index = 0; index < pieces; index++)
        {
            float progress = (index + .5f) / pieces;
            float reachedAt = Mathf.Lerp(flight.StartAt, flight.ReachAt, progress);
            if (reachedAt > Mathf.Min(at, stoppedAt)) break;

            float age = at - reachedAt;
            float open = PixelMotion.EaseOut(Mathf.InverseLerp(.02f, .28f, age));
            float fold = PixelMotion.EaseOut(Mathf.InverseLerp(.80f + progress * .13f,
                1.21f + progress * .13f, at - stoppedAt));
            float visible = 1f - Mathf.InverseLerp(1.18f, GrandWake, at - stoppedAt);
            if (visible <= 0f) break;
            Vector2 root = flight.At(reachedAt);
            DrawGrandPlate(root, flight.Direction, progress, scale, open * (1f - fold), visible, crown);
        }
    }

    /// <summary>低伏时能见到横排宽晶，翻起后露出有暗背、亮面和错棱的厚断面。</summary>
    /// <param name="root">脚下已经经过的实际飞行位置。</param>
    /// <param name="axis">晶路方向。</param>
    /// <param name="progress">该片在一列中的位置。</param>
    /// <param name="size">晶片长成的比例。</param>
    /// <param name="hinge">从贴地到立起的程度。</param>
    /// <param name="visible">退场前可见程度。</param>
    /// <param name="crown">是否属于碎晶翻起的高排。</param>
    private void DrawGrandPlate(Vector2 root, Vector2 axis, float progress, float size, float hinge,
        float visible, bool crown)
    {
        bool spine = crown && seekPrimaryTarget;
        Vector2 outward = new(-axis.y * wingSide, axis.x * wingSide);
        float width = Mathf.Lerp(.8f, 1.8f, size);
        float sweep = Mathf.Lerp(1.4f, 7.1f, progress) * size;
        float tilt = Mathf.Sin(progress * Mathf.PI);
        Vector2 foot = root + outward * width * .35f;
        Vector2 heel = root - axis * width * .65f - outward * width * .18f;
        Vector2 toe = root + axis * width * .67f;
        Vector2 edge;
        if (seekPrimaryTarget)
        {
            edge = root + axis * ((3.9f * progress - 1.55f) * size) +
                outward * ((progress - .5f) * 2.6f * size);
        }
        else
        {
            // 两翼的晶片以真实碎晶路径为脚，一列向左后铺，另一列向右前铺。
            // 翻起后仍留足水平间隔，使远处的视线不把两翼和中脊压成同一根柱。
            float reach = Mathf.Lerp(3.7f, 11.4f, progress) * size;
            edge = root + forward * (wingSide * reach) + outward * sweep;
        }
        if (!crown) edge = Vector2.Lerp(root, edge, .68f);
        Vector2 groundTip = Vector2.Lerp(root, edge, Mathf.Lerp(.97f, .37f, hinge));
        Vector2 tip = Vector2.Lerp(groundTip, edge, .6f * hinge);
        float height = (spine ? 6f + 9.8f * tilt : crown ? 3.5f + 4.6f * tilt : 1.5f) * size * hinge;

        ground.Poly(GroundShade, .64f * visible, GroundPixel(heel), GroundPixel(foot), GroundPixel(groundTip),
            GroundPixel(toe));
        float flatFace = (1f - hinge) * visible;
        if (flatFace > .04f)
        {
            Vector2 bevel = Vector2.Lerp(foot, groundTip, .64f);
            ground.Poly(CrystalViolet, .94f * flatFace, GroundPixel(heel), GroundPixel(bevel),
                GroundPixel(groundTip), GroundPixel(toe));
            ground.Poly(CrystalFace, .88f * flatFace, GroundPixel(heel), GroundPixel(foot),
                GroundPixel(bevel), GroundPixel(Vector2.Lerp(heel, toe, .45f)));
        }
        if (height <= .04f) return;

        Vector2 baseLeft = Lift(heel, .08f), baseRight = Lift(toe, .05f);
        Vector2 lip = Lift(Vector2.Lerp(foot, tip, .59f), .36f * height);
        Vector2 crest = Lift(tip, height);
        Vector2 shoulder = Lift(Vector2.Lerp(heel, tip, .70f) - axis * (width * .55f), height * .77f);
        Vector2 fold = Lift(Vector2.Lerp(heel, tip, .34f), height * .44f);
        Vector2 notch = Lift(Vector2.Lerp(toe, tip, .73f) + axis * (width * .43f), height * .58f);
        front.Poly(Rim, .98f * visible, baseLeft, shoulder, crest, notch, baseRight, lip);
        front.Poly(CrystalViolet, .97f * visible, baseLeft, shoulder, crest, fold, lip);
        front.Poly(CrystalFace, .94f * visible, crest, notch, baseRight, lip, fold);
        front.Poly(CrystalCut, .89f * visible, shoulder, crest, notch,
            Vector2.Lerp(notch, lip, .33f), Vector2.Lerp(shoulder, fold, .22f));

        Vector2 Lift(Vector2 point, float z) => AirPixel(new Vector3(point.x, point.y, z));
    }
}
