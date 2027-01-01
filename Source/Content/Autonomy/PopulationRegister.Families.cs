using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core;
using Cultiway.Content.ExternalPotions;

namespace Cultiway.Content.Autonomy;

internal static partial class PopulationRegister
{
    /// <summary>夫妻一方在城册时按原编号恢复。交接从城册移除本人才会重连配偶，不代替原版生育。</summary>
    /// <param name="resident">仍在场的配偶。</param>
    internal static void Reunite(Actor resident)
    {
        var city = resident.city;
        long id = SpouseOf(resident.id);
        if (id <= 0 || SpouseOf(id) != resident.id || resident.hasLover() || World.world.units.get(id) != null ||
            !WorldLawLibrary.world_law_civ_babies.isEnabled() || !resident.isSapient() ||
            !resident.hasSubspecies() || !resident.subspecies.needs_mate || !resident.canBreed() ||
            !BabyHelper.canMakeBabies(resident) || !PotionWorld.AvailableForWork(resident) ||
            resident.isHungry() || resident.isInDangerZone() || city?.isAlive() != true ||
            city.isInDanger() || !city.hasFreeHouseSlots() || BabyHelper.isMetaLimitsReached(resident)) return;
        bool blessed = PotionRites.HouseholdBonus(resident) > 0;
        // 仪式血脉迁城后，配偶仍可能留在本国旧城。只在本人登记的原城恢复。
        if (!blessed && OnRoll(city) >= ActiveQuota(city) + 2) return;
        var town = city;
        var row = Local(city).Find(id);
        if (row == null && blessed)
        {
            var entry = FindPerson(id);
            town = entry.Source.Town;
            if (town == null || town.kingdom != city.kingdom || town.isInDanger()) return;
            row = entry.Row;
        }
        if (row == null || row.Spouse != resident.id || row.Identity == null || row.Invalid ||
            row.HasDeadline || row.PoisonTicks > 0 || row.Wounds > 0 || row.Shortfall > 0 ||
            row.RecoveryDay > WorldCalendar.Today || WorldLawLibrary.world_law_hunger.isEnabled() &&
            row.Level < SimGlobals.m.nutrition_cost_new_baby && resident.subspecies.needs_food) return;
        var partner = OpenMember(town, id);
        if (partner == null || resident.lover != partner || partner.lover != resident) return;
        // 给原版择偶、相会任务留出时间，保留之前更久的在场期限。
        long until = WorldCalendar.MonthIndex(PotionWorld.Now) + (blessed ? 12 : 2);
        Stay(resident);
        Stay(partner);
        void Stay(Actor actor)
        {
            actor.data.get(TermKey, out long term, 0L);
            if (term < until) actor.data.set(TermKey, until);
        }
    }

