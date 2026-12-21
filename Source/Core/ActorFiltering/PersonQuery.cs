using System;
using Cultiway.Core.Persistence;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Cultiway.Core.ActorFiltering;

/// <summary>缺项可做存在性判断。未知和损坏即使取反也不参与命中。</summary>
public enum PersonMissing { Absent, Unknown, LiveOnly, Invalid }
public enum PersonTest { Exists, Equal, AtLeast, AtMost, Contains, StartsWith, EndsWith, Any, All }

/// <summary>条件只持有字段路径和比较量，可传到后台求值。</summary>
public sealed class PersonCondition
{
    private readonly Func<Func<string,object>,bool?> evaluate;
    internal readonly string[] Fields;
    internal readonly long? ExactId;
    internal readonly PersonCondition NameFilter;
    internal bool? Match(Func<string,object> read) => evaluate(read);
    private PersonCondition(string[] fields, Func<Func<string,object>,bool?> predicate, long? exactId = null, PersonCondition name = null)
    {
        Fields = fields;
        ExactId = exactId;
        NameFilter = name;
        evaluate = predicate;
    }

    public PersonCondition(string key, PersonTest test, object expected = null)
    {
        Fields = new[] { key };
        evaluate = read => Test(read(key), test, expected);
        if ((key is "id" or "actor.id") && test == PersonTest.Equal && long.TryParse(expected?.ToString(), out long id)) ExactId = id;
        if (key == "name") NameFilter = this;
    }
    public PersonCondition Not() => new(Fields, read => !Match(read));
    public PersonCondition And(PersonCondition other) => new(Fields.Union(other.Fields).ToArray(), read => Match(read) & other.Match(read), ExactId ?? other.ExactId, NameFilter ?? other.NameFilter);
    public PersonCondition Or(PersonCondition other) => new(Fields.Union(other.Fields).ToArray(), read => Match(read) | other.Match(read));

    internal static int Compare(object a, object b)
    {
        if (a is int left && b is int right) return left.CompareTo(right);
        if (a is long first && b is long second) return first.CompareTo(second);
        if (a is string || b is string) return StringComparer.OrdinalIgnoreCase.Compare(a?.ToString(), b?.ToString());
        return Convert.ToDecimal(a, CultureInfo.InvariantCulture).CompareTo(Convert.ToDecimal(b, CultureInfo.InvariantCulture));
    }

    private static bool? Test(object value, PersonTest test, object expected)
    {
        if (value is PersonMissing missing) return missing == PersonMissing.Absent ? false : null;
        if (test == PersonTest.Exists) return true;
        if (expected == null) return false;
        if (value is object[] list)
        {
            bool? result = test == PersonTest.All;
            foreach (var item in list)
            {
                var equal = Test(item, PersonTest.Equal, expected);
                result = test == PersonTest.All ? result & equal : result | equal;
            }
            return result;
        }
        return test switch
        {
            PersonTest.AtLeast => Compare(value, expected) >= 0,
            PersonTest.AtMost => Compare(value, expected) <= 0,
            PersonTest.Contains => value.ToString().IndexOf(expected.ToString(), StringComparison.OrdinalIgnoreCase) >= 0,
            PersonTest.StartsWith => value.ToString().StartsWith(expected.ToString(), StringComparison.OrdinalIgnoreCase),
            PersonTest.EndsWith => value.ToString().EndsWith(expected.ToString(), StringComparison.OrdinalIgnoreCase),
            _ => Compare(value, expected) == 0
        };
    }
}

/// <summary>排序值相同按原版编号升序。继续翻页时沿用同一只读快照。</summary>
public readonly struct PersonHit(long id, object value)
{
    public readonly long Id = id;
    public readonly object Value = value;
}

public sealed class PersonPage
{
    public long Matched, Absent, Unknown, Numeric;
    public double Sum;
    public double? Average => Numeric == 0 ? null : Sum / Numeric;
    public readonly Dictionary<object,long> Groups = new();
    public PersonHit[] Rows;
}

