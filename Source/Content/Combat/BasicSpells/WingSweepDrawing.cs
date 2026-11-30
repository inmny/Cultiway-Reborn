using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.WingSweepCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>以原版整身姿态、低位风翼和沿真实弧线消散的余风表现同一次横扫。</summary>
internal sealed class WingSweepDrawing : IDisposable
{
    /// <summary>像素画布的边长与每格像素数。</summary>
    private const int CanvasSize = 88;
    private const float Density = 12f;
    private const float MaxWingSize = 10f;

    /// <summary>脚下投影与背风面，以及遮在脚前的风翼。</summary>
    private PixelWorldCanvas ground, front;

    /// <summary>当前画面边长和已展开的巨相大小。</summary>
    private int drawSize;
    private float wingSize;
    private Vector2 foot;
    private readonly Vector2 aim;
    private readonly float HalfSweep;
    private readonly float[] reach;
    private readonly SpellAppearance appearance;
    private readonly int id;
    private float swept, frontReach;
    private int reachCount;
    private float Arc => 2f * HalfSweep;
    private Vector2 Axis(float angle) => WingSweepCast.Axis(aim, HalfSweep, angle);

    /// <summary>按原版人物的前后层次建立低位画布。</summary>
    internal WingSweepDrawing(Transform root, Vector2 foot, Vector2 aim, float half, float[] reach,
        SpellAppearance appearance, int id)
    {
        this.foot = foot;
        this.aim = aim;
        this.reach = reach;
        this.appearance = appearance;
        this.id = id;
        HalfSweep = half;
        drawSize = appearance.Target > 1f
            ? Mathf.CeilToInt(2f * Density * (Outer + (Mathf.Min(appearance.Target, MaxWingSize) - 1f) * 4.35f)) + 24
            : CanvasSize;
        ground = new PixelWorldCanvas(root, "拂翼 · 地面与背风", RenderSortingLayerNames.Objects_4, -90,
            drawSize, drawSize, Density);
        front = new PixelWorldCanvas(root, "拂翼 · 前风", RenderSortingLayerNames.EffectsTop_5, 1,
            drawSize, drawSize, Density);
        ground.Place(foot, false);
        front.Place(foot, false);
    }

