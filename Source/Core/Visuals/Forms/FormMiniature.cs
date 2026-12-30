using System;
using System.Collections.Generic;
using System.Threading;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Core.Visuals.Forms;

/// <summary>为小件模型保留有限个观察角度。各世界共用只读的像素，不保留人物、相机和时钟。</summary>
internal sealed class FormMiniature
{
    /// <summary>正面宽三十二格，两侧留出转动余量。每格取四个深度样本。</summary>
    internal const int Width = 32, Size = 48;
    /// <summary>取样边长和单侧角度档数。</summary>
    private const int Side = Size * 2, Steps = 16;

    /// <summary>只在对应器物入镜后构造一次局部面，转动时不再解析模型。</summary>
    private readonly Lazy<List<(Vector3[] points, Rgba32 color)>> parts;
    /// <summary>围绕正面左右各十六档。每档只留最终画格。</summary>
    private readonly PixelImage[] views = new PixelImage[2 * Steps + 1];
    /// <summary>俯视角、左右摆幅及常态偏角，单位为度。</summary>
    private readonly float pitch, arc, bearing;

    /// <summary>模型正面朝向正 Z，左上方受光。构造函数不接触场景。</summary>
    internal FormMiniature(Action<List<(Vector3[] points, Rgba32 color)>> build, float pitch, float arc, float bearing)
    {
        this.pitch = pitch;
        this.arc = arc;
        this.bearing = bearing;
        parts = new(() =>
        {
            var faces = new List<(Vector3[], Rgba32)>();
            build(faces);
            return faces;
        });
    }

    /// <summary>按摆动进度取图。首次相遇的并行请求只生成一份。</summary>
    internal PixelImage View(float sway)
    {
        int step = RoundToInt(Clamp(sway, -1, 1) * Steps);
        ref PixelImage slot = ref views[step + Steps];
        var image = Volatile.Read(ref slot);
        if (image != null) return image;
        lock (views)
        {
            if (slot == null) Volatile.Write(ref slot, Render(bearing + arc * step / Steps));
            return slot;
        }
    }

    /// <summary>每条绘制线程只借用一套深度和色样，输出与暂存区没有引用关系。</summary>
    [ThreadStatic] private static float[] depth;
    /// <summary>色样只在对应位置通过深度检查时读取。</summary>
    [ThreadStatic] private static Rgba32[] colors;

    /// <summary>先绕竖轴转向，再俯看。复用法宝的逐面遮挡，最后按深度差勾暗边。</summary>
    private PixelImage Render(float yaw)
    {
        depth ??= new float[Side * Side];
        colors ??= new Rgba32[Side * Side];
        Array.Clear(depth, 0, depth.Length);
        float ca = Cos(yaw * Deg2Rad), sa = Sin(yaw * Deg2Rad);
        float cb = Cos(pitch * Deg2Rad), sb = Sin(pitch * Deg2Rad);
        Vector3 Project(Vector3 p)
        {
            float x = p.x * ca + p.z * sa, z = p.z * ca - p.x * sa;
            return new Vector3(2 * x + Size - .5f, 2 * (p.y * cb - z * sb) + Size - .5f,
                2 * (p.y * sb + z * cb) + Side);
        }

        foreach (var (points, color) in parts.Value)
        {
            Vector3 a = Project(points[0]), b = Project(points[1]);
            for (int i = 2; i < points.Length; i++)
            {
                Vector3 c = Project(points[i]);
                var raster = new FormRaster(a, b, c, Side, depth);
                if (raster.Next())
                {
                    Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                    var shade = Light(color, n.z < 0 ? -n : n);
                    do colors[raster.Index] = shade;
                    while (raster.Next());
                }
                b = c;
            }
        }

        var output = new Rgba32[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int k = 2 * (y * Side + x);
                int r = 0, g = 0, b = 0, count = 0;
                for (int sample = 0; sample < 4; sample++)
                {
                    int j = k + (sample & 1) + (sample >> 1) * Side;
                    float z = depth[j];
                    float near = Max(Max(j % Side != 0 ? depth[j - 1] : 0, (j + 1) % Side != 0 ? depth[j + 1] : 0),
                        Max(j >= Side ? depth[j - Side] : 0, j + Side < depth.Length ? depth[j + Side] : 0));
                    if (z == 0 && near == 0) continue;
                    var c = z == 0 ? outline : near - z > 4 ? Rgba32.Mix(colors[j], outline, .53f) : colors[j];
                    r += c.R;
                    g += c.G;
                    b += c.B;
                    count++;
                }
                if (count > 0) output[y * Size + x] = new Rgba32((byte)(r / count), (byte)(g / count),
                    (byte)(b / count), (byte)Min(255, count * 92));
            }
        return new PixelImage(Size, Size, output);
    }

    /// <summary>冷色暗部与暖色反光。</summary>
    private static readonly Rgba32 outline = new(31, 20, 40), sun = new(255, 251, 205);

    /// <summary>依面朝向保留明暗分界，朝向半角的窄面取高光。</summary>
    private static Rgba32 Light(Rgba32 baseColor, Vector3 n)
    {
        float diffuse = -.57f * n.x + .72f * n.y + .39f * n.z;
        float glint = -.34f * n.x + .43f * n.y + .835f * n.z;
        float light = Round(Clamp01(.33f + diffuse * .79f) * 6) / 6;
        var tone = Rgba32.Mix(outline, baseColor, .33f + .67f * light);
        return Rgba32.Mix(tone, sun, .18f * Max(0, diffuse) + .69f * Clamp01((glint - .925f) * 14));
    }
}
