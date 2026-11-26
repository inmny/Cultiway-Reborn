using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat;

/// <summary>只在有效格子上画余火或贴地放电，保留原版地块的纹理。</summary>
internal sealed class GroundHazardDrawing : IDisposable
{
    /// <summary>同一画布内统一像素密度，格子边缘与地图对齐。</summary>
    private const int Density = 12;
    private readonly PixelWorldCanvas canvas;
    private readonly CombatGroundHazard request;
    private readonly int width, height;
    private readonly Vector2[,] nodes;
    /// <summary>每次放电从接触格分叉，方向顺序用于记录一格的四条相邻边。</summary>
    private readonly Vector2Int root;
    private static readonly Vector2Int[] Directions = [Vector2Int.left, Vector2Int.right, Vector2Int.down, Vector2Int.up];

    /// <summary>提前确定贴地放电的节点，分支随放电而闪烁。</summary>
    internal GroundHazardDrawing(Transform parent, CombatGroundHazard request, int x, int y, int width, int height)
    {
        this.request = request;
        this.width = width;
        this.height = height;
        canvas = new PixelWorldCanvas(parent, "地面 · " + request.Affix.Label, RenderSortingLayerNames.Objects_4, -102,
            width * Density, height * Density, Density);
        canvas.Place(new Vector2(x + width * .5f, y + height * .5f), false);
        if (request.Affix.Fire) return;
        root = new Vector2Int(Mathf.FloorToInt(request.Centre.x) - x, Mathf.FloorToInt(request.Centre.y) - y);
        nodes = new Vector2[width, height];
        for (int j = 0; j < height; j++)
        for (int i = 0; i < width; i++)
        {
            int seed = Seed(i, j);
            nodes[i, j] = new Vector2(i + .23f + .54f * Noise(seed, 0), j + .23f + .54f * Noise(seed, 1));
        }
    }

    /// <summary>先铺材质与余辉，再按实际时钟重画火舌或短弧。</summary>
    internal void Draw(bool[] cells, float age, float pulse)
    {
        canvas.Clear();
        float opacity = Mathf.Clamp01(age / .15f) * Mathf.Clamp01((request.Affix.Duration - age) / .48f);
        float flash = pulse < 0f ? 0f : Mathf.Clamp01(1f - (age - pulse) / .29f);
        int beat = Mathf.RoundToInt(pulse * 60f);
        int stride = width * Density;
        for (int j = 0; j < height; j++)
        for (int i = 0; i < width; i++)
        {
            if (!Contains(cells, i, j)) continue;
            int seed = Seed(i, j);
            int links = request.Affix.Fire ? 0 : Connections(cells, new Vector2Int(i, j), beat);
            for (int row = 0; row < Density; row++)
            for (int col = 0; col < Density; col++)
            {
                int px = i * Density + col, py = j * Density + row;
                float u = (col + .5f) / Density, v = (row + .5f) / Density;
                float grain = Noise(request.Seed, px + py * stride);
                float edge = Edge(cells, i, j, u, v);
                Rgba32 shade = request.Affix.Fire
                    ? Fire(seed, u, v, grain, edge, age, flash, opacity)
                    : Electric(links, i, j, new Vector2(i + u, j + v), grain, edge, age, flash, opacity);
                canvas.Pixels[py * stride + px] = shade.Packed;
            }
        }
        canvas.Publish();
    }

