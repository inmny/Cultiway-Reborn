using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Cultiway.Core.Persistence;

namespace Cultiway.Core.Chronicles;

/// <summary>资料和公开史实分开计数。资料页沿用史实的时间、见证人和块格式，首号加长度表示同一批人。</summary>
public sealed partial class Chronicle
{
    /// <summary>越靠前越晚整理。玩家托付的纪念不自动丢弃。</summary>
    public enum Retention { Pinned, Life, Lineage, Population }
    private sealed class MemoryShelf
    {
        internal readonly SortedDictionary<long, Volume> Sealed = new();
        internal readonly SortedSet<long> Reclaimable = new();
        internal Block Tail = new();
    }

    private readonly MemoryShelf[] memory = { new(), new(), new(), new() };
    private readonly Dictionary<long, HashSet<Volume>> byPage = new();
    private readonly SortedSet<long> protectedPeople = new();
    private const long BroadWidth = PersonPages.Width * 1024L;
    private readonly long[] reduced = new long[4];
    private long memorySerial, memoryBytes, earlierBytes;
    private readonly SortedDictionary<int,long> departures = new();
    /// <summary>名册死亡按实际交割的人数统计，世纪总数独立于可整理的展示明细。</summary>
    public long Departures(int century) { lock(sync) return departures.TryGetValue(century,out long value) ? value : 0; }
    private long budget = 256L * 1024 * 1024;
    /// <summary>封卷后按编码字节核算。热区、显式纪念和正在提交的尾块可超出目标。</summary>
    public long HistoryBudget
    {
        get { lock (sync) return budget; }
        set { lock (sync) { FinishArchives(); budget = Math.Max(1024, value); Trim(); } }
    }
    public long SealedBytes { get { lock (sync) return memoryBytes + earlierBytes; } }
    /// <summary>仅统计已经完成的压缩块，按年表、人物和明确托付分项显示。</summary>
    public (long Public, long Personal, long Pinned, int Pending) Storage()
    {
        lock (sync)
        {
            long pinned = memory[0].Sealed.Values.Sum(v => (long)v.Size);
            return (earlierBytes, memoryBytes - pinned, pinned, packing.Count);
        }
    }
    public long Reduced { get { lock (sync) return reduced.Sum(); } }

    /// <summary>人物编号来自存档，独立于当前场景与原版对象。</summary>
    public static long PersonId(Witness witness)
    {
        string key = witness.Key;
        if (key == null || !key.StartsWith("actor:", StringComparison.Ordinal)) return 0;
        long id = 0;
        for (int i = 6; i < key.Length; i++)
        {
            int digit = key[i] - '0';
            if ((uint)digit > 9 || id > (long.MaxValue - digit) / 10) return 0;
            id = id * 10 + digit;
        }
        return id;
    }

    /// <summary>区间中的父母与子女一一对应。普通见证人的编号不随成员偏移。</summary>
    private static int Extent(Fact item, Witness party) => item.Kind is "Descent" or "Departed" or "Contacts" or "Experience" &&
        (party.Key == item.Lead.Key || party.Role == "parent" && item.Process == "paired") ? item.Value : 1;

    /// <summary>冻结一个观察结果。只在确认时调用，不触发新闻、因果或年度统计。</summary>
    public void Remember(Fact item, Retention priority)
    {
        if (item == null || PersonId(item.Lead) == 0 || item.Cause != 0 || item.Links.Count != 0 ||
            (uint)priority >= memory.Length) throw new ArgumentException("历史身份或来源无效");
        foreach (var party in item.Parties)
        {
            int width = Extent(item, party);
            if (width <= 0 || PersonId(party) > long.MaxValue - width) throw new ArgumentException("历史区间越界");
        }
        lock (sync)
        {
            if (item.Kind == "Departed")
            {
                int era = CenturyOf(item.At.Year);
                departures.TryGetValue(era,out long total);
                departures[era] = total + item.Value;
            }
            var shelf = memory[(int)priority];
            shelf.Tail.Add(new Fact(++memorySerial, item, true));
            if (!shelf.Tail.Full) return;
            Seal(shelf, shelf.Tail);
            shelf.Tail = new Block();
            Trim();
        }
    }

