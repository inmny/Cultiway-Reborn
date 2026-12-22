using System;
using System.Collections.Generic;
using System.Linq;

namespace Cultiway.Core.Chronicles;

/// <summary>对象的稳定键、当时称呼和参与身份。键以对象类别为前缀。</summary>
public readonly struct Witness(string key, string name, string role = "")
{
    public readonly string Key = key;
    public readonly string Name = name ?? "";
    public readonly string Role = role ?? "";
}

/// <summary>取时和取地点由提交者负责。异界使用本地坐标和本地钟。</summary>
public readonly struct HistoryStamp(double time, int year, long space = 0, double local = 0, int x = -1, int y = -1)
{
    public readonly double Time = time;
    public readonly int Year = year;
    public readonly long Space = space;
    public readonly double Local = local;
    public readonly int X = x;
    public readonly int Y = y;
}

/// <summary>关联说明证据能支持的最强说法。延续仅表示同一过程，不能推断动机。</summary>
public enum HistoryRelation : byte { Trigger, Purpose, Dependency, Source, Continuation, Obstacle, Inheritance, Impact }

/// <summary>同一存档内指向前事的稀疏引用。</summary>
public readonly struct HistoryLink(long id, HistoryRelation relation)
{
    /// <summary>前事在本册中的序号。</summary>
    public readonly long Id = id;
    /// <summary>本次结果与前事之间的关系。</summary>
    public readonly HistoryRelation Relation = relation;
}

/// <summary>一份已结算事实。首位是行动者，其他人、实物及地点以角色区分。</summary>
public sealed class Fact
{
    public long Id { get; }
    public HistoryStamp At { get; }
    public string Kind { get; }
    public string Subject { get; }
    public int Value { get; }
    public string Process { get; }
    public long Cause { get; }
    /// <summary>玩法返回的原因键，允许为空。</summary>
    public string Reason { get; }
    /// <summary>只保存有证据的前事，旧存档的直接原因仍可单独读取。</summary>
    public IReadOnlyList<HistoryLink> Links { get; }
    public bool Major { get; }
    public IReadOnlyList<Witness> Parties { get; }
    /// <summary>冻结后由本卷持有的数值切片，展示层通过编号读取。</summary>
    internal int[] Values { get; set; }
    /// <summary>可跨同一卷多次复用的不可变构造，随所属事实一同回收。</summary>
    internal string[] Attachments { get; set; }
    public Witness Lead => Parties[0];

    /// <summary>只接受已经脱离游戏对象的值，调用方可在提交后复用数组。</summary>
    public Fact(HistoryStamp at, string kind, Witness[] parties, string subject = "", int value = 0,
        string process = "", long cause = 0, bool major = false, string reason = null,
        HistoryLink[] links = null)
    {
        if (string.IsNullOrEmpty(kind) || parties == null || parties.Length == 0 || parties.Length > 255 ||
            parties.Any(p => string.IsNullOrEmpty(p.Key))) throw new ArgumentException("缺少历史类型或参与身份");
        At = at;
        Kind = kind;
        Parties = Array.AsReadOnly((Witness[])parties.Clone());
        Subject = subject ?? "";
        Value = value;
        Process = process ?? "";
        Reason = reason ?? "";
        if (links?.Length > 255) throw new ArgumentException("单次回执的前事过多");
        Links = links is { Length: > 0 } ? Array.AsReadOnly((HistoryLink[])links.Clone()) : Array.Empty<HistoryLink>();
        Cause = cause;
        Major = major;
    }

    /// <summary>归档时分配序号，原始回执与已发布的快照都保持不变。</summary>
    internal Fact(long id, Fact source, bool major, IReadOnlyList<HistoryLink> links = null)
    {
        Id = id;
        At = source.At;
        Kind = source.Kind;
        Parties = source.Parties;
        Subject = source.Subject;
        Value = source.Value;
        Values = source.Values;
        Attachments = source.Attachments;
        Process = source.Process;
        Reason = source.Reason;
        Links = links ?? source.Links;
        Cause = source.Cause;
        Major = major;
    }

