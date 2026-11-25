using System;
using System.Collections.Generic;
using PixelFx;
using Point = System.Numerics.Vector3;
using PixelPoint = System.Numerics.Vector2;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>从同一套算法目录创作、试画和显示已学新术。</summary>
internal static class PixelFxCreationDraw
{
    /// <summary>同一画格在世界里共用像素图，换世界清空缓存。</summary>
    private static readonly Dictionary<(string, uint, int), PixelImage> Images = new();

    /// <summary>记录绘制失败的定义，保留原来的视觉回退。</summary>
    private static readonly HashSet<string> Failed = new();

    /// <summary>默认主体和细节分开登记，供创法时交叉组合。</summary>
    internal static void Init(PixelComposition compositions)
    {
        compositions.Register("cultiway.facet.v1", new PixelAlgorithm(PixelAlgorithmRole.Body, Facet));
        compositions.Register("cultiway.cloven.v1", new PixelAlgorithm(PixelAlgorithmRole.Body, Cloven));
        compositions.Register("cultiway.vein.v1", new PixelAlgorithm(PixelAlgorithmRole.Detail, Vein));
        compositions.Register("cultiway.grain.v1", new PixelAlgorithm(PixelAlgorithmRole.Detail, Grain));
    }

    /// <summary>基于实际位置、朝向和成形尺度摆这份画法。</summary>
    internal static bool Draw(PixelComposition compositions, string id, double age, in EffectPose pose, List<PixelDraw> output)
    {
        if (!PixelComposition.IsDefinition(id) || Failed.Contains(id)) return false;
        int phase = (int)(Math.Max(0d, age) * 10d) % 6;
        var key = (id, pose.Tint.Packed, phase);
        if (!Images.TryGetValue(key, out var image))
        {
            try { image = compositions.Paint(id, pose.Tint, phase); }
            catch (Exception error)
            {
                Failed.Add(id);
                UnityEngine.Debug.LogError($"PixelFX 创作画法 {id} 执行失败\n{error}");
                return false;
            }
            if (image == null) return false;
            if (Images.Count >= 1024) Images.Clear();
            Images.Add(key, image);
        }

        Point direction = pose.Forward;
        Point across = new(-direction.Y, direction.X, 0);
        float width = Math.Max(.12f, pose.Size.X), length = Math.Max(.2f, pose.Size.Y);
        output.Add(new PixelDraw(image, pose.Center, across * width, direction * length, PixelPlacement.Oriented,
            new Rgba32(255, 255, 255), relativeHeight: pose.RelativeHeight));
        return true;
    }

    /// <summary>换世界后下一次绘制按保存的定义重建。</summary>
    internal static void Clear()
    {
        Images.Clear();
        Failed.Clear();
    }

    /// <summary>实心晶体的转折来自种子，亮面与暗面有共同边。</summary>
    private static void Facet(PixelSurface canvas, PixelAlgorithmInput input)
    {
        float side = 3f + PixelMotion.Noise(input.Seed, 11) * 6f;
        float tip = 22f + PixelMotion.Noise(input.Seed, 12) * 8f;
        PixelPoint heel = new(16, 2), left = new(side, 11), head = new(17, tip), edge = new(31 - side, 18);
        canvas.Polygon(Rgba32.Mix(input.Tint, new Rgba32(12, 18, 27), .56f), heel, left, head, edge);
        canvas.Polygon(input.Tint, left, new PixelPoint(16, 7), head, new PixelPoint(15, 23));
        canvas.Polygon(Rgba32.Mix(input.Tint, new Rgba32(255, 255, 244), .55f), left, new PixelPoint(15, 23), head);
    }

    /// <summary>双瓣中间留暗隙，两个指向相邻的实体轮廓保留分量。</summary>
    private static void Cloven(PixelSurface canvas, PixelAlgorithmInput input)
    {
        float split = 4f + PixelMotion.Noise(input.Seed, 23) * 5f;
        canvas.Polygon(Rgba32.Mix(input.Tint, new Rgba32(15, 20, 28), .44f),
            new PixelPoint(10, 2), new PixelPoint(split, 11), new PixelPoint(9, 25), new PixelPoint(15, 17), new PixelPoint(15, 6));
        canvas.Polygon(input.Tint, new PixelPoint(17, 5), new PixelPoint(18, 21), new PixelPoint(21, 31),
            new PixelPoint(30 - split, 16), new PixelPoint(26, 8));
        canvas.Polygon(Rgba32.Mix(input.Tint, new Rgba32(255, 253, 230), .52f),
            new PixelPoint(18, 21), new PixelPoint(21, 31), new PixelPoint(23, 18));
    }

    /// <summary>沿主体已画区域推出一拍亮脉。</summary>
    private static void Vein(PixelSurface canvas, PixelAlgorithmInput input)
    {
        var light = new Rgba32(255, 250, 225);
        for (int y = 6; y < 27; y++)
        {
            int x = 10 + y / 3;
            var under = canvas.Get(x, y);
            if (under.A == 0) continue;
            float highlight = Math.Max(.15f, 1f - Math.Abs(y - input.Phase * 4) / 9f);
            canvas.Set(x, y, Rgba32.Mix(under, light, highlight * .8f));
        }
    }

    /// <summary>在实体内部留下错时流动的明暗结晶。</summary>
    private static void Grain(PixelSurface canvas, PixelAlgorithmInput input)
    {
        var glint = new Rgba32(239, 255, 255);
        for (int i = 0; i < 52; i++)
        {
            int x = 4 + (int)(PixelMotion.Noise(input.Seed, i * 2) * 23);
            int y = 3 + ((int)(PixelMotion.Noise(input.Seed, i * 2 + 1) * 24) + input.Phase) % 24;
            var under = canvas.Get(x, y);
            if (under.A != 0) canvas.Set(x, y, Rgba32.Mix(under, glint, .42f));
        }
    }
}
