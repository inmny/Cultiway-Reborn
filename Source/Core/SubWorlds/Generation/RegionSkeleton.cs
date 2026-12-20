using System;
using UnityEngine;
using Random = System.Random;

namespace Cultiway.Core.SubWorlds.Generation;

/// <summary>只选择支点的排列方式。表土、生态、洞口和实际形状各自从独立种子展开。</summary>
internal enum RegionPattern { Legacy, Radial, Chain, Ring, Fork, Isles, Broken, Spiral, Network, Clusters, Nested }

internal sealed partial class RegionLayout
{
    /// <summary>旧档取零，按原有轮廓重建外景。已保存的坐标是通道和资源的依据。</summary>
    public RegionPattern Pattern;
    /// <summary>归一化的主轴、横向收束和断裂宽度。</summary>
    public float Width, Split;

    /// <summary>沿主脉排布支点，控制相邻工位间隔。子部件可以跨越不同材料带。</summary>
    private void Arrange(int seed)
    {
        var rng = new Random(Fork(seed, 891));
        Pattern = (RegionPattern)rng.Next(1, 11);
        Width = .6f + .35f * (float)rng.NextDouble();
        Split = .04f + .055f * (float)rng.NextDouble();
        float c = Mathf.Cos(Heading), s = Mathf.Sin(Heading);
        Loop = Pattern is RegionPattern.Ring or RegionPattern.Network or RegionPattern.Nested;
        for (int i = 0; i < Parts.Length; i++)
        {
            var part = Parts[i];
            float t = i / (Parts.Length - 1f);
            float side = i % 2 == 0 ? -1 : 1;
            float angle = i * 2 * Mathf.PI / Parts.Length;
            float radius = part.Position.magnitude;
            float x = Mathf.Cos(angle) * radius, y = Mathf.Sin(angle) * radius;
            int parent = i;
            switch (Pattern)
            {
                case RegionPattern.Chain:
                    x = (t - .5f) * 1.54f;
                    y = .17f * Mathf.Sin(6 * t) + side * .09f;
                    if (t < .5f) parent = 0;
                    break;
                case RegionPattern.Fork:
                    x = (t - .5f) * 1.21f;
                    y = side * (.24f + .29f * t);
                    parent = Math.Max(0, i - 1);
                    break;
                case RegionPattern.Spiral:
                    angle = t * 2.5f * Mathf.PI;
                    radius = .29f + .49f * t;
                    x = Mathf.Cos(angle) * radius;
                    y = Mathf.Sin(angle) * radius;
                    break;
                case RegionPattern.Nested:
                    x *= i % 2 == 0 ? 1.04f : .51f;
                    y *= i % 2 == 0 ? 1.04f : .51f;
                    break;
                case RegionPattern.Clusters:
                    x = side * .46f + .19f * Mathf.Cos(angle);
                    y = .53f * Mathf.Sin(angle);
                    parent = Math.Max(0, i - 1);
                    break;
                case RegionPattern.Network:
                    parent = i % 3 == 0 ? 0 : i;
                    break;
                case RegionPattern.Broken:
                    x = (x >= 0 ? 1 : -1) * (.15f + .78f * Mathf.Abs(x));
                    break;
                case RegionPattern.Radial:
                    parent = 0;
                    break;
            }
            var spot = new Vector2(x * c - y * s, x * s + y * c);
            bool free = true;
            for (int j = 0; j < i; j++)
                if ((spot - Parts[j].Position).sqrMagnitude < .036f) free = false;
            if (!free) spot = part.Position;
            part.X = spot.x;
            part.Y = spot.y;
            part.Radius = Mathf.Min(.98f - spot.magnitude, part.Radius * 1.24f);
            part.Parent = parent;
        }
        // 从最大空隙落脚，防止门口与采收建筑重叠。
        float clearance = -1;
        for (int i = 0; i < 32; i++)
        {
            float a = Heading + i * Mathf.PI / 16;
            var point = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * .76f;
            float distance = 1;
            foreach (var p in Parts) distance = Mathf.Min(distance, (point - p.Position).sqrMagnitude);
            if (distance <= clearance) continue;
            Entry = a;
            clearance = distance;
        }
    }

    /// <summary>对各条脊线和局部形体取并集，再按空间结构挖空。负数表示地面内部。</summary>
    internal float Boundary(Vector2 point, float noise, out int owner)
    {
        owner = -1;
        float radius = point.magnitude;
        float d = Pattern switch
        {
            RegionPattern.Ring => Mathf.Abs(radius - .63f) - .195f,
            RegionPattern.Nested => Mathf.Min(radius - .31f, Mathf.Abs(radius - .73f) - .11f),
            RegionPattern.Isles => radius - .23f,
            RegionPattern.Clusters => radius - .22f,
            RegionPattern.Broken => radius - .78f,
            RegionPattern.Radial => radius - Core,
            _ => radius - .24f
        };
        for (int i = 0; i < Parts.Length; i++)
        {
            var p = Parts[i];
            var delta = point - p.Position;
            float reach = p.Radius;
            if (Mathf.Abs(delta.x) < 2 * reach && Mathf.Abs(delta.y) < 2 * reach)
            {
                float shape = Composition.Features[i].Distance(delta.x / reach, delta.y / reach, noise);
                float edge = (Mathf.Abs(shape) - 1) * reach;
                if (shape < 0) edge = -shape * reach;
                if (edge < d) { d = edge; owner = i; }
            }
            if (Pattern is RegionPattern.Isles or RegionPattern.Ring or RegionPattern.Nested) continue;
            var from = p.Parent == 0 ? Vector2.zero : Parts[p.Parent - 1].Position;
            var line = p.Position - from;
            float t = Mathf.Clamp01(Vector2.Dot(point - from, line) / Mathf.Max(.0001f, line.sqrMagnitude));
            float span = Pattern == RegionPattern.Network ? .09f : .19f;
            float ridge = (point - from - t * line).magnitude - span * Width * (1.3f - .4f * t);
            if (ridge < d) { d = ridge; owner = i; }
        }
        if (Pattern == RegionPattern.Broken)
        {
            float x = point.x * Mathf.Cos(Heading) + point.y * Mathf.Sin(Heading);
            d = Mathf.Max(d, Split - Mathf.Abs(x + noise * .18f));
        }
        return d + noise * .13f;
    }
}
