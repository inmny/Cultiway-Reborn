using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从原版俯视角绘制返潮的浅青水头、暗尾和短暂的脚下分流。</summary>
internal sealed class WashCircleDrawing : IDisposable
{
    /// <summary>每地块的像素数和留有裁边余量的画布尺寸。</summary>
    private const int Density = 16;

    /// <summary>实际清毒后分流保持的世界秒数。</summary>
    private const float SplitTime = .16f;

    /// <summary>实际点选中心、画布左下角和本次潮纹方向。</summary>
    private Vector2 centre, bottomLeft;
    private readonly float flowAngle;
    private readonly int size;
    private readonly float radius, spread, drain;

    /// <summary>原版人物背后的贴地画布，沿与结算相同的实地边界裁剪。</summary>
    private readonly PixelWorldCanvas canvas;
    private readonly List<Vector2> footSplits = new();

    /// <summary>以原版像素尺度绘制，作画取样保留真实中心。</summary>
    /// <param name="root">施放的原版画层根。</param>
    /// <param name="centre">点选的实际地面位置。</param>
    /// <param name="flowAngle">这次水面起伏的角度基准。</param>
    /// <param name="radius">接受结算的真实水面半径。</param>
    /// <param name="spread">水头走到外沿的世界秒数。</param>
    /// <param name="drain">一处水纹退尽的世界秒数。</param>
    internal WashCircleDrawing(Transform root, Vector2 centre, float flowAngle, float radius, float spread, float drain)
    {
        this.flowAngle = flowAngle;
        this.radius = radius;
        this.spread = spread;
        this.drain = drain;
        size = 2 * Mathf.CeilToInt(radius * Density) + 2;
        canvas = new PixelWorldCanvas(root, "返潮 · 浅水", RenderSortingLayerNames.EffectsBack_3, 1, size, size, Density);
        Place(centre);
    }

    internal void Place(Vector2 point)
    {
        centre = point;
        Vector2 snapped = new(Mathf.Round(centre.x * Density) / Density, Mathf.Round(centre.y * Density) / Density);
        bottomLeft = snapped - Vector2.one * (size * .5f / Density);
        canvas.Place(snapped, false);
    }

    /// <summary>按当地水龄重画水体，把成功触足的短分流叠回同一水面。</summary>
    /// <param name="time">当前施放的世界秒数。</param>
    /// <param name="splits">实际清毒的脚点、来向和时点。</param>
    /// <param name="blockers">真实地图上会挡住浅水的格子。</param>
    internal void Draw(float time, List<(Vector2 Foot, Vector2 Direction, float Time)> splits,
        IReadOnlyList<Vector2Int> blockers)
    {
        canvas.Clear();
        DrawWaterOnGpu(time, splits, blockers);
        canvas.Publish();
    }

    /// <summary>显卡依照来水时钟与真实脚点画浅水和两边的分流。</summary>
    private void DrawWaterOnGpu(float time, List<(Vector2 Foot, Vector2 Direction, float Time)> splits,
        IReadOnlyList<Vector2Int> blockers)
    {
        footSplits.Clear();
        foreach (var split in splits)
        {
            float age = time - split.Time;
            if (age >= SplitTime) continue;
            footSplits.Add(split.Foot - centre);
            footSplits.Add(split.Direction);
            footSplits.Add(new Vector2(age / SplitTime, 0f));
        }
        Vector2 screen = (centre - bottomLeft) * Density;
        screen.y = size - screen.y;
        float reach = radius * Density;
        canvas.CutBehindWalls(centre, blockers);
        canvas.SpellInk(PixelSpellInk.WashCircle,
            new Rect(screen - Vector2.one * reach, Vector2.one * (2f * reach)),
            new Vector4(screen.x, screen.y, Density, radius),
            new Vector4(time, flowAngle, spread, drain), data: footSplits);
    }

    /// <summary>收回本次水面使用的原版画布。</summary>
    public void Dispose() => canvas.Dispose();
}
