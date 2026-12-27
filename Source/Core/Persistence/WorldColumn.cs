using System;
using System.Collections.Generic;
using System.IO;
using Cultiway.Core.Performance;
using System.IO.Compression;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Cultiway.Core.Persistence;

/// <summary>世界存档的大型数值列。目录保持原来的字段位置，只在带附加卷的文件内使用偏移。</summary>
internal sealed class WorldColumn : JsonConverter
{
    /// <summary>原版内存快照、短数组与历史格式仍为普通数组。</summary>
    internal static readonly JsonSerializerSettings Settings = new()
    {
        ContractResolver = StableSaveJson.Settings.ContractResolver,
        NullValueHandling = NullValueHandling.Ignore,
        TypeNameHandling = TypeNameHandling.None,
        Converters = { new WorldColumn(), new Palette<SubWorlds.Model.SubWorldTile>() }
    };

    /// <summary>重复结构先编号，再将编号交给相同的无损数值列。字典只存在于一次调用。</summary>
    private sealed class Palette<T> : JsonConverter where T : struct
    {
        public override bool CanConvert(Type type) => type == typeof(T[]);

        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
        {
            var items = (T[])value;
            if (ModClass.I.WorldSaves.Blocks == null || items.Length < 64)
            {
                writer.WriteStartArray();
                foreach (var item in items) serializer.Serialize(writer, item);
                writer.WriteEndArray();
                return;
            }
            var index = new Dictionary<T, int>();
            var models = new List<T>();
            var ids = new int[items.Length];
            for (int i = 0; i < items.Length; i++)
            {
                if (!index.TryGetValue(items[i], out int id))
                {
                    id = models.Count;
                    index.Add(items[i], id);
                    models.Add(items[i]);
                }
                ids[i] = id;
            }
            writer.WriteStartObject();
            writer.WritePropertyName("models");
            serializer.Serialize(writer, models);
            writer.WritePropertyName("indices");
            serializer.Serialize(writer, ids);
            writer.WriteEndObject();
        }

        public override object ReadJson(JsonReader reader, Type type, object existing, JsonSerializer serializer)
        {
            if (reader.TokenType == JsonToken.Null) return null;
            if (reader.TokenType == JsonToken.StartArray)
                return JsonSerializer.Create(StableSaveJson.Settings).Deserialize<T[]>(reader);
            var obj = JObject.Load(reader);
            if (obj["models"] is not JArray choices || choices.Count < 1 ||
                obj["indices"]?.ToObject<int[]>(serializer) is not { } indices || choices.Count > indices.Length)
                throw new InvalidDataException("地貌索引不完整");
            var models = choices.ToObject<List<T>>(serializer);
            var cells = new T[indices.Length];
            for (int i = 0; i < indices.Length; i++)
            {
                if ((uint)indices[i] >= models.Count) throw new InvalidDataException("地貌编号越界");
                cells[i] = models[indices[i]];
            }
            return cells;
        }
    }

    /// <summary>每块十六页，压缩任务只接触该范围的副本。</summary>
    private const int Chunk = 16 * PersonPages.Width;
    private const int MaxCount = 1 << 26;
    /// <summary>仅供同步编码单页使用。每条线程最多保留一个整型页和一个浮点块。</summary>
    [ThreadStatic] private static int[] integerPage;
    [ThreadStatic] private static byte[] floatPage;

    public override bool CanConvert(Type type) => type == typeof(int[]) || type == typeof(float[]);

    /// <summary>将已冻结的数据写入分块流。整数逐页压位，浮点保留原始位。</summary>
    internal static byte[] Encode(Array values, int start, int count)
    {
        using var memory = new MemoryStream();
        using (var stream = new DeflateStream(memory, CompressionLevel.Fastest, true))
        using (var output = new BinaryWriter(stream))
        {
            if (values is int[] integers)
            {
                for (int i = 0; i < count; i += PersonPages.Width)
                {
                    int n = Math.Min(count - i, PersonPages.Width);
                    var page = n == PersonPages.Width ? integerPage ??= new int[n] : new int[n];
                    Array.Copy(integers, start + i, page, 0, n);
                    NumberColumn.Write(output, page);
                }
            }
            else
            {
                var bytes = count == Chunk / 2 ? floatPage ??= new byte[count * 4] : new byte[count * 4];
                Buffer.BlockCopy(values, start * 4, bytes, 0, bytes.Length);
                Endian(bytes);
                output.Write(bytes);
            }
        }
        return memory.ToArray();
    }

    /// <summary>浮点统一用小端顺序。</summary>
    private static void Endian(byte[] bytes)
    {
        if (!BitConverter.IsLittleEndian)
            for (int i = 0; i < bytes.Length; i += 4) Array.Reverse(bytes, i, 4);
    }

