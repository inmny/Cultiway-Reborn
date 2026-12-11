using System;
using System.Collections.Generic;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Visuals.WorldEffects;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>把实际云口叠成有背脊、云腹和前缘的云层，逐拍读出手与收势。</summary>
internal sealed class RemoteCloudDrawing(PixelWorldCanvas canvas, Func<Vector3, Vector2> project, int seed)
{
    private const float Lifetime = .54f, Density = 12f;

    private readonly struct Ink(string deep, string belly, string face, string ridge, string wisp, string flash)
    {
        internal readonly string Deep = deep, Belly = belly, Face = face, Ridge = ridge, Wisp = wisp, Flash = flash;
    }
    private static readonly Ink Bank = new("#222e43", "#39495d", "#626e7c", "#93a4ac", "#b3c9cb", "#e4efdb");
    private static readonly Ink Storm = new("#1d213c", "#3b4062", "#59698e", "#829bbe", "#aad3ea", "#e5fcff");

    /// <summary>从云脊顶部开始顺时针围住下沉的云腹。每层的边缘错开以留出暗面。</summary>
    private static readonly Vector2[] Silhouette =
    [
        new(-1f,.05f), new(-.88f,-.37f), new(-.67f,-.52f), new(-.49f,-.88f),
        new(-.18f,-1f), new(.10f,-.85f), new(.31f,-.99f), new(.57f,-.78f),
        new(.69f,-.55f), new(.93f,-.36f), new(1f,.02f), new(.78f,.40f),
        new(.58f,.43f), new(.28f,.68f), new(-.09f,.60f), new(-.26f,.45f),
        new(-.62f,.48f), new(-.89f,.26f),
    ];

    /// <summary>内部受光面在右下角断开，露出向前翻卷的暗面。</summary>
    private static readonly Vector2[] Face =
    [
        new(-.91f,-.04f), new(-.69f,-.38f), new(-.52f,-.37f), new(-.43f,-.78f),
        new(-.13f,-.88f), new(.10f,-.63f), new(.32f,-.84f), new(.53f,-.67f),
        new(.64f,-.32f), new(.85f,-.19f), new(.80f,.04f), new(.60f,.19f),
        new(.43f,.08f), new(.24f,.30f), new(-.02f,.38f), new(-.20f,.22f),
        new(-.54f,.29f), new(-.67f,.12f),
    ];

    /// <summary>较薄的上沿及片状云丝，断面比主体小，便于出现和散去。</summary>
    private static readonly Vector2[] Curl =
    [
        new(-1f,.25f), new(-.79f,-.35f), new(-.40f,-.69f), new(.02f,-.84f),
        new(.44f,-.59f), new(.76f,-.46f), new(1f,.03f), new(.64f,-.05f),
        new(.27f,-.27f), new(.05f,-.12f), new(-.22f,-.27f), new(-.52f,.02f),
    ];

    /// <summary>翻开的云腹留下不规则暗口，亮面只从开口内部透出。</summary>
    private static readonly Vector2[] Mouth =
    [
        new(-1f,0f), new(-.72f,-.42f), new(-.32f,-.66f), new(.20f,-.67f),
        new(.48f,-.40f), new(.86f,-.28f), new(1f,.08f), new(.79f,.28f),
        new(.50f,.24f), new(.28f,.59f), new(-.26f,.68f), new(-.57f,.38f),
    ];

    private readonly Vector2[] large = new Vector2[Silhouette.Length], small = new Vector2[Curl.Length];
    private readonly Dictionary<int, Outlet> outlets = new();
    private readonly List<int> retired = new();
    private readonly List<Outlet> ordered = new();

    private sealed class Outlet
    {
        internal Vector3 Point;
        internal Vector2 Forward;
        internal Ink Colors;
        internal int Index;
        internal float Rise, Near, End = -1f;
        internal bool Released;
    }

    /// <summary>是否还有云口正在形成或散开。</summary>
    internal bool HasCloud => outlets.Count > 0;

    /// <summary>画落雷时由同一云口确定可用的纵向通路。</summary>
    internal bool Contains(int slot) => outlets.ContainsKey(slot);