    /// <summary>焦色压在地表，火光聚在低矮火舌和不同时起落的炽粒上。</summary>
    private static Rgba32 Fire(int seed, float u, float v, float grain, float edge, float age, float flash, float opacity)
    {
        float heat = 0f, bed = 0f;
        for (int i = 0; i < 3; i++)
        {
            int salt = 8 * i;
            float life = (age * (.95f + Noise(seed, salt) * 1.35f) + Noise(seed, salt + 1)) % 1f;
            float rootX = .18f + .64f * Noise(seed, salt + 2);
            float rootY = .12f + .35f * Noise(seed, salt + 3);
            float rise = v - rootY;
            float offset = u - rootX;
            bed = Mathf.Max(bed, Mathf.Clamp01(1f - 7.8f * offset * offset - 34f * rise * rise));
            float tall = Mathf.Min(.97f - rootY, (.26f + .49f * Noise(seed, salt + 4)) * (.42f + .58f * Mathf.Sin(life * Mathf.PI)));
            if (rise < -.06f || rise > tall) continue;
            float t = Mathf.Clamp01(rise / tall);
            float bend = (.20f + .32f * Noise(seed, salt + 5)) * t * t + Mathf.Sin(t * 5f + life * 7f) * .08f * t;
            float half = (.125f + .12f * Noise(seed, salt + 6)) * (1f - .86f * t);
            float core = 1f - Mathf.Abs(u - rootX - bend) / half;
            heat = Mathf.Max(heat, Mathf.Clamp01((core + grain * .21f) * (1.51f - .65f * t)));
        }

        float pit = .5f + .5f * Mathf.Sin((u * 4.2f + v * 5.7f) + Noise(seed, 37) * 7f);
        var ash = new Rgba32((byte)(41 + pit * 38), (byte)(19 + grain * 15), 16);
        var coal = new Rgba32(235, 69, 20);
        var flame = new Rgba32(255, 222, 155);
        float ember = grain > .91f && Mathf.Sin(age * 13f + grain * 97f + seed % 389) > .1f ? .19f : 0f;
        float glow = Mathf.Clamp01(heat * (1f + .23f * flash) + ember);
        Rgba32 color = Rgba32.Mix(ash, coal, Mathf.Clamp01(bed * .31f + glow * 2.3f));
        if (glow > .46f) color = Rgba32.Mix(color, flame, Mathf.InverseLerp(.46f, 1f, glow));
        float alpha = (36f + pit * 24f + bed * 35f + glow * 195f) * Mathf.Lerp(.37f + .63f * edge, 1f, glow) * opacity;
        return color.WithAlpha((byte)Mathf.Min(255f, alpha));
    }

    /// <summary>贴在地上的银蓝余辉在每次结算时集中成断续的分叉电弧。</summary>
    private Rgba32 Electric(int links, int i, int j, Vector2 at, float grain, float edge, float age, float flash, float opacity)
    {
        int seed = Seed(i, j);
        Vector2 node = nodes[i, j];
        Vector2 fork = node + new Vector2(Noise(seed, 5) - .5f, Noise(seed, 6) - .5f) * .57f;
        int spark = Mathf.FloorToInt(age * 17f);
        float arc = Segment(at, node, fork, Noise(seed, spark + 13), flash);
        if ((links & 1) != 0) arc = Mathf.Max(arc, Arc(at, nodes[i - 1, j], node, Seed(i - 1, j), spark, flash));
        if ((links & 2) != 0) arc = Mathf.Max(arc, Arc(at, node, nodes[i + 1, j], seed, spark, flash));
        if ((links & 4) != 0) arc = Mathf.Max(arc, Arc(at, nodes[i, j - 1], node, Seed(i, j - 1) + 67, spark, flash));
        if ((links & 8) != 0) arc = Mathf.Max(arc, Arc(at, node, nodes[i, j + 1], seed + 67, spark, flash));

        float haze = .5f + .5f * Mathf.Sin(at.x * 7f + at.y * 4f + grain * .6f - age * 3f);
        var shade = Rgba32.Mix(new Rgba32(28, 27, 67), new Rgba32(69, 86, 139), haze);
        float core = Mathf.Clamp01(arc * (1.15f + .60f * flash));
        var sparkColor = Rgba32.Mix(new Rgba32(114, 149, 222), new Rgba32(228, 245, 255), Mathf.Clamp01(flash * core * 1.5f));
        var color = Rgba32.Mix(shade, sparkColor, core);
        float alpha = ((42f + 39f * haze) * (.38f + .62f * edge) + core * (81f + flash * 122f)) * opacity;
        return color.WithAlpha((byte)Mathf.Min(255f, alpha));
    }

