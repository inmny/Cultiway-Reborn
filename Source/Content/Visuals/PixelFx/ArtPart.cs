using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>工序可以取一张小配件，也可以取本命物正在活动的主体。</summary>
internal readonly struct ArtPart
{
    /// <summary>固定原画与分件画稿只用其一。</summary>
    private readonly PixelImage image;
    private readonly InkReel reel;

    /// <summary>固定原画按宽高比绘制。</summary>
    private ArtPart(PixelImage image) => this.image = image;
    /// <summary>分件画稿按工序的本场时间取样。</summary>
    private ArtPart(InkReel reel) => this.reel = reel;
    /// <summary>固定配件。</summary>
    public static implicit operator ArtPart(PixelImage image) => new(image);
    /// <summary>取用随身物。</summary>
    public static implicit operator ArtPart(InkReel reel) => new(reel);

    /// <summary>两个入口沿用同一遮挡顺序和透明度。</summary>
    internal void Draw(InkLines lines, float time, Vector2 at, float width, float roll, float alpha, bool rear = false)
    {
        if (alpha <= .01f) return;
        if (reel != null) reel.Draw(lines, time, at, width, roll, alpha, rear);
        else lines.Picture(image, at, width, roll, alpha, rear);
    }
}
