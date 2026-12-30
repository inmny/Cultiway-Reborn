using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals;
using PixelFx;
using UnityEngine;
using Point = System.Numerics.Vector3;

namespace Cultiway.Core.PixelFx;

/// <summary>为地图、预览和可选空间视角准备同一份像素素材。</summary>
internal static class PixelFxMeshView
{
    /// <summary>着色器视图只需要素材和紧贴内容的边界。</summary>
    private static ConditionalWeakTable<PixelImage, ImageMesh> images = new();
    /// <summary>需要空间投影的外部视图继续取得逐像素几何。</summary>
    private static ConditionalWeakTable<PixelImage, ImageMesh> spatialImages = new();
    /// <summary>符箓与实际装备的像素颜色从原精灵取得一次。</summary>
    private static ConditionalWeakTable<Sprite, PixelImage> sprites = new();

    /// <summary>只缓存已经完成的薄像素平面。</summary>
    private sealed class ImageMesh
    {
        /// <summary>像素边缘和原色，空图像没有几何。</summary>
        internal readonly SpatialVisualMesh Mesh;

        /// <summary>保存贴片几何。</summary>
        internal ImageMesh(SpatialVisualMesh mesh) => Mesh = mesh;
    }

    /// <summary>追加已经绘制完成的像素画面。</summary>
    internal static void Append(IReadOnlyList<PixelDraw> frame, AbilityHeightField terrain,
        List<SpatialVisualMeshInstance> output, Vector2? anchor = null, Actor actor = null, string effectId = null,
        bool drawNative = true, bool preview = false, long? depthOwner = null)
    {
        if (frame.Count == 0) return;
        bool needsGeometry = !preview && (SpatialVisualEffects.HasSpatialView || PixelWorldBatch.SupportedShader() == null);
        foreach (PixelDraw draw in frame)
        {
            if (draw.Image == null || draw.Tint.A == 0) continue;
            SpatialVisualMesh mesh = needsGeometry ? spatialImages.GetValue(draw.Image, BuildSpatialImage).Mesh : ModelFor(draw.Image);
            if (mesh == null) continue;
            Vector3 point = Game(draw.Position);
            Vector3 right = Game(draw.Right), up = Game(draw.Up);
            float width = right.magnitude, height = up.magnitude;
            if (width <= .001f || height <= .001f) continue;
            bool billboard = draw.Placement == PixelPlacement.Billboard;
            Quaternion rotation = billboard
                ? Rotation(Vector3.right, Vector3.forward)
                : Rotation(right, up);
            var color = new Color32(draw.Tint.R, draw.Tint.G, draw.Tint.B, draw.Tint.A);
            float ground = draw.RelativeHeight ? 0 : terrain?.Sample(point.x, point.y) ?? 0;
            output.Add(new SpatialVisualMeshInstance(mesh, point, rotation, new Vector3(width, height, 1),
                color, drawNative: drawNative, emissive: true, groundAnchor: anchor, groundActor: actor, additive: draw.Light,
                absoluteHeight: !draw.RelativeHeight, nativeGround: ground, billboard: billboard, pixelFx: true, effectId: effectId, depthOwner: depthOwner));
        }
    }

    /// <summary>为同一张图复用尺寸和只读资料。</summary>
    internal static SpatialVisualMesh ModelFor(PixelImage image) => images.GetValue(image, BuildImageBounds).Mesh;

    /// <summary>相机面对像素片时，世界高度仍沿真正的垂直方向。</summary>
    internal static Quaternion Rotation(Vector3 right, Vector3 up)
    {
        Vector3 normal = Vector3.Cross(right, up);
        return normal.sqrMagnitude > .000001f ? Quaternion.LookRotation(normal, up) : Quaternion.identity;
    }

    /// <summary>清理世界中的像素片引用。</summary>
    internal static void Clear()
    {
        images = new();
        spatialImages = new();
        sprites = new();
    }

    /// <summary>在共用像素绘制中保留实际纸符图案与透明边缘。</summary>
    internal static PixelImage SpriteImage(Sprite sprite) => sprites.GetValue(sprite, ReadSprite);

    private static PixelImage ReadSprite(Sprite sprite)
    {
        int width = Mathf.RoundToInt(sprite.textureRect.width);
        int height = Mathf.RoundToInt(sprite.textureRect.height);
        Color32[] colors = SpatialSpriteMesh.ReadPixels(sprite, width, height);
        var canvas = new PixelSurface(width, height);
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            Color32 color = colors[y * width + x];
            canvas.Set(x, y, new Rgba32(color.r, color.g, color.b, color.a));
        }
        return canvas.Capture();
    }

    /// <summary>世界坐标在两个程序集中使用同一组分量。</summary>
    internal static Point Shared(Vector3 point) => new(point.x, point.y, point.z);

    /// <summary>从共用世界坐标恢复 Unity 向量。</summary>
    private static Vector3 Game(Point point) => new(point.X, point.Y, point.Z);

    /// <summary>原版和万法阁用着色器直接读素材，只保留裁剪和排序所需的边界。</summary>
    private static ImageMesh BuildImageBounds(PixelImage image)
    {
        int left = image.Width, right = -1, bottom = image.Height, top = -1;
        for (int y = 0; y < image.Height; y++)
        for (int x = 0; x < image.Width; x++)
        {
            if (image.Get(x, y).A == 0) continue;
            left = Mathf.Min(left, x);
            right = Mathf.Max(right, x);
            bottom = Mathf.Min(bottom, y);
            top = Mathf.Max(top, y);
        }
        if (right < left) return new ImageMesh(null);
        float x0 = left / (float)image.Width - .5f, x1 = (right + 1f) / image.Width - .5f;
        float y0 = bottom / (float)image.Height - .5f, y1 = (top + 1f) / image.Height - .5f;
        var mesh = new SpatialVisualMeshBuilder();
        mesh.AddFace(new[] { new Vector3(x0, y0), new Vector3(x1, y0), new Vector3(x1, y1), new Vector3(x0, y1) },
            new Color32(255, 255, 255, 255));
        return new ImageMesh(mesh.Build("pixel_fx", image: image));
    }

    /// <summary>外部空间视图需要逐色几何时，把一行中连续同色的像素合成同一段薄片。</summary>
    private static ImageMesh BuildSpatialImage(PixelImage image)
    {
        var builder = new SpatialVisualMeshBuilder();
        float dx = 1f / image.Width, dy = 1f / image.Height;
        bool hasPixels = false;
        for (int y = 0; y < image.Height; y++)
        {
            int x = 0;
            while (x < image.Width)
            {
                Rgba32 value = image.Get(x, y);
                int first = x++;
                while (x < image.Width && image.Get(x, y).Packed == value.Packed) x++;
                if (value.A == 0) continue;
                float left = first * dx - .5f, right = x * dx - .5f;
                float bottom = y * dy - .5f, top = (y + 1) * dy - .5f;
                Vector3 a = new(left, bottom), b = new(right, bottom);
                Vector3 c = new(right, top), d = new(left, top);
                var color = new Color32(value.R, value.G, value.B, value.A);
                builder.AddFace(new[] { a, b, c, d }, color);
                builder.AddFace(new[] { d, c, b, a }, color);
                hasPixels = true;
            }
        }

        return new ImageMesh(hasPixels ? builder.Build("pixel_fx", image: image) : null);
    }
}
