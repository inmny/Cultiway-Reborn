using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>巨灯由铜梁和错拍翻起的灯片组成，地上的亮带沿实际扫光前沿行进。</summary>
internal sealed class RevealGleamGrandDrawing : IDisposable
{
    /// <summary>地块换算到固定像素密度，画布留足灯顶和脚点闪光的高度。</summary>
    private const int Size = 352, Density = 14;
    private const float MaximumAppearance = 12.5f;
    private static readonly Vector2 Origin = Vector2.one * (Size * .5f);

    /// <summary>铜壳的暗边、厚面、透光灯片和亮芯。</summary>
    private const string Ink = "#2F2637", Copper = "#765049", Bronze = "#AA6C48", Amber = "#D99455",
        Glass = "#F6C178", Light = "#FFF0B5";

    /// <summary>照地和离地的两层画布，以及实际光路和范围。</summary>
    private readonly PixelWorldCanvas ground, lamp;
    private readonly Vector2 centre, direction, across;
    private readonly float radius, band;
    private readonly Func<Vector2, bool> exposed;
    private readonly SpellAppearance appearance;

    /// <summary>灯体朝向与落地查挡沿用实际施放方位。</summary>
    /// <param name="root">本次施放托管的画根。</param><param name="centre">本盏灯的实际落点。</param>
    /// <param name="direction">亮带的实际前进方向。</param><param name="radius">真实扫光半径。</param>
    /// <param name="band">真实亮带宽度。</param><param name="exposed">照向世界位置时是否被实际遮挡。</param>
    /// <param name="appearance">灯体外观的成长曲线。</param>
    internal RevealGleamGrandDrawing(Transform root, Vector2 centre, Vector2 direction, float radius, float band,
        Func<Vector2, bool> exposed, SpellAppearance appearance)
    {
        this.centre = centre;
        this.direction = direction;
        across = new Vector2(-direction.y, direction.x);
        this.radius = radius;
        this.band = band;
        this.exposed = exposed;
        this.appearance = appearance;
        ground = new PixelWorldCanvas(root, "照影巨相 · 地尺", RenderSortingLayerNames.Objects_4, -108, Size, Size, Density);
        lamp = new PixelWorldCanvas(root, "照影巨相 · 铜梁展灯", RenderSortingLayerNames.EffectsTop_5, 1, Size, Size, Density);
        ground.Place(centre, false);
        lamp.Place(centre, false);
    }

    /// <summary>先在地面拉出亮带与刻道，再折起空中的灯梁，最后只给已确认的脚点留光。</summary>
    /// <param name="gather">聚晕进度。</param><param name="front">实际前沿离中心的距离。</param>
    /// <param name="recovery">收灯进度。</param><param name="time">本盏灯经过的世界秒数。</param>
    /// <param name="gleams">已确认显形的脚点和时点。</param>
    internal void Draw(float gather, float front, float recovery, float time, IReadOnlyList<(Vector2 Foot, float At)> gleams)
    {
        ground.Clear();
        lamp.Clear();
        float remain = 1f - SmoothStep(0f, 1f, recovery);
        float size = Min(MaximumAppearance, appearance.At(time, appearance.Seconds));
        DrawGround(front, remain, gather);
        DrawLantern(gather, front, remain * SmoothStep(0f, 1f, gather), size);
        foreach (var gleam in gleams)
        {
            float age = Clamp01((time - gleam.At) / .51f);
            if (age >= 1f) continue;
            Vector2 foot = Origin + Pixels(gleam.Foot - centre);
            Vector2 peak = foot + Vector2.down * (Density * Lerp(.55f, 1.65f, age));
            float opacity = 1f - SmoothStep(0f, 1f, age);
            ground.Disc(foot, Lerp(8f, 2f, age), Lerp(4.5f, 1f, age), Light, opacity * .88f);
            lamp.Poly(Glass, opacity, foot - Vector2.right * 5f, peak, foot + Vector2.right * 5f,
                foot + Vector2.up * 2f);
            lamp.Bar(foot, peak, 1.1f, Light, opacity);
        }
        ground.Publish();
        lamp.Publish();
    }

