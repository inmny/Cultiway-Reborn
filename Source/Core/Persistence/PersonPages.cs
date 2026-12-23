using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Cultiway.Core.Persistence;

/// <summary>编号固定的个人列。写入只替换受影响的页，已经发布给查询线程的片段保持只读。</summary>
internal sealed partial class PersonPages : IDisposable
{
    internal const int Width = 4096;
    /// <summary>提交完整一代后推进。旧模拟结果不得覆盖后写入的个人差异。</summary>
    internal long Revision { get; private set; }
    private const string Key = "Cultiway.People.Pages.1";
    private readonly Dictionary<string, Dictionary<long, Piece[]>> columns = new(StringComparer.Ordinal);
    // 仅登记每块实际占用的列和页数。万年轮换后整块清空时无需继续保存空目录。
    private readonly Dictionary<long, Dictionary<string, int>> fieldsByBlock = new();
    private readonly HashSet<long> dirty = new();
    private readonly HashSet<long> saved = new();
    private readonly Dictionary<long, string> blocks = new();
    private const int BlockPages = 32;
    // 复用最近一次完整文件中的块。文件句柄允许原版原子更名与删除，内容改变时重新编码。
    private FileStream previousFile;
    private Dictionary<long, (long Offset, int Length, byte[] Digest)> directory = new();
    private const int BatchBytes = 16 * 1024 * 1024;
    private const int BatchCount = 12;
    internal IEnumerable<string> Keys => columns.Keys;
    private readonly HashSet<string> mutable = new(StringComparer.Ordinal);
    internal IEnumerable<string> MutableFields => mutable;
    internal bool ContainsField(string field) => columns.TryGetValue(field, out var pages) && pages.Count != 0;
    /// <summary>参与经历按页反查，查询一个人只检查该页实际出现过的经历。</summary>
    private readonly Dictionary<long, HashSet<string>> histories = new();

    internal IEnumerable<string> HistoryFields(long id) => histories.TryGetValue(id / Width, out var keys)
        ? keys : Array.Empty<string>();

    private void LinkHistory(string key, long page)
    {
        if (!key.StartsWith("history.", StringComparison.Ordinal)) { mutable.Add(key); return; }
        if (!histories.TryGetValue(page, out var keys)) histories.Add(page, keys = new());
        keys.Add(key);
    }

    /// <summary>只追加的历史超过预算后写入当前进程临时文件。查询线程各自只保留最近读取的一个片段。</summary>
    internal sealed class Backing : IDisposable
    {
        private readonly FileStream file = new(Path.Combine(Path.GetTempPath(), "cultiway-" + Guid.NewGuid().ToString("N") + ".pages"),
            FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 65536, FileOptions.DeleteOnClose);
        [ThreadStatic] private static byte[] buffer;
        [ThreadStatic] private static WeakReference<Piece> recent;
        private bool closed;

        internal void Add(Piece piece)
        {
            lock (file)
            {
                piece.Offset = file.Seek(0, SeekOrigin.End);
                file.Write(piece.Small, 0, piece.Count);
                piece.Disk = this;
                piece.Small = null;
            }
        }

        internal byte[] Read(Piece piece)
        {
            if (recent != null && recent.TryGetTarget(out var previous) && previous == piece) return buffer;
            buffer ??= new byte[Width];
            lock (file)
            {
                if (closed) throw new OperationCanceledException("世界已经切换");
                file.Position = piece.Offset;
                int read = 0;
                while (read < piece.Count)
                {
                    int count = file.Read(buffer, read, piece.Count - read);
                    if (count == 0) throw new EndOfStreamException();
                    read += count;
                }
            }
            if (recent == null) recent = new WeakReference<Piece>(piece);
            else recent.SetTarget(piece);
            return buffer;
        }

        public void Dispose()
        {
            lock (file)
            {
                closed = true;
                file.Dispose();
            }
        }
    }

    private Backing backing;
    private long historyBytes;
    public void Dispose()
    {
        previousFile?.Dispose();
        previousFile = null;
        backing?.Dispose();
    }

    private Piece Retain(string key, Piece part)
    {
        if (part.Small == null || !key.StartsWith("history.", StringComparison.Ordinal)) return part;
        historyBytes += part.Count;
        if (historyBytes > 256L * 1024 * 1024) (backing ??= new Backing()).Add(part);
        return part;
    }