    /// <summary>解码时严格限定输出个数，拒绝缺页或多余数据。</summary>
    internal static void Decode(byte[] packed, Array values, int start, int count)
    {
        using var input = new BinaryReader(new DeflateStream(new MemoryStream(packed, false), CompressionMode.Decompress));
        if (values is int[] integers)
        {
            for (int i = 0; i < count; i += PersonPages.Width)
            {
                int n = Math.Min(count - i, PersonPages.Width);
                Array.Copy(NumberColumn.Read(input, n), 0, integers, start + i, n);
            }
        }
        else
        {
            byte[] bytes = input.ReadBytes(4 * count);
            if (bytes.Length != count * 4) throw new InvalidDataException("浮点列未读完");
            Endian(bytes);
            Buffer.BlockCopy(bytes, 0, values, start * 4, bytes.Length);
        }
        if (input.BaseStream.ReadByte() != -1) throw new InvalidDataException("地块列长度不符");
    }

    /// <summary>正式文件沿用同一个附加卷、摘要和落盘顺序。</summary>
    public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
    {
        var file = ModClass.I.WorldSaves.Blocks;
        var column = (Array)value;
        if (file == null || column.Length < 64)
        {
            JsonSerializer.Create(StableSaveJson.Settings).Serialize(writer, value);
            return;
        }
        if (column.Length > MaxCount) throw new InvalidDataException("地块列超出容量");
        var pages = new JArray();
        // 一次只复制八块以内的原始数据。压缩结果随本次附加卷保留到写盘，工作线程不访问世界和文件。
        int stride = column.Length >= Chunk ? Chunk / 2 : Chunk;
        int blocks = (column.Length + stride - 1) / stride;
        var packed = new byte[Math.Min(blocks, 8)][];
        for (int from = 0; from < blocks; from += packed.Length)
        {
            int batch = Math.Min(packed.Length, blocks - from);
            int first = from * stride;
            int length = Math.Min(column.Length - first, batch * stride);
            if (batch == 1) packed[0] = Encode(column, first, length);
            else
            {
                var frozen = Array.CreateInstance(column.GetType().GetElementType(), length);
                Array.Copy(column, first, frozen, 0, length);
                SimulationWorkerPool.Instance.RunIndexed(0, batch, part =>
                {
                    int offset = part * stride;
                    packed[part] = Encode(frozen, offset, Math.Min(stride, length - offset));
                });
            }
            for (int i = 0; i < batch; i++) Record(packed[i]);
        }
        void Record(byte[] bytes)
        {
            long offset = file.Add(bytes.Length, () => bytes);
            pages.Add(new JArray(offset, bytes.Length, Convert.ToBase64String(PersonPages.Checksum(bytes))));
        }
        new JObject { ["format"] = column is int[] ? "i32.1" : "f32.1", ["count"] = column.Length, ["stride"] = stride, ["pages"] = pages }.WriteTo(writer);
    }

    /// <summary>在所属世界恢复时读取，整列成功后才交给原有系统的验证与恢复入口。</summary>
    public override object ReadJson(JsonReader reader, Type type, object existing, JsonSerializer serializer)
    {
        if (reader.TokenType == JsonToken.Null) return null;
        if (reader.TokenType == JsonToken.StartArray) return JsonSerializer.Create(StableSaveJson.Settings).Deserialize(reader, type);
        var source = JObject.Load(reader);
        if (source["count"]?.Type != JTokenType.Integer || source["stride"]?.Type != JTokenType.Integer ||
            (double)source["count"] > MaxCount || (double)source["count"] < 1 ||
            (double)source["stride"] > Chunk || (double)source["stride"] < 1)
            throw new InvalidDataException("世界地块列缺少长度");
        int count = source.Value<int>("count"), stride = source.Value<int>("stride");
        if ((string)source["format"] != (type == typeof(int[]) ? "i32.1" : "f32.1") ||
            count < 1 || count > MaxCount || source["pages"] is not JArray pages ||
            stride != Chunk && stride != Chunk / 2 || pages.Count != (count + stride - 1) / stride || ModClass.I.WorldSaves.Blocks is not { } file)
            throw new InvalidDataException("世界地块目录无效");
        Array output = null;
        try
        {
            for (int i = 0; i < pages.Count; i++)
            {
                if (pages[i] is not JArray item || item.Count != 3 || item[0].Type != JTokenType.Integer ||
                    item[1].Type != JTokenType.Integer || item[2].Type != JTokenType.String ||
                    (string)item[2] is not { Length: 44 } hash || (long)item[1] <= 0 || (long)item[1] > 8 * Chunk)
                    throw new InvalidDataException("世界地块页无效");
                var bytes = file.Read((long)item[0], (int)item[1], Convert.FromBase64String(hash));
                output ??= Array.CreateInstance(type.GetElementType(), count);
                Decode(bytes, output, i * stride, Math.Min(count - i * stride, stride));
            }
        }
        catch (Exception error) when (error is FormatException or IOException or OverflowException)
        {
            throw new InvalidDataException("地块列损坏", error);
        }
        return output;
    }
}
