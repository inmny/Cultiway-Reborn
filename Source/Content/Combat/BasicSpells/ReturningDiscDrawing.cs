using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.ReturningDiscCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>地面读飞行来路，空中读半环的厚度、滚转及实际触点。</summary>
internal sealed class ReturningDiscDrawing : IDisposable
{
    /// <summary>按一地块十六像素绘制，留出转弯和触点飞屑的边距。</summary>
    private const int Density = 16, CanvasSize = 160, RimSegments = 12;

    /// <summary>巨相需要容纳抬高的轮脊和多块分开的铜甲。</summary>
    private const int GrandCanvasSize = 512, GrandSegments = 18;

    /// <summary>地面短痕、空中余迹和接触火星各自的存续时间。</summary>
    private const float WakeTime = .30f, AirWakeTime = .11f;
    internal const float SparkTime = .23f;

    /// <summary>地面暗影、含铁的厚底、黄铜表面及烧红的碎屑。</summary>
    private const string Shadow = "#2C282A", Rim = "#392A2C", Bronze = "#795044", Brass = "#B98046",
        Face = "#E6B864", Edge = "#F8D68C", Glint = "#FFF0C3", Ember = "#A65231";

    /// <summary>固定的地面和空中画布中心，以及人物前后的画层。</summary>
    private Vector2 groundCentre, airCentre;
    private PixelWorldCanvas ground, back, front;
    private readonly Vector3 origin;
    private readonly Vector2 forward;
    private readonly int id;
    private readonly SpellAppearance wheelAppearance;
    private readonly Func<float, Vector3> CentreAt;
    private readonly Func<float, Vector2> DirectionAt;

    /// <summary>只为实际启用巨相的阵位扩大画布。</summary>
    private int DrawingSize => wheelAppearance.Target > 1f ? GrandCanvasSize : CanvasSize;

    /// <summary>巨轮留下更久的两道轮迹，给远景留出读清折返的时间。</summary>
    private float GroundWakeTime => wheelAppearance.Target > 1f ? .72f : WakeTime;
    internal float Linger => GroundWakeTime;

    /// <summary>让影子贴地图，轮缘在人物前后按站位切换。</summary>
    internal ReturningDiscDrawing(Transform root, Vector3 origin, Vector2 forward, int id, SpellAppearance appearance,
        Func<float, Vector3> centreAt, Func<float, Vector2> directionAt)
    {
        this.origin = origin;
        this.forward = forward;
        this.id = id;
        wheelAppearance = appearance;
        CentreAt = centreAt;
        DirectionAt = directionAt;
        groundCentre = (Vector2)origin + forward * (ReturningDiscCast.Range * .45f);
        airCentre = groundCentre + Vector2.up * origin.z;
        ground = new PixelWorldCanvas(root, "回金轮 · 地面", RenderSortingLayerNames.Objects_4, -108,
            DrawingSize, DrawingSize, Density);
        back = new PixelWorldCanvas(root, "回金轮 · 后层", RenderSortingLayerNames.Objects_4, -62,
            DrawingSize, DrawingSize, Density);
        front = new PixelWorldCanvas(root, "回金轮 · 前层", RenderSortingLayerNames.EffectsTop_5, 1,
            DrawingSize, DrawingSize, Density);
        ground.Place(groundCentre, false);
        back.Place(airCentre, false);
        front.Place(airCentre, false);
    }

    /// <summary>用原版整身贴图表现短收、向所指方向平送、随后回正。</summary>
    /// <param name="actor">正在绘制的人物。</param><param name="renderer">原版整身贴图。</param>
    internal static bool PaintPose(Actor actor, SpriteRenderer renderer, Vector2 forward, float time)
    {
        if (renderer.sprite == null || time >= RecoverAt) return false;
        float pull = Mathf.InverseLerp(0f, .09f, time) * (1f - Mathf.InverseLerp(.09f, ReleaseAt, time));
        float push = Mathf.InverseLerp(.09f, ReleaseAt, time) * (1f - Mathf.InverseLerp(ReleaseAt, RecoverAt, time));
        Vector3 shift = (Vector3)forward * (.17f * push - .12f * pull);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .57f;
        bool right = Mathf.Abs(forward.x) > .01f ? forward.x > 0f : actor.flip;
        FormNativeSpriteDeformation.SetAction(renderer, shift, shoulder, renderer.transform.position,
            scale, null, Vector2.zero, flipX: right);
        return true;
    }

