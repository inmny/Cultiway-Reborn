using System;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace Cultiway.Core.Visuals.Forms;

/// <summary>从原始三角形同步导出的逐像素归属。前三十二格用于鉴赏，附行存图标和八个地图帧。</summary>
internal sealed class FormAtlas
{
    internal const int Size = 144;
    private const int Width = 8 * Size;
    private const int Height = 4 * Size;
    /// <summary>索引和 Unity 的像素顺序一致，从左下开始。</summary>
    private readonly byte[] roles = new byte[Width * (Height + 32)];

    internal FormAtlas(string file)
    {
        using var stream = new GZipStream(File.OpenRead(file), CompressionMode.Decompress);
        int count = 0;
        while (count < roles.Length)
        {
            int bytes = stream.Read(roles, count, roles.Length - count);
            if (bytes == 0) throw new InvalidDataException($"部件图层不完整 {file}");
            count += bytes;
        }
    }

    /// <summary>带笔画坐标的像素归属于同一块书写面。</summary>
    private static int Part(byte role) => role >= 16 ? 6 : role;

    /// <summary>取当前方向的可见部件。只在点选时拷贝。</summary>
    internal void Pick(FormObservation view, Vector2 point, int frame)
    {
        int origin = (3 - frame / 8) * Size * Width + frame % 8 * Size;
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++) view.Owners[y * Size + x] = Part(roles[origin + y * Width + x]);
        view.Pick(point);
    }

    /// <summary>同一份材质选择作用于小图、地图和详情。只在构造改变时计算。</summary>
    internal void Paint(Color32[] pixels, Color32[] ramp, bool[,] strokes, int selected = 0, int small = -1, int colorPart = 2)
    {
        int width = small < 0 ? Width : 32;
        int start = small < 0 ? 0 : Height * Width + small * 32;
        for (int i = 0; i < pixels.Length; i++)
        {
            if (pixels[i].a == 0) continue;
            int pos = small < 0 ? i : start + i / width * Width + i % width;
            byte role = roles[pos];
            if (role == 0) continue;
            var original = pixels[i];
            if (role == colorPart && ramp != null)
            {
                int value = (original.r * 2 + original.g * 3 + original.b) / 6;
                pixels[i] = Color32.Lerp(original, ramp[value * (ramp.Length - 1) / 255], .63f);
            }
            if (role >= 16 && strokes != null)
            {
                int cell = role - 16;
                pixels[i] = strokes[cell % 10, cell / 10]
                    ? new Color32(255, 223, 133, 255) : Color32.Lerp(original, new Color32(122, 29, 36, 255), .93f);
            }
            if (selected > 0 && Part(role) == selected && pos >= Width && pos < roles.Length - Width &&
                (Part(roles[pos - 1]) != selected || Part(roles[pos + 1]) != selected ||
                 Part(roles[pos - Width]) != selected || Part(roles[pos + Width]) != selected))
                pixels[i] = new Color32(255, 223, 117, 255);
        }
    }
}
