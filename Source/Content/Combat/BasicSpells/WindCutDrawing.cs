using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.WindCutCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>风切的原版整身动作、共同锋线和独立退场画面。</summary>
internal sealed partial class WindCutDrawing : IDisposable
{
    /// <summary>整像素画布的分辨率和每格像素数。</summary>
    private const int CanvasSize = 96;
    private const float Density = 12f;

    /// <summary>风面的背光面、本色、受光面、短亮芯和散去的气丝。</summary>
    private static readonly Rgba32 Shade = new(44, 121, 120), Wind = new(105, 208, 191),
        Face = new(181, 243, 216), Crest = new(234, 252, 221), Wake = new(65, 134, 129);

    /// <summary>地面层画预告和尘屑，前层画略离地的风面和脱开的残片。</summary>
    private PixelWorldCanvas ground, air;
    private readonly List<Vector2> windData = new();

    /// <summary>两层同以世界地面位置为基准，锋线层叠上实际高度。</summary>
    private Vector2 drawingCentre;
    private readonly int seed;
    private readonly SpellAppearance appearance;
    private readonly Func<Vector2, bool> Allows;
    private readonly Func<float, Edge> EdgeAt;
    private readonly Func<float, float> WorldSeconds;
    private readonly Func<PixelWorldFact, bool> allowFact;
    private IReadOnlyList<PixelWorldFact> facts;
    private double now;
    private Vector2 origin, forward, side;
    private float height;

    /// <summary>由本次施放统一持有并回收两张原版画布。</summary>
    internal WindCutDrawing(Transform root, int seed, SpellAppearance appearance, Func<Vector2, bool> allows,
        Func<float, Edge> edgeAt, Func<float, float> worldSeconds, Func<PixelWorldFact, bool> allowFact = null)
    {
        this.seed = seed;
        this.appearance = appearance;
        Allows = allows;
        EdgeAt = edgeAt;
        WorldSeconds = worldSeconds;
        this.allowFact = allowFact;
        if (appearance.Target > 1f)
        {
            CreateGrandDrawing(root);
            return;
        }
        ground = new PixelWorldCanvas(root, "风切 · 贴地", RenderSortingLayerNames.Objects_4, -96,
            CanvasSize, CanvasSize, Density);
        air = new PixelWorldCanvas(root, "风切 · 锋线", RenderSortingLayerNames.EffectsTop_5, 1,
            CanvasSize, CanvasSize, Density);
    }

    /// <summary>用原版整张人物贴图表达短收身和送出，并临时朝向出刃方向。</summary>
    /// <param name="actor">本帧要绘制的人物。</param>
    /// <param name="renderer">原版人物贴图的绘制器。</param>
    internal static bool PaintGesture(Actor actor, SpriteRenderer renderer, Vector2 forward, float time)
    {
        if (renderer.sprite == null || time >= SlowAt) return false;
        float drawBack = Mathf.Sin(Mathf.PI * .75f * Mathf.InverseLerp(0f, ReleaseAt, time)) *
            (1f - Mathf.InverseLerp(ReleaseAt, OpenAt, time));
        float push = Mathf.InverseLerp(ReleaseAt - .025f, OpenAt, time) *
            (1f - Mathf.InverseLerp(OpenAt, SlowAt, time));
        Vector2 shift = forward * (.23f * push - .13f * drawBack);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .64f;
        bool right = Mathf.Abs(forward.x) > .01f ? forward.x > 0f : actor.flip;
        FormNativeSpriteDeformation.SetAction(renderer, new Vector3(shift.x, shift.y, -.07f * drawBack),
            shoulder, renderer.transform.position, scale, null, Vector2.zero, flipX: right);
        return true;
    }

