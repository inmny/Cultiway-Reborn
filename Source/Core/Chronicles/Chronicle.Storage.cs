using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace Cultiway.Core.Chronicles;

/// <summary>世界存档段。完整块复用压缩文本，当前尾块仅在变更后重新生成。</summary>
public sealed class ChronicleArchive
{
    public long Last;
    public int NormalLimit, MajorLimit;
    public string[] Watch;
    public SortedDictionary<int, Dictionary<string, long>> Periods;
    public string[] Ordinary;
    public string[] Milestones;
    public string[] Earlier;
    /// <summary>按保留级别分别封卷，旧档缺省为空。</summary>
    public string[][] Memories;
    public long MemorySerial, HistoryBudget;
    public long[] Reduced;
}

public sealed partial class Chronicle
{
    private const int BlockSize = 128;
    private readonly Shelf ordinary;
    private readonly Shelf milestones;

    /// <summary>分开轮换日常与重要记录，避免普通交付冲掉百年大事。</summary>
    private sealed class Shelf(int capacity)
    {
        internal readonly int Limit = Math.Max(1, capacity);
        internal readonly Queue<Block> Blocks = new();
        internal Block Tail;
    }

    /// <summary>旧卷只在访问时解开。散列仅用于排除无关块，命中后仍比对原键。</summary>
    private sealed class Volume(Block block)
    {
        internal readonly string Data = block.Pack();
        internal readonly int Count = block.Items.Count;
        internal bool Protected;
        internal long[] Pages;
        internal readonly long First = block.Items[0].Id;
        internal readonly long Last = block.Items[block.Items.Count - 1].Id;
        internal readonly int[] names = block.Items.SelectMany(Keys).Select(k => k.GetHashCode()).Distinct().OrderBy(x => x).ToArray();
        internal bool Includes(string key) => string.IsNullOrEmpty(key) || Array.BinarySearch(names, key.GetHashCode()) >= 0;
    }

    // 每份存档独立缓存少量旧卷。查询线程不在索引锁内解压。
    private readonly (Volume Volume, Block Block)[] recent = new (Volume, Block)[4];
    private int victim;
    private Block Open(Volume volume)
    {
        lock (recent)
            foreach (var entry in recent)
                if (entry.Volume == volume) return entry.Block;
        var block = Block.Unpack(volume.Data, true);
        lock (recent)
        {
            recent[victim] = (volume, block);
            victim = (victim + 1) % recent.Length;
        }
        return block;
    }

    private readonly List<Volume> volumes = new();
    // 旧卷按键直接定位，哈希碰撞仍按原始见证人复核。
    private readonly Dictionary<int, List<Volume>> past = new();
    private void IndexVolume(Block block)
    {
        var volume = new Volume(block) { Protected = block.Items.Any(x => x.Parties.Any(p => watched.Contains(p.Key))) };
        volumes.Add(volume);
        archived += volume.Count;
        earlierBytes += volume.Data.Length;
        foreach (int hash in volume.names)
        {
            if (!past.TryGetValue(hash, out var list)) past[hash] = list = new List<Volume>();
            list.Add(volume);
        }
    }

    private void Unindex(Volume volume)
    {
        foreach (int hash in volume.names)
        {
            var list = past[hash];
            list.Remove(volume);
            if (list.Count == 0) past.Remove(hash);
        }
    }

    private long archived;
    public long Summarized { get { lock (sync) return sequence - facts.Count - archived; } }

    private void Store(Fact fact)
    {
        var shelf = fact.Major ? milestones : ordinary;
        if (shelf.Tail == null || shelf.Tail.Items.Count == BlockSize)
        {
            if (shelf.Blocks.Count == shelf.Limit)
            {
                var oldest = shelf.Blocks.Dequeue();
                if (fact.Major)
                {
                    IndexVolume(oldest);
                    Trim();
                }
                // 退到世纪合计前，按本人、活动和阶段保留有意义的最后一次结果。
                if (!fact.Major)
                {
                    foreach (var group in oldest.Items.Where(x => PersonId(x.Lead) > 0 && x.Kind is
                        "Study" or "Failed" or "FoundingPlan" or "Settle" or "Graduate" or "JoinMaster" or "Born")
                        .GroupBy(x => (x.Lead.Key, x.Kind, x.Subject, x.Process, x.At.Year / 20)))
                    {
                        var point = group.Last();
                        Remember(new Fact(point.At, "TurningPoint", point.Parties.ToArray(), point.Subject, point.Value,
                            point.Kind, reason: point.Id.ToString()), Retention.Lineage);
                    }
                }
                foreach (var old in oldest.Items) Evict(old);
            }
            shelf.Blocks.Enqueue(shelf.Tail = new Block());
        }
        shelf.Tail.Items.Add(fact);
        shelf.Tail.Encoded = null;
    }

    /// <summary>按块压缩名称与身份重复的事实，避免为每位读者持久化一篇正文。</summary>
    private sealed class Block
    {
        internal readonly List<Fact> Items = new(BlockSize);
        internal string Encoded;

