using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.SweepRayCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>短白块聚光，实色金刃沿真实扫边掠动，暗金碎边留在刚扫过的位置。</summary>
internal sealed partial class SweepRayDrawing : IDisposable
{
    /// <summary>以原版地格为单位的像素密度及画布边长。</summary>
    private const float Density = 12f;
    private const int CanvasSize = 136, WakeCount = 4;

    /// <summary>人物前后各一张画层，暗边在实际扫过的位置保留到自己退光。</summary>
    private PixelWorldCanvas back, front;
    private readonly (Vector3 Pivot, Edge Edge, float At)[] wake;
    private readonly List<Vector2Int> wallTiles = new();
    private int wakeCount;
    private Vector3 foot, pivot;
    private readonly Vector2 forward;
    private readonly float sweepSide, sweepHalfAngle, recovery, fullReach;
    private readonly SpellAppearance appearance;
    private readonly MapBox map;
    private readonly Func<WorldTile, bool> TileAllows;
    private readonly Func<Vector3, Vector2, float, float> clip;
    private bool Grand => appearance.Target > 1f;
    private Vector2 Axis(float angle) => SweepRayCast.Axis(forward, sweepSide, angle);
    private float GrandGrowth(float age) => appearance.At(age - ReleaseAt, appearance.Seconds);

    /// <summary>按世界时点取得下一个暗边片段应出现的位置。</summary>
    internal float NextWakeTime => wakeCount < wake.Length
        ? Mathf.Lerp(ReleaseAt, recovery, (wakeCount + .64f) / wake.Length)
        : float.PositiveInfinity;

    /// <summary>保留那一拍已经按真实墙格和屏障裁过的刃。</summary>
    /// <param name="edge">当时的实际刃向和刃长。</param>
    /// <param name="at">留下片段的时点。</param>
    internal void RememberWake(Vector3 from, Edge edge, float at) => wake[wakeCount++] = (from, edge, at);

    /// <summary>两张画层跟随一次施放的生命周期。</summary>
    internal SweepRayDrawing(Transform root, Vector3 foot, Vector3 pivot, Vector2 forward, float sweepSide,
        float sweepHalfAngle, float recovery, SpellAppearance appearance, MapBox map, Func<WorldTile, bool> tileAllows,
        Func<Vector3, Vector2, float, float> clip, float fullReach)
    {
        this.foot = foot;
        this.pivot = pivot;
        this.forward = forward;
        this.sweepSide = sweepSide;
        this.sweepHalfAngle = sweepHalfAngle;
        this.recovery = recovery;
        this.appearance = appearance;
        this.map = map;
        TileAllows = tileAllows;
        this.clip = clip;
        this.fullReach = fullReach;
        wake = new (Vector3, Edge, float)[Grand ? 9 : WakeCount];
        back = new PixelWorldCanvas(root, "转辉 · 低处暗边", RenderSortingLayerNames.Objects_4, -96,
            CanvasSize, CanvasSize, Density);
        front = new PixelWorldCanvas(root, "转辉 · 前刃与触光", RenderSortingLayerNames.EffectsTop_5, 1,
            CanvasSize, CanvasSize, Density);
        back.Place(foot, false);
        front.Place(foot, false);
        if (Grand) CreateGrandDrawing(root);
    }

