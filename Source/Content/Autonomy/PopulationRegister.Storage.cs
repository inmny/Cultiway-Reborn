using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using Newtonsoft.Json;

namespace Cultiway.Content.Autonomy;

/// <summary>少量住户沿用可直接查询的城市资料。密集聚落在保存边界一次性写入整本名册。</summary>
internal static partial class PopulationRegister
{
    internal static void AppendPages(string file) => pages?.Append(file);
    private const string Compressed = "deflate1.";
    private const int Dense = 2048;

    /// <summary>兼容普通城市和原有按年分组的名册。压缩档流式还原。</summary>
    private static Census Decode(string value)
    {
        if (string.IsNullOrEmpty(value)) return new Census();
        if (!value.StartsWith(Compressed, StringComparison.Ordinal)) return JsonConvert.DeserializeObject<Census>(value);
        using var bytes = new MemoryStream(Convert.FromBase64String(value.Substring(Compressed.Length)));
        using var compressed = new DeflateStream(bytes, CompressionMode.Decompress);
        using var text = new StreamReader(compressed, Encoding.UTF8);
        using var reader = new JsonTextReader(text);
        return JsonSerializer.Create().Deserialize<Census>(reader);
    }

    /// <summary>无中间整本字符串，避免载入同一城的数万个人时产生多份临时文本。</summary>
    private static string Encode(Census book)
    {
        if (book.Residents.Count < Dense) return JsonConvert.SerializeObject(book, Compact);
        using var bytes = new MemoryStream();
        using (var compressed = new DeflateStream(bytes, CompressionLevel.Fastest, true))
        using (var text = new StreamWriter(compressed, new UTF8Encoding(false)))
        using (var writer = new JsonTextWriter(text)) JsonSerializer.Create(Compact).Serialize(writer, book);
        return Compressed + Convert.ToBase64String(bytes.GetBuffer(), 0, (int)bytes.Length);
    }

    /// <summary>原版保存前结清所有已更改的大城。撤城、转移和快速保存共享同一边界。</summary>
    internal static void Flush()
    {
        if (World.world?.cities == null) return;
        if (occasions != null)
        {
            World.world.map_stats.custom_data ??= new SaveCustomData();
            World.world.map_stats.custom_data.set(EventsKey, JsonConvert.SerializeObject(occasions));
        }
        Pages.Save(World.world.map_stats.custom_data ??= new SaveCustomData());
        foreach (var city in World.world.cities.list)
        {
            if (city?.data == null || !towns.TryGetValue(city.data, out var book) || !book.Dirty) continue;
            city.data.set(Key, Encode(book));
            book.Dirty = false;
        }
    }
}