    /// <summary>每一格最多沿一个方向向接触格靠拢，避免相邻格连成一圈。</summary>
    private int Connections(bool[] cells, Vector2Int cell, int beat)
    {
        Vector2Int parent = Inward(cells, cell, beat);
        int mask = 0;
        for (int i = 0; i < Directions.Length; i++)
        {
            Vector2Int neighbour = cell + Directions[i];
            if (neighbour == parent || Contains(cells, neighbour.x, neighbour.y) && Inward(cells, neighbour, beat) == cell)
                mask |= 1 << i;
        }
        return mask;
    }

    /// <summary>有多个向心方向时，同一拍内稳定选一路，下拍可以走另一边。</summary>
    private Vector2Int Inward(bool[] cells, Vector2Int cell, int beat)
    {
        int dx = Math.Sign(root.x - cell.x), dy = Math.Sign(root.y - cell.y);
        bool horizontal = dx != 0 && Contains(cells, cell.x + dx, cell.y);
        bool vertical = dy != 0 && Contains(cells, cell.x, cell.y + dy);
        if (horizontal && (!vertical || Noise(Seed(cell.x, cell.y), beat + 541) < .5f))
            return new Vector2Int(cell.x + dx, cell.y);
        return vertical ? new Vector2Int(cell.x, cell.y + dy) : cell;
    }

    /// <summary>相邻格共用连接点，弧身用不规则折点保留移动方向。</summary>
    private static float Arc(Vector2 at, Vector2 from, Vector2 to, int seed, int spark, float flash)
    {
        Vector2 side = new(to.y - from.y, from.x - to.x);
        Vector2 elbow = Vector2.Lerp(from, to, .35f + .29f * Noise(seed, 3)) + side * ((Noise(seed, spark + 7) - .5f) * .53f);
        float strength = Noise(seed, spark + 101);
        return Mathf.Max(Segment(at, from, elbow, strength, flash), Segment(at, elbow, to, strength, flash));
    }

    /// <summary>计算当前像素到局部电弧的距离与亮度。</summary>
    private static float Segment(Vector2 at, Vector2 from, Vector2 to, float strength, float flash)
    {
        Vector2 segment = to - from;
        float t = Mathf.Clamp01(Vector2.Dot(at - from, segment) / Mathf.Max(.0001f, segment.sqrMagnitude));
        float distance = (at - from - t * segment).sqrMagnitude;
        return Mathf.Clamp01(1f - distance / (.004f + .010f * flash)) * (.19f + .48f * strength + .45f * flash);
    }

    /// <summary>只沿真正的区域边缘减淡，内部格子之间连续。</summary>
    private float Edge(bool[] cells, int i, int j, float u, float v)
    {
        float edge = 1f;
        if (!Contains(cells, i - 1, j)) edge = Mathf.Min(edge, u);
        if (!Contains(cells, i + 1, j)) edge = Mathf.Min(edge, 1f - u);
        if (!Contains(cells, i, j - 1)) edge = Mathf.Min(edge, v);
        if (!Contains(cells, i, j + 1)) edge = Mathf.Min(edge, 1f - v);
        return Mathf.Clamp01(edge * 3.7f);
    }

    /// <summary>读取和结算共用的已确认地格。</summary>
    private bool Contains(bool[] cells, int i, int j) => i >= 0 && i < width && j >= 0 && j < height && cells[j * width + i];

    /// <summary>各格各自取种子，关联的放电共用同一连接种子。</summary>
    private int Seed(int i, int j) => unchecked(request.Seed * 113 + 317 * i + 1793 * j);

    /// <summary>取得可重现的像素与运动细节。</summary>
    private static float Noise(int seed, int index) => PixelMotion.Noise(seed, index);

    /// <summary>到期时同时回收绘制对象与图片。</summary>
    public void Dispose() => canvas.Dispose();
}
