using System;
using System.Collections.Generic;

namespace Cultiway.Core.Persistence;

internal sealed partial class PersonPages
{
    /// <summary>按实际命中的页组织选择。连续整页只留边界，只有不连续时才分配位图。</summary>
    internal sealed class Selection
    {
        private readonly Dictionary<long, SelectionPage> pages = new();
        private SelectionPage cached;
        internal IEnumerable<SelectionPage> Pages => pages.Values;

        internal void Add(long first, long end)
        {
            if (rangeEnd != 0 && (first > rangeEnd || end < rangeStart)) separated = true;
            rangeStart = Math.Min(rangeStart, first);
            rangeEnd = Math.Max(rangeEnd, end);
            while (first < end)
            {
                long page = first / Width;
                long to = first + Math.Min(end - first, Width - first % Width);
                if (cached == null || cached.Index != page)
                {
                    if (!pages.TryGetValue(page, out cached)) pages.Add(page, cached = new SelectionPage(page));
                }
                cached.Add(first, to);
                first = to;
            }
        }

        private long rangeStart = long.MaxValue, rangeEnd;
        private bool separated;
        internal bool Covers(long first, long end) => !separated && first >= rangeStart && end <= rangeEnd;
        internal bool Includes(long id) => pages.TryGetValue(id / Width, out var page) && page.Contains(id);
    }

    /// <summary>单页可复用的选择范围，右端不包含在内。</summary>
    internal sealed class SelectionPage(long index)
    {
        internal readonly long Index = index;
        internal long First = long.MaxValue, End;
        internal ulong[] Bits;

        internal bool Contains(long id) => id >= First && id < End && (Bits == null || IsSet(Bits, id));
        internal static bool IsSet(ulong[] bits, long id) => (bits[(id % Width) >> 6] & (1UL << (int)(id & 63))) != 0;
        private static void Set(ulong[] bits, long first, long end)
        {
            for (long id = first; id < end; id++) bits[(id % Width) >> 6] |= 1UL << (int)(id & 63);
        }

        internal void Add(long first, long end)
        {
            if (Bits == null && End != 0 && (first > End || end < First))
            {
                Bits = new ulong[Width / 64];
                Set(Bits, First, End);
            }
            if (Bits != null) Set(Bits, first, end);
            First = Math.Min(First, first);
            End = Math.Max(End, end);
        }
    }

    /// <summary>一次交割双方。整页直接摘下，局部只替换位图，旧查询仍持有完整的原页。</summary>
    internal void RetirePairs(string field, Selection lost, Action<long, int[], long> remember)
    {
        var pages = columns[field];
        var peers = new Selection();
        // 已核对的完整配对批次可以原页转交，成员与关系两端都在死亡名单里。
        bool Whole(Piece part) => part.PartnerEnd > part.Basis && part.Removed == null &&
            part.Numbers != null && lost.Covers(part.Basis, part.PartnerEnd);
        foreach (var page in lost.Pages)
        {
            if (!pages.TryGetValue(page.Index, out var parts)) continue;
            foreach (var part in parts)
            {
                long from = Math.Max(part.First, page.First), end = Math.Min(part.End, page.End);
                if (from >= end || Whole(part)) continue;
                for (long id = from; id < end; id++)
                {
                    if (!page.Contains(id) || part.Excluded(id)) continue;
                    long other = part.Basis + part.Number(id);
                    if (!lost.Includes(other)) peers.Add(other, other + 1);
                }
            }
        }
        foreach (var page in peers.Pages)
        {
            if (page.Bits == null) lost.Add(page.First, page.End);
            else for (long i = page.First; i < page.End; i++) if (page.Contains(i)) lost.Add(i, i + 1);
        }
        var changes = new List<(long Page, Piece[] Parts)>();
        foreach (var page in lost.Pages)
        {
            if (!pages.TryGetValue(page.Index, out var parts)) continue;
            var keep = new List<Piece>();
            foreach (var part in parts)
            {
                long from = Math.Max(part.First, page.First), end = Math.Min(part.End, page.End);
                if (from >= end) { keep.Add(part); continue; }
                if (Whole(part))
                {
                    remember?.Invoke(part.First, part.Numbers, part.Basis);
                    continue;
                }
                var values = remember == null ? null : new int[end - from];
                bool whole = page.Bits == null && part.Removed == null && from == part.First && end == part.End;
                var mask = whole ? null : part.Removed == null ? new ulong[Width / 64] : (ulong[])part.Removed.Clone();
                int removed = 0;
                for (long id = from; id < end; id++)
                {
                    if (!page.Contains(id) || part.Excluded(id)) continue;
                    if (values != null) values[id - from] = checked((int)(part.Basis + part.Number(id) - id));
                    if (mask != null) mask[(id % Width) >> 6] |= 1UL << (int)(id & 63);
                    removed++;
                }
                if (removed == 0) { keep.Add(part); continue; }
                remember?.Invoke(from, values, 0);
                if (part.RemovedCount + removed < part.Count) keep.Add(part.WithMask(mask, removed));
            }
            changes.Add((page.Index, keep.ToArray()));
        }
        if (changes.Count > 0) Publish(field, pages, changes);
    }
}
