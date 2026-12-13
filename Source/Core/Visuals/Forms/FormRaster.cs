using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Core.Visuals.Forms;

/// <summary>扫描投影后的三角形。保留原版图集的整数采样与法宝像素中心的半格采样。</summary>
internal struct FormRaster
{
    /// <summary>屏幕坐标与局部两边。</summary>
    private readonly Vector3 a, b, c, ab, ac;
    /// <summary>方形画幅与扫描范围。</summary>
    private readonly int size, left, right, top;
    /// <summary>有向面积和采样位置。</summary>
    private readonly float area, offset, epsilon;
    /// <summary>本张图的深度和可选的同深度排序。</summary>
    private readonly float[] depths;
    private readonly int[] orders;
    private readonly int order;
    private int x, y;
    /// <summary>当前通过遮挡检查的像素及其三个插值权重。</summary>
    internal int Index;
    internal float A, B, C;

    /// <summary>装配面指定绘制顺序。连续曲面采用顶点所在的整数像素为中心。</summary>
    internal FormRaster(Vector3 a, Vector3 b, Vector3 c, int size, float[] depths, int[] orders = null, int order = 0)
    {
        this.a = a;
        this.b = b;
        this.c = c;
        this.size = size;
        this.depths = depths;
        this.orders = orders;
        this.order = order;
        ab = b - a;
        ac = c - a;
        offset = orders == null ? 0 : .5f;
        epsilon = orders == null ? .00001f : .000001f;
        area = ab.x * ac.y - ab.y * ac.x;
        left = Max(0, CeilToInt(Min(a.x, Min(b.x, c.x)) - offset));
        right = Min(size - 1, FloorToInt(Max(a.x, Max(b.x, c.x)) - offset));
        top = Min(size - 1, FloorToInt(Max(a.y, Max(b.y, c.y)) - offset));
        y = Max(0, CeilToInt(Min(a.y, Min(b.y, c.y)) - offset));
        x = left - 1;
        if (right < left || Abs(area) < (orders == null ? .00001f : 1e-7f)) y = top + 1;
    }

    /// <summary>在重合边保留原先各自的舍入约定，避免晶尖、剑刃产生跳点。</summary>
    internal bool Next()
    {
        while (y <= top)
        {
            if (++x > right)
            {
                x = left;
                if (++y > top) break;
            }
            float px = x + offset, py = y + offset;
            C = (ab.x * (py - a.y) - ab.y * (px - a.x)) / area;
            B = orders == null ? ((px - a.x) * ac.y - (py - a.y) * ac.x) / area :
                ((a.x - c.x) * (py - c.y) - (a.y - c.y) * (px - c.x)) / area;
            A = orders == null ? 1 - B - C :
                ((c.x - b.x) * (py - b.y) - (c.y - b.y) * (px - b.x)) / area;
            if (A < -epsilon || B < -epsilon || C < -epsilon) continue;
            Index = y * size + x;
            float z = orders == null ? a.z + B * ab.z + C * ac.z : a.z * A + b.z * B + c.z * C;
            if (orders == null)
            {
                if (z < depths[Index]) continue;
            }
            else
            {
                float distance = z - depths[Index];
                if (distance < -1e-7f || distance <= 1e-7f && (order < orders[Index] ||
                    order == orders[Index] && distance <= 0)) continue;
                orders[Index] = order;
            }
            depths[Index] = z;
            return true;
        }
        return false;
    }
}