    /// <summary>一段相同的组件资料，或按编号连续存放的数值。空组件是明确的移除记录。</summary>
    internal sealed class Piece
    {
        public long First;
        /// <summary>大编号关系以首号加页内差值保存，旧列基址为零。</summary>
        internal long Basis;
        internal long PartnerEnd;
        internal ulong[] Removed;
        internal int RemovedCount;
        internal bool Excluded(long id) => Removed != null && SelectionPage.IsSet(Removed,id);
        internal Piece WithMask(ulong[] mask, int count)
        {
            var copy = (Piece)MemberwiseClone();
            copy.Removed = mask;
            copy.RemovedCount += count;
            copy.Summary = null;
            return copy;
        }
        public int Count;
        public JObject Value;
        public int[] Numbers;
        public byte[] Small;
        internal Backing Disk;
        internal long Offset;
        internal bool Numeric => Numbers != null || Small != null || Disk != null;
        internal int Number(long id) => Numbers != null ? Numbers[id - First] : (Small ?? Disk.Read(this))[id - First];
        /// <summary>先筛再排。只在整段参加排行时缓存统计，写入产生新片段，旧快照仍能读取旧统计。</summary>
        internal sealed class Bounds(long sum, int minimum, int maximum)
        {
            internal readonly long Sum = sum;
            internal readonly int Minimum = minimum, Maximum = maximum;
        }
        internal volatile Bounds Summary;
        internal long End => First + Count;
        internal Piece Slice(long first, long end)
        {
            int count = checked((int)(end - first));
            var slice = new Piece { First = first, Count = count, Value = Value, Basis = Basis, PartnerEnd = PartnerEnd };
            if (Removed != null)
            {
                slice.Removed = Removed;
                for(long id=first;id<end;id++) if (Excluded(id)) slice.RemovedCount++;
            }
            if (!Numeric) return slice;
            int offset = (int)(first - First);
            if (Numbers == null)
            {
                slice.Small = new byte[count];
                Array.Copy(Small ?? Disk.Read(this), offset, slice.Small, 0, count);
                return slice;
            }
            // 切页时顺带统计上下界。共享段发生写入后会换掉整个片段，旧快照继续沿用旧摘要。
            long sum = 0;
            int low = int.MaxValue, high = int.MinValue;
            for (int i = offset; i < offset + count; i++)
            {
                int value = Numbers[i];
                sum += value;
                if (value < low) low = value;
                if (value > high) high = value;
            }
            if (Basis == 0 && Removed == null && count >= 64) slice.Summary = new Bounds(sum, low, high);
            if (low < 0 || high > byte.MaxValue)
            {
                slice.Numbers = new int[count];
                Array.Copy(Numbers, offset, slice.Numbers, 0, count);
            }
            else
            {
                slice.Small = new byte[count];
                for (int i = 0; i < count; i++) slice.Small[i] = (byte)Numbers[offset + i];
            }
            return slice;
        }
    }

    /// <summary>覆盖连续人物。先分好页并复制外部数组，调用者后续修改数组不会污染人物。</summary>
    internal void Write(string key, long first, int count, JObject data = null, int[] numbers = null, bool erase = false, long basis = 0)
    {
        if (first <= 0 || count < 1 || first > long.MaxValue - count || numbers != null && numbers.Length != count)
            throw new ArgumentOutOfRangeException(nameof(count));
        if (!columns.TryGetValue(key, out var pages))
        {
            if (erase) return;
            columns.Add(key, pages = new());
        }
        var input = new Piece { First = first, Count = count, Value = data, Numbers = numbers, Basis = basis, PartnerEnd = basis > 0 ? first + count : 0 };
        // 先完成跨页切片和可能失败的临时写入。整批准备好后才替换，读者始终看到完整的一代。
        var changes = new List<(long Page, Piece[] Parts)>();
        for (long at = first; at < input.End;)
        {
            long page = at / Width;
            long end = at + Math.Min(input.End - at, Width - at % Width);
            var result = new List<Piece>();
            if (pages.TryGetValue(page, out var previous))
                foreach (var part in previous)
                {
                    if (part.End <= at || part.First >= end) result.Add(part);
                    else
                    {
                        if (part.First < at) result.Add(part.Slice(part.First, at));
                        if (part.End > end) result.Add(part.Slice(end, part.End));
                    }
                }
            if (!erase) result.Add(Retain(key, input.Slice(at, end)));
            result.Sort((a,b) => a.First.CompareTo(b.First));
            changes.Add((page, result.ToArray()));
            at = end;
        }
        Publish(key, pages, changes);
    }