/// <summary>只读分区。共享值整段参与筛选和汇总，个人列按需解开，不给每个人分配字典。</summary>
public sealed class PersonSnapshot
{
    internal sealed class Partition
    {
        internal long First;
        internal int Length;
        internal object[] Columns;
        internal Func<long,int,object> Individual;
        internal Func<long,bool> Sparse;
        internal Func<PersonCondition,Func<long,bool>> NameIndex;
        internal int[] Holders;
    }
    private readonly Partition[] parts;
    private readonly Dictionary<string,int> columns;
    private readonly CancellationToken world;
    private int cachedIds;
    private const int MaxCachedIds = 262144;
    internal PersonSnapshot(string[] keys, IEnumerable<Partition> entries, CancellationToken lifetime)
    {
        columns = keys.Select((key,i) => (key,i)).ToDictionary(x => x.key, x => x.i, StringComparer.Ordinal);
        world = lifetime;
        parts = entries.ToArray();
        // 已登记的连续成员通常已有序，活动人物在尾端。只在确有逆序时排序一次。
        for (int i = 1; i < parts.Length; i++)
        {
            if (parts[i - 1].First <= parts[i].First) continue;
            Array.Sort(parts, (a, b) => a.First.CompareTo(b.First));
            break;
        }
        for (int i = 1; i < parts.Length; i++)
            if (parts[i - 1].First + parts[i - 1].Length > parts[i].First) throw new InvalidOperationException("重复的人物编号 " + parts[i].First);
    }
    public int Blocks => parts.Length;
    public bool Expired => world.IsCancellationRequested;
    public long Population => parts.Sum(p => (long)p.Length);
    private object Value(Partition part, long id, string key)
    {
        if (key is "id" or "actor.id") return id;
        if (!columns.TryGetValue(key, out int at)) return PersonMissing.Unknown;
        if (part.Columns[at] is PersonPages.Piece piece)
        {
            if (piece.Excluded(id)) return PersonMissing.Absent;
            if (piece.Basis != 0) return piece.Basis + piece.Number(id);
            return piece.Number(id);
        }
        return part.Columns[at] ?? part.Individual(id, at);
    }

