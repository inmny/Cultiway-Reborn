#if S3COND2_WORLDFALL
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using FirstPerson.Core;

namespace Cultiway.Content.Worldfall;

/// <summary>为建筑接入保留原色的表面明暗纹理。</summary>
internal static class WorldfallHallSurfaces
{
    /// <summary>随建筑模型包读取的表面纹理文件。</summary>
    private const string SurfaceFile = "surfaces.bin";
    /// <summary>建筑表面纹理文件标记 CWHS。</summary>
    private const uint Signature = 0x53485743;

    /// <summary>读取该组内模或外模的纹理和相应贴图坐标。</summary>
    /// <param name="meshFile">建筑的现有网格包。</param>
    /// <param name="meshHash">网格包中保存的编辑源摘要。</param>
    /// <param name="models">从该网格包读出的各档和状态。</param>
    internal static void ReadModelSurfaces(string meshFile, byte[] meshHash, MeshModel[] models)
    {
        string path = Path.Combine(Path.GetDirectoryName(meshFile), SurfaceFile);
        if (!File.Exists(path)) return;

        using FileStream file = File.OpenRead(path);
        using BinaryReader header = new(file, Encoding.UTF8, leaveOpen: true);
        uint signature = header.ReadUInt32();
        int version = header.ReadInt32();
        if (signature != Signature || version is < 1 or > 2 || !header.ReadBytes(32).SequenceEqual(meshHash))
            throw new InvalidDataException("建筑纹理文件与网格包不匹配：" + path);

        using DeflateStream compressed = new(file, CompressionMode.Decompress);
        using BinaryReader reader = new(compressed, Encoding.UTF8);
        MeshTexture[] maps;
        if (version == 1)
            maps =
            [
                ReadShadeTexture(reader, "sect_hall_roof_tiles"),
                ReadShadeTexture(reader, "sect_hall_exterior_wood"),
                ReadShadeTexture(reader, "sect_hall_ashlar")
            ];
        else
        {
            int count = reader.ReadInt32();
            if (count is < 1 or > 64) throw new InvalidDataException("建筑纹理数量不正确：" + path);
            maps = new MeshTexture[count];
            for (int i = 0; i < maps.Length; i++) maps[i] = ReadShadeTexture(reader, reader.ReadString());
        }

        int modelCount = version == 1 ? 3 : models.Length;
        for (int i = 0; i < modelCount; i++)
        {
            if (version == 2 && !reader.ReadBoolean()) continue;
            MeshModel model = models[i];
            model.Textures = maps;
            model.SlotTexture = new int[model.SlotNames.Length];
            for (int slot = 0; slot < model.SlotTexture.Length; slot++) model.SlotTexture[slot] = reader.ReadSByte();
            foreach (MeshPart part in model.Parts)
                if (reader.ReadBoolean()) ReadPartUv(reader, part);
        }
    }

    /// <summary>读取灰度图并用原生明暗贴图保留模型和实例调色。</summary>
    /// <param name="reader">灰度图的宽、高和从纹理下沿开始的像素。</param>
    /// <param name="name">原生纹理名称。</param>
    /// <returns>可供原生 CPU 和显卡绘制使用的纹理。</returns>
    internal static MeshTexture ReadShadeTexture(BinaryReader reader, string name)
    {
        int width = reader.ReadInt32(), height = reader.ReadInt32();
        if (width is <= 0 or > 512 || height is <= 0 or > 512)
            throw new InvalidDataException("建筑纹理尺寸不正确：" + name);
        uint[] pixels = new uint[width * height];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = 0xff000000u | (0x010101u * reader.ReadByte());
        MeshTexture map = new() { Name = name, Shade = true, Pixels = pixels, Width = width, Height = height };
        MeshTextures.Ready(map, pixels, width, height);
        return map;
    }