    /// <summary>按本帧实际锋线、来向和受击位置更新旧画层。</summary>
    internal void DrawFrame(float elapsed, Vector2 origin, Vector2 forward, float height,
        IReadOnlyList<PixelWorldFact> facts, double now, Vector2? focus = null)
    {
        this.origin = origin;
        this.forward = forward;
        side = new Vector2(-forward.y, forward.x);
        this.height = height;
        this.facts = facts;
        this.now = now;
        if (appearance.Target > 1f)
        {
            grandCentre = origin - forward * 3f + Vector2.up * 3f;
            grandFloor.Place(grandCentre, false);
            grandAir.Place(grandCentre, false);
            DrawGrand(elapsed);
            return;
        }
        drawingCentre = focus ?? origin + forward * (WindCutCast.Range * .5f);
        ground.Place(drawingCentre, false);
        air.Place(drawingCentre + Vector2.up * height, false);
        Draw(elapsed);
    }

    /// <summary>先画预告或落后的气丝，再盖上真实锋线和局部触感，最后补贴地尘屑。</summary>
    /// <param name="elapsed">施放以来的世界秒数。</param>
    private void Draw(float elapsed)
    {
        ground.Clear();
        air.Clear();
        if (elapsed < ReleaseAt)
        {
            var opening = EdgeAt(ReleaseAt).Segment(1);
            byte alpha = (byte)Mathf.RoundToInt(134f * Mathf.InverseLerp(.018f, ReleaseAt, elapsed));
            var ink = new Rgba32(154, 185, 153, alpha);
            Stroke(ground, opening.A, Vector3.Lerp(opening.A, opening.B, .33f), .052f, ink);
            Stroke(ground, Vector3.Lerp(opening.A, opening.B, .55f), opening.B, .052f, ink);
        }
        else
        {
            DrawWake(elapsed);
            if (elapsed <= RecoverAt)
            {
                Edge edge = EdgeAt(elapsed);
                float pressure = Mathf.InverseLerp(ReleaseAt, OpenAt, elapsed) *
                    (1f - Mathf.InverseLerp(OpenAt + .045f, SlowAt, elapsed));
                float closing = Mathf.InverseLerp(OpenAt + .045f, RecoverAt, elapsed);
                DrawSegment(edge, 0, pressure, closing);
                DrawSegment(edge, 2, pressure, closing);
                DrawSegment(edge, 1, pressure, closing);
            }
            DrawContacts();
        }

        if (elapsed >= SlowAt && elapsed < FinishAt && height <= .9f) Dust(elapsed);
        ground.Publish();
        air.Publish();
    }

    /// <summary>沿实际刃段铺实色，收势时先退两端，再压窄中段的风面。</summary>
    /// <param name="edge">判定同一时刻的锋线。</param>
    /// <param name="index">当前刃段的编号。</param>
    /// <param name="pressure">发力时受光面的亮度。</param>
    /// <param name="closing">当前收势进度。</param>
    private void DrawSegment(in Edge edge, int index, float pressure, float closing)
    {
        var segment = edge.Segment(index);
        float fade = index == 1 ? Mathf.InverseLerp(.48f, 1f, closing) : closing;
        float radius = segment.Radius * Mathf.Lerp(1f, .64f, fade);
        var ink = Rgba32.Mix(Wind, Wake, fade).WithAlpha((byte)Mathf.Lerp(255f, 120f, fade));
        Stroke(air, segment.A, segment.B, radius, ink,
            index, pressure, closing, segment.A.z - height);
    }

