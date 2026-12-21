using System.Collections.Generic;
using PixelFx;
using PixelFx.Cultiway;
using UnityEngine;
using Point = System.Numerics.Vector3;

namespace Cultiway.Core.PixelFx;

/// <summary>从正式像素画法生成技能目录和悬浮预览使用的小图。</summary>
internal static class PixelFxSkillSprites
{
    /// <summary>共用登记和已生成的像素小图。</summary>
    private static readonly EffectRegistry painters = CreatePainters();
    private static readonly List<PixelDraw> drawing = new();
    private static readonly Dictionary<(PixelImage, uint), Sprite> sprites = new();

    /// <summary>把旧变体的稳定标识交给对应用途的像素画法。</summary>
    /// <param name="variant">稳定变体标识。</param><param name="time">当前预览秒数。</param>
    /// <param name="progress">出现或退出的可见进度。</param>
    internal static Sprite Resolve(string variant, double time = 0, float progress = 1f)
    {
        string[] parts = variant.Split('/');
        string family = parts[2] == "core_formation" ? parts[3] : parts[2];
        string painterKey = OfficialEffects.ShapeFor(family);
        if (painterKey == null || !painters.TryPainter(painterKey, out EffectPainter painter)) return null;
        var pose = new EffectPose(Point.Zero, Point.UnitX, Point.One, OfficialEffects.ColorFor(family), progress, time, true, family);
        drawing.Clear();
        painter(in pose, drawing);
        if (drawing.Count == 0 || drawing[0].Image == null) return null;
        PixelDraw draw = drawing[0];
        Rgba32 tint = draw.Tint.WithAlpha((byte)(draw.Tint.A * progress));
        return GetOrCreate(draw.Image, tint);
    }

    /// <summary>复用同一张像素画稿与材质色，供地图标记和目录共用。</summary>
    internal static Sprite GetOrCreate(PixelImage image, Rgba32 tint)
    {
        var key = (image, tint.Packed);
        if (!sprites.TryGetValue(key, out Sprite sprite)) sprites.Add(key, sprite = CreateSprite(image, tint));
        return sprite;
    }

    /// <summary>目录缩略图和常驻像素画面使用同一组内建画法。</summary>
    private static EffectRegistry CreatePainters()
    {
        var registry = new EffectRegistry();
        new OfficialEffects().Register(registry);
        return registry;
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