    /// <summary>出手前以当前阵位与当地时钟更新云口。</summary>
    internal void Prepare(SpellInstance part, float now)
    {
        int index = part.Step.Index;
        if (!outlets.TryGetValue(index, out var outlet))
        {
            outlet = new Outlet
            {
                Index = index, Colors = part.Step.Shape is ISpellOverheadStrike ? Storm : Bank,
            };
            outlets.Add(index, outlet);
        }
        if (outlet.End >= 0f) return;
        float clock = now - part.PausedSeconds;
        outlet.Point = SpellProjectileOptions.Outlet(part);
        outlet.Forward = part.Step.CastForward;
        outlet.Rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .37f, clock - part.PreparationAt));
        outlet.Near = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.31f, 0f, part.Step.Start - clock));
    }

    /// <summary>封住本阵位的时钟。已经结束的阵位不再被后续回执点亮。</summary>
    internal void Finish(int slot, float now, bool released)
    {
        if (!outlets.TryGetValue(slot, out var outlet) || outlet.End >= 0f) return;
        outlet.End = now;
        outlet.Released = released;
    }

    /// <summary>先画后景暗壳，再分层压上云腹和高光。最后统一显示真实发端。</summary>
    internal void Draw(float now)
    {
        ordered.Clear();
        foreach (var pair in outlets)
        {
            Outlet outlet = pair.Value;
            if (outlet.End >= 0f && now - outlet.End >= Lifetime) retired.Add(pair.Key);
            else ordered.Add(outlet);
        }
        foreach (int slot in retired) outlets.Remove(slot);
        retired.Clear();
        ordered.Sort(BackToFront);
        for (int layer = 0; layer < 3; layer++)
            foreach (Outlet outlet in ordered) DrawBank(outlet, now, layer);
        foreach (Outlet outlet in ordered) DrawBreach(outlet, now);
    }

    /// <summary>地图偏北或更高的云团先画，再由近处的卷缘遮住。</summary>
    private static int BackToFront(Outlet first, Outlet second)
    {
        int depth = (second.Point.y + second.Point.z * .83f).CompareTo(first.Point.y + first.Point.z * .83f);
        return depth != 0 ? depth : first.Index.CompareTo(second.Index);
    }

    /// <summary>云背先拢成实色，分层隆起的云脊再滑向各自云口。</summary>
    private void DrawBank(Outlet outlet, float now, int layer)
    {
        float age = outlet.End < 0f ? 0f : now - outlet.End;
        float breakup = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / Lifetime));
        float opacity = outlet.Rise * (1f - breakup);
        if (opacity < .012f) return;

        int mark = outlet.Index * 17 + layer * 7;
        float grain = PixelMotion.Noise(seed, mark);
        float drift = Mathf.Sin(now * (1.1f + layer * .27f) + grain * 6.28f);
        float wake = outlet.Released ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(age / .40f)) : 0f;
        float scatter = outlet.End < 0f ? 0f : outlet.Released ? breakup : -breakup * .55f;
        float spread = Mathf.Lerp(.67f, 1f, outlet.Rise) * (1f + scatter * .24f);
        float sign = (outlet.Index & 1) == 0 ? 1f : -1f;
        Vector2 centre = project(outlet.Point);
        centre.x += Density * (drift * .17f + sign * (.13f + .27f * layer) * (1f + scatter * 1.4f));
        centre.y += Density * (layer * .34f - .80f - wake * (.39f - layer * .18f) +
            (1f - outlet.Rise) * .53f - scatter * .47f);
        float width = Density * (1.68f + grain * .42f - layer * .17f) * spread;
        float height = Density * (.80f + grain * .29f - layer * .12f) *
            Mathf.Lerp(.52f, 1f, outlet.Rise) * (1f - breakup * .45f);
        Ink color = outlet.Colors;
        Paint(Silhouette, centre, width, height, layer == 0 ? color.Belly : color.Deep, opacity * .96f, sign);
        Paint(Face, centre - Vector2.up * (.085f * Density), width * .94f, height * .94f,
            layer == 0 ? color.Face : color.Belly, opacity * .96f, sign);
        Paint(Curl, centre + new Vector2(-width * .10f * sign, -height * .36f), width * .63f, height * .60f,
            layer == 0 ? color.Ridge : color.Face, opacity * (.66f + .21f * outlet.Near), sign);
        if (layer != 1) return;
        Paint(Curl, centre + new Vector2(width * .96f * sign, -height * .10f), width * (.34f + scatter * .20f),
            height * .35f, color.Ridge, opacity * .63f, sign);
        Paint(Curl, centre + new Vector2(-width * .97f * sign, height * .28f), width * .45f,
            height * .30f, color.Face, opacity * .61f, -sign);
    }

    /// <summary>出手把暗口压开并甩脱云丝。取消只有短促回拢，没有出手亮芯。</summary>
    private void DrawBreach(Outlet outlet, float now)
    {
        Vector2 point = project(outlet.Point);
        Ink color = outlet.Colors;
        float age = outlet.End < 0f ? 0f : now - outlet.End;
        float after = outlet.Released ? Mathf.Clamp01(1f - age / .30f) : 0f;
        float ready = outlet.End < 0f ? outlet.Near : 0f;
        float force = Mathf.Max(ready * .46f, after);
        float alpha = outlet.Rise * force;
        if (alpha <= .01f) return;

        float width = Density * (.36f + force * .84f + after * age * 3.4f);
        float depth = Density * (.12f + force * .35f);
        Paint(Mouth, point, width, depth, color.Deep, alpha * .97f);
        Paint(Mouth, point + Vector2.up * (depth * .24f), width * .81f, depth * .59f, color.Wisp, alpha * .97f);
        Paint(Curl, point, width * .70f, depth * .41f, color.Flash, alpha * after);
        if (after <= 0f) return;

        for (int index = 0; index < 7; index++)
        {
            float sample = PixelMotion.Noise(seed + outlet.Index, index * 3 + 123);
            float side = (index & 1) == 0 ? -1f : 1f;
            var motion = new Vector2(side * (.73f + sample * 1.40f),
                -.45f - sample * .75f + outlet.Forward.y * .22f);
            Vector2 tip = point + motion * (Density * (.28f + age * 5.2f));
            Vector2 root = tip - motion * (Density * (.10f + sample * .20f) * after);
            canvas.Bar(root, tip, .75f + sample * 1.15f, index < 2 ? color.Flash : color.Wisp, alpha * .89f);
        }
    }

    /// <summary>重用点位缓冲，按云团的实际像素密度把轮廓交给原版画层。</summary>
    private void Paint(Vector2[] contour, Vector2 centre, float width, float height, string color, float alpha,
        float facing = 1f)
    {
        Vector2[] points = contour.Length == large.Length ? large : small;
        for (int index = 0; index < points.Length; index++)
            points[index] = centre + new Vector2(contour[index].x * width * facing, contour[index].y * height);
        canvas.Poly(color, alpha, points);
    }
}