    /// <summary>在两端走过的刃段上留下先后脱开的短气片，逐片变短、回暗。</summary>
    /// <param name="elapsed">施放以来的世界秒数。</param>
    private void DrawWake(float elapsed)
    {
        for (int index = 0; index < 3; index++)
        {
            float delay = .022f + index * .014f;
            float birth = OpenAt + index * .032f;
            float end = RecoverAt + .056f + index * .016f;
            if (elapsed <= birth || elapsed >= end) continue;

            float loose = Mathf.InverseLerp(SlowAt, end, elapsed);
            var old = EdgeAt(elapsed - delay).Segment(index == 1 ? 2 : 0);
            float place = index switch
            {
                0 => Mathf.Lerp(.65f, .43f, loose),
                1 => Mathf.Lerp(.57f, .78f, loose),
                _ => Mathf.Lerp(.24f, .13f, loose)
            };
            float halfLength = (index == 0 ? .19f : .11f) * Mathf.Lerp(1f, .32f, loose);
            float visible = Mathf.InverseLerp(birth, birth + .024f, elapsed) * (1f - loose);
            var ink = Rgba32.Mix(Wind, Wake, .34f + .66f * loose).WithAlpha((byte)(219f * visible));
            Stroke(air, Vector3.Lerp(old.A, old.B, place - halfLength), Vector3.Lerp(old.A, old.B, place + halfLength),
                old.Radius * Mathf.Lerp(index == 0 ? .91f : .72f, .44f, loose), ink, lift: old.A.z - height);
        }
    }

    /// <summary>在确认扣血或挡下的位置短促压亮，随后让两截气丝沿刃的后侧松开。</summary>
    private void DrawContacts()
    {
        foreach (var fact in facts)
        {
            float age = (float)(now - fact.WorldTime);
            if (age < 0f || age >= .13f || allowFact?.Invoke(fact) == false ||
                fact.HealthLost == 0 && fact.ShieldAbsorbed <= 0f) continue;

            float lift = fact.Height - height;
            if (age < .045f)
            {
                Vector2 back = fact.Point - forward * .08f - side * .13f;
                Vector2 end = fact.Point + side * .035f;
                Stroke(air, back, end, .065f, Rgba32.Mix(Face, Wind, age / .045f), lift: lift);
                Stroke(air, Vector2.Lerp(back, end, .50f), end, .036f,
                    Rgba32.Mix(Crest, Wind, age / .045f), lift: lift);
                continue;
            }

            float peel = Mathf.InverseLerp(.045f, .13f, age);
            float drift = PixelMotion.EaseOut(peel);
            Vector2 anchor = fact.Point - forward * (.12f + .13f * drift);
            Vector2 lower = anchor - side * (.11f + .09f * drift);
            Vector2 upper = anchor + side * (.09f + .07f * drift);
            var ink = Wake.WithAlpha((byte)(185f * (1f - peel)));
            Stroke(air, lower - forward * .15f - side * .04f, lower, .054f, ink, lift: lift);
            Stroke(air, upper - forward * .10f + side * .03f, upper, .052f, ink, lift: lift);
        }
    }

    /// <summary>让几簇灰灰的尘屑从真实刃段的后侧脱开，贴地向两边错开。</summary>
    /// <param name="elapsed">施放以来的世界秒数。</param>
    private void Dust(float elapsed)
    {
        int grainSeed = unchecked(seed * 71);
        for (int index = 0; index < 7; index++)
        {
            float variation = PixelMotion.Noise(grainSeed, index);
            float born = Mathf.Lerp(SlowAt, RecoverAt, index / 6f);
            float life = Mathf.Lerp(.14f, .27f, variation);
            float age = (elapsed - born) / life;
            if (age <= 0f || age >= 1f) continue;

            var segment = EdgeAt(born).Segment(index % 2 == 0 ? 0 : 2);
            Vector2 start = Vector3.Lerp(segment.A, segment.B, .18f + .72f * variation);
            if (!Allows(start) ||
                World.world.GetTile(Mathf.FloorToInt(start.x), Mathf.FloorToInt(start.y))?.Type.liquid != false) continue;
            Vector2 slide = forward * (.27f + variation * .31f) + side * (index % 2 == 0 ? -.34f : .38f);
            Vector2 point = start + slide * PixelMotion.EaseOut(age);
            float fade = Mathf.Min(age * 6f, 1f - age);
            Stroke(ground, point, point + slide * (.19f + .12f * variation), .053f,
                new Rgba32(106, 117, 96, (byte)(160f * fade)));
        }
    }

