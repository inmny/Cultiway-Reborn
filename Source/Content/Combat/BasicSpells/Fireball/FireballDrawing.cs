using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells.Fireball;

/// <summary>符箓图标。飞行和触地交给法体共用的像素画笔。</summary>
internal static class FireballDrawing
{
    private static Sprite icon;
    internal static Sprite Icon => icon ??= CreateIcon();

    private static Sprite CreateIcon()
    {
        var canvas = new PixelRaster(24, 24);
        canvas.Disc(10, 13, 7, 6, new Rgba32(113, 38, 32));
        canvas.Disc(12, 13, 6, 5, new Rgba32(232, 79, 36));
        canvas.Disc(14, 12, 4, 4, new Rgba32(255, 167, 61));
        canvas.Disc(15, 11, 2.6f, 2.6f, new Rgba32(255, 234, 161));
        canvas.Box(5, 11, 5, 3, new Rgba32(240, 107, 43));
        canvas.Box(3, 16, 6, 2, new Rgba32(164, 52, 34));
        var texture = new Texture2D(24, 24, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        texture.SetPixelData(canvas.Pixels, 0);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0f, 0f, 24f, 24f), new Vector2(.5f, .5f), 1f);
    }
}
