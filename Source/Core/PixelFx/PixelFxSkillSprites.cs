using System.Collections.Generic;
using PixelFx;
using UnityEngine;

namespace Cultiway.Core.PixelFx;

/// <summary>缓存已绘制的像素图在界面上使用的精灵。</summary>
internal static class PixelFxSkillSprites
{
    private static readonly Dictionary<(PixelImage, uint), Sprite> sprites = new();

    /// <summary>复用同一张像素画稿与材质色，供地图标记和目录共用。</summary>
    internal static Sprite GetOrCreate(PixelImage image, Rgba32 tint)
    {
        var key = (image, tint.Packed);
        if (!sprites.TryGetValue(key, out Sprite sprite)) sprites.Add(key, sprite = CreateSprite(image, tint));
        return sprite;
    }

    /// <summary>生成带透明像素的界面小图。</summary>
    /// <param name="image">读取到的像素图。</param><param name="tint">本次材质色。</param>
    private static Sprite CreateSprite(PixelImage image, Rgba32 tint)
    {
        var colors = new Color32[image.Width * image.Height];
        for (int y = 0; y < image.Height; y++)
        for (int x = 0; x < image.Width; x++)
        {
            Rgba32 pixel = image.Get(x, y);
            colors[y * image.Width + x] = new Color32(Channel(pixel.R, tint.R), Channel(pixel.G, tint.G),
                Channel(pixel.B, tint.B), Channel(pixel.A, tint.A));
        }
        var texture = new Texture2D(image.Width, image.Height, TextureFormat.RGBA32, false)
        {
            name = "PixelFX skill preview",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Point,
            hideFlags = HideFlags.DontSave
        };
        texture.SetPixels32(colors);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, image.Width, image.Height), new Vector2(.5f, .5f), 1f, 0,
            SpriteMeshType.FullRect);
    }

    /// <summary>合成一个像素色阶。</summary>
    private static byte Channel(byte value, byte tint) => (byte)(value * tint / 255);
}
