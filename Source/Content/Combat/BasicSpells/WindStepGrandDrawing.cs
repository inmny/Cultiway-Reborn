using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.WindStepCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把实际掠过的地面折成双层风帆，帆尖抬高，帆脚跟着转向和收步。</summary>
internal sealed partial class WindStepDrawing
{
    /// <summary>巨相采用固定地图画布，原式仍使用自己的两缕脚后风。</summary>
    private PixelWorldCanvas grandGround, grandAir;
    private Vector2 grandCenter;
    private int grandSize;
    private const float GrandDensity = 8f, MaxSailScale = 9f;

    /// <summary>同一条接续链的各段共用结果接收者。仅为画面留存已经走完的脚路，整链结束后自动释放。</summary>
    private static readonly ConditionalWeakTable<Action<SpellResult>, List<SailStep>> GrandRoutes = new();
    private List<SailStep> grandRoute;

    /// <summary>一段经实际收步确认的帆面，保留当时的真实坐标与外观。</summary>
    private readonly struct SailStep(Vector2 from, Vector2 to, float size)
    {
        internal readonly Vector2 From = from, To = to;
        internal readonly float Size = size;
    }

    /// <summary>预留侧向风面和屏幕高度，受阻也在同一块地图上收回。</summary>
    private void CreateGrandWake(Transform root, Action<SpellResult> observer)
    {
        if (appearance.Target <= 1f) return;
        if (observer != null) grandRoute = GrandRoutes.GetOrCreateValue(observer);
        Vector2 low = Vector2.Min(origin, destination), high = Vector2.Max(origin, destination);
        float largest = Mathf.Min(appearance.Target, MaxSailScale);
        if (grandRoute != null)
            foreach (SailStep step in grandRoute)
            {
                low = Vector2.Min(low, step.From);
                high = Vector2.Max(high, step.From);
                largest = Mathf.Max(largest, step.Size);
            }
        Vector2 area = high - low;
        grandCenter = (low + high) * .5f + Vector2.up * largest * .63f;
        grandSize = Mathf.CeilToInt((Mathf.Max(area.x, area.y) + 5f + largest * 3.5f) * GrandDensity);
        grandGround = new PixelWorldCanvas(root, "引风步 · 贴地风帆", RenderSortingLayerNames.Objects_4,
            -107, grandSize, grandSize, GrandDensity);
        grandAir = new PixelWorldCanvas(root, "引风步 · 翻起风帆", RenderSortingLayerNames.EffectsTop_5,
            0, grandSize, grandSize, GrandDensity);
        grandGround.Place(grandCenter, false);
        grandAir.Place(grandCenter, false);
    }

    /// <summary>只有实际抵达的段落才交给下一段保留余帆。</summary>
    internal void Remember(Vector2 position)
    {
        if (position.Equals(destination))
            grandRoute?.Add(new SailStep(origin, position, Mathf.Min(appearance.Target, MaxSailScale)));
    }

    /// <summary>沿实走的脚路铺一片相连的帆底，再把两侧帆面向同一条帆脊提起。</summary>
    internal void Grand(Vector2 position, float time, float settledAt)
    {
        if (grandGround == null) return;
        float retreat = settledAt < 0f ? 0f : Mathf.InverseLerp(settledAt, settledAt + Settle, time);
        float charge = Mathf.InverseLerp(0f, Windup, time);
        float growth = Mathf.Min(appearance.At(time, appearance.Seconds), MaxSailScale);
        float gathering = Mathf.Sqrt(charge);
        float span = growth * gathering * (1f - .64f * retreat);
        float height = growth * gathering * (1f - retreat);
        float opacity = gathering * (1f - Mathf.SmoothStep(0f, 1f, retreat));
        float travelled = Vector2.Distance(origin, position);
        Vector2 crosswind = new(-forward.y, forward.x);
        float gatheredTail = (.38f + 1.5f * gathering) * (1f - Mathf.Clamp01(travelled / .95f));

        grandGround.Clear();
        grandAir.Clear();
        DrawEarlierSails(time, retreat);
        DrawSail(origin - forward * gatheredTail, position, crosswind, span, height, opacity);
        if (settledAt >= 0f) DrawSettlingFringe(position, crosswind, growth, retreat);
        grandGround.Publish();
        grandAir.Publish();
    }

