using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用同一条地面弯带画出压地暗边、冷紫厚面和短促合亮的暖棱。</summary>
internal sealed class MoonCrescentDrawing : IDisposable
{
    /// <summary>从合亮回到地纹的世界秒数。</summary>
    internal const float FadeFor = .24f;

    /// <summary>每格像素数，以及容纳整个弯带的方形画布边长。</summary>
    private const int Density = 14, Size = (int)(MoonCrescentShape.Reach * Density * 2f) + 2;

    /// <summary>一次取定的弯带像素及其在画布和弧面上的位置。</summary>
    /// <param name="index">当前像素在画布中的位置。</param>
    /// <param name="point">当前像素中心的真实地面坐标。</param>
    /// <param name="along">沿弧从一端到另一端的比例。</param>
    /// <param name="across">从月弯内缘到外缘的比例。</param>
    private readonly struct Sample(int index, Vector2 point, float along, float across)
    {
        internal readonly int Index = index;
        internal readonly Vector2 Point = point;
        internal readonly float Along = along, Across = across;
    }

    /// <summary>画布、完整弯带和当前能够露出的部分。</summary>
    private readonly PixelWorldCanvas canvas;
    private readonly List<Sample> band = new(), exposed = new();
    private readonly bool[] openPixels;
    private readonly Vector2[] mask;
    private MoonCrescentShape shape;

    /// <summary>把弯面压在原版地面和人物脚底之间。</summary>
    /// <param name="root">本次世界的特效根节点。</param>
    /// <param name="shape">画面与伤害共用的真实弯带。</param>
    internal MoonCrescentDrawing(Transform root, MoonCrescentShape shape)
    {
        canvas = new PixelWorldCanvas(root, "伏月 · 暗弯", RenderSortingLayerNames.Objects_4, -108,
            Size, Size, Density);
        openPixels = new bool[Size * Size];
        mask = new Vector2[(openPixels.Length + 47) / 48];
        Place(shape, 0f);
    }

    internal void Place(MoonCrescentShape next, float height)
    {
        canvas.Place(next.Centre + Vector2.up * height, false);
        if (shape.Forward == next.Forward && shape.Centre == next.Centre) return;
        shape = next;
        band.Clear();
        Array.Clear(openPixels, 0, openPixels.Length);
        for (int row = 0; row < Size; row++)
        for (int column = 0; column < Size; column++)
        {
            Vector2 point = shape.Centre + new Vector2(column + .5f - Size * .5f, row + .5f - Size * .5f) / Density;
            if (shape.TrySample(point, out float along, out float across))
                band.Add(new Sample(row * Size + column, point, along, across));
        }
    }

    /// <summary>沿真实通路剪去整片被隔断的像素，包括它下方的暗影。</summary>
    /// <param name="visible">脚点与地面像素共用的遮挡检查。</param>
    internal void Refresh(Func<Vector2, bool> visible)
    {
        if (mask != null)
        {
            foreach (Sample sample in band) openPixels[sample.Index] = visible(sample.Point);
            PixelWorldCanvas.PackMask(openPixels, mask);
            return;
        }
        exposed.Clear();
        foreach (Sample sample in band)
            if (visible(sample.Point)) exposed.Add(sample);
    }

    /// <summary>两端的折面沿暗影向中央合拢。合亮后，厚面从外侧向内缘压薄并退回地纹。</summary>
    /// <param name="gather">两端到中间已经走过的比例。</param>
    /// <param name="age">合亮后的世界秒数，负数表示尚在起势。</param>
    internal void Draw(float gather, float age)
    {
        canvas.Clear();
        float retreat = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.035f, FadeFor, age));
        float flash = 1f - Mathf.InverseLerp(.02f, .10f, age);
        float front = Mathf.Lerp(.96f, -.12f, gather);
        float outer = Mathf.Lerp(1f, .16f, retreat);
        float shadowLimit = Mathf.Lerp(1f, .26f, retreat);
        float opacity = 1f - retreat;
        canvas.SpellInk(PixelSpellInk.MoonCrescent, new Rect(0, 0, Size, Size),
                new Vector4(shape.Forward.x, shape.Forward.y, Size, Density), new Vector4(front, outer, shadowLimit, opacity),
                new Vector4(age < 0f ? -1f : flash, MoonCrescentShape.SpineRadius, MoonCrescentShape.HalfWidth,
                    MoonCrescentShape.HalfAngle * Mathf.Deg2Rad), mask);
        canvas.Publish();
    }

    /// <summary>结束施放时回收贴地画布。</summary>
    public void Dispose() => canvas.Dispose();
}