    /// <summary>给有限长度的出生或除名段建页号索引。超长段只放一份，避免按人口展开。</summary>
    private void Seal(MemoryShelf shelf, Block block)
    {
        var pages = new HashSet<long>();
        foreach (var item in block.Items)
            foreach (var party in item.Parties)
            {
                long id = PersonId(party);
                if (id == 0) continue;
                long first = id / PersonPages.Width;
                long last = (id + Extent(item, party) - 1) / PersonPages.Width;
                if (last - first > 64)
                    for (long group = first / 1024; group <= last / 1024; group++) pages.Add(~group);
                else for (long p = first; p <= last; p++) pages.Add(p);
            }
        var volume = new Volume(block, true) { Pages = pages.ToArray(), Protected = HasMemorial(block) };
        RegisterMemory(shelf,volume);
    }

    private void RegisterMemory(MemoryShelf shelf, Volume volume)
    {
        shelf.Sealed.Add(volume.First, volume);
        if (shelf != memory[(int)Retention.Pinned] ) shelf.Reclaimable.Add(volume.First);
        QueueVolume(volume, true);
        foreach (long page in volume.Pages)
        {
            if (!byPage.TryGetValue(page, out var set)) byPage[page] = set = new HashSet<Volume>();
            set.Add(volume);
        }
    }

    /// <summary>纪念也覆盖区间中间的编号。按卷保护，避免复制整户或拆散共同父母。</summary>
    private bool HasMemorial(Block block)
    {
        if (protectedPeople.Count == 0) return false;
        foreach (var item in block.Items)
            foreach (var party in item.Parties)
            {
                long first = PersonId(party);
                if (first <= 0) continue;
                int count = Extent(item, party);
                if (count == 1 && protectedPeople.Contains(first)) return true;
                if (count > 1)
                    foreach (var id in protectedPeople.GetViewBetween(first, first+count-1))
                        if (Present(item,id-first)) return true;
            }
        return false;
    }

    private static bool Present(Fact item, long offset) => item.Kind != "Contacts" ||
        item.Reason.Length != 0 || (item.Values != null ? item.Values[offset] != 0 :
            BitConverter.ToInt32(Convert.FromBase64String(item.Subject), (int)offset * sizeof(int)) != 0);

    /// <summary>旧人新设纪念或撤销时仅重查所在页。尾块到封卷时统一判定。</summary>
    private void WatchMemories(string key, bool enabled)
    {
        long id = PersonId(new Witness(key, null));
        if (id <= 0) return;
        if (enabled) protectedPeople.Add(id);
        else protectedPeople.Remove(id);
        foreach (long page in new[] { id / PersonPages.Width, ~(id / BroadWidth) })
        {
            if (!byPage.TryGetValue(page, out var entries)) continue;
            foreach (var volume in entries)
                for (int i = 1; i < memory.Length; i++)
                {
                    var shelf = memory[i];
                    if (!shelf.Sealed.ContainsKey(volume.First)) continue;
                    volume.Protected = HasMemorial(Open(volume));
                    shelf.Reclaimable.Add(volume.First);
                    break;
                }
        }
    }

    /// <summary>先丢弃普通批次的详细区间，其次是谱系和小传。保留同一史册的世纪总计。</summary>
    private void Trim()
    {
        for (int i = memory.Length - 1; i > 0 && memoryBytes > budget / 2; i--)
        {
            var shelf = memory[i];
            while (shelf.Reclaimable.Count > 0 && memoryBytes > budget / 2)
            {
                var oldest = shelf.Sealed[shelf.Reclaimable.Min];
                if (oldest.Pending != null) break;
                shelf.Reclaimable.Remove(oldest.First);
                var kept = oldest.Protected ? KeepWatched(Open(oldest)) : null;
                if (kept?.Items.Count == oldest.Count && kept.Items.SequenceEqual(Open(oldest).Items)) continue;
                shelf.Sealed.Remove(oldest.First);
                memoryBytes -= oldest.Size;
                reduced[i] += oldest.Count - (kept?.Items.Count ?? 0);
                foreach (long page in oldest.Pages)
                {
                    var set = byPage[page];
                    set.Remove(oldest);
                    if (set.Count == 0) byPage.Remove(page);
                }
                if (kept?.Items.Count > 0)
                {
                    kept.Compress();
                    Seal(shelf,kept);
                    shelf.Reclaimable.Remove(kept.Items[0].Id);
                }
            }
        }
        TrimPublic();
    }

