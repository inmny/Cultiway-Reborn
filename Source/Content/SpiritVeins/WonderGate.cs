using System.Collections.Generic;
using Cultiway.Content.Crafting;
using Cultiway.Content.Visuals.Nature;
using Cultiway.Core.Visuals;
using UnityEngine;

namespace Cultiway.Content.SpiritVeins;

/// <summary>以门基原图为中心，在两肩接上相邻分区的实物。像素比例、脚点与原入口一致。</summary>
internal sealed partial class WonderGate
{
    /// <summary>每座门仅保留当前阶段的一张合成图。</summary>
    private readonly Dictionary<long, (int Stage, Sprite Image)> images = new();

    /// <summary>释放失效门的自有纹理，原版帧和共用矿植仍由原所有者管理。</summary>
    internal void Release(long door)
    {
        if (!images.TryGetValue(door, out var previous)) return;
        images.Remove(door);
        Object.Destroy(previous.Image.texture);
        Object.Destroy(previous.Image);
    }

    /// <summary>入口由门基、两个生境挂点和当前供养共同决定。</summary>
    internal Sprite Picture(NaturalSite site, Sprite basis, int stage)
    {
        if (images.TryGetValue(site.Entrance, out var cached) && cached.Stage == stage) return cached.Image;
        Release(site.Entrance);
        var plan = site.Layout;
        int width = (int)basis.textureRect.width, height = (int)basis.textureRect.height;
        const int margin = 10;
        int stride = width + 2 * margin;
        var result = new Color32[stride * height];
        var pixels = SpatialSpriteMesh.ReadPixels(basis, width, height);
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            Color32 color = pixels[y * width + x];
            if (stage > 0) color = Color32.Lerp(color, new Color32(71, 53, 51, color.a), stage * .24f);
            result[y * stride + x + margin] = color;
        }
        if (plan.Composition != null)
            Assemble(result, stride, Mathf.RoundToInt(basis.pivot.y) - 3, plan.Composition, stage);
        for (int side = 0; side < 2; side++)
        {
            var part = plan.Parts[side == 0 ? 0 : plan.Parts.Length - 1];
            foreach (var candidate in plan.Parts)
                if (candidate.Surface == plan.Trim && (candidate.X < 0) == (side == 0)) part = candidate;
            var model = NaturalPictures.Icon(new NaturalForm(part.Form), NaturalView.Whole);
            var colors = SpatialSpriteMesh.ReadPixels(model, 32, 32);
            int span = 17 + part.Seed % 5 - stage * 3;
            int left = side == 0 ? 0 : stride - span;
            for (int y = 0; y < span && y + 1 < height; y++)
            for (int x = 0; x < span; x++)
            {
                var pixel = colors[(y * 32 / span) * 32 + x * 32 / span];
                if (pixel.a > 127) result[(y + 1) * stride + left + x] = pixel;
            }
        }
        var texture = new Texture2D(stride, height, TextureFormat.RGBA32, false)
        { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
        texture.SetPixels32(result);
        texture.Apply();
        var sprite = Sprite.Create(texture, new Rect(0, 0, stride, height),
            new Vector2((basis.pivot.x + margin) / stride, basis.pivot.y / height), basis.pixelsPerUnit, 0, SpriteMeshType.FullRect);
        images.Add(site.Entrance, (stage, sprite));
        return sprite;
    }
}
