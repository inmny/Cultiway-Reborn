using System;
using System.Collections.Generic;

namespace Cultiway.Content.Autonomy;

internal static partial class PopulationRegister
{
    /// <summary>只读汇总在场与在册的后代，已故中间世代仍可传递血脉，但不计在世人数。</summary>
    /// <param name="founder">不计入后代的仪式发起人。</param>
    /// <param name="line">已登记的全部血脉编号。</param>
    internal static (int Living, int Eligible, int Married) FamilyCounts(long founder, HashSet<long> line)
    {
        int living = 0, eligible = 0, married = 0;
        double day = Core.WorldCalendar.Today;
        foreach (long id in line)
        {
            if (id == founder) continue;
            var person = World.world.units.get(id);
            if (person?.isAlive() == true)
            {
                living++;
                if (person.hasLover() || SpouseOf(id) > 0) married++;
                if (person.hasSubspecies() && person.canBreed() && BabyHelper.canMakeBabies(person) &&
                    !person.isHungry()) eligible++;
                continue;
            }
            var (entry, row) = FindPerson(id);
            if (row == null || row.Invalid) continue;
            living++;
            if (row.Spouse > 0) married++;
            if (new Household(row, entry.Year, 0, day).CanHaveChildren(true)) eligible++;
        }
        return (living, eligible, married);
    }

    /// <summary>一次阅览的反向亲缘表。活动人物只读一次，城册按仍在册的出生区间建立索引。</summary>
    internal sealed class Descendants
    {
        /// <summary>父母一段连续编号各自对应的孩子首号。末端不计入区间。</summary>
        private readonly List<(long Parent, long End, long First, long Count)> spans = new();
        /// <summary>前缀最远端用于跳过已经不可能相交的出生批次。</summary>
        private readonly long[] farthest;

        /// <summary>活动者和旧存档中的单户单独记一段，批量人口只做编号区间求交。</summary>
        internal Descendants(bool includeHistory = false)
        {
            if (includeHistory)
                foreach (var pair in Ancestry.Recorded)
                    Add(pair.Value.p1, pair.Value.p2, pair.Key, 1);
            foreach (var unit in World.world.units.getSimpleList())
                if (unit.isAlive()) Add(unit.data.parent_id_1, unit.data.parent_id_2, unit.id, 1);
            foreach (var entry in Books())
            foreach (var row in entry.Book.Residents)
            {
                var births = row.Ancestry;
                int index = 0;
                foreach (var run in row.Units)
                {
                    if (births == null)
                    {
                        if (row.Parent > 0 || row.Other > 0)
                            Add(row.Parent, row.Other, run.First, 1, run.Length);
                        continue;
                    }
                    while (index < births.Length && births[index].First + births[index].Length <= run.First) index++;
                    for (int i = index; i < births.Length && births[i].First < run.End; i++)
                    {
                        var span = births[i];
                        long start = Math.Max(span.First, run.First);
                        long offset = start - span.First;
                        Add(span.Father + offset, span.Mother + offset, start, Math.Min(run.End, span.First + span.Length) - start);
                    }
                }
            }
            spans.Sort((a,b) => a.Parent.CompareTo(b.Parent));
            farthest = new long[spans.Count];
            for (int i = 0; i < spans.Count; i++) farthest[i] = Math.Max(i == 0 ? 0 : farthest[i-1], spans[i].End);
        }

        /// <summary>双亲分别可以反查到这一批人。</summary>
        private void Add(long father, long mother, long first, long length, long count = 1)
        {
            if (father > 0) spans.Add((father, father + length, first, count));
            if (mother > 0 && mother != father) spans.Add((mother, mother + length, first, count));
        }

        /// <summary>只在查某一位父母时换算对应的子女编号。</summary>
        internal IEnumerable<long> Children(long id)
        {
            int lo = 0, hi = spans.Count;
            while (lo < hi)
            {
                int mid = lo + (hi - lo) / 2;
                if (spans[mid].Parent <= id) lo = mid + 1;
                else hi = mid;
            }
            for (int i = lo - 1; i >= 0 && farthest[i] > id; i--)
            {
                var span = spans[i];
                if (id >= span.End) continue;
                long first = span.First + (id - span.Parent);
                for (long n = 0; n < span.Count; n++) yield return first + n;
            }
        }
    }

    /// <summary>只检查在册编号，避免为查看图谱复制一个人的装备和修为。</summary>
    internal static bool InDirectory(long id) => FindPerson(id).Row != null;

    /// <summary>用城册本地年份检查是否成年，不将人唤回现场。</summary>
    /// <param name="id">永久人物编号。</param>
    /// <param name="adult">是否已满该物种成年年龄。</param>
    internal static bool RegisteredAge(long id, out bool adult)
    {
        var (entry, row) = FindPerson(id);
        adult = row != null && entry.Year - row.Year >= row.Adult;
        return row != null;
    }

    /// <summary>沿出生区间查询当前人物的双亲。</summary>
    internal static (long Father, long Mother) ParentsOf(long id) => FindPerson(id).Row?.Parents(id) ?? default;
}