    /// <summary>锁内取卷引用和尾部快照，解压与个人匹配在锁外完成。</summary>
    public Fact[] Memories(long id, int until = int.MaxValue)
    {
        if (id <= 0) return Array.Empty<Fact>();
        var result = new List<Fact>();
        Volume[] local, large;
        lock (sync)
        {
            local = byPage.TryGetValue(id / PersonPages.Width, out var set) ? set.ToArray() : Array.Empty<Volume>();
            large = byPage.TryGetValue(~(id / BroadWidth), out var broad) ? broad.ToArray() : Array.Empty<Volume>();
            foreach (var shelf in memory) Add(shelf.Tail);
        }
        foreach (var volume in local) Add(Open(volume));
        foreach (var volume in large)
            if (Array.IndexOf(local, volume) < 0) Add(Open(volume));
        result.Sort((a, b) => b.Id.CompareTo(a.Id));
        return result.ToArray();

        void Add(Block block)
        {
            foreach (var item in block.Items)
            {
                if (item.At.Year > until) continue;
                for (int i = 0; i < item.Parties.Count; i++)
                {
                    var party = item.Parties[i];
                    long first = PersonId(party);
                    if (first <= 0 || id < first || id - first >= Extent(item, party) || !Present(item,id-first)) continue;
                    result.Add(item);
                    break;
                }
            }
        }
    }

    /// <summary>存档只重打发生变化的尾块，旧块已封存。</summary>
    private void SaveMemories(ChronicleArchive archive, WorldBlockFile file)
    {
        archive.Departures = new SortedDictionary<int,long>(departures);
        archive.SealedCounts = memory.Select(s => s.Sealed.Count).ToArray();
        archive.MemorySerial = memorySerial;
        archive.HistoryBudget = budget;
        archive.Reduced = (long[])reduced.Clone();
        archive.Memories = memory.Select(s => (file == null ? s.Sealed.Values.Select(v => v.Export()) : Array.Empty<string>()).Concat(s.Tail.Items.Count == 0 ?
            Array.Empty<string>() : new[] { s.Tail.Pack() }).ToArray()).ToArray();
    }

    /// <summary>旧档没有人物留影段。按原层级和序号重建新档的索引。</summary>
    private void LoadMemories(ChronicleArchive archive)
    {
        if (archive.Memories == null) return;
        if (archive.Memories.Length != memory.Length || archive.Reduced?.Length != memory.Length || archive.HistoryBudget < 1024)
            throw new InvalidDataException("历史资料目录损坏");
        if (archive.Departures != null) foreach (var kv in archive.Departures) departures.Add(kv.Key, kv.Value);
        if (archive.SealedCounts != null && archive.SealedCounts.Length != memory.Length) throw new InvalidDataException("分卷层级有误");
        memorySerial = archive.MemorySerial;
        budget = archive.HistoryBudget;
        archive.Reduced.CopyTo(reduced, 0);
        for (int i = 0; i < memory.Length; i++)
        {
            long previous = 0;
            var shelf = memory[i];
            int position = 0;
            foreach (var block in DecodeBlocks(archive.Memories[i]))
            {
                if (shelf.Tail.Items.Count > 0) throw new InvalidDataException("历史资料尾块错位");
                foreach (var item in block.Items)
                {
                    if (item.Id <= previous || item.Id > memorySerial || PersonId(item.Lead) == 0 || Extent(item, item.Lead) <= 0)
                        throw new InvalidDataException("人物资料编号错误");
                    foreach (var party in item.Parties)
                        if (PersonId(party) > long.MaxValue - Extent(item, party)) throw new InvalidDataException("历史区间越界");
                    previous = item.Id;
                }
                bool sealedBlock = archive.SealedCounts == null ? block.Items.Count == BlockSize : archive.Directory == null && position < archive.SealedCounts[i];
                position++;
                if (sealedBlock) Seal(shelf, block);
                else shelf.Tail = block;
            }
        }
        Trim();
    }

    /// <summary>大批旧卷并行校验，按原序交付，每次只保留一批解压结果。</summary>
    private static IEnumerable<Block> DecodeBlocks(string[] data)
    {
        for (int start = 0; start < data.Length; start += 16)
        {
            var batch = new Block[Math.Min(16, data.Length - start)];
            if (batch.Length < 4)
                for (int i = 0; i < batch.Length; i++) batch[i] = Block.Unpack(data[start + i], true);
            else Parallel.For(0, batch.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 },
                i => batch[i] = Block.Unpack(data[start + i], true));
            foreach (var item in batch) yield return item;
        }
    }
}
