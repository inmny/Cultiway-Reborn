using System;
using System.Collections.Generic;
using System.Linq;

namespace Cultiway.Content.Autonomy;

internal static partial class PopulationRegister
{
    /// <summary>同批孩子和两列父母一一对应。编号在出生时固定，日后搬迁、离世都不改写。</summary>
    private sealed class Descent
    {
        /// <summary>孩子的首号与父母的首号。</summary>
        public long First, Father, Mother;
        /// <summary>本次生育的家庭数。相邻孩子对应相邻两对父母。</summary>
        public int Length;
    }

    private sealed partial class Cohort
    {
        /// <summary>城册出生的世系。区间一经发布只读。</summary>
        public Descent[] Ancestry;

        /// <summary>从固定的出生区间取父母，原版出生继续用单户字段。</summary>
        internal (long Father, long Mother) Parents(long id) => Ancestry == null ? (Parent, Other) : FindParents(Ancestry, id);
    }

    /// <summary>纯编号查询也供后台排行使用，不访问世界。</summary>
    private static (long Father, long Mother) FindParents(Descent[] spans, long id)
    {
        int low = 0, high = spans.Length - 1;
        while (low <= high)
        {
            int mid = low + (high - low) / 2;
            var span = spans[mid];
            long offset = id - span.First;
            if (offset < 0) high = mid - 1;
            else if (offset >= span.Length) low = mid + 1;
            else return (span.Father + offset, span.Mother + offset);
        }
        throw new InvalidOperationException("出生区间缺失");
    }

    /// <summary>同一段只提供同一性别、同一家庭条件的候选人。</summary>
    private sealed class ParentsPool
    {
        internal readonly List<(Cohort Row, Members Range)> Fathers = new();
        internal readonly List<(Cohort Row, Members Range)> Mothers = new();
        internal readonly Dictionary<long,Cohort> Married = new();
        internal int Requested;
    }

    /// <summary>排除同户、亲子及共享任一已知父母的配对。</summary>
    private static bool Related(Cohort a, long first, Cohort b, long second)
    {
        if (a.Home != 0 && a.Home == b.Home || first == second) return true;
        var x = a.Parents(first);
        var y = b.Parents(second);
        return x.Father == second || x.Mother == second || y.Father == first || y.Mother == first ||
            x.Father > 0 && (x.Father == y.Father || x.Father == y.Mother) ||
            x.Mother > 0 && (x.Mother == y.Father || x.Mother == y.Mother);
    }