    /// <summary>整身沿固定脚下从左收肩、向右发力，再回正。</summary>
    /// <param name="actor">原版正在绘制的人物。</param>
    /// <param name="renderer">人物的整张贴图。</param>
    internal static bool PaintPose(SpriteRenderer renderer, Vector2 aim, bool facedRight, float age)
    {
        if (renderer.sprite == null) return false;
        float load = Mathf.SmoothStep(0f, 1f, age / ReleaseAt) *
            (1f - Mathf.InverseLerp(ReleaseAt, ReleaseAt + .09f, age));
        float drive = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ReleaseAt, .29f, age)) *
            (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.32f, RecoverAt, age)));
        Vector2 shift = Tangent(aim) * (.24f * drive - .15f * load) + aim * (.12f * drive);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, new Vector3(shift.x, shift.y, -.10f * load - .07f * drive),
            renderer.sprite.bounds.size.y * scale * .64f, renderer.transform.position, scale, null, Vector2.zero, flipX: facedRight);
        return true;
    }

    /// <summary>先收起低风，再叠上余风、主翼和脚边的接触画面。</summary>
    /// <param name="age">施放经过的世界秒数。</param>
    internal void Draw(Vector2 point, float age, float swept, float frontReach, int reachCount,
        IReadOnlyList<PixelWorldFact> facts)
    {
        if (foot != point)
        {
            foot = point;
            ground.Place(point, false);
            front.Place(point, false);
        }
        this.swept = swept;
        this.frontReach = frontReach;
        this.reachCount = reachCount;
        ground.Clear();
        front.Clear();
        wingSize = appearance.Target > 1f ? Mathf.Min(MaxWingSize, appearance.At(age, appearance.Seconds)) : 1f;
        float opening = Mathf.SmoothStep(0f, 1f, swept / 13f);
        float startingReach = reachCount == 0 ? frontReach : reach[0];
        if (startingReach > Inner && swept < 13f)
        {
            float gathered = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.03f, ReleaseAt, age));
            float extent = Mathf.Lerp(.20f, .79f, gathered);
            Vector2 axis = Axis(0f);
            Vector2 start = Pixel(axis, Inner, .08f), end = Pixel(axis, Mathf.Lerp(Inner, startingReach, extent), .15f);
            ground.Bar(start + Vector2.up, end + Vector2.up, .7f, "#405e61", gathered * (1f - opening) * .7f);
            (axis.y >= 0f ? ground : front).Bar(start, end, .90f, "#a7d2c7", gathered * (1f - opening) * .76f);
        }

        if (swept > 0f)
        {
            DrawWake(age);
            float folding = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(SweepEnd, .455f, age));
            if (wingSize > 1f) DrawGrandPlumes(age);
            if (folding < 1f) DrawWing(opening, folding);
            DrawContacts(age, facts);
        }
        ground.Publish();
        front.Publish();
    }

    /// <summary>低风扫过一段后，从实际通畅的翼根翻出离地长羽，再沿原弧逐片压回。</summary>
    private void DrawGrandPlumes(float age)
    {
        const int plumes = 15;
        for (int index = 0; index < plumes; index++)
        {
            float angle = (index + .5f) * Arc / plumes;
            if (angle > swept) break;
            float reach = ReachAt(angle);
            if (reach <= Inner + .15f) continue;

            float lag = (swept - angle) / Arc;
            float settle = Mathf.Clamp01(lag * .42f + Mathf.Max(0f, age - SweepEnd) / (.20f + .05f * index / plumes));
            float fold = 1f - Mathf.SmoothStep(0f, 1f, settle);
            float extend = (wingSize - 1f) * fold * Mathf.Lerp(.66f, 1f, Mathf.Sin(Mathf.PI * index / plumes));
            if (extend <= .08f) continue;

            float featherSpan = Arc / plumes * Mathf.Lerp(.84f, 2.8f, index / (float)(plumes - 1));
            Vector2 axis = Axis(angle), trailing = Axis(Mathf.Max(0f, angle - featherSpan));
            Vector2 root = Pixel(axis, reach, .27f);
            Vector2 rib = Pixel(axis, reach + 1.82f * extend, .56f + .63f * extend);
            Vector2 tip = Pixel(trailing, reach + 3.04f * extend, .39f + .93f * extend);
            Vector2 foldEdge = Pixel(trailing, reach + 1.98f * extend, .21f + .29f * extend);
            Vector2 castShadow = Pixel(trailing, reach + 2.74f * extend, 0f);
            ground.Poly("#234f4a", fold * .43f, root, Pixel(axis, reach + 1.40f * extend, 0f), castShadow,
                Pixel(trailing, reach + 1.06f * extend, 0f));
            front.Poly("#184b49", fold, root, rib, tip, foldEdge);
            front.Poly("#61b5a5", fold, root, rib, tip, Vector2.Lerp(foldEdge, rib, .43f));
            front.Poly("#a4dfc8", fold, Vector2.Lerp(root, rib, .32f), rib, tip,
                Vector2.Lerp(foldEdge, rib, .74f));
            front.Bar(rib, Vector2.Lerp(rib, tip, .83f), 1.3f, "#d1f3dc", fold);
        }
    }

    /// <summary>从细尾铺到当前前缘，让深青近侧托住断续反光的风面。</summary>
    /// <param name="opening">风从薄片撑开为翼面的程度。</param>
    /// <param name="folding">扫毕后翼面沿已走轨迹收拢的程度。</param>
    private void DrawWing(float opening, float folding)
    {
        float width = Mathf.Min(swept, Mathf.Lerp(29f, 12f, folding) * Mathf.Sqrt(wingSize));
        float opacity = (1f - folding) * Mathf.Lerp(.74f, 1f, opening);
        int sections = Mathf.CeilToInt(10f * Mathf.Sqrt(wingSize));
        var tail = WingPoints(swept - width, 1f, opening, folding);
        for (int section = sections - 1; section >= 0; section--)
        {
            float part = section / (float)sections;
            float angle = swept - width * part;
            var lead = WingPoints(angle, part, opening, folding);
            if (lead.Extent > Inner && tail.Extent > Inner)
            {
                float alpha = opacity * (1f - .90f * part * part);
                PixelWorldCanvas layer = Axis(angle - width / (2f * sections)).y >= 0f ? ground : front;
                ground.Poly("#2c5d57", alpha * Mathf.Lerp(.24f, .48f, (wingSize - 1f) / (MaxWingSize - 1f)),
                    tail.Root, lead.Root, lead.Toe, tail.Toe);
                layer.Poly("#225450", alpha, tail.Sole, lead.Sole, lead.Ridge, tail.Ridge);
                layer.Poly("#3b837a", alpha, tail.Ridge, lead.Ridge, lead.Tip, tail.Tip);
                layer.Poly("#79bbab", alpha, tail.Ridge, lead.Ridge, lead.Brow, tail.Brow);
                if (section is 0 or 1 or 3 or 4 or 6)
                    layer.Poly("#c7eee0", alpha * (1f - part), tail.Ridge, lead.Ridge,
                        Vector2.Lerp(lead.Ridge, lead.Brow, .61f), Vector2.Lerp(tail.Ridge, tail.Brow, .55f));
                if (wingSize > 1f && section % 3 == 1)
                    DrawRaisedFeather(layer, angle, lead.Extent, part, alpha, opening, folding);
            }
            tail = lead;
        }
    }

    /// <summary>从同一段贴地风脊上折出羽片，接近边缘时逐片升起，收势时压回翼面。</summary>
    private void DrawRaisedFeather(PixelWorldCanvas layer, float angle, float extent, float part,
        float alpha, float opening, float folding)
    {
        float raise = (wingSize - 1f) * opening * (1f - folding) * (1f - .68f * part);
        float tailAngle = Mathf.Max(0f, angle - Mathf.Lerp(5f, 13f, part));
        float tailExtent = ReachAt(tailAngle);
        if (tailExtent <= Inner) return;

        Vector2 hinge = Pixel(Axis(angle), Mathf.Lerp(Inner, extent, .52f), .20f + .53f * raise);
        Vector2 ridge = Pixel(Axis(tailAngle), Mathf.Lerp(Inner, tailExtent, .70f), .25f + .79f * raise);
        Vector2 tip = Pixel(Axis(tailAngle), Mathf.Lerp(Inner, tailExtent, .97f), .22f + .93f * raise);
        Vector2 low = Pixel(Axis(tailAngle), Mathf.Lerp(Inner, tailExtent, .86f), .12f + .28f * raise);
        alpha *= Mathf.Clamp01(raise);
        layer.Poly("#1e514c", alpha, hinge, ridge, tip, low);
        layer.Poly("#68ae9c", alpha, hinge, ridge, tip, Vector2.Lerp(hinge, low, .54f));
        layer.Bar(ridge, tip, 1.1f, "#c7eee0", alpha * .78f);
    }

    /// <summary>从同一段真实半径取落地边、拱起的青色厚面和薄外缘。</summary>
    /// <param name="angle">从左侧起点扫过的实际角度。</param>
    /// <param name="part">从风翼前缘到尾梢的比例。</param>
    /// <param name="opening">风翼展开的程度。</param>
    /// <param name="folding">风翼的收势比例。</param>
    private (Vector2 Root, Vector2 Toe, Vector2 Sole, Vector2 Ridge, Vector2 Brow, Vector2 Tip, float Extent)
        WingPoints(float angle, float part, float opening, float folding)
    {
        Vector2 axis = Axis(angle);
        float extent = ReachAt(angle);
        float root = Mathf.Lerp(Inner, extent, .80f * part * part + .10f * folding);
        float outer = Mathf.Lerp(extent, root, .14f * part + .60f * part * part);
        float ridge = Mathf.Lerp(root, outer, .59f + .17f * part);
        float lift = Mathf.Lerp(.49f, .075f, part) * Mathf.Lerp(.74f, 1f, opening) * (1f - .76f * folding);
        lift *= 1f + (wingSize - 1f) * .58f * (1f - folding);
        return (Pixel(axis, root, 0f), Pixel(axis, outer, 0f), Pixel(axis, root, lift * .10f),
            Pixel(axis, ridge, lift), Pixel(axis, Mathf.Lerp(ridge, outer, .69f), lift * .65f),
            Pixel(axis, outer, lift * .20f), extent);
    }

    /// <summary>在已走过的弧段留下固定的短风纹，各自在原处收短、沉低、错时回暗。</summary>
    /// <param name="age">本次动作已经过去的世界秒数。</param>
    private void DrawWake(float age)
    {
        int seed = id;
        int grains = Mathf.CeilToInt(16f * Mathf.Sqrt(Mathf.Clamp(appearance.Target, 1f, MaxWingSize)));
        for (int index = 0; index < grains; index++)
        {
            float grain = PixelMotion.Noise(seed, index);
            float angle = (index + .35f + .3f * grain) * Arc / grains;
            float lag = swept - angle;
            float fade = (lag - 8f) / 88f + Mathf.Max(0f, age - SweepEnd) / Mathf.Lerp(.17f, .245f, grain);
            if (lag < 8f || fade >= 1f) continue;

            float halfArc = Mathf.Lerp(2.9f, .65f, fade) * Mathf.Sqrt(wingSize);
            float firstAngle = Mathf.Max(0f, angle - halfArc), lastAngle = angle + halfArc;
            float first = ReachAt(firstAngle), last = ReachAt(lastAngle);
            float clearance = Mathf.Min(ReachAt(angle), Mathf.Min(first, last)) - Inner;
            if (clearance <= .12f) continue;

            float spot = Mathf.Lerp(.49f, .87f, grain);
            float lift = .09f * (1f - fade);
            Vector2 start = Pixel(Axis(firstAngle), Mathf.Lerp(Inner, first, spot), lift);
            Vector2 end = Pixel(Axis(lastAngle), Mathf.Lerp(Inner, last, spot), lift);
            float half = Mathf.Min(Mathf.Lerp(1.15f, .35f, fade), clearance * Density * .12f);
            ground.Bar(start, end, half, "#3d736a", .78f * (1f - fade));
            if (fade < .57f)
                ground.Bar(Vector2.Lerp(start, end, .31f), end, half * .47f, "#a9d6c5", .79f * (1f - fade));
        }
    }

    /// <summary>在真实触身处压亮前面，在实际停点把同一股风折向来路。</summary>
    /// <param name="age">本次动作已经过去的世界秒数。</param>
    private void DrawContacts(float age, IReadOnlyList<PixelWorldFact> facts)
    {
        foreach (var fact in facts)
        {
            if (fact.Phase == "拂翼外拨")
            {
                float fadeOutward = Mathf.InverseLerp(0f, .13f, age - fact.Time);
                if (fadeOutward >= 1f) continue;

                Vector2 stop = fact.Point - foot;
                Vector2 heelPoint = stop - stop.normalized * (.46f * (1f - fadeOutward));
                Vector2 tip = Pixel(stop.normalized, stop.magnitude, .08f);
                Vector2 outwardHeel = Pixel(heelPoint.normalized, heelPoint.magnitude, .16f);
                Vector2 side = new(stop.y, stop.x);
                side = side.normalized * (2f * (1f - fadeOutward));
                ground.Poly("#3b837a", 1f - fadeOutward, outwardHeel + side, tip, outwardHeel - side);
                ground.Bar(Vector2.Lerp(outwardHeel, tip, .36f), tip, .55f, "#c7eee0", 1f - fadeOutward);
                continue;
            }
            bool blocked = fact.Phase == "拂翼受阻";
            if (!blocked && fact.Phase != "拂翼触身") continue;
            float fade = (age - fact.Time) / (blocked ? .12f : .075f);
            if (fade >= 1f) continue;

            Vector2 offset = fact.Point - foot;
            float radius = offset.magnitude;
            float angle = Mathf.Clamp(HalfSweep - Vector2.SignedAngle(aim, offset), 0f, swept);
            float curl = Mathf.Max(0f, angle - Mathf.Lerp(blocked ? 7f : 2f, blocked ? 18f : 6f, fade));
            float bend = Mathf.Lerp(angle, curl, .44f);
            if (Mathf.Min(ReachAt(curl), ReachAt(bend)) <= Inner) curl = bend = angle;

            float opacity = blocked ? 1f - Mathf.SmoothStep(0f, 1f, fade) : 1f - fade;
            float lift = Mathf.Lerp(blocked ? .42f : .22f, .08f, fade);
            Vector2 toe = Pixel(offset.normalized, radius, .05f);
            Vector2 ridge = ContactPoint(bend, radius - (blocked ? .42f : .09f), lift);
            Vector2 end = ContactPoint(curl, radius - (blocked ? .84f : .18f), lift * (blocked ? 1.05f : .48f));
            Vector2 heel = ContactPoint(bend, radius - (blocked ? .62f : .41f), .045f);
            front.Poly("#215650", opacity, toe, end, heel);
            front.Poly("#74b7a5", opacity, toe, ridge, end, Vector2.Lerp(end, heel, .34f));
            front.Bar(ridge, Vector2.Lerp(ridge, toe, .74f), blocked ? .85f : .64f, "#d2efe0", opacity);
            if (blocked)
                front.Bar(Vector2.Lerp(ridge, end, .38f), end, .68f, "#b2ddcc", opacity);
        }
    }

    /// <summary>把接触皱褶的回卷部分留在真正扫过的半径里。</summary>
    /// <param name="angle">已经扫过的角度。</param>
    /// <param name="radius">希望到达的离脚距离。</param>
    /// <param name="height">皱褶离地的高度。</param>
    private Vector2 ContactPoint(float angle, float radius, float height)
    {
        float extent = ReachAt(angle);
        return Pixel(Axis(angle), Mathf.Clamp(radius, Mathf.Min(Inner, extent), extent), height);
    }

    /// <summary>取实际扫过的外缘；最后一小段连接当前风尖。</summary>
    /// <param name="angle">已经扫过的角度。</param>
    private float ReachAt(float angle)
    {
        int index = Mathf.Min(Mathf.FloorToInt(angle / AngleStep), reachCount - 1);
        if (index + 1 < reachCount) return Mathf.Lerp(reach[index], reach[index + 1], angle / AngleStep - index);
        return Mathf.Lerp(reach[index], frontReach, Mathf.InverseLerp(index * AngleStep, swept, angle));
    }

    /// <summary>投到原版俯视画面，离地高度只加在屏幕纵向。</summary>
    /// <param name="axis">该处从固定脚下向外的方向。</param>
    /// <param name="radius">实际离脚点的距离。</param>
    /// <param name="height">实际像素面离地的高度。</param>
    private Vector2 Pixel(Vector2 axis, float radius, float height) =>
        new(drawSize * .5f + axis.x * radius * Density,
            drawSize * .5f - (axis.y * radius + height) * Density);

    public void Dispose()
    {
        ground.Dispose();
        front.Dispose();
    }
}
