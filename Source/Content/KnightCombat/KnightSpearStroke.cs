using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals;
using Cultiway.Core.Visuals.WorldEffects;
using UnityEngine;

namespace Cultiway.Content.KnightCombat;

/// <summary>枪势沿实际枪尖留下短痕。震枪只有在正式落点确认后才留下地表余势。</summary>
internal sealed class KnightSpearStroke(long cast, KnightSpearChain.Move move) : PixelWorldCast
{
    private readonly long castId = cast;
    private const float Density = 16f;
    private const int Size = 192;
    private const string Deep = "#386E71", Jade = "#7ED8CE", Pale = "#C6F4E2", Edge = "#FFF1D4";
    private readonly List<(Vector3 Hand, Vector3 Tip, float At)> path = new(15);
    private readonly Vector2[] fan = new Vector2[4], stone = new Vector2[3];
    private Vector2 origin, landing;
    private double landedAt = -1d;
    private PixelWorldCanvas air, ground;
    private bool readEnd;

    /// <summary>这层只显示，不取得动作控制；真正的能力仍按原入口完整执行。</summary>
    protected override bool HoldsCaster => false;
    protected override bool SurvivesSource => true;

    /// <summary>为可见的已受理枪技启动同一套枪势画法。</summary>
    internal static void Start(Actor source, ConstructedCastStarted fact, KnightSpearChain.Move move)
    {
        if (!SpatialVisualEffects.IsRelevant(source.current_position, 6f)) return;
        Start(fact.AbilityId + ".Stroke", new PixelWorldCastInput(source, source.current_position),
            _ => new KnightSpearStroke(fact.CastId, move), ownsCaster: false);
    }

    /// <summary>指定一次实际落地时点，不在原人物及其他层重复补冲击。</summary>
    internal static void MarkLanding(Actor source, long cast, Vector2 point, Vector2 direction, double at)
    {
        if (Find<KnightSpearStroke>(source) is not { } stroke || stroke.castId != cast || stroke.landedAt >= 0d) return;
        stroke.landing = point;
        stroke.landedAt = at;
        stroke.Report("SpearLanding", point, 0f, direction);
        SpatialCombatFeedback.Sound(CombatContactFeedback.Stone, point);
        SpatialCombatFeedback.Shake(point, .1f);
    }

    /// <summary>开一层锋尖和一层地面。像素资料固定在本招实际地图起点附近。</summary>
    protected override void Begin(PixelWorldCastInput input)
    {
        origin = input.Target;
        air = Own(new PixelWorldCanvas(Root, "枪势", RenderSortingLayerNames.EffectsTop_5, 2, Size, Size, Density));
        ground = Own(new PixelWorldCanvas(Root, "震枪落点", RenderSortingLayerNames.Objects_4, -36, Size, Size, Density));
        air.Place(origin, false);
        ground.Place(origin, false);
    }

    /// <summary>最新样点取正式动作。上一段余势先淡下去，结束后回收两层。</summary>
    protected override void Advance(float elapsed)
    {
        float linger = move == KnightSpearChain.Move.Wheel ? .235f : .175f;
        while (path.Count > 0 && elapsed - path[0].At > linger) path.RemoveAt(0);
        if (!readEnd)
        {
            if (!ConstructedAbilityService.TryReadHeldStroke(castId, out var hand, out var tip, out _, out bool released, out bool active))
                readEnd = true;
            else if (active || released && move is KnightSpearChain.Move.Pursuit or KnightSpearChain.Move.Groundbreak)
            {
                if (path.Count == 0 || elapsed > path[path.Count - 1].At && (tip - path[path.Count - 1].Tip).sqrMagnitude > .0003f)
                    path.Add((hand, tip, elapsed));
            }
        }
        float landAge = landedAt < 0d ? -1f : (float)(Map.getCurWorldTime() - landedAt);
        if (readEnd && path.Count == 0 && (landAge < 0f || landAge > .42f)) { Complete(); return; }
        air.Clear();
        ground.Clear();
        DrawTrail(elapsed, linger);
        if (landAge is >= 0f and <= .42f) DrawGround(landAge);
        air.Publish();
        ground.Publish();
    }

