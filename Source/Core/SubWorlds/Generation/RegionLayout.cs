using System;
using System.IO;
using UnityEngine;
using Random = System.Random;

namespace Cultiway.Core.SubWorlds.Generation;

/// <summary>已选定的局部区域。编号从一开始，零是中心，连接只指向已经放好的区域。</summary>
internal sealed class RegionPart
{
    /// <summary>局部坐标和半径，以地点半径为单位。</summary>
    public float X, Y, Radius;
    /// <summary>区域材料、连接目标和独立的构造种子。</summary>
    public int Surface, Parent, Seed;
    /// <summary>当地取材对象的实际构造编码。</summary>
    public int Form;
    /// <summary>头一次装配时确认的当地实体种类。</summary>
    public string Deposit;
    /// <summary>只在采样时展开位置。</summary>
    internal Vector2 Position => new(X, Y);
}

/// <summary>可重放的空间构造。只持有数值，格网、实体及资源消耗各归所在世界。</summary>
internal sealed partial class RegionLayout
{
    /// <summary>按稳定的局部编号保存。</summary>
    public RegionPart[] Parts;
    /// <summary>初版档案没有分层构造，继续沿用原地表。</summary>
    public RegionComposition Composition;
    /// <summary>核心半径、主地方向和入口角度。</summary>
    public float Core, Heading, Entry;
    /// <summary>闭合末端、是否有遗存以及是否参与演化。</summary>
    public bool Loop, Relic, Evolving;
    /// <summary>外部半径、内景尺寸和门侧附属部件的材质。</summary>
    public int Radius, Size, Trim;

    /// <summary>每个用途按独立种子抽取，避免植被变化挪动通路。</summary>
    internal static int Fork(int seed, int branch)
    {
        unchecked
        {
            uint hash = (uint)seed ^ ((uint)branch * 0x9e3779b9u);
            hash = (hash ^ (hash >> 16)) * 0x7feb352du;
            hash = (hash ^ (hash >> 15)) * 0x846ca68bu;
            return (int)((hash ^ hash >> 16) & int.MaxValue);
        }
    }

    /// <summary>在主方向两侧排布分区，先约束间隙，再按距离决定支路，最后确定入口。</summary>
    internal static RegionLayout Plan(int seed, int primary, float[] affinities, float flow, int complexity,
        int size, bool evolving)
    {
        var random = new Random(Fork(seed, 1));
        // 大格网外围有更多落脚空间，扩展分区数量时沿用原有的轮廓半径和支路规则。
        int extra = Math.Min(complexity, Math.Max(0, (size - 80) / 8));
        int count = random.Next(3, 6 + extra) + complexity;
        float step = 2f * Mathf.PI / count;
        float heading = flow + (float)random.NextDouble() * step;
        int pattern = random.Next(3);
        var layout = new RegionLayout
        {
            Parts = new RegionPart[count], Core = .38f + (float)random.NextDouble() * .15f,
            Heading = heading, Entry = heading + (random.Next(count) + .5f) * step,
            Loop = pattern == 2, Relic = random.Next(3) == 0, Radius = random.Next(16, 21) + complexity,
            Size = size, Evolving = evolving, Trim = primary
        };
        int start = random.Next(count);
        int extras = complexity == 0 ? 0 : random.Next(1, Math.Min(count / 2, complexity + 1) + 1);
        for (int i = 0; i < count; i++)
        {
            int localSeed = Fork(seed, 100 + i);
            var local = new Random(localSeed);
            float angle = heading + step * (i + ((float)local.NextDouble() - .5f) * .29f);
            float distance = .54f + (float)local.NextDouble() * .22f;
            int surface = primary;
            if ((i - start + count) % count < extras)
            {
                double best = 0;
                for (int k = 0; k < affinities.Length; k++)
                {
                    if (k == primary || affinities[k] <= 0) continue;
                    double score = Math.Pow(local.NextDouble(), 1d / affinities[k]);
                    if (score <= best) continue;
                    best = score;
                    surface = k;
                }
                layout.Trim = surface;
            }
            layout.Parts[i] = new RegionPart
            {
                X = distance * (float)Math.Cos(angle), Y = distance * (float)Math.Sin(angle),
                Radius = Math.Min(.98f - distance, .15f + (float)local.NextDouble() * .105f),
                Parent = i > 0 && (pattern == 2 || pattern == 1 && i % 3 != 0) ? i : 0,
                Seed = localSeed, Surface = surface
            };
        }
        layout.Arrange(seed);
        layout.Validate(affinities.Length);
        return layout;
    }

    /// <summary>并行展开独立的曲线路段。主线程按编号顺序把各段转成地块。</summary>
    internal int[][] Paths(int entry)
    {
        int center = Size / 2, scale = center - 4;
        var result = new int[1 + Parts.Length + (Loop ? 1 : 0)][];
        System.Threading.Tasks.Parallel.For(0, result.Length, index =>
        {
            int to = index > Parts.Length ? 1 : index;
            int from = index > Parts.Length ? Parts.Length : to == 0 ? 0 : Parts[to - 1].Parent;
            float x = from == 0 ? center : center + Parts[from - 1].X * scale;
            float y = from == 0 ? center : center + Parts[from - 1].Y * scale;
            float dx = (to == 0 ? entry % Size : center + Parts[to - 1].X * scale) - x;
            float dy = (to == 0 ? entry / Size : center + Parts[to - 1].Y * scale) - y;
            float bend = to == 0 ? .1f : (Parts[to - 1].Seed % 13 - 6) * .025f;
            var tiles = new System.Collections.Generic.HashSet<int>();
            for (int step = 0; step <= Size; step++)
            {
                float t = step / (float)Size;
                float curve = (float)Math.Sin(t * Math.PI) * bend;
                int px = (int)Math.Round(x + dx * t - dy * curve);
                int py = (int)Math.Round(y + dy * t + dx * curve);
                int width = step < 6 || step > Size - 6 ? 2 : 1;
                for (int j = -width; j <= width; j++)
                for (int i = -width; i <= width; i++)
                    if ((uint)(px + i) < Size && (uint)(py + j) < Size) tiles.Add(px + i + (py + j) * Size);
            }
            var path = new int[tiles.Count];
            tiles.CopyTo(path);
            result[index] = path;
        });
        return result;
    }

    /// <summary>拒绝越界、无效或循环的父链。额外的环路独立保存。</summary>
    internal void Validate(int surfaces)
    {
        if ((uint)Pattern > (uint)RegionPattern.Nested || Parts == null || Parts.Length < 2 || Parts.Length > 16 || Radius < 8 || Radius > 48 ||
            Size < 64 || Size > 128 || (uint)Trim >= surfaces || !(Core > 0 && Core < 1) ||
            !(Math.Abs(Heading) < 20 && Math.Abs(Entry) < 30)) throw new InvalidDataException("地点尺寸或入口无效");
        Composition?.Validate(Parts.Length);
        for (int i = 0; i < Parts.Length; i++)
        {
            var p = Parts[i];
            if (p == null || (uint)p.Parent > i || (uint)p.Surface >= surfaces ||
                !(p.Radius > 0 && p.Position.magnitude + p.Radius <= 1f))
                throw new InvalidDataException("分区位置、连接或材质无效");
        }
    }
}