    /// <summary>按同亚种汇集生育机会。新一代同批同性别，旧档混合批只取有界的候选窗口。</summary>
    private static List<Cohort> Families(Census book, Work[] tasks, int room, int year)
    {
        var babies = new List<Cohort>();
        if (room <= 0) return babies;
        var pools = new Dictionary<long,ParentsPool>();
        for (int i = 0; i < tasks.Length; i++)
        {
            if (!tasks[i].Fertile) continue;
            var row = book.Residents[i];
            if (!pools.TryGetValue(row.Subspecies, out var pool)) pools.Add(row.Subspecies, pool = new ParentsPool());
            pool.Requested += tasks[i].Births;
            if (row.Spouse > 0)
            {
                pool.Married[row.IdAt(0)] = row;
                continue;
            }
            foreach (var run in row.Units)
            {
                if (row.Forms?.Length == 1 || run.Length == 1)
                {
                    AddCandidate(pool, row, run);
                    continue;
                }
                int count = Math.Min(run.Length, 64);
                int start = (int)(Mix(run.First, book.Month, 23) % (run.Length - count + 1));
                for (int n = 0; n < count; n++) AddCandidate(pool, row, new Members(run.First + start + n, 1));
            }
        }
        foreach (var pool in pools.Values)
        {
            int need = Math.Min(room, pool.Requested);
            if (need == 0) continue;
            foreach (var pair in pool.Married)
            {
                var a = pair.Value;
                if (a.Spouse <= pair.Key || !pool.Married.TryGetValue(a.Spouse, out var b) || b.Spouse != pair.Key) continue;
                if (Related(a, pair.Key, b, a.Spouse) || a.AppearanceFor(pair.Key)?.Sex == b.AppearanceFor(a.Spouse)?.Sex) continue;
                bool father = a.AppearanceFor(pair.Key)?.Sex == ActorSex.Male;
                AddChildren(father ? a : b, father ? pair.Key : a.Spouse, father ? b : a, father ? a.Spouse : pair.Key, 1);
                if (--need == 0) break;
            }
            int men = pool.Fathers.Count, women = pool.Mothers.Count;
            if (men == 0 || women == 0 || need == 0) continue;
            int startMen = (int)(Mix(book.Month, men, 4) % men);
            int startWomen = (int)(Mix(book.Month, women, 5) % women);
            int left = 0, right = 0;
            while (left < men && right < women && need > 0)
            {
                int i = (left + startMen) % men, j = (right + startWomen) % women;
                var (man, male) = pool.Fathers[i];
                var (woman, female) = pool.Mothers[j];
                int amount = Math.Min(need, Math.Min(male.Length, female.Length));
                if (Related(man, male.First, woman, female.First))
                {
                    // 同号段同一偏移的亲属可能占满一整组，换一个配对顺序后重新检查。
                    if (female.Length > 1 && !Related(man, male.First, woman, female.First + 1))
                        pool.Mothers[j] = (woman, new Members(female.First + 1, female.Length - 1));
                    else right++;
                    continue;
                }
                AddChildren(man, male.First, woman, female.First, amount);
                need -= amount;
                if (amount == male.Length) left++;
                else pool.Fathers[i] = (man, new Members(male.First + amount, male.Length - amount));
                if (amount == female.Length) right++;
                else pool.Mothers[j] = (woman, new Members(female.First + amount, female.Length - amount));
            }
        }
        return babies;

        void AddChildren(Cohort man, long father, Cohort woman, long mother, int count)
        {
            if (WorldLawLibrary.world_law_hunger.isEnabled())
                woman.BirthCost += count * (double)SimGlobals.m.nutrition_cost_new_baby / woman.People;
            int sons = (int)((count + (Mix(father, mother, book.Month) & 1)) / 2);
            Deliver(man, father, mother, sons, true);
            Deliver(woman, father + sons, mother + sons, count - sons, false);
            room -= count;
            book.Born += count;
            Testing.SimulationLab.Active?.Flow("vital.born.family", count);
            RecordBirths(count);
        }

        void Deliver(Cohort lineage, long father, long mother, int count, bool son)
        {
            if (count == 0) return;
            long source = son ? father : mother;
            var form = lineage.AppearanceFor(source);
            var child = new Cohort
            {
                Nutrition = SimGlobals.m.nutrition_start_level_baby,
                Year = year, Adult = lineage.Adult, Lifespan = lineage.Lifespan, Species = lineage.Species,
                Subspecies = lineage.Subspecies, Clan = lineage.Clan, Domicile = lineage.Domicile, Home = lineage.Home > 0 ? lineage.Home : 0,
                Forms = form == null ? null : new[] { form }, Seed = Mix(father, mother, book.Month) | 1u
            };
            child.Grow(count);
            child.Ancestry = new[] { new Descent { First = child.IdAt(0), Father = father, Mother = mother, Length = count } };
            Lineage(Core.Chronicles.WorldChronicle.Stamp(null), child.IdAt(0), father, mother, count, true);
            babies.Add(child);
        }
    }

    /// <summary>同一人每月只进入一个候选段。</summary>
    private static void AddCandidate(ParentsPool pool, Cohort row, Members run)
    {
        var sex = row.AppearanceFor(run.First)?.Sex ?? (row.PersonalSeed(run.First) % 2 == 0 ? ActorSex.Female : ActorSex.Male);
        if (sex == ActorSex.Male) pool.Fathers.Add((row, run));
        if (sex == ActorSex.Female) pool.Mothers.Add((row, run));
    }
}