    private void TrackPage(long page, string key, int change)
    {
        long block = page / BlockPages;
        if (!fieldsByBlock.TryGetValue(block, out var fields)) fieldsByBlock.Add(block, fields = new());
        fields.TryGetValue(key, out int count);
        if (count + change > 0) fields[key] = count + change;
        else fields.Remove(key);
        if (fields.Count == 0) fieldsByBlock.Remove(block);
    }

    private void Publish(string key, Dictionary<long, Piece[]> pages, List<(long Page, Piece[] Parts)> changes)
    {
        foreach (var change in changes)
        {
            if (change.Parts.Length == 0)
            {
                if (pages.Remove(change.Page)) TrackPage(change.Page, key, -1);
                if (histories.TryGetValue(change.Page,out var keys) && keys.Remove(key) && keys.Count==0)
                    histories.Remove(change.Page);
            }
            else
            {
                if (!pages.ContainsKey(change.Page)) TrackPage(change.Page, key, 1);
                pages[change.Page] = change.Parts;
                LinkHistory(key, change.Page);
            }
            long block = change.Page / BlockPages;
            dirty.Add(block);
            directory.Remove(block);
        }
        if (pages.Count == 0 && key.StartsWith("history.",StringComparison.Ordinal)) columns.Remove(key);
        Revision++;
    }

    /// <summary>仅访问与查询区间相交的页。长区间上的罕见资料从已有页开始找。</summary>
    internal IEnumerable<Piece> OrderedRange(string key, long first, long end)
    {
        var pieces = Range(key, first, end);
        return columns.TryGetValue(key, out var pages) && (end - 1) / Width - first / Width > pages.Count * 2L
            ? pieces.OrderBy(piece => piece.First) : pieces;
    }

    internal IEnumerable<Piece> Range(string key, long first, long end)
    {
        if (!columns.TryGetValue(key, out var pages) || end <= first) yield break;
        long start = first / Width, last = (end - 1) / Width;
        if (last - start > pages.Count * 2L)
        {
            foreach (var pair in pages)
                if (pair.Key >= start && pair.Key <= last)
                    foreach (var piece in pair.Value)
                        if (piece.End > first && piece.First < end) yield return piece;
            yield break;
        }
        for (long page = start; page <= last; page++)
            if (pages.TryGetValue(page, out var pieces))
                foreach (var piece in pieces)
                    if (piece.End > first && piece.First < end) yield return piece;
    }

    /// <summary>完整组件覆盖旧的字段增量，只删除相交的槽位。</summary>
    internal void ResetFields(string component, long first, int count)
    {
        foreach (var key in columns.Keys)
            if (key.StartsWith(component + ".", StringComparison.Ordinal) && Range(key, first, first + count).Any())
                Write(key, first, count, erase: true);
    }

    internal Piece At(string key, long id)
    {
        if (!columns.TryGetValue(key, out var pages) || !pages.TryGetValue(id / Width, out var pieces)) return null;
        int lo = 0, hi = pieces.Length - 1;
        while (lo <= hi)
        {
            int mid = lo + (hi - lo) / 2;
            var piece = pieces[mid];
            if (id < piece.First) hi = mid - 1;
            else if (id >= piece.End) lo = mid + 1;
            else return piece.Excluded(id) ? null : piece;
        }
        return null;
    }

    /// <summary>已经移交演员的原版字段和组件只由演员写回。经历与长期关系保留在原页。</summary>
    internal void Detach(long id)
    {
        foreach (string key in columns.Keys)
            if ((key.StartsWith("person.", StringComparison.Ordinal) || key.StartsWith("actor.", StringComparison.Ordinal) ||
                key.StartsWith("custom.", StringComparison.Ordinal)) && At(key,id) != null)
                Write(key, id, 1, erase: true);
    }