    /// <summary>让上一折余帆和当前帆短暂相接，更早的折线压在地面，收步时一同退去。</summary>
    /// <param name="retreat">当前收步的进度。</param>
    private void DrawEarlierSails(float time, float retreat)
    {
        if (grandRoute == null) return;
        float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.44f, 1f, retreat));
        for (int index = 0; index < grandRoute.Count; index++)
        {
            SailStep step = grandRoute[index];
            Vector2 heading = (step.To - step.From).normalized;
            Vector2 crosswind = new(-heading.y, heading.x);
            int age = grandRoute.Count - index;
            float rolling = age == 1 ? 1f - Mathf.InverseLerp(.08f, .31f, time) : 0f;
            DrawSail(step.From, step.To, crosswind, step.Size * (.62f + .16f * rolling),
                step.Size * (.10f + .58f * rolling) * fade, (.51f + .23f * rolling) * fade);
        }
    }

    /// <summary>把一片帆按前后位置分成相连的小面。</summary>
    /// <param name="from">帆的地面后端。</param>
    /// <param name="to">帆的地面前端。</param>
    /// <param name="crosswind">本段脚路的横向。</param>
    /// <param name="span">画面的横向大小。</param>
    /// <param name="height">画面的离地高度。</param>
    /// <param name="opacity">整片帆的可见度。</param>
    private void DrawSail(Vector2 from, Vector2 to, Vector2 crosswind, float span, float height, float opacity)
    {
        if (opacity <= 0f) return;
        const int panels = 5;
        SailRib last = GrandRib(0f, from, crosswind, span, height);
        for (int panel = 1; panel <= panels; panel++)
        {
            float along = (float)panel / panels;
            SailRib next = GrandRib(along, Vector2.Lerp(from, to, along), crosswind, span, height);
            grandGround.Poly("#30756a", opacity, GrandPixel(last.Near), GrandPixel(last.Far),
                GrandPixel(next.Far), GrandPixel(next.Near));
            grandGround.Poly("#7ccbb4", opacity, GrandPixel(last.Foot), GrandPixel(last.Near),
                GrandPixel(next.Near), GrandPixel(next.Foot));
            DrawSailPanel(last, next, panel, opacity);
            last = next;
        }
    }

    /// <summary>一条横肋的两侧帆缘、贴地中线、上半部明暗分界和帆脊。</summary>
    private readonly struct SailRib(Vector2 near, Vector2 far, Vector2 foot, Vector2 fold, Vector2 crest)
    {
        internal readonly Vector2 Near = near, Far = far, Foot = foot, Fold = fold, Crest = crest;
    }

    /// <summary>低矮的前端贴住真实脚点，中后段迎风鼓起，首尾逐步收窄。</summary>
    /// <param name="fraction">从实际起点到脚点在这一段内的比例。</param>
    /// <param name="foot">这条横肋所依的地面脚路位置。</param>
    /// <param name="crosswind">垂直于当前行进的方向。</param>
    /// <param name="span">这一帧的帆底宽度。</param>
    /// <param name="height">这一帧的实际画面高度。</param>
    private SailRib GrandRib(float fraction, Vector2 foot, Vector2 crosswind, float span, float height)
    {
        float swell = Mathf.Sin(Mathf.PI * fraction);
        float width = span * (.16f + .75f * swell);
        float rise = height * (.06f + 1.18f * swell);
        Vector2 near = foot + crosswind * width;
        Vector2 far = foot - crosswind * (width * .84f);
        Vector2 crest = foot + crosswind * (width * .48f) + Vector2.up * rise;
        Vector2 fold = Vector2.Lerp(near, crest, .57f) + new Vector2(-crosswind.y, crosswind.x) * (.25f * swell);
        return new SailRib(near, far, foot, fold, crest);
    }

    /// <summary>相邻帆面共用一条横肋。阴面撑厚底部，浅青前面和奶白帆脊在远景仍成片。</summary>
    /// <param name="start">这片帆面和前一片的接边。</param>
    /// <param name="end">这片帆面和后一片的接边。</param>
    /// <param name="index">帆片位置，用于交替明暗。</param>
    /// <param name="opacity">这一帧的整体可见度。</param>
    private void DrawSailPanel(SailRib start, SailRib end, int index, float opacity)
    {
        grandAir.Poly("#4b9488", opacity, GrandPixel(start.Far), GrandPixel(end.Far),
            GrandPixel(end.Crest), GrandPixel(start.Crest));
        grandAir.Poly(index % 2 == 0 ? "#95d8bf" : "#ace3c9", opacity, GrandPixel(start.Near),
            GrandPixel(end.Near), GrandPixel(end.Fold), GrandPixel(start.Fold));
        grandAir.Poly(index % 2 == 0 ? "#d1f1d2" : "#eff8d9", opacity, GrandPixel(start.Fold),
            GrandPixel(end.Fold), GrandPixel(end.Crest), GrandPixel(start.Crest));
        grandAir.Bar(GrandPixel(start.Crest), GrandPixel(end.Crest), 1.25f, "#f8ffdc", opacity);
        grandAir.Bar(GrandPixel(Vector2.Lerp(end.Fold, end.Near, .64f)), GrandPixel(end.Fold), .85f,
            "#dcf4d8", opacity * .78f);
    }

    /// <summary>帆脊压下时，几簇被压散的亮边贴着实际收步位置向两侧退尽。</summary>
    /// <param name="crosswind">垂直于本段脚路的方向。</param>
    /// <param name="growth">当前的帆面尺度。</param>
    /// <param name="retreat">收步后的退场比例。</param>
    private void DrawSettlingFringe(Vector2 position, Vector2 crosswind, float growth, float retreat)
    {
        float spread = growth * (.24f + .44f * retreat);
        float opacity = Mathf.Sin(Mathf.PI * retreat) * .95f;
        for (int index = 0; index < 5; index++)
        {
            float across = (index - 2f) / 2f;
            Vector2 start = position - forward * (.32f + .9f * retreat) + crosswind * (across * spread);
            Vector2 end = start - forward * (.38f + Mathf.Abs(across) * .33f) +
                crosswind * (across * .5f * retreat);
            grandGround.Bar(GrandPixel(start), GrandPixel(end), 2.1f, "#388479", opacity);
            grandGround.Bar(GrandPixel(start), GrandPixel(Vector2.Lerp(start, end, .76f)), 1.45f,
                "#dbf6d6", opacity);
        }
    }

    /// <summary>把地面位置和离地抬高量换算成同一张画布的像素坐标。</summary>
    /// <param name="point">要画出的地图投影位置。</param>
    private Vector2 GrandPixel(Vector2 point) => new(
        grandSize * .5f + (point.x - grandCenter.x) * GrandDensity,
        grandSize * .5f - (point.y - grandCenter.y) * GrandDensity);
}
