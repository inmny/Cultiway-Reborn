using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using Cultiway.Core.Performance;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Cultiway.Core.Persistence;

/// <summary>一代世界共用的压缩结果。按未压缩内容校验，淘汰后不影响任何已发布的存档。</summary>
internal sealed class SnapshotCache
{
    /// <summary>缓存只保留有限数量的不可变字节，不持有人物、文件或地图引用。</summary>
    private readonly Dictionary<string, byte[]> entries = new();
    private readonly Queue<string> order = new();
    private int bytes;

    internal bool TryGet(string key, out byte[] data) => entries.TryGetValue(key, out data);

    internal void Keep(string key, byte[] data)
    {
        const int limit = 8 * 1024 * 1024;
        if (data.Length > limit || entries.ContainsKey(key)) return;
        while (entries.Count >= 1024 || bytes + data.Length > limit)
        {
            string first = order.Dequeue();
            bytes -= entries[first].Length;
            entries.Remove(first);
        }
        order.Enqueue(key);
        entries.Add(key, data);
        bytes += data.Length;
    }
}

/// <summary>按原有字段契约分页。主线程冻结值和登记文件位置，后台仅处理字节。</summary>
internal sealed class SnapshotRows<T>(JsonSerializerSettings plain, bool attached) : JsonConverter
{
    private const int Width = 128;
    private const int MaxBytes = 128 * 1024 * 1024;

    /// <summary>保留原序列化规则，转换器只负责一种实际列表。</summary>
    internal static JsonSerializerSettings Bind(JsonSerializerSettings original, bool file = false) => new()
    {
        ContractResolver = original.ContractResolver,
        NullValueHandling = original.NullValueHandling,
        DefaultValueHandling = original.DefaultValueHandling,
        TypeNameHandling = TypeNameHandling.None,
        Converters = { new SnapshotRows<T>(original, file) }
    };

    public override bool CanConvert(Type type) => type == typeof(List<T>);

    /// <summary>小列表和无附加卷的世界导出保持可读。城市页内嵌，可随原版城市单独复制。</summary>
    public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
    {
        var list = (List<T>)value;
        var saves = ModClass.I.WorldSaves;
        var file = attached ? saves.Blocks : null;
        var encoder = JsonSerializer.Create(plain);
        if (list.Count < 64 || attached && file == null)
        {
            encoder.Serialize(writer, list);
            return;
        }
        writer.WriteStartObject();
        writer.WritePropertyName("rows");
        writer.WriteValue(list.Count);
        writer.WritePropertyName("v1");
        writer.WriteStartArray();
        int at = 0;
        const int batch = 4;
        var raw = new byte[batch][];
        var keys = new string[batch];
        var packed = new byte[batch][];
        var missing = new List<int>(batch);
        while (at < list.Count)
        {
            missing.Clear();
            int used = 0;
            for (; used < batch && at < list.Count; used++, at += Width)
            {
                using var memory = new MemoryStream();
                using (var text = new StreamWriter(memory, new UTF8Encoding(false), 4096, true))
                using (var json = new JsonTextWriter(text))
                {
                    json.WriteStartArray();
                    for (int i = at; i < Math.Min(list.Count, at + Width); i++) encoder.Serialize(json, list[i]);
                    json.WriteEndArray();
                }
                if (memory.Length > MaxBytes) throw new InvalidDataException("存档行页过大");
                raw[used] = memory.ToArray();
                keys[used] = Convert.ToBase64String(PersonPages.Checksum(raw[used]));
                if (!saves.Snapshots.TryGet(keys[used], out packed[used])) missing.Add(used);
            }
            void Compress(int index)
            {
                int i = missing[index];
                using var output = new MemoryStream();
                using (var stream = new DeflateStream(output, CompressionLevel.Fastest, true))
                    stream.Write(raw[i], 0, raw[i].Length);
                packed[i] = output.ToArray();
            }
            if (missing.Count == 1) Compress(0);
            else if (missing.Count > 1) SimulationWorkerPool.Instance.RunIndexed(0, missing.Count, Compress);
            for (int i = 0; i < used; i++)
            {
                var data = packed[i];
                saves.Snapshots.Keep(keys[i], data);
                writer.WriteStartArray();
                writer.WriteValue(raw[i].Length);
                writer.WriteValue(keys[i]);
                if (file == null) writer.WriteValue(data);
                else
                {
                    writer.WriteValue(file.Add(data.Length, () => data));
                    writer.WriteValue(data.Length);
                    writer.WriteValue(PersonPages.Checksum(data));
                }
                writer.WriteEndArray();
            }
        }
        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    /// <summary>整页校验后才构造对象，禁止把损坏页当作无人或无装备。</summary>
    public override object ReadJson(JsonReader reader, Type type, object existing, JsonSerializer serializer)
    {
        if (reader.TokenType == JsonToken.Null) return null;
        var decoder = JsonSerializer.Create(plain);
        if (reader.TokenType == JsonToken.StartArray) return decoder.Deserialize<List<T>>(reader);
        var root = JObject.Load(reader);
        if (root["rows"]?.Type != JTokenType.Integer || (long)root["rows"] is < 1 or > 100000000 ||
            root["v1"] is not JArray pages) throw new InvalidDataException("存档行页目录无效");
        int count = (int)root["rows"];
        if (pages.Count != (count + Width - 1) / Width) throw new InvalidDataException("存档行页数量不符");
        var rows = new List<T>(Math.Min(count, 4096));
        foreach (var token in pages)
        {
            if (token is not JArray entry || entry.Count != (attached ? 5 : 3) ||
                entry[0].Type != JTokenType.Integer || (long)entry[0] is < 1 or > MaxBytes)
                throw new InvalidDataException("存档行页长度错误");
            var file = ModClass.I.WorldSaves.Blocks;
            byte[] data;
            if (attached)
            {
                if (file == null || (long)entry[3] is < 1 or > 2 * MaxBytes) throw new InvalidDataException("缺少行页附加卷");
                data = file.Read((long)entry[2], (int)entry[3], entry[4].ToObject<byte[]>());
            }
            else data = entry[2].ToObject<byte[]>();
            var raw = new byte[(int)entry[0]];
            using var stream = new DeflateStream(new MemoryStream(data), CompressionMode.Decompress);
            for (int start = 0; start < raw.Length;)
            {
                int read = stream.Read(raw, start, raw.Length - start);
                if (read == 0) throw new InvalidDataException("存档行页被截断");
                start += read;
            }
            if (stream.ReadByte() != -1 || Convert.ToBase64String(PersonPages.Checksum(raw)) != (string)entry[1])
                throw new InvalidDataException("存档行页校验失败");
            using var text = new StreamReader(new MemoryStream(raw), Encoding.UTF8);
            using var json = new JsonTextReader(text);
            var page = decoder.Deserialize<List<T>>(json);
            if (page == null || page.Count != Math.Min(Width, count - rows.Count))
                throw new InvalidDataException("存档行数不符");
            rows.AddRange(page);
        }
        return rows;
    }
}