    /// <summary>小档嵌入原版自定义数据。大档直接追加到同一个临时地图文件，沿用原版的替换时点。</summary>
    private const string Tail = "pages-v1/";
    private const long Signature = 0x3147505743594c43;
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SaveCustomData,PersonPages> incoming = new();
    [ThreadStatic] internal static bool SavingFile;

    [ThreadStatic] private static int lastLength;

    private byte[] Encode(long block)
    {
        // 沿用最近一块的量级，避免稠密列每次从 256 字节反复翻倍。
        using var stream = new MemoryStream(Math.Min(2 * 1024 * 1024, lastLength));
        using var writer = new BinaryWriter(stream);
        var raw = new byte[Width * sizeof(int)];
        foreach (var field in fieldsByBlock[block].Keys)
            for (long page = block * BlockPages; page < (block + 1) * BlockPages; page++)
            {
                if (!columns[field].TryGetValue(page, out var pieces)) continue;
                foreach (var part in pieces)
                {
                    writer.Write(field);
                    writer.Write(part.First);
                    writer.Write(part.Count);
                    if (part.Removed != null)
                    {
                        writer.Write((byte)6);
                        foreach (ulong value in part.Removed) writer.Write(value);
                    }
                    if (part.Numbers != null && part.Basis > 0)
                    {
                        writer.Write((byte)5);
                        writer.Write(part.Basis);
                        writer.Write(part.PartnerEnd);
                        NumberColumn.Write(writer,part.Numbers);
                    }
                    else if (part.Small != null || part.Disk != null)
                    {
                        writer.Write((byte)(part.Basis == 0 ? 2 : 4));
                        if (part.Basis != 0) writer.Write(part.Basis);
                        writer.Write(part.Small ?? part.Disk.Read(part), 0, part.Count);
                    }
                    else if (part.Numbers != null)
                    {
                        writer.Write((byte)(part.Basis == 0 ? 1 : 3));
                        if (part.Basis != 0) writer.Write(part.Basis);
                        int length = part.Count * sizeof(int);
                        Buffer.BlockCopy(part.Numbers, 0, raw, 0, length);
                        writer.Write(raw, 0, length);
                    }
                    else
                    {
                        writer.Write((byte)0);
                        writer.Write(part.Value?.ToString(Formatting.None) ?? "");
                    }
                }
            }
        lastLength = (int)stream.Length;
        return stream.ToArray();
    }

    internal void Save(SaveCustomData target)
    {
        saved.RemoveWhere(id => !fieldsByBlock.ContainsKey(id));
        foreach (long id in dirty)
        {
            if (fieldsByBlock.ContainsKey(id)) saved.Add(id);
            else if (blocks.Remove(id)) target.set(Key + "." + id, "");
        }
        if (SavingFile && saved.Count >= 4)
        {
            foreach (long block in blocks.Keys) target.set(Key + "." + block, "");
            blocks.Clear();
            target.set(Key, Tail + saved.Count);
            return;
        }
        using var hash = SHA256.Create();
        foreach (long block in saved)
        {
            if (dirty.Contains(block) || !blocks.TryGetValue(block, out string encoded))
            {
                var bytes = Encode(block);
                encoded = Convert.ToBase64String(hash.ComputeHash(bytes)) + Convert.ToBase64String(bytes);
                blocks[block] = encoded;
            }
            target.set(Key + "." + block, encoded);
        }
        target.set(Key, JsonConvert.SerializeObject(saved.OrderBy(x => x)));
        dirty.Clear();
    }

    private sealed class Chunk(long id)
    {
        internal readonly long Id = id;
        internal byte[] Data, Digest;
    }

    private static void Process(List<Chunk> chunks, Action<Chunk> action)
    {
        if (chunks.Count < 3)
        {
            foreach (var chunk in chunks) action(chunk);
        }
        else Performance.SimulationWorkerPool.Instance.RunIndexed(0, chunks.Count, i => action(chunks[i]));
    }

    internal static byte[] Checksum(byte[] data)
    {
        using var hash = SHA256.Create();
        return hash.ComputeHash(data);
    }

