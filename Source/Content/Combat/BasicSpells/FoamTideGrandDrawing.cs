using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>沫汐巨相的水脚和架起的卷浪，实际入岸时从各段浪唇退回浅水。</summary>
internal sealed class FoamTideGrandDrawing(Transform root, FoamTidePath route) : IDisposable
{
    /// <summary>收浪时长、像素密度和画布边长。</summary>
    internal const float Fade = .88f;
    private const int Density = 10, Size = 512;

    /// <summary>宽浪的暗影、水背、卷内暗面与厚沫。</summary>
    private const string Shadow = "#163C5A", Back = "#25688C", Face = "#56B4C2", Curl = "#17364F",
        Foam = "#A8DCD7", Edge = "#F8F9E0";

    /// <summary>宽浪的水脚留在地面，卷浪顶和破碎沫片单独抬高。</summary>
    private readonly PixelWorldCanvas water = new(root, "沫汐巨相 · 潮脚", RenderSortingLayerNames.Objects_4,
        -106, Size, Size, Density);
    private readonly PixelWorldCanvas wall = new(root, "沫汐巨相 · 高卷", RenderSortingLayerNames.Objects_4,
        -67, Size, Size, Density);

    /// <summary>用实际行程定卷浪前缘，入岸时折下各段，停浪后沿来路散开。</summary>
    /// <param name="time">本次施放时间。</param>
    /// <param name="distance">实际浪头走过的距离。</param>
    /// <param name="bankAt">实际入岸时点，未入岸为负数。</param>
    /// <param name="stoppedAt">实际停浪时点，运行中为负数。</param>
    /// <param name="stop">实际触足或停浪点。</param>
    /// <param name="rebound">挡面朝外方向，未撞挡面时为空。</param>
    /// <param name="growth">当前巨相倍数。</param>
    internal (float Width, float Height) Draw(float time, float distance, float bankAt, float stoppedAt,
        Vector2 stop, Vector2 rebound, float growth)
    {
        Vector2 front = route.At(distance);
        Vector2 centre = new Vector2(Round(front.x * Density), Round(front.y * Density)) / Density;
        water.Place(centre, false);
        wall.Place(centre, false);
        water.Clear();
        wall.Clear();

        float build = SmoothStep(0f, 1f, time / FoamTideCast.Gather);
        float age = stoppedAt < 0f ? 0f : time - stoppedAt;
        float bankAge = bankAt < 0f ? 0f : time - bankAt;
        float half = Min(16f, growth * 1.60f) * build;
        float depth = Min(9f, .55f + growth * .99f) * build;
        float maxHeight = Min(11f, growth * 1.24f) * build;
        int strips = Mathf.Max(1, CeilToInt(half * 3.5f));
        float widest = 0f, highest = 0f;
        float nearSide = route.Side.y < 0f ? -1f : 1f;

        Vector2 Pixel(Vector2 point, float height = 0f) => new(Size * .5f + (point.x - centre.x) * Density,
            Size * .5f - (point.y - centre.y + height) * Density);

        for (int index = 0; index < strips; index++)
        {
            float across = (1f - (index + .5f) * 2f / strips) * nearSide;
            float sideWidth = half / strips;
            float body = 1f - across * across;
            float crestWave = Sin(across * 10f - time * 19f);
            float collapse = SmoothStep(0f, 1f, Max(bankAge, age) / Lerp(.17f, .49f, Abs(across)));
            float melt = SmoothStep(0f, 1f, age / Fade);
            float opacity = build * (1f - melt);
            float shoulder = across * half;
            Vector2 lipFoot = front + route.Side * shoulder - route.Forward *
                (.18f + (1f - body) * depth * .34f + collapse * 1.5f + melt * 2.2f);
            Vector2 step = route.Forward * .28f;
            for (int back = 0; back < 11 && !OpenWater(lipFoot); back++) lipFoot -= step;
            if (!OpenWater(lipFoot)) continue;
            Vector2 left = lipFoot - route.Side * sideWidth;
            Vector2 right = lipFoot + route.Side * sideWidth;
            if (!OpenWater(left) || !OpenWater(right)) continue;

            Vector2 heel = lipFoot;
            int depthSteps = CeilToInt(depth * Lerp(.35f, 1f, body) / .28f);
            for (int back = 0; back < depthSteps && OpenWater(heel - step - route.Side * sideWidth) &&
                OpenWater(heel - step + route.Side * sideWidth); back++) heel -= step;
            Vector2 heelLeft = Pixel(heel - route.Side * sideWidth);
            Vector2 heelRight = Pixel(heel + route.Side * sideWidth);
            Vector2 leftFoot = Pixel(left), rightFoot = Pixel(right);
            water.Poly(Shadow, opacity * .88f, leftFoot, rightFoot, heelRight, heelLeft);
            for (int band = 1; band <= 3; band++)
            {
                float flow = Repeat(band * .31f - time * .55f + .035f * crestWave, 1f);
                float bandWidth = Lerp(.04f, .11f, flow) * (1f - .55f * melt);
                Vector2 leftEdge = Vector2.Lerp(heelLeft, leftFoot, flow);
                Vector2 rightEdge = Vector2.Lerp(heelRight, rightFoot, flow);
                water.Poly(band == 2 ? Foam : Face, opacity * Sin(flow * PI) * .74f,
                    leftEdge, rightEdge, Vector2.Lerp(heelRight, rightFoot, flow + bandWidth),
                    Vector2.Lerp(heelLeft, leftFoot, flow + bandWidth));
            }

            float height = maxHeight * Lerp(.10f, 1f, body) * Lerp(.72f, 1f, .5f + .5f * crestWave) * (1f - collapse);
            widest = Max(widest, Abs(shoulder) + sideWidth);
            highest = Max(highest, height);
            if (height < .14f)
            {
                if (index % 3 != 1) water.Bar(leftFoot, rightFoot, 1.8f, Foam, opacity);
                continue;
            }

            Vector2 rise = Vector2.Lerp(heel, lipFoot, .33f + .28f * collapse) - lipFoot;
            Vector2 crownLeft = Pixel(left + rise, height), crownRight = Pixel(right + rise, height);
            Vector2 lipLeft = Pixel(left, height * .62f), lipRight = Pixel(right, height * .62f);
            Vector2 foldLeft = Pixel(left + rise * .48f, height * .29f);
            Vector2 foldRight = Pixel(right + rise * .48f, height * .29f);
            wall.Poly(Back, opacity, heelLeft, heelRight, crownRight, crownLeft);
            wall.Poly(index % 3 == 1 ? Back : Face, opacity, heelLeft, heelRight,
                Vector2.Lerp(heelRight, crownRight, .68f), Vector2.Lerp(heelLeft, crownLeft, .63f));
            wall.Poly(Curl, opacity, leftFoot, rightFoot, lipRight, lipLeft);
            wall.Poly(Face, opacity * .92f, leftFoot, rightFoot, foldRight, foldLeft);
            wall.Poly(Foam, opacity, crownLeft, crownRight, lipRight, lipLeft);
            wall.Bar(crownLeft, lipRight, Lerp(2f, 5f, body), Edge, opacity);
            if (index % 4 == 0)
                wall.Bar(Vector2.Lerp(lipLeft, leftFoot, .26f), Vector2.Lerp(lipRight, rightFoot, .59f),
                    1.2f, Foam, opacity);
        }

        water.Publish();
        wall.Publish();
        return (widest * 2f, highest);

        bool OpenWater(Vector2 point) => route.CanDraw(point, true) &&
            (rebound == Vector2.zero || Vector2.Dot(point - stop, rebound) >= 0f);
    }

    /// <summary>全部巨相画稿随原施放或换世界回收。</summary>
    public void Dispose()
    {
        water.Dispose();
        wall.Dispose();
    }
}
