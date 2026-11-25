using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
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

    /// <summary>读取已经发布的数值部位。</summary>
    /// <param name="reader">当前形体资料输入。</param>
    private FormPartGeometry(BinaryReader reader)
    {
        Id = reader.ReadString();
        Bounds = new Bounds(ReadPoint(reader), ReadPoint(reader));
        Positions = new Vector3[reader.ReadInt32()];
        for (int i = 0; i < Positions.Length; i++) Positions[i] = ReadPoint(reader);
        Triangles = new int[reader.ReadInt32()];
        for (int i = 0; i < Triangles.Length; i++) Triangles[i] = reader.ReadInt32();
        if (reader.ReadBoolean())
        {
            Controls = ReadValues(reader, Positions.Length);
            Weights = ReadValues(reader, Positions.Length);
        }
        if (reader.ReadBoolean()) Builds = ReadValues(reader, Positions.Length);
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

    /// <summary>加载整组形体数据，固定热重载前的实际输入。</summary>
    /// <param name="path">发布资料路径。</param>
    internal static Dictionary<string, FormPartGeometry[]> ReadArchive(string path)
    {
        using var compressed = new GZipStream(File.OpenRead(path), CompressionMode.Decompress);
        using var reader = new BinaryReader(compressed);
        if (reader.ReadInt32() != 0x31504643) throw new InvalidDataException("不支持的形体表面资料：" + path);
        int count = reader.ReadInt32();
        var forms = new Dictionary<string, FormPartGeometry[]>(count, StringComparer.Ordinal);
        for (int i = 0; i < count; i++)
        {
            string id = reader.ReadString();
            var parts = new FormPartGeometry[reader.ReadInt32()];
            for (int part = 0; part < parts.Length; part++) parts[part] = new FormPartGeometry(reader);
            forms.Add(id, parts);
        }
        if (compressed.ReadByte() != -1) throw new InvalidDataException("形体表面资料有多余内容：" + path);
        return forms;
    }

    /// <summary>读取三维点。</summary>
    /// <param name="reader">当前资料输入。</param>
    private static Vector3 ReadPoint(BinaryReader reader) => new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());

    /// <summary>读取与顶点一一对应的四项取样输入。</summary>
    /// <param name="reader">当前资料输入。</param><param name="count">实际顶点数。</param>
    private static Vector4[] ReadValues(BinaryReader reader, int count)
    {
        var values = new Vector4[count];
        for (int i = 0; i < values.Length; i++)
            values[i] = new Vector4(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        return values;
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