    /// <summary>按原网格顶点顺序读取贴图坐标。</summary>
    /// <param name="reader">每个顶点的两个单精度坐标。</param>
    /// <param name="part">需要贴图的真实部件。</param>
    internal static void ReadPartUv(BinaryReader reader, MeshPart part)
    {
        part.Uv = new float[part.VertexCount * 2];
        for (int i = 0; i < part.Uv.Length; i++) part.Uv[i] = reader.ReadSingle();
    }

    /// <summary>让新生成的地基或台阶沿用源建筑砖纹和接缝位置。</summary>
    /// <param name="attachment">新生成的石制附件。</param>
    /// <param name="source">已加载砖纹的建筑模型。</param>
    /// <param name="origin">石制附件原点在源模型中的对应位置。</param>
    /// <param name="scale">附件三轴分别换算为源模型坐标的倍率。</param>
    internal static void BindHallStone(MeshModel attachment, MeshModel source, Vec3 origin, Vec3 scale)
    {
        int stone = source.SlotIndex(source.Info("cultiway_stair_stone") ?? "stone");
        BindStone(attachment, source, stone, origin, scale);
    }

    /// <summary>按源模型的材质和坐标给地基或台阶接续贴图。</summary>
    /// <param name="attachment">新生成的地基或台阶。</param>
    /// <param name="source">带有材质的原建筑。</param>
    /// <param name="slot">要沿用的材质槽。</param>
    /// <param name="origin">附件原点在原建筑中的位置。</param>
    /// <param name="scale">附件坐标换算为原建筑坐标的倍率。</param>
    internal static void BindStone(MeshModel attachment, MeshModel source, int slot, Vec3 origin, Vec3 scale) =>
        BindStone(attachment, source, slot, origin,
            new Mat3(new Vec3(scale.X, 0, 0), new Vec3(0, scale.Y, 0), new Vec3(0, 0, scale.Z)));

    /// <summary>石阶转向后，仍按原建筑的轴向铺设砖纹。</summary>
    /// <param name="attachment">新生成的石制附件。</param><param name="source">带有材质的原建筑。</param>
    /// <param name="slot">要沿用的材质槽。</param><param name="origin">附件原点在原建筑中的位置。</param>
    /// <param name="basis">附件三个轴在原建筑中的方向和倍率。</param>
    internal static void BindStone(MeshModel attachment, MeshModel source, int slot, Vec3 origin, Mat3 basis)
    {
        if (slot < 0 || source.SlotTexture == null || source.SlotTexture[slot] < 0) return;
        MeshTexture map = source.Textures[source.SlotTexture[slot]];
        (float across, float rise, float depth) = map.Name switch
        {
            "sect_hall_ashlar" => (.152f, .116f, .23f),
            "eastern_cut_stone" => (.40f, .31f, .31f),
            "eastern_mineral" => (.32f, .24f, .24f),
            _ => default
        };
        if (across == 0f) return;
        float patternScale = source.InfoFloat("cultiway_surface_scale", 1f);
        attachment.Textures = [map];
        attachment.SlotTexture = new int[attachment.SlotNames.Length];
        foreach (MeshPart part in attachment.Parts)
        {
            part.Uv = new float[part.VertexCount * 2];
            for (int vertex = 0; vertex < part.VertexCount; vertex++)
            {
                int p = vertex * 3, uv = vertex * 2;
                Vec3 at = origin + basis.Mul(new Vec3(part.Pos[p], part.Pos[p + 1], part.Pos[p + 2]));
                Vec3 normal = basis.Mul(new Vec3(part.Nrm[p], part.Nrm[p + 1], part.Nrm[p + 2]));
                float nx = Math.Abs(normal.X), ny = Math.Abs(normal.Y), nz = Math.Abs(normal.Z);
                part.Uv[uv] = (nx >= ny && nx >= nz ? at.Y : at.X) * patternScale / across;
                part.Uv[uv + 1] = (nz > nx && nz > ny ? at.Y / depth : at.Z / rise) * patternScale;
            }
        }
    }
}
#endif