    /// <summary>将实际三维枪头投到原版俯视画面，地面另外绘制。</summary>
    private Vector2 Pixel(Vector3 at) => Pixel(new Vector2(at.x, at.y + at.z));

    /// <summary>将地图点换到固定像素画布。</summary>
    private Vector2 Pixel(Vector2 at) => (at - origin) * Density + Vector2.one * (Size * .5f);

    /// <summary>横扫用不同时间的杆与锋尖围成刃面。其他直刺以锋尖原路拖出厚短痕。</summary>
    private void DrawTrail(float elapsed, float linger)
    {
        for (int i = 1; i < path.Count; i++)
        {
            var before = path[i - 1];
            var after = path[i];
            Vector2 a = Pixel(before.Tip), b = Pixel(after.Tip);
            float trail = 1f - Mathf.Clamp01((elapsed - after.At) / linger);
            Vector2 stride = b - a;
            if (stride.sqrMagnitude < .04f) continue;
            if (move is KnightSpearChain.Move.Wheel or KnightSpearChain.Move.Pursuit)
            {
                fan[0] = Vector2.Lerp(a, Pixel(before.Hand), .52f);
                fan[1] = a;
                fan[2] = b;
                fan[3] = Vector2.Lerp(b, Pixel(after.Hand), .52f);
                air.Poly(Deep, trail * .69f, fan);
                fan[0] = Vector2.Lerp(a, fan[0], .53f);
                fan[3] = Vector2.Lerp(b, fan[3], .53f);
                air.Poly(Jade, trail * .75f, fan);
            }
            else air.Bar(a, b, 2.8f * trail + .45f, Deep, trail * .84f);
            air.Bar(a, b, 1.24f * trail + .36f, Pale, trail * .94f);
            if (trail > .53f) air.Bar(Vector2.Lerp(a, b, .34f), b, .55f, Edge, trail);
        }
    }

    /// <summary>从实际落点翻开带暗缘的碎石波。只在地表范围内留短余势。</summary>
    private void DrawGround(float age)
    {
        const int segments = 24;
        float radius = 2.34f * (1f - Mathf.Pow(1f - Mathf.Clamp01(age / .21f), 2f));
        float opacity = 1f - Mathf.Clamp01((age - .07f) / .35f);
        Vector2 at(float angle, float step) => Pixel(landing + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * step);
        for (int i = 0; i < segments; i++)
        {
            float angle = i * Mathf.PI * 2f / segments;
            float reach = radius * (.93f + (i * 17 % 11) * .007f);
            float lower = Mathf.Max(0f, reach - .26f - i % 4 * .035f);
            stone[0] = at(angle - .112f, reach);
            stone[1] = at(angle + .111f, reach);
            stone[2] = at(angle + .021f, lower);
            ground.Poly("#4A493C", opacity * .77f, stone);
            ground.Bar(stone[0], stone[1], i % 3 == 0 ? 1.45f : .87f,
                i % 3 == 0 ? "#E1D5A8" : "#B7AB87", opacity * .84f);
            if (i % 3 != 0) continue;
            Vector2 fragment = at(angle + .03f, reach * .91f) + Vector2.up * (Mathf.Sin(age * 7f) * (i % 5 + 2));
            ground.Disc(fragment, 1.9f, 1.35f, "#897451", opacity);
            ground.Bar(fragment + Vector2.up, fragment + new Vector2(2f, 1f), .55f, Edge, opacity * .6f);
        }
        if (age < .14f) ground.Disc(Pixel(landing), 2.4f, 1.7f, Edge, 1f - age / .14f);
    }
}