    // 只在存档边界并行读冻结的列。读取上一份文件和发布新文件均在调用线程。
    private void Freeze(Chunk chunk)
    {
        if (chunk.Data != null && Checksum(chunk.Data).SequenceEqual(chunk.Digest)) return;
        chunk.Data = Encode(chunk.Id);
        chunk.Digest = Checksum(chunk.Data);
    }

    private void Reuse(Chunk chunk)
    {
        if (previousFile == null || !directory.TryGetValue(chunk.Id, out var entry)) return;
        try
        {
            previousFile.Position = entry.Offset;
            var bytes = new byte[entry.Length];
            for (int read = 0; read < bytes.Length;)
            {
                int n = previousFile.Read(bytes, read, bytes.Length - read);
                if (n == 0) return;
                read += n;
            }
            chunk.Data = bytes;
            chunk.Digest = entry.Digest;
        }
        catch (IOException) { previousFile.Dispose(); previousFile = null; }
    }

    /// <summary>写完所有页和尾标才替换缓存。失败时原资料仍可重试。</summary>
    internal void Append(string file)
    {
        if (!SavingFile || saved.Count < 4) return;
        var next = new Dictionary<long, (long, int, byte[])>();
        var chunks = new List<Chunk>(BatchCount);
        using (var output = new FileStream(file, FileMode.Append, FileAccess.Write, FileShare.None))
        using (var writer = new BinaryWriter(output))
        {
            long start = output.Position;
            int bytes = 0;
            foreach (long block in saved.OrderBy(x => x))
            {
                var chunk = new Chunk(block);
                Reuse(chunk);
                chunks.Add(chunk);
                bytes += chunk.Data?.Length ?? 0;
                if (chunks.Count >= BatchCount || bytes >= BatchBytes) Flush();
            }
            if (chunks.Count != 0) Flush();
            writer.Write(start);
            writer.Write(Signature);

            void Flush()
            {
                Process(chunks, Freeze);
                foreach (var chunk in chunks)
                {
                    writer.Write(chunk.Id);
                    writer.Write(chunk.Data.Length);
                    writer.Write(chunk.Digest);
                    next.Add(chunk.Id, (output.Position, chunk.Data.Length, chunk.Digest));
                    writer.Write(chunk.Data);
                }
                chunks.Clear();
                bytes = 0;
            }
        }
        previousFile?.Dispose();
        previousFile = null;
        directory = next;
        dirty.Clear();
        try { previousFile = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); }
        catch (IOException) { directory.Clear(); }
        catch (UnauthorizedAccessException) { directory.Clear(); }
    }

    /// <summary>只对独立的二进制块并行校验，按原编号顺序解码。失败立即释放临时历史文件。</summary>
    internal static void Prepare(SaveCustomData source, string folder)
    {
        if (source == null) return;
        long pagesEnd = WorldBlockFile.Prepare(source, folder);
        source.get(Key, out string index, "");
        if (string.IsNullOrEmpty(index) || !index.StartsWith(Tail, StringComparison.Ordinal)) return;
        if (string.IsNullOrEmpty(folder)) throw new InvalidDataException("请从完整的地图文件加载人物资料");
        using var input = File.OpenRead(Path.Combine(folder, "map.wbox"));
        using var reader = new BinaryReader(input);
        if (pagesEnd == 0) pagesEnd = input.Length;
        input.Position = pagesEnd - 16;
        long start = reader.ReadInt64();
        if (reader.ReadInt64() != Signature || start <= 0 || start >= pagesEnd - 16) throw new InvalidDataException("缺少人物资料尾标");
        input.Position = start;
        var store = new PersonPages();
        int count = int.Parse(index.Substring(Tail.Length));
        var chunks = new List<Chunk>(BatchCount);
        try
        {
            for (int i = 0; i < count;)
            {
                int bytes = 0;
                do
                {
                    long block = reader.ReadInt64();
                    int length = reader.ReadInt32();
                    if (length < 0 || length > pagesEnd - input.Position - 48 || !store.saved.Add(block))
                        throw new InvalidDataException("人物资料块损坏");
                    chunks.Add(new Chunk(block) { Digest = reader.ReadBytes(32), Data = reader.ReadBytes(length) });
                    bytes += length;
                    i++;
                } while (i < count && chunks.Count < BatchCount && bytes < BatchBytes);
                Process(chunks, chunk =>
                {
                    if (!Checksum(chunk.Data).SequenceEqual(chunk.Digest))
                        throw new InvalidDataException("人物资料校验失败 " + chunk.Id);
                });
                foreach (var chunk in chunks) store.Decode(chunk.Id, chunk.Data);
                chunks.Clear();
            }
            if (input.Position != pagesEnd - 16) throw new InvalidDataException("人物块计数不符");
            if (incoming.TryGetValue(source, out var old)) old.Dispose();
            incoming.Remove(source);
            incoming.Add(source, store);
        }
        catch { store.Dispose(); throw; }
    }

    internal static PersonPages Load(SaveCustomData source)
    {
        var store = new PersonPages();
        if (source == null) return store;
        if (incoming.TryGetValue(source, out var loaded))
        {
            incoming.Remove(source);
            return loaded;
        }
        source.get(Key, out string index, "");
        if (string.IsNullOrEmpty(index)) return store;
        using var hash = SHA256.Create();
        foreach (long block in JsonConvert.DeserializeObject<long[]>(index))
        {
            source.get(Key + "." + block, out string encoded, "");
            if (encoded.Length < 44 || !store.saved.Add(block)) throw new InvalidDataException("人物资料块丢失或重复 " + block);
            var bytes = Convert.FromBase64String(encoded.Substring(44));
            if (Convert.ToBase64String(hash.ComputeHash(bytes)) != encoded.Substring(0, 44))
                throw new InvalidDataException("人物资料校验失败 " + block);
            store.blocks[block] = encoded;
            store.Decode(block, bytes);
        }
        return store;
    }

    private void Decode(long block, byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        using var reader = new BinaryReader(stream);
        while (stream.Position < stream.Length)
        {
            string field = reader.ReadString();
            long first = reader.ReadInt64();
            int count = reader.ReadInt32();
            long page = first / Width;
            if (first <= 0 || page / BlockPages != block || count <= 0 || count > Width - first % Width)
                throw new InvalidDataException("人物页越界");
            var part = new Piece { First = first, Count = count };
            int encoding = reader.ReadByte();
            if (encoding==6)
            {
                if (!field.StartsWith("relation.",StringComparison.Ordinal)) throw new InvalidDataException("人物位图所属列错误");
                part.Removed = new ulong[Width/64];
                for(int i=0;i<part.Removed.Length;i++) part.Removed[i]=reader.ReadUInt64();
                for(long id=first;id<part.End;id++) if(part.Excluded(id)) part.RemovedCount++;
                encoding=reader.ReadByte();
            }
            if (encoding is 3 or 4 or 5)
            {
                part.Basis = reader.ReadInt64();
                if (part.Basis <= 0 || !field.StartsWith("relation.", StringComparison.Ordinal)) throw new InvalidDataException("关系首号无效");
                if(encoding!=5) encoding -= 2;
            }
            switch (encoding)
            {
                case 0:
                    string json = reader.ReadString();
                    if (json.Length > 0) part.Value = JObject.Parse(json);
                    break;
                case 5:
                    part.PartnerEnd = reader.ReadInt64();
                    part.Numbers = NumberColumn.Read(reader, count);
                    break;
                case 1:
                    part.Numbers = new int[count];
                    Buffer.BlockCopy(reader.ReadBytes(count * sizeof(int)), 0, part.Numbers, 0, count * sizeof(int));
                    break;
                case 2:
                    part.Small = reader.ReadBytes(count);
                    if (part.Small.Length != count) throw new EndOfStreamException();
                    break;
                default: throw new InvalidDataException("未知人物列格式");
            }
            Retain(field, part);
            LinkHistory(field, page);
            if (!columns.TryGetValue(field, out var pages)) columns.Add(field, pages = new());
            if (!pages.TryGetValue(page, out var previous))
            {
                TrackPage(page, field, 1);
                pages.Add(page, new[] { part });
            }
            else
            {
                if (previous[previous.Length-1].End > first) throw new InvalidDataException("重复的个人记录");
                Array.Resize(ref previous, previous.Length + 1);
                previous[previous.Length-1] = part;
                pages[page] = previous;
            }
        }
    }
}