    public object Read(long id, string key)
    {
        world.ThrowIfCancellationRequested();
        int lo = 0, hi = parts.Length - 1;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            var part = parts[mid];
            if (id < part.First) hi = mid - 1;
            else if (id >= part.First + part.Length) lo = mid + 1;
            else
            {
                var value = Value(part, id, key);
                return value is object[] array ? array.Clone() : value;
            }
        }
        return PersonMissing.Absent;
    }

    /// <summary>后台任务只捕获不可变列和取消信号。调用方在主线程发布前检查 Expired。</summary>
    public Task<PersonPage> QueryAsync(string sort, int take, PersonCondition where = null, bool descending = true,
        string group = null, PersonHit? after = null, CancellationToken cancel = default) =>
        Task.Run(() => ParallelQuery(sort, take, where, descending, group, after, cancel), cancel);

    private static int Order(PersonHit a, PersonHit b, bool descending)
    {
        int order = PersonCondition.Compare(a.Value, b.Value);
        if (order == 0) return a.Id.CompareTo(b.Id);
        return descending ? -order : order;
    }

    private PersonPage ParallelQuery(string sort, int take, PersonCondition where, bool descending,
        string group, PersonHit? after, CancellationToken cancel)
    {
        if (parts.Length < 64 || Population < 100000 || where?.ExactId != null)
            return Query(sort, take, where, descending, group, after, cancel);
        int workers = Math.Min(4, Math.Max(1, Environment.ProcessorCount / 2));
        var pages = new PersonPage[workers];
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(world, cancel);
        try
        {
            Parallel.For(0, workers, new ParallelOptions { CancellationToken = stop.Token, MaxDegreeOfParallelism = workers }, i =>
            {
                pages[i] = Slice(i * parts.Length / workers, (i + 1) * parts.Length / workers,
                    sort, take, where, descending, group, after, stop.Token);
            });
        }
        catch (Exception) when (stop.IsCancellationRequested)
        {
            cancel.ThrowIfCancellationRequested();
            world.ThrowIfCancellationRequested();
            throw;
        }
        stop.Token.ThrowIfCancellationRequested();
        var result = new PersonPage();
        foreach (var page in pages)
        {
            result.Matched += page.Matched;
            result.Unknown += page.Unknown;
            result.Absent += page.Absent;
            result.Numeric += page.Numeric;
            result.Sum += page.Sum;
            foreach (var entry in page.Groups)
            {
                result.Groups.TryGetValue(entry.Key, out long previous);
                result.Groups[entry.Key] = previous + entry.Value;
            }
        }
        result.Rows = pages.SelectMany(page => page.Rows).OrderBy(hit => hit,
            Comparer<PersonHit>.Create((a,b) => Order(a,b,descending))).Take(take).ToArray();
        return result;
    }

    public PersonPage Query(string sort, int take, PersonCondition where = null, bool descending = true,
        string group = null, PersonHit? after = null, CancellationToken cancel = default) =>
        Slice(0, parts.Length, sort, take, where, descending, group, after, cancel);

    private PersonPage Slice(int begin, int finish, string sort, int take, PersonCondition where, bool descending,
        string group, PersonHit? after, CancellationToken cancel)
    {
        if (take < 0 || take > 10000) throw new ArgumentOutOfRangeException(nameof(take));
        int Compare(PersonHit a, PersonHit b) => Order(a, b, descending);
        if (!columns.ContainsKey(sort) && sort != "id") throw new ArgumentException("快照缺少排序列 " + sort);
        if (group != null && !columns.ContainsKey(group)) throw new ArgumentException("快照缺少分组列 " + group);
        var best = new SortedSet<PersonHit>(Comparer<PersonHit>.Create(Compare));
        var page = new PersonPage();
        void Check()
        {
            world.ThrowIfCancellationRequested();
            cancel.ThrowIfCancellationRequested();
        }
        Check();
        var needed = new HashSet<string>(where?.Fields ?? Array.Empty<string>()) { sort };
        if (group != null) needed.Add(group);
        var indices = needed.Where(columns.ContainsKey).Select(k => columns[k]).ToArray();
        // 先从末端几个完整数值段取得保底门槛。只跳过严格劣于门槛的整段，平分仍按编号。
        int seed = descending ? int.MinValue : int.MaxValue;
        if (take > 0 && where == null && after == null && group == null && sort != "id" && sort != "actor.id")
        {
            int column = columns[sort];
            for (int i = finish - 1; i >= begin && i >= finish - 32; i--)
            {
                if (parts[i].Length < take || parts[i].Columns[column] is not PersonPages.Piece { Summary: { } bounds }) continue;
                seed = descending ? Math.Max(seed, bounds.Minimum) : Math.Min(seed, bounds.Maximum);
            }
        }
        for (int index = begin; index < finish; index++)
        {
            var block = parts[index];
            Check();
            long id = block.First, end = id + block.Length;
            object ReadAt(string key) => Value(block, id, key);
            Func<string,object> read = ReadAt;
            bool hasNumbers = false, dynamic = needed.Contains("id") || needed.Contains("actor.id");
            foreach (int column in indices)
            {
                object value = block.Columns[column];
                if (value is PersonPages.Piece) { hasNumbers = dynamic = true; break; }
                if (value == null) dynamic = true;
            }
            if (where?.ExactId is long target)
            {
                if (target < id || target >= end) continue;
                id = target;
                Collect(1);
                continue;
            }
            var nameMatch = where?.NameFilter != null ? block.NameIndex?.Invoke(where.NameFilter) : null;
            bool sparse = !hasNumbers && dynamic && !needed.Contains("id") && !needed.Contains("actor.id") && block.Sparse != null;
            if (sparse)
            {
                var offsets = Volatile.Read(ref block.Holders);
                if (offsets == null)
                {
                    var found = new List<int>();
                    for (; id < end; id++)
                    {
                        if ((id & 4095) == 0) Check();
                        if (block.Sparse(id)) found.Add((int)(id - block.First));
                    }
                    offsets = found.ToArray();
                    if (Interlocked.Add(ref cachedIds, offsets.Length) > MaxCachedIds ||
                        Interlocked.CompareExchange(ref block.Holders, offsets, null) != null)
                        Interlocked.Add(ref cachedIds, -offsets.Length);
                }
                foreach (int offset in offsets)
                {
                    id = block.First + offset;
                    Collect(1);
                }
                if (offsets.Length < block.Length)
                {
                    id = block.First;
                    while (block.Sparse(id)) id++;
                    Collect(block.Length - offsets.Length, true);
                }
                continue;
            }
            if (!dynamic) { Collect(block.Length); continue; }
            bool Constant(string key) => key != "id" && key != "actor.id" && columns.TryGetValue(key, out int at) &&
                block.Columns[at] is not (null or PersonPages.Piece);
            if (hasNumbers && (where == null || where.Fields.All(Constant)) && (group == null || Constant(group)) &&
                after == null && sort != "id" && block.Columns[columns[sort]] is PersonPages.Piece { Basis: 0, Removed: null } numbers)
            {
                bool? match = where == null ? true : where.Match(read);
                if (!match.HasValue) page.Unknown += block.Length;
                if (match != true) continue;
                if (group != null)
                {
                    object category = ReadAt(group);
                    page.Groups.TryGetValue(category, out long n);
                    page.Groups[category] = n + block.Length;
                }
                long sum = 0;
                int boundary = descending ? int.MinValue : int.MaxValue;
                if (take > 0 && best.Count == take) boundary = Convert.ToInt32(best.Max.Value);
                bool full = id == numbers.First && end == numbers.End;
                var summary = numbers.Summary;
                if (full && summary != null && (take == 0 ||
                    (descending ? summary.Maximum < seed : summary.Minimum > seed) ||
                    best.Count == take && (descending ? summary.Maximum <= boundary : summary.Minimum >= boundary)))
                {
                    page.Numeric += block.Length;
                    page.Matched += block.Length;
                    page.Sum += summary.Sum;
                    continue;
                }
                int minimum = int.MaxValue, maximum = int.MinValue;
                // 每个片段只读取一次文件，避免逐人访问线程缓存和弱引用。
                var large = numbers.Numbers;
                var small = numbers.Small ?? numbers.Disk?.Read(numbers);
                for (; id < end; id++)
                {
                    long offset = id - numbers.First;
                    int number = large != null ? large[offset] : small[offset];
                    sum += number;
                    if (number < minimum) minimum = number;
                    if (number > maximum) maximum = number;
                    if (take == 0 || best.Count == take && (descending ? number <= boundary : number >= boundary)) continue;
                    best.Add(new PersonHit(id, number));
                    if (best.Count > take) best.Remove(best.Max);
                    if (best.Count == take) boundary = Convert.ToInt32(best.Max.Value);
                }
                if (full && summary == null) numbers.Summary = new PersonPages.Piece.Bounds(sum, minimum, maximum);
                page.Numeric += block.Length;
                page.Matched += block.Length;
                page.Sum += sum;
                continue;
            }
            for (; id < end; id++)
            {
                if ((id & 4095) == 0) Check();
                if (nameMatch == null || nameMatch(id)) Collect(1);
            }
            void Collect(long count, bool gaps = false)
            {
                bool? match = where == null ? true : where.Match(read);
                if (match == false) return;
                object value = ReadAt(sort);
                if (value is object[]) throw new ArgumentException("集合请按数量或其中的数值排序");
                if (match == null || value is PersonMissing and not PersonMissing.Absent) { page.Unknown += count; return; }
                if (value is PersonMissing) { page.Absent += count; return; }
                page.Matched += count;
                if (group != null)
                {
                    object category = ReadAt(group);
                    page.Groups.TryGetValue(category, out long n);
                    page.Groups[category] = n + count;
                }
                if (value is not (string or bool or object[]))
                {
                    page.Sum += Convert.ToDouble(value, CultureInfo.InvariantCulture) * count;
                    page.Numeric += count;
                }
                if (take == 0) return;
                long start = id;
                if (after is { } cursor)
                {
                    int order = PersonCondition.Compare(value, cursor.Value);
                    if (descending ? order > 0 : order < 0) return;
                    if (order == 0) start = Math.Max(start, cursor.Id + 1);
                }
                int added = 0;
                for (long next = start; next < (dynamic && !gaps ? id + 1 : end) && added < take; next++)
                {
                    if (gaps && block.Sparse(next)) continue;
                    var candidate = new PersonHit(next, value);
                    if (best.Count == take && Compare(candidate, best.Max) >= 0) break;
                    best.Add(candidate);
                    if (best.Count > take) best.Remove(best.Max);
                    added++;
                }
            }
        }
        Check();
        page.Rows = best.ToArray();
        return page;
    }
}
