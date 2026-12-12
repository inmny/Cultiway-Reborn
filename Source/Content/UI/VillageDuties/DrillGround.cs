using UnityEngine;

namespace Cultiway.Content.UI.VillageDuties;

/// <summary>演兵场静态底图。按半分辨率铺旧石砖、草沿、木栏和旗杆，坐标从左上角起算。</summary>
internal static class DrillGround
{
    private const int Width = 188, Height = 104;

    /// <summary>窗口持有生成的贴图，重排队伍时复用。局部随机数不消耗世界随机序列。</summary>
    internal static Texture2D Draw()
    {
        var pixels = new Color32[Width * Height];
        var random = new System.Random(641);
        var dark = new Color32(20, 34, 36, 255);
        var wood = new Color32(91, 55, 33, 255);
        var light = new Color32(173, 123, 67, 255);
        var brass = new Color32(239, 188, 98, 255);
        void Fill(int x, int y, int w, int h, Color32 color)
        {
            for (int row = Mathf.Max(0, y); row < Mathf.Min(Height, y + h); row++)
            for (int col = Mathf.Max(0, x); col < Mathf.Min(Width, x + w); col++)
                pixels[(Height - row - 1) * Width + col] = color;
        }

        // 明暗随砖块变化，中央留出干净的脚点区域。
        for (int y = 0; y < Height; y += 6)
        for (int x = -((y / 6) % 2) * 8; x < Width; x += 16)
        {
            float center = Mathf.Clamp01(1 - Mathf.Abs(x + 8 - Width / 2) / 100f);
            var color = Color.Lerp(new Color32(59, 72, 65, 255), new Color32(123, 118, 89, 255),
                .18f + .62f * center + random.Next(-6, 7) * .01f);
            Fill(x, y, 16, 6, Color.Lerp(color, dark, .22f));
            Fill(x, y, 15, 5, color);
            Fill(x + 1, y, random.Next(3, 13), 1, Color.Lerp(color, light, .16f));
            Fill(x + random.Next(1, 12), y + random.Next(1, 5), 2, 1, Color.Lerp(color, dark, .11f));
        }
        for (int x = 0; x < Width; x++)
        {
            int edge = Mathf.Min(x, Width - 1 - x);
            for (int y = 0; y < Height; y++)
            {
                int depth = Mathf.Min(edge - 13, Mathf.Min(y - 5, Height - y - 5));
                if (depth > random.Next(-1, 4)) continue;
                var grass = Color.Lerp(new Color32(24, 51, 43, 255), new Color32(94, 115, 58, 255),
                    (random.Next(16) + Mathf.Clamp(depth + 6, 0, 8)) / 24f);
                Fill(x, y, 1, 1, grass);
            }
        }
        // 直向栏杆和带铜扣的立柱，两侧留给所属国旗。
        foreach (int x in new[] { 7, Width - 9 })
        {
            Fill(x - 1, 5, 5, 95, dark);
            Fill(x, 5, 3, 94, wood);
            Fill(x, 5, 1, 94, light);
            for (int y = 6; y < Height; y += 17)
            {
                Fill(x - 2, y, 7, 9, dark);
                Fill(x - 1, y + 1, 5, 6, wood);
                Fill(x - 1, y + 1, 5, 2, light);
                Fill(x, y + 1, 2, 1, brass);
            }
        }
        foreach (int x in new[] { 13, Width - 14 })
        {
            Fill(x - 2, 3, 5, 31, dark);
            Fill(x - 1, 2, 3, 30, wood);
            Fill(x, 2, 1, 30, light);
            Fill(x - 1, 1, 3, 3, brass);
            Fill(x - 9, 5, 19, 3, dark);
            Fill(x - 9, 5, 19, 1, brass);
            Fill(x - 4, 30, 9, 4, dark);
            Fill(x - 3, 30, 7, 2, light);
        }
        var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false)
        {
            name = "Cultiway.DrillGround", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }
}
