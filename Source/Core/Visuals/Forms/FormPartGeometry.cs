using System;
using System.Collections.Generic;
using UnityEngine;

namespace Cultiway.Core.Visuals.Forms;

/// <summary>一个部位在绑定姿态下的实际范围和表面取样数据。</summary>
internal sealed class FormPartGeometry
{
    /// <summary>与形体说明对应的稳定部位编号。</summary>
    internal readonly string Id;
    /// <summary>绑定姿态的完整边界。</summary>
    internal readonly Bounds Bounds;
    /// <summary>用于着地和表面取样的位置及三角面索引。</summary>
    internal readonly Vector3[] Positions;
    internal readonly int[] Triangles;
    /// <summary>计算实际姿态和分件运动所用的控制、权重和成形数据。</summary>
    internal readonly Vector4[] Controls, Weights, Builds;

    private readonly Lazy<FormPartGeometry> sampled;

    /// <summary>目录构建只需绑定边界，真正访问精细表面时才展开一次。</summary>
    internal FormPartGeometry(string id, Bounds bounds, Func<ActionStructures.Surface> build)
    {
        Id = id;
        Bounds = bounds;
        sampled = new Lazy<FormPartGeometry>(() => new FormPartGeometry(id, bounds, build()), true);
    }

    internal FormPartGeometry Materialize() => sampled == null ? this : sampled.Value;

    private FormPartGeometry(string id, Bounds bounds, ActionStructures.Surface surface)
    {
        Id = id;
        Bounds = bounds;
        Positions = surface.Points;
        Triangles = surface.Faces;
        Controls = surface.Bones;
        Weights = surface.Weights;
        Builds = surface.Builds;
    }

    /// <summary>实际器身或游戏即时生成的形体仍可以提供同样的取样输入。</summary>
    /// <param name="part">已编译的部位说明。</param>
    /// <param name="mesh">实际显示物件或运行中生成的几何。</param>
    internal FormPartGeometry(FormPartDescription part, Mesh mesh)
    {
        Id = part.Id;
        Bounds = mesh.bounds;
        Positions = mesh.vertices;
        Triangles = mesh.triangles;
        if (part.Skin)
        {
            Controls = ReadChannel(mesh, 1);
            Weights = ReadChannel(mesh, 2);
        }
        if (part.HasBuildData) Builds = ReadChannel(mesh, 4);
    }

    /// <summary>从保留的身体或器身网格复制一组数值。</summary>
    /// <param name="mesh">实际网格。</param><param name="channel">数据通道。</param>
    private static Vector4[] ReadChannel(Mesh mesh, int channel)
    {
        var values = new List<Vector4>();
        mesh.GetUVs(channel, values);
        return values.ToArray();
    }
}