    /// <summary>按像素中心铺色。风面在真实刃宽内从背光过渡到本色和亮面。</summary>
    /// <param name="layer">接收像素的画布。</param>
    /// <param name="start">线段起点的地面坐标。</param>
    /// <param name="end">线段止点的地面坐标。</param>
    /// <param name="radius">以地格计的半宽。</param>
    /// <param name="ink">风面的本色或单色笔画的颜色。</param>
    /// <param name="segment">活动刃段编号，负数用于单色笔画。</param>
    /// <param name="pressure">发力时受光面的亮度。</param>
    /// <param name="closing">当前收势进度。</param>
    /// <param name="lift">相对画布高度额外抬起的距离。</param>
    private void Stroke(PixelWorldCanvas layer, Vector2 start, Vector2 end, float radius, Rgba32 ink,
        int segment = -1, float pressure = 0f, float closing = 0f, float lift = 0f)
    {
        if (ink.A == 0) return;
        Vector2 corner = drawingCentre - Vector2.one * (CanvasSize * .5f / Density) - Vector2.up * lift;
        Vector2 first = (start - corner) * Density;
        Vector2 last = (end - corner) * Density;
        float width = radius * Density;
        int left = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(first.x, last.x) - width));
        int right = Mathf.Min(CanvasSize - 1, Mathf.FloorToInt(Mathf.Max(first.x, last.x) + width));
        int bottom = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(first.y, last.y) - width));
        int top = Mathf.Min(CanvasSize - 1, Mathf.FloorToInt(Mathf.Max(first.y, last.y) + width));
        Vector2 axis = last - first;
        float span = Mathf.Max(.0001f, axis.sqrMagnitude);
        Vector2 leading = new Vector2(-axis.y, axis.x).normalized;
        if (Vector2.Dot(leading, forward) < 0f) leading = -leading;
        uint body = ink.Packed;
        uint shade = Rgba32.Mix(Shade, Wake, closing).WithAlpha(ink.A).Packed;
        uint lit = Rgba32.Mix(ink, Face.WithAlpha(ink.A), .62f + .38f * pressure).Packed;
        uint peak = Rgba32.Mix(Face, Crest, pressure).WithAlpha(ink.A).Packed;
        if (right < left || top < bottom) return;
        Vector2 worldMin = corner + new Vector2(left, bottom) / Density;
        Vector2 worldMax = corner + new Vector2(right + 1, top + 1) / Density;
        int firstColumn = Mathf.FloorToInt(worldMin.x), lastColumn = Mathf.CeilToInt(worldMax.x);
        int firstRow = Mathf.FloorToInt(worldMin.y), lastRow = Mathf.CeilToInt(worldMax.y);
        windData.Clear();
        windData.Add(leading);
        windData.Add(new Vector2(ink.A, CanvasSize));
        windData.Add(corner);
        windData.Add(new Vector2(firstColumn, firstRow));
        windData.Add(new Vector2(lastColumn - firstColumn, Density));
        int index = 0;
        for (int row = firstRow; row < lastRow; row++)
        for (int column = firstColumn; column < lastColumn; column++, index++)
        {
            float open = Allows(new Vector2(column + .5f, row + .5f)) ? 1f : 0f;
            if (index % 2 == 0) windData.Add(new Vector2(open, 0f));
            else windData[windData.Count - 1] = new Vector2(windData[windData.Count - 1].x, open);
        }
        layer.SpellInk(PixelSpellInk.WindCut, Rect.MinMaxRect(left, CanvasSize - top - 1, right + 1, CanvasSize - bottom),
            new Vector4(first.x, first.y, axis.x, axis.y), new Vector4(width, closing, pressure, segment),
            new Vector4(body & 0xffffffu, shade & 0xffffffu, lit & 0xffffffu, peak & 0xffffffu), windData);
    }

    /// <summary>收回风切选用的地面和空中画层。</summary>
    public void Dispose()
    {
        ground?.Dispose();
        air?.Dispose();
        grandFloor?.Dispose();
        grandAir?.Dispose();
    }
}