    /// <summary>原版整身略向蓄光侧收，再转肩送出并回正。</summary>
    /// <param name="actor">正在绘制的原版人物。</param>
    /// <param name="renderer">人物的原版整身贴图。</param>
    internal static bool PaintPose(SpriteRenderer renderer, Vector2 forward, float sweepSide, float time,
        float recovery, float finish, bool grand)
    {
        if (renderer.sprite == null) return false;
        float load = Mathf.InverseLerp(.02f, ReleaseAt, time) * (1f - Mathf.InverseLerp(ReleaseAt, .23f, time));
        float drive = Mathf.InverseLerp(ReleaseAt, .26f, time) * (1f - Mathf.InverseLerp(.29f, .45f, time));
        if (grand) drive = Mathf.InverseLerp(ReleaseAt, .36f, time) *
            (1f - Mathf.InverseLerp(recovery - .10f, finish - .08f, time));
        Vector2 shift = forward * (.13f * drive - .08f * load) +
            new Vector2(-forward.y, forward.x) * (sweepSide * (.16f * drive - .10f * load));
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, new Vector3(shift.x, shift.y, -.045f * drive - .06f * load),
            renderer.sprite.bounds.size.y * scale * .60f, renderer.transform.position, scale,
            null, Vector2.zero, flipX: sweepSide > 0f);
        return true;
    }

    /// <summary>画当前光刃，再补短余边和真实触点。</summary>
    /// <param name="age">当前经过的世界秒数。</param>
    internal void Draw(Vector3 origin, Vector3 anchor, float age, Edge finalEdge, List<Contact> flashes)
    {
        if (foot != origin)
        {
            foot = origin;
            back.Place(foot, false);
            front.Place(foot, false);
            canopy?.Place(foot, false);
        }
        pivot = anchor;
        back.Clear();
        front.Clear();
        if (age < ReleaseAt) DrawCharge(age);
        else if (age < recovery) DrawEdge(finalEdge, age);
        for (int index = 0; index < wakeCount; index++)
            DrawWake(index, age - wake[index].At);
        foreach (Contact contact in flashes) DrawContact(contact, age - contact.Time);
        back.Publish();
        front.Publish();
        if (Grand) DrawGrand(age, finalEdge);
    }

    /// <summary>蓄光从人物身侧收往开刃点，放开时与光刃根部接上。</summary>
    /// <param name="charge">从零到一的聚光进度。</param>
    internal Vector2 ChargePoint(float charge) => (Vector2)pivot +
        Axis(Mathf.Lerp(-Mathf.Max(68f, sweepHalfAngle + 20f), -sweepHalfAngle, charge)) *
        Mathf.Lerp(.54f, StartAt, charge);

    /// <summary>先在脚侧聚光，接到实际离地刃高。</summary>
    /// <param name="charge">聚光进度。</param>
    internal float ChargeHeight(float charge) => pivot.z + foot.z * (1f - charge);

    /// <summary>用小白块带出发力点，两粒暗金沿短斜线收进亮处。</summary>
    /// <param name="age">施放后经过的世界秒数。</param>
    private void DrawCharge(float age)
    {
        float charge = Mathf.InverseLerp(.012f, ReleaseAt, age);
        Vector2 anchor = ChargePoint(charge);
        Vector2 at = PixelAt(anchor, ChargeHeight(charge));
        Vector2 grain = ScreenAxis(Axis(-50f));
        PixelWorldCanvas layer = anchor.y < foot.y ? front : back;
        float opacity = Mathf.InverseLerp(0f, .06f, age);
        layer.Bar(at - grain * 2.5f, at + grain * Mathf.Lerp(0f, 3.5f, charge), 1.65f, "#67442d", opacity);
        layer.Box(at.x - 1f, at.y - 1f, 1f + 3f * charge, 1f + 2f * charge, "#fff4ce", opacity);
        for (int index = 0; index < 2; index++)
        {
            float gap = Mathf.Lerp(6.5f + 1.8f * index, 1.5f, charge);
            Vector2 chip = at + new Vector2(-grain.y, grain.x) * gap * (index == 0 ? -1f : 1f) - grain * gap * .6f;
            layer.Box(chip.x, chip.y, 2f, 1f, "#c6924c", opacity * (1f - charge));
        }
    }

    /// <summary>亮脊随真实刃尖转动，靠外的一段向扫过侧展开金色切面。</summary>
    /// <param name="edge">当前实际刃向和裁短后的长度。</param>
    /// <param name="age">决定切面开合和最宽处的位置。</param>
    private void DrawEdge(Edge edge, float age)
    {
        Vector2 axis = ScreenAxis(edge.Direction), across = ScreenAxis(Tangent(edge.Direction));
        Vector2 root = PixelAt((Vector2)pivot + edge.Direction * StartAt, pivot.z);
        PixelWorldCanvas layer = edge.Direction.y < 0f ? front : back;
        float length = (edge.Reach - StartAt) * Density;
        if (length <= 0f) return;
        float progress = Mathf.InverseLerp(ReleaseAt, recovery, age);
        float shoulder = Mathf.Lerp(.58f, .77f, progress);
        float width = Mathf.Min(8.5f, length * .21f) *
            (.68f + .32f * Mathf.Sin(progress * Mathf.PI)) * Mathf.Lerp(1f, .72f, progress);
        Vector2 heel = root - axis * Mathf.Min(1.7f, length * .12f), tip = root + axis * length;
        Vector2 neck = root + axis * (length * .23f);
        Vector2 shoulderPoint = root + axis * (length * shoulder);
        Vector2 outer = root + axis * (length * .92f);
        Vector2 ridge = shoulderPoint + across * Mathf.Min(1.25f, width * .5f);

        layer.Poly("#563d34", 1f, heel, neck - across * (width * .29f), shoulderPoint - across * width,
            outer - across * (width * .57f), tip, ridge, neck + across * .8f);
        layer.Poly("#d9933e", 1f, root, neck - across * (width * .18f), shoulderPoint - across * (width * .82f),
            outer - across * (width * .45f), tip, ridge - across * .4f, neck);
        layer.Poly("#ffcf64", 1f, neck, shoulderPoint - across * (width * .62f),
            outer - across * (width * .34f), tip, ridge - across * .3f);
        Vector2 crest = root + axis * (length * (shoulder - .16f));
        layer.Poly("#fff1bd", 1f, crest, shoulderPoint - across * (width * .32f),
            outer - across * (width * .17f), tip, ridge - across * .38f);
        layer.Box(root.x - 1f, root.y - 1f, 3f, 2f, "#fff7d7", 1f - .39f * progress);
        ClipBladePixels(layer, heel, tip, width + 2f);
    }

    /// <summary>加宽的刃面也按同一套挡光规则裁到墙边或屏障前。</summary>
    /// <param name="layer">只含当前刃面的画层。</param>
    /// <param name="heel">刃根的像素位置。</param>
    /// <param name="tip">真实刃尖的像素位置。</param>
    /// <param name="margin">画面比刃脊多出的最大像素宽度。</param>
    private void ClipBladePixels(PixelWorldCanvas layer, Vector2 heel, Vector2 tip, float margin)
    {
        Vector2 center = PixelAt(pivot, pivot.z);
        int left = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(heel.x, tip.x) - margin));
        int right = Mathf.Min(CanvasSize, Mathf.CeilToInt(Mathf.Max(heel.x, tip.x) + margin));
        int top = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(heel.y, tip.y) - margin));
        int bottom = Mathf.Min(CanvasSize, Mathf.CeilToInt(Mathf.Max(heel.y, tip.y) + margin));
        Vector2 origin = pivot;
        Vector2 low = origin + ScreenAxis(new Vector2(left, bottom) - center) / Density;
        Vector2 high = origin + ScreenAxis(new Vector2(right, top) - center) / Density;
        low = Vector2.Min(low, origin);
        high = Vector2.Max(high, origin);
        Vector2 half = (high - low) * .5f;
        if (!ConstructedAbilityService.HasSweepRayBarrierNear(low + half, Mathf.Max(half.x, half.y)))
        {
            wallTiles.Clear();
            for (int row = Mathf.CeilToInt(low.y) - 1; row <= Mathf.FloorToInt(high.y); row++)
            for (int column = Mathf.CeilToInt(low.x) - 1; column <= Mathf.FloorToInt(high.x); column++)
                if (!TileAllows(map.GetTile(column, row))) wallTiles.Add(new Vector2Int(column, row));
            layer.CutBehindWalls(origin, wallTiles, Vector2.up * pivot.z, currentStrokesOnly: true);
            return;
        }
        bool Visible(Vector2 pixel)
        {
            Vector2 offset = ScreenAxis(pixel - center) / Density;
            float reach = offset.magnitude;
            return reach <= 0f || clip(pivot, offset / reach, reach) >= reach;
        }
        layer.CutVisibility(new RectInt(left, top, right - left, bottom - top), Visible);
    }

    /// <summary>在真实扫过的旧刃上留下两截薄暗边，各截错开收暗。</summary>
    /// <param name="index">该片缘对应的实际扫动时点。</param>
    /// <param name="age">这片暗边已存在的秒数。</param>
    private void DrawWake(int index, float age)
    {
        Edge edge = wake[index].Edge;
        float length = (edge.Reach - StartAt) * Density;
        if (age <= .019f || age >= .12f || length < 3f) return;
        Vector2 along = ScreenAxis(edge.Direction);
        Vector3 trace = wake[index].Pivot;
        Vector2 root = PixelAt((Vector2)trace + edge.Direction * StartAt, trace.z - .09f);
        for (int piece = 0; piece < 2; piece++)
        {
            float endAt = .075f + .028f * piece + .007f * (index % 3);
            float fade = Mathf.InverseLerp(.019f, .033f, age) * (1f - Mathf.InverseLerp(endAt - .035f, endAt, age));
            if (fade <= 0f) continue;
            float gap = .06f * (index % 3);
            float end = piece == 0 ? .53f + gap : .98f - gap * .4f;
            float start = end - Mathf.Lerp(.22f, .08f, age / endAt);
            back.Bar(root + along * (start * length), root + along * (end * length),
                piece == 0 ? .62f : .85f, piece == 0 ? "#795038" : "#9a643a", fade * .60f);
        }
    }

    /// <summary>真触点先在亮脊上闪一下，再顺扫向放出少量金屑。</summary>
    /// <param name="contact">实际接触的时点、位置及方向。</param>
    /// <param name="age">距这次实际接触的秒数。</param>
    private void DrawContact(Contact contact, float age)
    {
        if (age < 0f || age >= .13f) return;
        Vector2 at = PixelAt(contact.Point, contact.Point.z), across = ScreenAxis(Tangent(contact.Direction));
        float flash = 1f - Mathf.InverseLerp(.018f, .054f, age);
        if (flash > 0f)
        {
            front.Bar(at - across * 2f, at + across * 3f, .92f, "#e9aa4c", flash);
            front.Box(at.x - 1f, at.y - 1f, 2f, 2f, "#fff4ce", flash);
        }
        for (int index = 0; index < 3; index++)
        {
            float life = .083f + .02f * index;
            float part = Mathf.InverseLerp(.018f, life, age);
            Vector2 drift = across * (2.7f + 1.4f * index) + ScreenAxis(contact.Direction) * (index - 1) * 1.8f;
            Vector2 chip = at + drift * PixelMotion.EaseOut(part);
            front.Box(chip.x, chip.y, index == 1 ? 2f : 1f, 1f, "#be803d", 1f - part);
        }
    }

    /// <summary>取得光刃的真实转动方向。</summary>
    /// <param name="axis">当前的刃向。</param>
    private Vector2 Tangent(Vector2 axis) => new Vector2(-axis.y, axis.x) * sweepSide;

    /// <summary>地图纵向在像素画布上从上往下。</summary>
    /// <param name="axis">地图平面的方向。</param>
    private static Vector2 ScreenAxis(Vector2 axis) => new(axis.x, -axis.y);

    /// <summary>沿原版纵向投影真实高度，保留脚下的世界坐标。</summary>
    /// <param name="point">实际位置。</param>
    /// <param name="height">原版相对地表的高度。</param>
    private Vector2 PixelAt(Vector2 point, float height) =>
        Vector2.one * (CanvasSize * .5f) + ScreenAxis(point - (Vector2)foot + Vector2.up * height) * Density;

    public void Dispose()
    {
        back.Dispose();
        front.Dispose();
        canopy?.Dispose();
    }
}