    /// <summary>先画已走过的路，再画地影、实体半环和各处接触火星。</summary>
    /// <param name="at">当前施放的世界秒数。</param>
    internal void Draw(float at, bool released, float endAt, Vector3 endPoint, bool returned, List<Spark> sparks)
    {
        ground.Clear();
        back.Clear();
        front.Clear();

        if (wheelAppearance.Target > 1f && at < ReleaseAt + .21f) DrawGrandLaunch(at);
        if (released) DrawWake(at, endAt);
        if (!released)
        {
            float gather = Mathf.SmoothStep(0f, 1f, at / ReleaseAt);
            Vector3 held = CentreAt(ReleaseAt) - (Vector3)forward * (.30f * (1f - gather));
            DrawWheel(held, forward, at, Mathf.Lerp(.55f, 1f, gather), gather);
        }
        else if (endAt < 0f)
            DrawWheel(CentreAt(at), DirectionAt(at), at, 1f, 1f);
        else if (returned && at < endAt + CloseTime)
        {
            float close = PixelMotion.EaseOut(Mathf.InverseLerp(endAt, endAt + CloseTime, at));
            Vector3 point = endPoint - Vector3.forward * (.13f * close);
            DrawWheel(point, DirectionAt(endAt), at, Mathf.Lerp(1f, .14f, close), 1f - close);
        }

        foreach (Spark spark in sparks)
            if (at - spark.Time < SparkTime) DrawSpark(spark, at);
        ground.Publish();
        back.Publish();
        front.Publish();
    }

