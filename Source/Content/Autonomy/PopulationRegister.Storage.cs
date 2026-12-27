using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using Newtonsoft.Json;
using Cultiway.Core.Persistence;

namespace Cultiway.Content.Autonomy;

/// <summary>运行中的名册归属城市或小世界。只有保存时才向原版数据发布快照。</summary>
internal static partial class PopulationRegister
{
    /// <summary>流离名册结构变动后，等到快照边界再发布。</summary>
    private static bool displacedDirty;

    internal static void AppendPages(string file) => pages?.Append(file);
    private const string Compressed = "deflate1.";
    private static readonly JsonSerializerSettings LedgerSettings = SnapshotRows<Cohort>.Bind(new JsonSerializerSettings { DefaultValueHandling = DefaultValueHandling.Ignore });

    /// <summary>兼容普通城市和原有按年分组的名册。压缩档流式还原。</summary>
    private static Census Decode(string value)
    {
        if (string.IsNullOrEmpty(value)) return new Census();
        if (!value.StartsWith(Compressed, StringComparison.Ordinal)) return JsonConvert.DeserializeObject<Census>(value, LedgerSettings);
        using var bytes = new MemoryStream(Convert.FromBase64String(value.Substring(Compressed.Length)));
        using var compressed = new DeflateStream(bytes, CompressionMode.Decompress);
        using var text = new StreamReader(compressed, Encoding.UTF8);
        using var reader = new JsonTextReader(text);
        return JsonSerializer.Create().Deserialize<Census>(reader);
    }

    /// <summary>小册写明文，大册仅展开当前批次的行，页内压缩并校验。</summary>
    private static string Encode(Census book)
    {
        Testing.SimulationLab.Active?.Session.Add("roll.encode");
        return JsonConvert.SerializeObject(book, LedgerSettings);
    }

    /// <summary>原版保存前结清所有已更改的名册。撤城、转移和快速保存共享同一边界。</summary>
    internal static void Flush()
    {
        if (World.world?.cities == null) return;
        if (occasions != null)
        {
            World.world.map_stats.custom_data ??= new SaveCustomData();
            World.world.map_stats.custom_data.set(EventsKey, JsonConvert.SerializeObject(occasions));
        }
        Pages.Save(World.world.map_stats.custom_data ??= new SaveCustomData());
        if (displacedDirty && displaced != null)
        {
            World.world.map_stats.custom_data.set(RefugeKey, displaced.Count == 0 ? "" : JsonConvert.SerializeObject(displaced, LedgerSettings));
            displacedDirty = false;
        }
        if (ModClass.I.SubWorldManager is { } manager)
        {
            foreach (var runtime in manager.Worlds)
            {
                var settlement = runtime.Settlement;
                if (settlement == null || !domains.TryGetValue(settlement, out var local) || !local.Dirty) continue;
                settlement.Register = Encode(local);
                local.Dirty = false;
            }
        }
        foreach (var city in World.world.cities.list)
        {
            if (city?.data == null || !towns.TryGetValue(city.data, out var book) || !book.Dirty) continue;
            city.data.set(Key, Encode(book));
            book.Dirty = false;
        }
    }
}