    /// <summary>记录独立子代的先天灵性。出生后不再向亲本补领特性。</summary>
    private static void Inherit(Cohort row, long id, long father, long mother)
    {
        row.BirthAffinity = (byte)PotionAffinity.Bonus(father, mother);
        if (row.BirthAffinity == 0) return;
        PotionAffinity.Pass(id, father, mother, World.world.getCurWorldTime());
    }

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
        /// <summary>出生时双亲留下的灵性加成。只有独立子代记录，其他家庭不增加存档字段。</summary>
        [Newtonsoft.Json.JsonProperty(DefaultValueHandling = Newtonsoft.Json.DefaultValueHandling.Ignore)]
        public byte BirthAffinity;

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
        /// <summary>本月受到血脉加成的候选人优先从自己的位置开始配对。</summary>
        internal int FirstMan = -1, FirstWoman = -1;
    }

    /// <summary>排除同户、亲子及共享任一已知父母的配对。</summary>
    private static bool Related(Cohort a, long first, Cohort b, long second, bool married = false)
    {
        if (!married && a.Home != 0 && a.Home == b.Home || first == second) return true;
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
        var relatives = PotionRites.FamilyIds(book.Month);
        for (int i = 0; i < tasks.Length; i++)
        {
            bool normal = tasks[i].Fertile;
            if (!normal && (!tasks[i].Extended || relatives == null)) continue;
            var row = book.Residents[i];
            if (!pools.TryGetValue(row.Subspecies, out var pool)) pools.Add(row.Subspecies, pool = new ParentsPool());
            pool.Requested += tasks[i].Births;
            if (row.Spouse > 0)
            {
                long id = row.IdAt(0);
                bool blessed = relatives != null && (Array.BinarySearch(relatives, id) >= 0 ||
                    Array.BinarySearch(relatives, row.Spouse) >= 0);
                if (normal || blessed) pool.Married[id] = row;
                if (blessed && Mix(id, book.Month, 71) % 48 == 0) pool.Requested++;
                continue;
            }
            foreach (var run in row.Units)
            {
                // 同一批人未必都是后代。只拆出确实获得额外机会的人，避免重复进入配对名单。
                if (relatives != null)
                {
                    int pos = Array.BinarySearch(relatives, run.First);
                    if (pos < 0) pos = ~pos;
                    long cursor = run.First;
                    for (; pos < relatives.Length && relatives[pos] < run.End; pos++)
                    {
                        long id = relatives[pos];
                        if (Mix(id, book.Month, 71) % 48 != 0) continue;
                        if (normal && cursor < id) AddRange(pool, row, new Members(cursor, (int)(id - cursor)));
                        cursor = id + 1;
                        int fathers = pool.Fathers.Count, mothers = pool.Mothers.Count;
                        AddCandidate(pool, row, new Members(id, 1));
                        if (pool.Fathers.Count > fathers) pool.FirstMan = fathers;
                        else if (pool.Mothers.Count > mothers) pool.FirstWoman = mothers;
                        else continue;
                        pool.Requested++;
                    }
                    if (normal && cursor < run.End) AddRange(pool, row, new Members(cursor, (int)(run.End - cursor)));
                    continue;
                }
                AddRange(pool, row, run);
            }
        }

        void AddRange(ParentsPool pool, Cohort row, Members run)
        {
            if (row.Forms?.Length == 1 || run.Length == 1)
            {
                AddCandidate(pool, row, run);
                return;
            }
            int count = Math.Min(run.Length, 64);
            int start = (int)(Mix(run.First, book.Month, 23) % (run.Length - count + 1));
            for (int n = 0; n < count; n++) AddCandidate(pool, row, new Members(run.First + start + n, 1));
        }
        foreach (var pool in pools.Values)
        {
            int need = Math.Min(room, pool.Requested);
            if (need == 0) continue;
            foreach (var pair in pool.Married)
            {
                var a = pair.Value;
                if (a.Spouse <= pair.Key || !pool.Married.TryGetValue(a.Spouse, out var b) || b.Spouse != pair.Key) continue;
                // 已登记夫妻可以同住。仍核对亲缘，不能把同住本身当成近亲。
                if (Related(a, pair.Key, b, a.Spouse, married: true) || a.AppearanceFor(pair.Key)?.Sex == b.AppearanceFor(a.Spouse)?.Sex) continue;
                bool father = a.AppearanceFor(pair.Key)?.Sex == ActorSex.Male;
                need -= AddChildren(father ? a : b, father ? pair.Key : a.Spouse, father ? b : a, father ? a.Spouse : pair.Key, 1);
                if (need <= 0) break;
            }
            int men = pool.Fathers.Count, women = pool.Mothers.Count;
            if (men == 0 || women == 0 || need == 0) continue;
            int startMen = pool.FirstMan >= 0 ? pool.FirstMan : (int)(Mix(book.Month, men, 4) % men);
            int startWomen = pool.FirstWoman >= 0 ? pool.FirstWoman : (int)(Mix(book.Month, women, 5) % women);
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
                need -= AddChildren(man, male.First, woman, female.First, amount);
                if (amount == male.Length) left++;
                else pool.Fathers[i] = (man, new Members(male.First + amount, male.Length - amount));
                if (amount == female.Length) right++;
                else pool.Mothers[j] = (woman, new Members(female.First + amount, female.Length - amount));
            }
        }
        return babies;

        int AddChildren(Cohort man, long father, Cohort woman, long mother, int count)
        {
            int sons = (int)((count + (Mix(father, mother, book.Month) & 1)) / 2);
            Deliver(man, father, mother, sons, true);
            Deliver(woman, father + sons, mother + sons, count - sons, false);
            // 多胎使用同一对父母。分别登记，不能把第二名孩子的父母编号也向后偏移。
            if (count == 1 && room > 1 && relatives != null &&
                (Array.BinarySearch(relatives, father) >= 0 || Array.BinarySearch(relatives, mother) >= 0) &&
                Mix(father, mother, book.Month + 73) % 4 == 0 &&
                (!WorldLawLibrary.world_law_hunger.isEnabled() || woman.Level >= 2 * SimGlobals.m.nutrition_cost_new_baby))
            {
                bool boy = (Mix(mother, father, book.Month + 74) & 1) == 0;
                Deliver(boy ? man : woman, father, mother, 1, boy);
                count++;
            }
            if (WorldLawLibrary.world_law_hunger.isEnabled())
                woman.BirthCost += count * (double)SimGlobals.m.nutrition_cost_new_baby / woman.People;
            room -= count;
            book.Born += count;
            Testing.SimulationLab.Active?.Flow("vital.born.family", count);
            RecordBirths(count);
            return count;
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
            if (Cultiway.Const.GeneralSettings.EnableSkillSystems && !ModClass.I.WorldSaves.Restoring)
            {
                long id = child.IdAt(0);
                PotionWorld.Book.RecordBirths(id, father, mother, count, year);
                // 服过药的亲本是独立城册行。两列父母按较短的一段配对，必然只交付一个孩子。
                if (count == 1) Inherit(child, id, father, mother);
            }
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