    /// <summary>把圆面分成若干横向短尺。每段查自己的端点和中心，墙后的部分不上色。</summary>
    /// <param name="front">实际前沿离中心的距离。</param>
    /// <param name="remain">收势时刻道剩下的浓度。</param>
    /// <param name="gather">聚晕进度。</param>
    private void DrawGround(float front, float remain, float gather)
    {
        const int Divisions = 11;
        for (int row = 0; row < Divisions; row++)
        {
            float depth = Lerp(-radius * .93f, radius * .93f, row / (Divisions - 1f));
            float half = Sqrt(Max(0f, radius * radius - depth * depth));
            float behind = front - depth;
            float active = gather >= 1f && behind >= 0f && behind < band * 1.7f ? 1f : 0f;
            for (int part = 0; part < Divisions; part++)
            {
                float left = Lerp(-half, half, part / (float)Divisions);
                float right = Lerp(-half, half, (part + (active > 0f ? 1f : .78f)) / Divisions);
                bool rim = part == 0 || part == Divisions - 1 || row == 0 || row == Divisions - 1;
                if (!rim && active <= 0f) continue;
                Vector2 start = direction * depth + across * left;
                Vector2 end = direction * depth + across * right;
                if (!exposed(centre + start) || !exposed(centre + end) ||
                    !exposed(centre + (start + end) * .5f)) continue;
                Vector2 a = Origin + Pixels(start), b = Origin + Pixels(end);
                ground.Bar(a, b, active > 0f ? 3.05f : 1.25f, Ink, remain * .82f);
                ground.Bar(a, b, active > 0f ? 2.10f : .66f, active > 0f ? Amber : Bronze,
                    remain * Lerp(.3f, .93f, Max(active, gather * .54f)));
                if (active > 0f)
                    ground.Bar(a, b, .95f, Light, remain * .96f);
            }
        }
    }

    /// <summary>高梁逐节抬起，左右灯片沿横轴展翅并露出实色厚边。光带靠近各节时才打开格栅。</summary>
    /// <param name="gather">聚晕进度。</param>
    /// <param name="front">实际前沿离中心的距离。</param>
    /// <param name="remain">灯面可见和张开的程度。</param>
    /// <param name="size">当前灯体的成长倍率。</param>
    private void DrawLantern(float gather, float front, float remain, float size)
    {
        Vector2 forward = Pixels(direction) / Density;
        // 灯片对镜头敞开。地面转向只带动梁的斜度，三盏灯不再在同一条细线上露侧边。
        Vector2 side = new Vector2(1f, .22f * across.x - .32f * across.y).normalized;
        float phase = Clamp(front / radius, -1f, 1f);
        float spread = Density * Lerp(.36f, .52f * size, remain);
        float lift = Density * (.23f + .33f * size) * gather * remain;
        Vector2 hinge = Origin + forward * (phase * Density * .40f) + Vector2.down * lift;
        Vector2 heel = Origin - forward * (Density * .20f);
        Vector2 brace = side * (spread * .39f);
        lamp.Poly(Ink, remain, heel - brace, hinge - brace * .36f, hinge + brace * .36f, heel + brace);
        lamp.Poly(Copper, remain, heel - brace * .68f, hinge, hinge + brace * .28f, heel + brace * .72f);
        lamp.Bar(heel, hinge + Vector2.up * 3f, 1.6f, Bronze, remain);

        for (int index = -2; index <= 2; index++)
        {
            float tier = Abs(index);
            float open = SmoothStep(0f, 1f, InverseLerp(-.94f + tier * .19f, -.20f + tier * .20f, phase));
            Vector2 rail = hinge + side * (index * spread * .47f) + Vector2.up * (tier * spread * .13f);
            Vector2 edge = side * (spread * .23f);
            Vector2 wing = forward * (spread * Lerp(.11f, .24f, open)) +
                Vector2.down * (spread * Lerp(.32f, .74f - tier * .11f, open));
            Vector2 foot = rail - wing * .18f;
            Vector2 left = rail - edge;
            Vector2 crown = rail + wing;
            Vector2 right = rail + edge;
            lamp.Poly(Ink, remain, foot + Vector2.up * 4f, left - edge * .08f, crown, right + edge * .12f);
            lamp.Poly(Copper, remain, foot, right, crown, rail + wing * .36f);
            lamp.Poly(Amber, remain, foot, left, crown, rail + wing * .36f);
            lamp.Poly(Glass, remain * open, rail - edge * .83f + wing * .12f, rail + wing * .89f,
                rail + edge * .71f + wing * .12f, rail + wing * .23f);
            for (int rib = 1; rib <= 3; rib++)
            {
                Vector2 centreRib = rail + wing * (rib * .22f);
                float reach = 1f - rib * .16f;
                lamp.Bar(centreRib - edge * reach, centreRib + edge * reach, 1.15f,
                    rib == 2 ? Light : Copper, remain * Lerp(.50f, 1f, open));
            }
        }
        lamp.Bar(hinge - side * spread, hinge + side * spread, 4.3f, Ink, remain);
        lamp.Bar(hinge - side * spread, hinge + side * spread, 2.15f, Glass, remain);
        Vector2 lowerRail = hinge + Vector2.up * 4.2f;
        lamp.Bar(lowerRail - side * (spread * .86f), lowerRail + side * (spread * .86f),
            1.25f, Bronze, remain);
    }

    /// <summary>地面朝上的坐标转换为画面朝下的像素坐标。</summary>
    /// <param name="offset">相对落点的地图偏移。</param>
    private static Vector2 Pixels(Vector2 offset) => new(offset.x * Density, -offset.y * Density);

    /// <summary>回收地面和空中画层。</summary>
    public void Dispose()
    {
        lamp.Dispose();
        ground.Dispose();
    }
}