    /// <summary>铜屑从掌前压出一截发射槽，朝本轮真正离手的方向逐段排开。</summary>
    /// <param name="at">当前施放的世界秒数。</param>
    private void DrawGrandLaunch(float at)
    {
        float spread = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, ReleaseAt, at));
        float alpha = spread * (1f - Mathf.InverseLerp(ReleaseAt, ReleaseAt + .21f, at));
        Vector2 hand = GroundPixel(CentreAt(ReleaseAt));
        Vector2 axis = PixelDirection(forward), flank = Vector2.Perpendicular(axis);
        for (int index = 0; index < 3; index++)
        {
            Vector2 foot = hand + axis * (index * 8f * spread);
            Vector2 tooth = flank * (4f + (2 - index) * 3.5f);
            ground.Poly(index == 0 ? Bronze : Brass, alpha, foot - tooth, foot + tooth,
                foot + axis * 4.5f + tooth * .7f, foot + axis * 4.5f - tooth * .7f);
            ground.Bar(foot - tooth * .85f, foot + tooth * .85f, 2.2f, Edge, alpha);
        }
    }

    /// <summary>从真实已飞过的曲线上取短划。出程偏暗，回程偏暖，拦下后从触点退净。</summary>
    /// <param name="at">当前施放的世界秒数。</param>
    private void DrawWake(float at, float endAt)
    {
        const float stride = .034f;
        float until = endAt < 0f ? at : endAt;
        int first = Mathf.Max(0, Mathf.CeilToInt((at - ReleaseAt - GroundWakeTime) / stride));
        for (int index = first; ; index++)
        {
            float start = ReleaseAt + index * stride;
            float stop = Mathf.Min(start + stride * .65f, until);
            if (stop <= start) break;
            Vector3 older = CentreAt(start), newer = CentreAt(stop);
            bool returning = start >= TurnAt;
            float fade = 1f - Mathf.InverseLerp(0f, GroundWakeTime, at - start);
            float spread = GrandSize(start) - 1f;
            if (spread > 0f)
            {
                Vector2 from = GroundPixel(older), to = GroundPixel(newer);
                Vector2 edge = Vector2.Perpendicular((to - from).normalized) * (spread * 1.25f);
                ground.Bar(from, to, 3f + spread * 2.75f, Shadow, .73f * fade);
                ground.Bar(from + edge, to + edge, 2.2f, Bronze, .93f * fade);
                ground.Bar(from - edge, to - edge, 2.7f, returning ? Edge : Brass, .96f * fade);
            }
            ground.Bar(GroundPixel(older), GroundPixel(newer), .72f, Shadow, .60f * fade);
            ground.Bar(GroundPixel(older), GroundPixel(newer), .49f, returning ? Brass : Bronze, .78f * fade);

            float airFade = 1f - Mathf.InverseLerp(.025f, AirWakeTime, at - start);
            if (airFade <= 0f || index % 2 != 0) continue;
            Vector2 glint = AirPixel(newer);
            Vector2 offset = new(0f, 1.2f);
            AirLayer(newer).Bar(AirPixel(older) + offset, glint + offset, .62f,
                returning ? Edge : Brass, .68f * airFade);
        }
    }

    /// <summary>在真实轮心下方压影，在高处转动一片有暗底和刃面的金属。</summary>
    /// <param name="point">轮心的实际空间位置。</param><param name="direction">轮心的运动方向。</param>
    /// <param name="at">当前世界秒数。</param><param name="size">蓄势或收拢时的轮缘尺寸。</param>
    /// <param name="opacity">实体显现和退场的浓淡。</param>
    private void DrawWheel(Vector3 point, Vector2 direction, float at, float size, float opacity)
    {
        float growth = GrandSize(Mathf.Min(at, ReturnAt));
        if (growth > 1.08f)
            DrawGrandWheel(point, direction, at, size, opacity, growth);

        Vector2 foot = GroundPixel(point);
        float shadeWidth = Mathf.Lerp(.31f, .42f, Mathf.InverseLerp(.40f, 1.05f, point.z));
        ground.Disc(foot, shadeWidth * Density * size, .17f * Density * size, Shadow, .34f * opacity);
        ground.Disc(foot, .27f * Density * size, .10f * Density * size, Shadow, .38f * opacity);

        var layer = AirLayer(point);
        Vector2 hub = AirPixel(point);
        float age = at - ReleaseAt;
        Vector2 axis = PixelDirection(direction);
        float spin = age * 11f + .75f;
        float bank = .62f + .17f * Mathf.Sin(age * 15f + .70f);
        float radius = RimRadius * Density * size;
        var outer = new Vector2[RimSegments + 1];
        var inner = new Vector2[RimSegments + 1];
        for (int index = 0; index <= RimSegments; index++)
        {
            float span = (float)index / RimSegments;
            float angle = spin + Mathf.Lerp(-1.69f, 1.69f, span);
            Vector2 radial = new(Mathf.Cos(angle), Mathf.Sin(angle) * bank);
            Vector2 spoke = (axis * radial.x + new Vector2(-axis.y, axis.x) * radial.y) * radius;
            float thickness = Mathf.Lerp(.12f, .51f, Mathf.Sin(span * Mathf.PI));
            outer[index] = hub + spoke;
            inner[index] = hub + spoke * (1f - thickness);
        }

        Vector2 lip = new(0f, 1.6f * size);
        RimBand(layer, outer, inner, 0, RimSegments, 0f, 1f, lip, Rim, opacity);
        RimBand(layer, outer, inner, 0, RimSegments, 0f, 1f, Vector2.zero, Rim, opacity);
        RimBand(layer, outer, inner, 0, RimSegments, .11f, .87f, Vector2.zero, Bronze, opacity);
        RimBand(layer, outer, inner, 1, RimSegments - 1, .12f, .60f, Vector2.zero, Brass, opacity);

        for (int index = 1; index < RimSegments - 1; index++)
        {
            Vector2 outward = (outer[index] - hub).normalized;
            if (Vector2.Dot(outward, new Vector2(-.45f, -.89f)) < .20f) continue;
            RimBand(layer, outer, inner, index, index + 1, .10f, .54f, Vector2.zero, Face, opacity);
            if (outward.y < -.63f)
                layer.Bar(outer[index], Vector2.Lerp(outer[index], outer[index + 1], .83f), .54f, Edge, opacity);
        }

        int shine = Mathf.RoundToInt(Mathf.Lerp(2f, RimSegments - 2, .5f + .5f * Mathf.Sin(spin + .9f)));
        if (outer[shine].y < hub.y && size > .65f)
        {
            Vector2 mark = Vector2.Lerp(outer[shine], inner[shine], .25f);
            layer.Box(mark.x - .5f, mark.y - .5f, 1f, 1f, Glint, opacity);
        }
    }

    /// <summary>离手后铜板逐段升起，最高处随轮沿转动。</summary>
    /// <param name="at">本次施放的世界秒数。</param>
    private float GrandSize(float at) => Mathf.Clamp(wheelAppearance.At(Mathf.Max(0f, at - ReleaseAt),
        wheelAppearance.Seconds), 1f, 10f);

    /// <summary>保留半环缺口，让铜板在径向打开、叠出厚底，再把轮脊抬到轮面上方。</summary>
    /// <param name="point">轮心的实际空间位置。</param><param name="direction">实际来向。</param>
    /// <param name="at">本次施放的世界秒数。</param><param name="size">收轮时剩下的大小。</param>
    /// <param name="opacity">轮板退场前的浓淡。</param><param name="growth">已经长到的倍率。</param>
    private void DrawGrandWheel(Vector3 point, Vector2 direction, float at, float size, float opacity, float growth)
    {
        float spanSize = growth * size;
        float open = Mathf.InverseLerp(1f, 2.2f, growth);
        float spin = (at - ReleaseAt) * 9f + .75f;
        float bank = .57f + .25f * Mathf.Sin(spin);
        float radius = RimRadius * Density * spanSize * 1.18f;
        float lift = (growth - 1f) * Density * .55f * size;
        Vector2 foot = GroundPixel(point), hub = AirPixel(point);
        Vector2 axis = PixelDirection(direction), side = Vector2.Perpendicular(axis);
        var layer = AirLayer(point);
        var outer = new Vector2[GrandSegments + 1];
        var inner = new Vector2[GrandSegments + 1];
        var ridge = new Vector2[GrandSegments + 1];
        for (int index = 0; index <= GrandSegments; index++)
        {
            float u = (float)index / GrandSegments;
            float angle = spin + Mathf.Lerp(-1.69f, 1.69f, u);
            float centre = Mathf.Sin(Mathf.PI * u);
            Vector2 radial = axis * Mathf.Cos(angle) + side * (Mathf.Sin(angle) * bank);
            radial.x *= 1.17f;
            outer[index] = hub + radial * radius * (index % 3 == 1 ? 1.06f : 1f);
            inner[index] = hub + radial * radius * Mathf.Lerp(.84f, .44f, centre);
            ridge[index] = Vector2.Lerp(outer[index], inner[index], .37f) +
                Vector2.down * lift * centre * (.67f + .33f * Mathf.Sin(angle));
        }

        float alpha = opacity * open;
        ground.Disc(foot, radius * 1.09f, radius * .44f, Shadow, .39f * alpha);
        Vector2 thickness = Vector2.up * (2f + spanSize * 1.25f);
        RimBand(layer, outer, inner, 0, GrandSegments, 0f, 1f, thickness, Rim, alpha);
        for (int index = 0; index < GrandSegments; index++)
        {
            int next = index + 1;
            bool lit = ((outer[index].y + outer[next].y) * .5f < hub.y) == (Mathf.Sin(spin) > 0f);
            Vector2 tail = Vector2.Lerp(outer[index], outer[next], .92f);
            if (outer[index].y + outer[next].y > hub.y * 2f)
            {
                layer.Poly(Bronze, alpha, outer[index], tail, tail + thickness, outer[index] + thickness);
                if (index % 3 == 1)
                    layer.Bar(outer[index] + thickness * .7f, tail + thickness * .7f,
                        1.4f + spanSize * .15f, Brass, alpha);
            }
            layer.Poly(lit ? Face : Brass, alpha, outer[index], tail,
                Vector2.Lerp(ridge[index], ridge[next], .92f), ridge[index]);
            layer.Poly(lit ? Bronze : Rim, alpha, ridge[index], ridge[next], inner[next], inner[index]);
            layer.Bar(outer[index], outer[index] + thickness, 1.2f, Bronze, alpha);
            if (index % 3 == 1)
            {
                Vector2 rivet = Vector2.Lerp(ridge[index], inner[index], .28f);
                layer.Bar(ridge[index], ridge[next], Mathf.Max(1f, spanSize * .42f), lit ? Glint : Edge, alpha);
                layer.Disc(rivet, 1.1f + spanSize * .27f, .75f + spanSize * .18f, Brass, alpha);
            }
        }
    }

    /// <summary>沿同一个半环轮廓填投影厚度、铜面或局部刃带。</summary>
    /// <param name="layer">空中画层。</param><param name="outer">外沿采样。</param><param name="inner">内沿采样。</param>
    /// <param name="start">首个采样。</param><param name="end">最后的采样。</param>
    /// <param name="near">涂色从外沿起的比例。</param><param name="far">涂色到内沿的比例。</param>
    /// <param name="offset">底部厚度的屏幕偏移。</param><param name="color">铜面颜色。</param><param name="opacity">浓淡。</param>
    private static void RimBand(PixelWorldCanvas layer, Vector2[] outer, Vector2[] inner, int start, int end,
        float near, float far, Vector2 offset, string color, float opacity)
    {
        int count = end - start + 1;
        var points = new Vector2[count * 2];
        for (int index = 0; index < count; index++)
        {
            points[index] = Vector2.Lerp(outer[start + index], inner[start + index], near) + offset;
            points[points.Length - index - 1] = Vector2.Lerp(outer[start + index], inner[start + index], far) + offset;
        }
        layer.Poly(color, opacity, points);
    }

    /// <summary>触点先亮成一记短而斜的焊闪，再把几粒火星沿着力道抛散。</summary>
    /// <param name="spark">已确认的一处接触。</param><param name="at">当前世界秒数。</param>
    private void DrawSpark(Spark spark, float at)
    {
        float age = Mathf.Max(0f, at - spark.Time);
        Vector2 point = AirPixel(spark.Point);
        Vector2 axis = PixelDirection(spark.Direction);
        Vector2 flank = new(-axis.y, axis.x);
        float flash = 1f - Mathf.InverseLerp(.028f, .068f, age);
        float grand = GrandSize(spark.Time) - 1f;
        if (grand > 0f)
        {
            float fade = 1f - Mathf.InverseLerp(.035f, .19f, age);
            Vector2 foot = GroundPixel(spark.Point);
            ground.Disc(foot, grand * 2.9f, grand * 1.4f, Brass, .8f * fade);
            float burst = grand * (1.1f + 2.3f * Mathf.Clamp01(age / .19f));
            front.Poly(Face, fade, point - axis * burst, point - flank * (burst * .24f),
                point + axis * (burst * .76f), point + flank * (burst * .29f));
            front.Bar(point, point + axis * (burst * .7f), 1.2f, Glint, fade);
        }
        if (flash > 0f)
        {
            float length = spark.Blocked ? 8f : 6f;
            front.Poly(Ember, flash, point - axis * 3f, point - flank * 3f, point + axis * length, point + flank * 3f);
            front.Bar(point - flank * 3.6f, point + flank * 2.2f + axis, .64f, Edge, flash);
            front.Bar(point - axis * 2f, point + axis * (length - 1f), .69f, Glint, flash);
        }

        int seed = unchecked(id * 47 + Mathf.RoundToInt(spark.Time * 1000f));
        int chips = spark.Blocked ? 6 : 4;
        for (int index = 0; index < chips; index++)
        {
            float progress = Mathf.InverseLerp(.018f, SparkTime - .010f * index, age);
            if (progress <= 0f || progress >= 1f) continue;
            float angle = (index - (chips - 1) * .5f) * .37f + .16f * PixelMotion.Noise(seed, index);
            Vector2 eject = axis * Mathf.Cos(angle) + flank * Mathf.Sin(angle);
            float reach = 5f + 6f * PixelMotion.Noise(seed + 13, index);
            Vector2 chip = point + eject * (1f + reach * PixelMotion.EaseOut(progress));
            chip.y -= progress * (1f - progress) * (9f + index);
            float opacity = 1f - progress * .84f;
            string color = progress < .25f ? Edge : progress < .59f ? Brass : Ember;
            front.Bar(chip - eject * Mathf.Lerp(2.6f, 1.2f, progress), chip, .66f, color, opacity);
        }
    }

    /// <summary>北侧的实体经过人物背后，南侧经过人物前面。</summary>
    /// <param name="point">实体的地图位置。</param>
    private PixelWorldCanvas AirLayer(Vector3 point) => point.y > origin.y + .20f ? back : front;

    /// <summary>地面采样不抬高，空中采样只在屏幕纵向加上离地高度。</summary>
    /// <param name="point">实际世界位置。</param>
    private Vector2 GroundPixel(Vector3 point) => PixelDirection((Vector2)point - groundCentre) * Density +
        Vector2.one * (DrawingSize * .5f);

    /// <summary>将真实空中位置映射到与原版人物同向的画布。</summary>
    /// <param name="point">实际世界位置。</param>
    private Vector2 AirPixel(Vector3 point) => PixelDirection(new Vector2(point.x, point.y + point.z) - airCentre) *
        Density + Vector2.one * (DrawingSize * .5f);

    /// <summary>原版地图向北，画布像素向下。</summary>
    /// <param name="direction">地图平面的方向或相对坐标。</param>
    private static Vector2 PixelDirection(Vector2 direction) => new(direction.x, -direction.y);

    public void Dispose()
    {
        ground.Dispose();
        back.Dispose();
        front.Dispose();
    }
}
