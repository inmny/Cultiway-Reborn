using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>让低位光晕折成有暗边和暖白亮面的薄灯，显形余光只画在确认过的脚点。</summary>
internal sealed class RevealGleamDrawing : IDisposable
{
    /// <summary>画布留出脚点余光的位置，每地块十二像素。</summary>
    private const int StandardSize = 36, ExpandedSize = 64, Density = 12;

    /// <summary>显形短光收完所需的世界秒数。</summary>
    private const float GleamFor = .16f;

    /// <summary>灯的外沿、暗侧、亮面与局部高光。</summary>
    private const string Lip = "#352538", Edge = "#755148", Face = "#DCA451", Glint = "#FFF1BA";

    /// <summary>画布原点及平面地形和灯面各自所在的画层。</summary>
    private readonly int size;
    private readonly Vector2 origin;
    private readonly float radius, band;
    private readonly PixelWorldCanvas ground, lamp;

    /// <summary>固定施放中心、扫动方向和与玩法共用的通光判断。</summary>
    private Vector2 centre;
    private readonly Vector2 direction;
    private readonly Func<Vector2, bool> exposed;
    private readonly Func<int, int, bool> passes;
    private readonly bool local;
    private readonly List<Vector2> gleamData = new();
    private readonly List<Vector2Int> wallTiles = new();

    /// <summary>两层都固定在同一个实际落点，原版人物照常绘制。</summary>
    /// <param name="root">本次画层的原版节点。</param><param name="centre">实际点选中心。</param>
    /// <param name="direction">实际扫光方向。</param><param name="exposed">逐点通光规则。</param>
    /// <param name="passes">地块本身是否通光。</param>
    /// <param name="radius">实际扫光半径。</param><param name="band">实际亮带宽度。</param>
    internal RevealGleamDrawing(Transform root, Vector2 centre, Vector2 direction, Func<Vector2, bool> exposed,
        Func<int, int, bool> passes, float radius, float band, bool local = false)
    {
        this.local = local;
        this.direction = direction;
        this.exposed = exposed;
        this.passes = passes;
        this.radius = radius;
        this.band = band;
        size = radius > RevealGleamCast.Radius ? ExpandedSize : StandardSize;
        origin = Vector2.one * (size * .5f);
        ground = new PixelWorldCanvas(root, "照影 · 地面扫光", RenderSortingLayerNames.Objects_4, -108, size, size, Density);
        lamp = new PixelWorldCanvas(root, "照影 · 薄照灯", RenderSortingLayerNames.EffectsTop_5, 1, size, size, Density);
        Place(centre, 0f);
    }

    internal void Place(Vector2 point, float height)
    {
        centre = point;
        Vector2 screen = point + Vector2.up * height;
        ground.Place(screen, false);
        lamp.Place(screen, false);
    }

    /// <summary>分别提交贴地色片和有厚度的灯面。</summary>
    /// <param name="gather">光晕折拢的比例。</param><param name="front">亮带当前前沿，以地块计。</param>
    /// <param name="recovery">灯面收回的比例。</param><param name="time">本次真实世界秒数。</param>
    /// <param name="gleams">已确认显形的脚点和时点。</param>
    internal void Draw(float gather, float front, float recovery, float time, IReadOnlyList<(Vector2 Foot, float At)> gleams)
    {
        ground.Clear();
        lamp.Clear();
        DrawGround(gather, front, recovery, time, gleams);
        DrawLamp(gather, front, recovery);
        ground.Publish();
        lamp.Publish();
    }