    public Witness Role(string role)
    {
        for (int i = 1; i < Parties.Count; i++)
            if (Parties[i].Role == role) return Parties[i];
        return default;
    }
}

/// <summary>一份存档的史册。主逻辑批量提交，查询只取得不可变事实。各独立游戏与试演自行持有实例。</summary>
public sealed partial class Chronicle
{
    private readonly object sync = new();
    private readonly Dictionary<long, Fact> facts = new();
    private readonly Dictionary<string, LinkedList<long>> links = new(StringComparer.Ordinal);
    private readonly LinkedList<long> order = new();
    private readonly Dictionary<long, List<LinkedListNode<long>>> entries = new();
    private readonly HashSet<string> watched = new(StringComparer.Ordinal);
    private readonly SortedDictionary<int, Dictionary<string, long>> centuries = new();
    private long sequence;

    /// <summary>保留最近的日常细节和较长时间的转折。一个块整体退场。</summary>
    public Chronicle(int normalBlocks = 192, int majorBlocks = 96)
    {
        ordinary = new Shelf(normalBlocks);
        milestones = new Shelf(majorBlocks);
    }

    public int Count { get { lock (sync) return facts.Count; } }
    public long Total { get { lock (sync) return sequence; } }
    public bool Watching(string key) { lock (sync) return watched.Contains(key); }

    /// <summary>关注只影响历史保留权重，避免改变人物模拟精度。</summary>
    public void Watch(string key, bool enabled)
    {
        if (string.IsNullOrEmpty(key)) return;
        lock (sync)
        {
            if (enabled ? !watched.Add(key) : !watched.Remove(key)) return;
            WatchMemories(key, enabled);
            if (past.TryGetValue(KeyCode(key), out var affected))
                foreach (var volume in affected)
                {
                    volume.Protected = watched.Any(volume.Includes);
                    volume.Compacted = false;
                }
            if (!enabled) Trim();
        }
    }

    /// <summary>分配编号前校验引用，只有同一份史册里较早的事实可以作为原因。</summary>
    public Fact Append(Fact value)
    {
        lock (sync)
        {
            Validate(value);
            bool major = value.Major || IsSource(value) || watched.Count > 0 && value.Parties.Any(p => watched.Contains(p.Key));
            var fact = new Fact(sequence + 1, value, major, ResolveLinks(value));
            sequence = fact.Id;
            Index(fact);
            int era = CenturyOf(fact.At.Year);
            if (!centuries.TryGetValue(era, out var totals)) centuries.Add(era, totals = new());
            totals.TryGetValue(fact.Kind, out long count);
            totals[fact.Kind] = count + 1;
            Store(fact);
            return fact;
        }
    }

    /// <summary>先验整批的依赖，再发布。线程计算结果要在游戏确认后才能进入史册。</summary>
    public void Commit(IReadOnlyList<Fact> batch)
    {
        lock (sync)
        {
            foreach (var item in batch)
                Validate(item);
            foreach (var item in batch) Append(item);
        }
    }

    public static int CenturyOf(int year) => Math.Max(0, year - 1) / 100 + 1;
    public int[] Periods() { lock (sync) return centuries.Keys.Reverse().ToArray(); }
    public Dictionary<string, long> Totals(int century)
    {
        lock (sync) return centuries.TryGetValue(century, out var table) ? new(table) : new();
    }

    /// <summary>同一对象身兼多职时只进入索引一次。</summary>
    private static IEnumerable<string> Keys(Fact fact)
    {
        for (int i = 0; i < fact.Parties.Count; i++)
        {
            string key = fact.Parties[i].Key;
            int j = 0;
            while (j < i && fact.Parties[j].Key != key) j++;
            if (i == j) yield return key;
        }
        if (fact.Process.Length > 0) yield return "@" + fact.Process;
        yield return "#" + CenturyOf(fact.At.Year);
    }

