using System;
using System.IO;
using UnityEngine;
using Random = System.Random;

namespace Cultiway.Core.SubWorlds.Generation;

/// <summary>局部高度场的构造方式，材料和通行由消费方确定。</summary>
internal enum ReliefForm { Mesa, Hollow, Rim, Arch, Spine, Gorge, Fork, Columns, Vault, Causeway, Skerries, Cluster }
/// <summary>地貌承载方式。</summary>
internal enum RegionSpace { Land, Floating, Cavern, Submerged, Living, Rift }
/// <summary>地域能量节点提供的主要作用。</summary>
internal enum RegionSource { Spring, Furnace, Heart, Crystal, Frost, Storm, Wind, Passage, Blight, Relic }
/// <summary>门的通行结构。</summary>
internal enum Aperture { Cave, Well, Crack, Landing, Pool, Roots, Portal, Bridge }

/// <summary>附着于一片地貌的局部结构及其长期状态。</summary>
internal sealed class RegionFeature
{
    /// <summary>生成后固定的形状、材质与朝向。</summary>
    public ReliefForm Shape;
    public float Angle, Aspect;
    /// <summary>直接供养或借用的核心编号。</summary>
    public int Source;
    /// <summary>已付供养后的当地生机和当前覆盖阶段。</summary>
    public float Life = 1;
    public int Stage;

    /// <summary>归一化坐标中以一为边界，负数代表挖去的内部。</summary>
    internal float Distance(float dx, float dy, float noise)
    {
        float c = Mathf.Cos(Angle), s = Mathf.Sin(Angle);
        float x = dx * c + dy * s, y = (dy * c - dx * s) * Aspect;
        float r = Mathf.Sqrt(x * x + y * y);
        float a = Mathf.Atan2(y, x);
        float line = Mathf.Abs(y + .19f * Mathf.Sin(x * 4));
        float stones = Mathf.Sqrt(Mathf.Pow(x - .54f * Mathf.Round(x / .54f), 2) +
            Mathf.Pow(y - .50f * Mathf.Round(y / .50f), 2));
        return .23f * noise + Shape switch
        {
            ReliefForm.Hollow => (r - .43f) * 1.7f,
            ReliefForm.Rim => Mathf.Abs(r - .69f) * 3.1f,
            ReliefForm.Arch => Mathf.Max(Mathf.Abs(r - .7f) * 3, x * 2),
            ReliefForm.Spine => Mathf.Max(Mathf.Abs(x) * .75f, line * 2.1f),
            ReliefForm.Gorge => Mathf.Max(line * 1.75f, Mathf.Abs(x)) - .36f,
            ReliefForm.Fork => r * (.94f + .42f * Mathf.Sin(5 * a + r * 3)),
            ReliefForm.Columns => Mathf.Max(r, stones * 4.1f),
            ReliefForm.Vault => Mathf.Max(r, .58f - y) - .25f,
            ReliefForm.Causeway => Mathf.Max(Mathf.Abs(x) * .72f, Mathf.Abs(y) * 3.3f),
            ReliefForm.Skerries => Mathf.Max(r, stones * (4.7f + Mathf.Sin(3 * a))),
            ReliefForm.Cluster => r + .26f * Mathf.Cos(6 * a + 2 * r),
            _ => Mathf.Pow(Mathf.Pow(x, 4) + Mathf.Pow(y, 4), .25f)
        };
    }
}

/// <summary>核心的位置用分区下标保存。同一节点可以维持多个区域。</summary>
internal sealed class RegionNode
{
    public RegionSource Kind;
    public int Part;
    public float Integrity = 1;
    /// <summary>被取走的实物需要重新安装。</summary>
    public bool Removed;
}

/// <summary>各空间共用的确定性构造。所有可变值归本图所有，子层使用自己的构造。</summary>
internal sealed class RegionComposition
{
    public RegionSpace Space;
    public RegionFeature[] Features;
    public RegionNode[] Nodes;
    public Aperture Opening;
    public int Foundation, Support, Crown, Medium;
    public int Outline, Depth;
    public float Moisture, Purity, Exposure;

    /// <summary>各组随机数按用途拆分。只读入地形、气候和元素快照，允许在工作线程计算。</summary>
    internal static RegionComposition Plan(RegionLayout layout, int seed, int outline, float water,
        float purity, float exposure, int depth)
    {
        var shape = new Random(RegionLayout.Fork(seed, 300));
        var gate = new Random(RegionLayout.Fork(seed, 301));
        var source = new Random(RegionLayout.Fork(seed, 302));
        int n = layout.Parts.Length;
        int count = source.Next(2, Math.Min(n, 4) + 1);
        var plan = new RegionComposition
        {
            Space = (RegionSpace)shape.Next(6), Outline = outline, Depth = depth,
            Features = new RegionFeature[n], Nodes = new RegionNode[count],
            Opening = (Aperture)gate.Next(8), Foundation = gate.Next(5), Support = gate.Next(6),
            Crown = gate.Next(5), Medium = gate.Next(6), Moisture = water, Purity = purity, Exposure = exposure
        };
        for (int i = 0; i < count; i++)
        {
            int part = i * n / count;
            var kind = (RegionSource)source.Next(10);
            if (i == 0 && source.Next(3) != 0)
                kind = layout.Parts[part].Surface switch { 1 => RegionSource.Heart, 2 => RegionSource.Furnace, _ => RegionSource.Wind };
            plan.Nodes[i] = new RegionNode { Kind = kind, Part = part };
        }
        for (int i = 0; i < n; i++)
        {
            var part = layout.Parts[i];
            int near = 0;
            float best = float.MaxValue;
            for (int j = 0; j < count; j++)
            {
                float distance = (layout.Parts[plan.Nodes[j].Part].Position - part.Position).sqrMagnitude;
                if (distance >= best) continue;
                near = j;
                best = distance;
            }
            plan.Features[i] = new RegionFeature
            {
                Shape = (ReliefForm)shape.Next(12), Source = near,
                Angle = (float)Math.Atan2(part.Y, part.X) + (float)shape.NextDouble() - .5f,
                Aspect = .82f + .65f * (float)shape.NextDouble()
            };
        }
        return plan;
    }

    /// <summary>还原时先验证全部引用，未知版本不会被当成旧结构重新抽取。</summary>
    internal void Validate(int count)
    {
        if (Features?.Length != count || Nodes == null || Nodes.Length == 0 || Nodes.Length > count ||
            (uint)Space >= 6 || (uint)Opening >= 8 || (uint)Outline >= 3 || (uint)Depth > 4 ||
            (uint)Foundation >= 5 || (uint)Support >= 6 || (uint)Crown >= 5 || (uint)Medium >= 6)
            throw new InvalidDataException("地域构造无效");
        foreach (var part in Features)
            if (part == null || (uint)part.Source >= Nodes.Length || (uint)part.Shape >= 12 ||
                !(part.Aspect > 0 && part.Aspect < 3) || !(part.Life >= 0 && part.Life <= 1))
                throw new InvalidDataException("地貌部件无效");
        foreach (var node in Nodes)
            if (node == null || (uint)node.Part >= count || (uint)node.Kind >= 10 || !(node.Integrity >= 0 && node.Integrity <= 1))
                throw new InvalidDataException("核心引用无效");
    }
}