    /// <summary>把聚晕和扫光裁在真实圆面及通光范围内，显形后才在脚点压入短促亮色。</summary>
    /// <param name="gather">光晕折拢的比例。</param><param name="front">亮带当前前沿。</param>
    /// <param name="recovery">灯面收回的比例。</param><param name="time">本次真实世界秒数。</param>
    /// <param name="gleams">已确认显形的脚点和时点。</param>
    private void DrawGround(float gather, float front, float recovery, float time, IReadOnlyList<(Vector2 Foot, float At)> gleams)
    {
        float halo = Lerp(radius, .18f, SmoothStep(0f, 1f, gather));
        gleamData.Clear();
        foreach (var gleam in gleams)
        {
            float age = (time - gleam.At) / GleamFor;
            if (age >= 1f) continue;
            gleamData.Add(gleam.Foot - centre);
            gleamData.Add(new Vector2(Lerp(.23f, .045f, SmoothStep(0f, 1f, age)), 1f - age));
        }
        ground.SpellInk(PixelSpellInk.RevealGleam, new Rect(0, 0, size, size),
            new Vector4(direction.x, direction.y, size, Density), new Vector4(radius, band, gather, front),
            new Vector4(recovery, halo), gleamData);
        if (!local && ConstructedAbilityService.HasSweepRayBarrierNear(centre, radius))
        {
            ground.CutVisibility(new RectInt(0, 0, size, size), pixel =>
            {
                Vector2 offset = new((pixel.x - origin.x) / Density, (origin.y - pixel.y) / Density);
                return offset.sqrMagnitude <= radius * radius && exposed(centre + offset);
            });
        }
        else
        {
            wallTiles.Clear();
            int right = FloorToInt(centre.x + radius), top = FloorToInt(centre.y + radius);
            for (int row = CeilToInt(centre.y - radius) - 1; row <= top; row++)
            for (int column = CeilToInt(centre.x - radius) - 1; column <= right; column++)
                if (!passes(column, row)) wallTiles.Add(new Vector2Int(column, row));
            ground.CutBehindWalls(centre, wallTiles, currentStrokesOnly: true);
        }
    }

    /// <summary>以两个错开的实色面画灯的厚边，扫过时翻出亮面，收尾再合成窄缝。</summary>
    /// <param name="gather">光晕折拢的比例。</param><param name="front">亮带当前前沿。</param>
    /// <param name="recovery">灯面收回的比例。</param>
    private void DrawLamp(float gather, float front, float recovery)
    {
        float formed = SmoothStep(0f, 1f, InverseLerp(.35f, 1f, gather));
        float remain = 1f - recovery;
        float opacity = formed * remain;
        if (opacity <= 0f) return;

        float tilt = Clamp(front / radius, -1f, 1f);
        Vector2 forward = new(direction.x, -direction.y);
        Vector2 across = new(-forward.y, forward.x);
        Vector2 face = origin - Vector2.up * (3.6f * formed * remain) + forward * (2f * tilt * formed);
        Vector2 span = (across + forward * Lerp(.06f, .31f, (tilt + 1f) * .5f)) *
            (Lerp(2f, 6.2f, formed) * Lerp(.34f, 1f, remain));
        Vector2 depth = forward * ((1f + 2.65f * (1f - Abs(tilt) * .48f)) * formed * remain);
        Vector2 thickness = Vector2.up * Lerp(.8f, 1.65f, formed);

        Panel(Lip, opacity, face + thickness, span, depth);
        Panel(Lip, opacity, face, span, depth);
        Panel(Edge, opacity, face - depth * .06f, span * .9f, depth * .77f);
        Panel(Face, opacity, face + depth * .06f, span * .78f, depth * .63f);
        Panel(Glint, opacity, face + depth * .27f + span * .10f, span * .57f, depth * .29f);
    }

    /// <summary>两端削角的灯片沿当前亮带横向展开。</summary>
    /// <param name="color">外壳、暗侧或亮面的颜色。</param><param name="opacity">本次亮面透明度。</param>
    /// <param name="at">画布上的灯面中心。</param><param name="span">灯片长边的一半。</param>
    /// <param name="depth">灯片窄边的一半。</param>
    private void Panel(string color, float opacity, Vector2 at, Vector2 span, Vector2 depth) =>
        lamp.Poly(color, opacity, at - span, at - span * .70f - depth, at + span * .74f - depth,
            at + span, at + span * .70f + depth, at - span * .74f + depth);

    /// <summary>施放结束时收回两张画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        lamp.Dispose();
    }
}