        internal string Pack()
        {
            if (Encoded != null) return Encoded;
            using var stream = new MemoryStream();
            using (var gzip = new GZipStream(stream, CompressionLevel.Fastest, true))
            using (var output = new BinaryWriter(gzip, Encoding.UTF8))
            {
                // 正数是首版块长。新版的标识放在块内，旧卷无须全量重新打包。
                output.Write(-2);
                output.Write(Items.Count);
                foreach (var f in Items)
                {
                    output.Write(f.Id);
                    output.Write(f.At.Time);
                    output.Write(f.At.Year);
                    output.Write(f.At.Space);
                    output.Write(f.At.Local);
                    output.Write(f.At.X);
                    output.Write(f.At.Y);
                    output.Write(f.Kind);
                    output.Write(f.Subject);
                    output.Write(f.Value);
                    output.Write(f.Process);
                    output.Write(f.Cause);
                    output.Write(f.Reason);
                    output.Write((byte)f.Links.Count);
                    for (int i = 0; i < f.Links.Count; i++)
                    {
                        output.Write(f.Links[i].Id);
                        output.Write((byte)f.Links[i].Relation);
                    }
                    output.Write((byte)f.Parties.Count);
                    foreach (var person in f.Parties)
                    {
                        output.Write(person.Key);
                        output.Write(person.Name);
                        output.Write(person.Role);
                    }
                }
            }
            return Encoded = Convert.ToBase64String(stream.GetBuffer(), 0, checked((int)stream.Length));
        }

        internal static Block Unpack(string text, bool major)
        {
            var block = new Block { Encoded = text };
            using var bytes = new MemoryStream(Convert.FromBase64String(text));
            using var gzip = new GZipStream(bytes, CompressionMode.Decompress);
            using var input = new BinaryReader(gzip, Encoding.UTF8);
            int count = input.ReadInt32();
            bool extended = count == -2;
            if (extended) count = input.ReadInt32();
            if (count < 1 || count > BlockSize) throw new InvalidDataException("史册块长度错误");
            for (int i = 0; i < count; i++)
            {
                long id = input.ReadInt64();
                var at = new HistoryStamp(input.ReadDouble(), input.ReadInt32(), input.ReadInt64(), input.ReadDouble(),
                    input.ReadInt32(), input.ReadInt32());
                string kind = input.ReadString(), subject = input.ReadString();
                int amount = input.ReadInt32();
                string process = input.ReadString();
                long cause = input.ReadInt64();
                if (cause < 0 || cause >= id) throw new InvalidDataException("史册因果倒置");
                string reason = extended ? input.ReadString() : "";
                int length = extended ? input.ReadByte() : 0;
                var links = length == 0 ? null : new HistoryLink[length];
                for (int j = 0; j < length; j++)
                {
                    var link = new HistoryLink(input.ReadInt64(), (HistoryRelation)input.ReadByte());
                    if (!ValidLink(link, id - 1)) throw new InvalidDataException("史册前事无效");
                    links[j] = link;
                }
                var parties = new Witness[input.ReadByte()];
                for (int p = 0; p < parties.Length; p++)
                    parties[p] = new Witness(input.ReadString(), input.ReadString(), input.ReadString());
                block.Items.Add(new Fact(id, new Fact(at, kind, parties, subject, amount, process, cause, reason: reason, links: links), major));
            }
            if (gzip.ReadByte() != -1) throw new InvalidDataException("史册块末尾有多余数据");
            return block;
        }
    }

    public ChronicleArchive Capture()
    {
        lock (sync)
        {
            var archive = new ChronicleArchive
            {
                NormalLimit = ordinary.Limit,
                MajorLimit = milestones.Limit,
                Last = sequence,
                Watch = watched.ToArray(),
                Periods = new(),
                Earlier = volumes.Select(v => v.Data).ToArray(),
                Ordinary = ordinary.Blocks.Select(b => b.Pack()).ToArray(),
                Milestones = milestones.Blocks.Select(b => b.Pack()).ToArray()
            };
            foreach (var pair in centuries) archive.Periods.Add(pair.Key, new(pair.Value));
            SaveMemories(archive);
            return archive;
        }
    }

    /// <summary>先在新实例完整校验，避免坏档污染正在读取的历史。</summary>
    public static Chronicle Restore(ChronicleArchive archive)
    {
        var book = new Chronicle(archive.NormalLimit, archive.MajorLimit) { sequence = archive.Last };
        foreach (var key in archive.Watch) book.Watch(key, true);
        foreach (var period in archive.Periods) book.centuries.Add(period.Key, new(period.Value));
        void Load(Shelf shelf, string[] source, bool major)
        {
            if (source.Length > shelf.Limit) throw new InvalidDataException("史册块数超限");
            long last = 0;
            foreach (string text in source)
            {
                var block = Block.Unpack(text, major);
                foreach (var item in block.Items)
                {
                    if (item.Id <= last || item.Id > archive.Last) throw new InvalidDataException("史册顺序错误");
                    last = item.Id;
                }
                shelf.Blocks.Enqueue(shelf.Tail = block);
            }
        }
        long previous = 0;
        foreach (var block in DecodeBlocks(archive.Earlier ?? Array.Empty<string>()))
        {
            foreach (var entry in block.Items)
            {
                if (entry.Id <= previous || entry.Id > archive.Last) throw new InvalidDataException("史册旧卷错位");
                previous = entry.Id;
            }
            book.IndexVolume(block);
        }
        Load(book.ordinary, archive.Ordinary, false);
        Load(book.milestones, archive.Milestones, true);
        if (book.milestones.Blocks.Count > 0 && previous >= book.milestones.Blocks.Peek().Items[0].Id)
            throw new InvalidDataException("史册旧卷重复");
        foreach (var f in book.ordinary.Blocks.Concat(book.milestones.Blocks).SelectMany(b => b.Items).OrderBy(f => f.Id))
            book.Index(f);
        book.LoadMemories(archive);
        book.Trim();
        return book;
    }
}
