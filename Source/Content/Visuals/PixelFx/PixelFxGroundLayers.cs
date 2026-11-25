using System.Collections.Generic;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using Point = System.Numerics.Vector3;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>水、熔浆和凝壳直接读取已经发布的格网，用实际湿区和高度绘制。</summary>
internal static class PixelFxGroundLayers
{
    private static readonly PixelImage cell = CreateCell();

    internal static void Append(FormLayerFrame layer, Rgba32 tint, List<PixelDraw> output)
    {
        for (int y = 0; y < layer.Cells; y++)
        {
            int x = 0;
            while (x < layer.Cells)
            {
                if (!TryCell(layer, x, y, tint, out float height, out Rgba32 color))
                {
                    x++;
                    continue;
                }
                int first = x++;
                // 高度、实际外观和覆盖相同的一串格合用一片，干格保持透明。
                while (x < layer.Cells && TryCell(layer, x, y, tint, out float nextHeight, out Rgba32 nextColor) &&
                       nextHeight == height && nextColor.Packed == color.Packed)
                    x++;
                var center = new Point(layer.Origin.x + (first + x) * .5f * layer.Cell,
                    layer.Origin.y + (y + .5f) * layer.Cell, height);
                output.Add(new PixelDraw(cell, center, Point.UnitX * (layer.Cell * (x - first)), Point.UnitY * layer.Cell,
                    PixelPlacement.Ground, color));
            }
        }
    }

    private static bool TryCell(FormLayerFrame layer, int x, int y, Rgba32 tint, out float height, out Rgba32 color)
    {
        float depth = layer.Depth(x, y);
        float weight = layer.AppearanceIndex >= 0 ? layer.MaskAt(layer.AppearanceIndex, x, y) : 1;
        if (depth <= layer.DryDepth || weight <= .002f)
        {
            height = 0;
            color = default;
            return false;
        }

        height = layer.GroundAt(x, y) + depth + .02f;
        float slope = PixelMotion.Clamp01(depth / layer.Cell);
        float glow = PixelMotion.Clamp01(layer.ConductionAt(x, y));
        color = Rgba32.Mix(tint, new Rgba32(255, 255, 243), .25f * (1 - slope) + .55f * glow)
            .WithAlpha((byte)(tint.A * (.56f + .42f * slope) * PixelMotion.Clamp01(weight)));
        return true;
    }

    private static PixelImage CreateCell()
    {
        var surface = new PixelSurface(1, 1);
        surface.Set(0, 0, new Rgba32(255, 255, 255));
        return surface.Capture();
    }
}