    private void Index(Fact fact)
    {
        facts.Add(fact.Id, fact);
        var nodes = new List<LinkedListNode<long>>(fact.Parties.Count + 3) { order.AddLast(fact.Id) };
        entries.Add(fact.Id, nodes);
        foreach (string key in Keys(fact))
        {
            if (!links.TryGetValue(key, out var list)) links.Add(key, list = new());
            nodes.Add(list.AddLast(fact.Id));
        }
    }

    private void Evict(Fact fact)
    {
        var nodes = entries[fact.Id];
        order.Remove(nodes[0]);
        int index = 1;
        entries.Remove(fact.Id);
        facts.Remove(fact.Id);
        foreach (string key in Keys(fact))
        {
            var list = links[key];
            list.Remove(nodes[index++]);
            if (list.Count == 0) links.Remove(key);
        }
    }

    public Fact Find(long id)
    {
        Volume found = null;
        lock (sync)
        {
            if (facts.TryGetValue(id, out var fact)) return fact;
            int left = 0, right = volumes.Count - 1;
            while (left <= right)
            {
                int middle = left + (right - left) / 2;
                var volume = volumes[middle];
                if (volume.First > id) right = middle - 1;
                else if (volume.Last < id) left = middle + 1;
                else { found = volume; break; }
            }
        }
        return found == null ? null : Open(found).Items.Find(e => e.Id == id);
    }

    /// <summary>按序号倒序翻页。已封存的旧卷在锁外读取，不阻塞新事实提交。</summary>
    public Fact[] Read(string key = null, int limit = 64, long before = long.MaxValue, string query = null,
        int since = int.MinValue, int until = int.MaxValue, bool onlyWatched = false, ISet<string> kinds = null)
    {
        if (limit <= 0) return Array.Empty<Fact>();
        var result = new List<Fact>(Math.Min(128, limit));
        Volume[] older;
        HashSet<string> watching = null;
        bool Include(Fact f) => f.At.Year >= since && f.At.Year <= until &&
            (!onlyWatched || f.Parties.Any(p => watching.Contains(p.Key))) &&
            (string.IsNullOrEmpty(query) || kinds?.Contains(f.Kind) == true || Matches(f, query));
        lock (sync)
        {
            if (onlyWatched) watching = new(watched);
            var list = order;
            if (!string.IsNullOrEmpty(key)) links.TryGetValue(key, out list);
            for (var node = list?.Last; node != null && result.Count < limit; node = node.Previous)
            {
                if (node.Value >= before) continue;
                var fact = facts[node.Value];
                if (Include(fact)) result.Add(fact);
            }
            if (volumes.Count == 0 || result.Count == limit && result[limit - 1].Id > volumes[volumes.Count - 1].Last)
                return result.ToArray();
            older = string.IsNullOrEmpty(key) ? volumes.ToArray() :
                past.TryGetValue(KeyCode(key), out var indexed) ? indexed.ToArray() : Array.Empty<Volume>();
        }
        int found = 0;
        for (int i = older.Length - 1; i >= 0 && found < limit; i--)
        {
            var volume = older[i];
            if (volume.First >= before || !volume.Includes(key)) continue;
            var rows = Open(volume).Items;
            for (int j = rows.Count - 1; j >= 0 && found < limit; j--)
            {
                var f = rows[j];
                if (f.Id >= before || !Include(f) || !string.IsNullOrEmpty(key) && !Keys(f).Contains(key)) continue;
                result.Add(f);
                found++;
            }
        }
        return result.OrderByDescending(f => f.Id).Take(limit).ToArray();
    }

    private static bool Matches(Fact fact, string text)
    {
        if (fact.Kind.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0 || fact.Subject.Contains(text)) return true;
        for (int i = 0; i < fact.Parties.Count; i++)
            if (fact.Parties[i].Name.Contains(text)) return true;
        return false;
    }
}
