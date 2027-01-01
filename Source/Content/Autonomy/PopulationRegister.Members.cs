using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace Cultiway.Content.Autonomy;

internal static partial class PopulationRegister
{
    /// <summary>原版单位号的连续区间。尾端不包含在内，迁居和跨界不换号。</summary>
    [method: JsonConstructor]
    private readonly struct Members(long first, int length)
    {
        public readonly long First = first;
        public readonly int Length = length;
        [JsonIgnore] internal long End => First + Length;
    }

    private sealed partial class Cohort
    {
        /// <summary>同户共享生活条件。People 是可重建的旧档兼容列，成员由这些区间决定。</summary>
        public List<Members> Units;
        /// <summary>生成规则随户保存，个人快照优先。</summary>
        public int Edition;

        /// <summary>碎片户按累计人数定位，拆分或扩充后由区间引用、长度和总人数自动作废。</summary>
        private List<Members> indexed;
        private int[] ends;

        /// <summary>只合并同一行内相接的永久编号，不改变成员顺序和关系页。</summary>
        private void Normalize()
        {
            int kept = 0;
            for (int i = 0; i < Units.Count; i++)
            {
                var run = Units[i];
                if (kept != 0 && Units[kept - 1].End == run.First)
                {
                    var left = Units[kept - 1];
                    Units[kept - 1] = new Members(left.First, checked(left.Length + run.Length));
                }
                else Units[kept++] = run;
            }
            Units.RemoveRange(kept, Units.Count - kept);
            indexed = null;
            ends = null;
        }

        /// <summary>首次读取旧档时先接回原版编号，其余成员向本地图一次预留。</summary>
        internal bool IndexMembers()
        {
            if (Units == null)
            {
                int count = People;
                People = 0;
                Units = new List<Members>(1);
                Edition = 2;
                if (count == 1 && !string.IsNullOrEmpty(Identity))
                {
                    long id = JsonConvert.DeserializeObject<ActorData>(Identity, JsonHelper.read_settings).id;
                    if (id > 0)
                    {
                        Bind(id);
                        return true;
                    }
                }
                Grow(count);
                return true;
            }
            if (Edition is not (1 or 2)) throw new InvalidOperationException("无法识别人物生成规则");
            int size = 0;
            long end = 0;
            bool adjacent = false;
            foreach (var run in Units)
            {
                if (run.First <= 0 || run.Length <= 0 || run.First < end || run.End <= run.First)
                    throw new InvalidOperationException("人口编号区间重叠或越界");
                adjacent |= end == run.First;
                size = checked(size + run.Length);
                end = run.End;
            }
            World.world.map_stats.id_unit = Math.Max(World.world.map_stats.id_unit, end);
            if (adjacent) Normalize();
            bool changed = People != size || adjacent;
            People = size;
            return changed;
        }

        /// <summary>退回既有单位，不增加世界出生计数。</summary>
        internal void Bind(long id)
        {
            Units = new List<Members>(1) { new(id, 1) };
            Edition = 1;
            People = 1;
            World.world.map_stats.id_unit = Math.Max(World.world.map_stats.id_unit, checked(id + 1));
        }

        /// <summary>新生儿按原版发号顺序领取一段，不能回填已死亡的编号。</summary>
        internal void Grow(int count)
        {
            if (count <= 0) return;
            if (Units == null) IndexMembers();
            var map = World.world.map_stats;
            long start = map.id_unit;
            map.id_unit = checked(start + count);
            People = checked(People + count);
            if (Units.Count > 0 && Units[Units.Count - 1].End == start)
            {
                var last = Units[Units.Count - 1];
                Units[Units.Count - 1] = new Members(last.First, last.Length + count);
            }
            else Units.Add(new Members(start, count));
        }

        /// <summary>按户内次序只展开被访问的一个编号。</summary>
        internal long IdAt(int index)
        {
            if (index < 0 || index >= People) throw new ArgumentOutOfRangeException(nameof(index));
            if (Units.Count >= 16)
            {
                if (indexed != Units || ends.Length != Units.Count || ends[ends.Length - 1] != People)
                {
                    int total = 0;
                    var counts = new int[Units.Count];
                    for (int i = 0; i < Units.Count; i++) counts[i] = total = checked(total + Units[i].Length);
                    ends = counts;
                    indexed = Units;
                }
                int at = Array.BinarySearch(ends, index + 1);
                if (at < 0) at = ~at;
                return Units[at].First + index - (at == 0 ? 0 : ends[at - 1]);
            }
            foreach (var run in Units)
            {
                if (index < run.Length) return run.First + index;
                index -= run.Length;
            }
            throw new InvalidOperationException("人口索引与户籍不符");
        }

        /// <summary>身份确认不依赖原版实体，删除或迁走后旧引用立即失效。</summary>
        internal bool Contains(long id)
        {
            int lo = 0, hi = Units.Count - 1;
            while (lo <= hi)
            {
                int at = lo + (hi - lo) / 2;
                var run = Units[at];
                if (id < run.First) hi = at - 1;
                else if (id >= run.End) lo = at + 1;
                else return true;
            }
            return false;
        }

        /// <summary>分组和行程的随机数不改变个人先天资料。</summary>
        internal uint PersonalSeed(long id)
        {
            if (People == 1 && Person != 0 && Seed != 0) return Seed;
            return SeedFor(id, Subspecies, Edition);
        }

        internal static uint SeedFor(long id, long subspecies, int edition)
        {
            uint seed = Mix(id, subspecies, edition);
            return edition == 1 ? seed | 1u : Math.Max(1u, seed);
        }

        /// <summary>取出户尾连续的若干人。只复制身份段，粮食与饥荒余数按人数交割。</summary>
        internal Cohort Take(int count)
        {
            if (count <= 0 || count > People) throw new ArgumentOutOfRangeException(nameof(count));
            var selection = new List<Members>();
            for (int i = Units.Count - 1, left = count; left > 0 && i >= 0; i--)
            {
                var run = Units[i];
                int size = Math.Min(left, run.Length);
                selection.Add(new Members(run.End - size, size));
                left -= size;
            }
            selection.Reverse();
            return Extract(selection);
        }

        /// <summary>按具体编号交割一个人，保留原户其他成员。</summary>
        internal Cohort TakePerson(long id) => Extract(new List<Members> { new(id, 1) });

        /// <summary>从有序区间中扣除指定成员。整个选择验证成功后才提交双方变更。</summary>
        internal Cohort Extract(List<Members> selection)
        {
            if (selection.Count == 0) throw new ArgumentException(nameof(selection));
            var rest = new List<Members>(Units.Count);
            int next = 0, count = 0;
            foreach (var run in Units)
            {
                long at = run.First;
                while (next < selection.Count && selection[next].First < run.End)
                {
                    var take = selection[next++];
                    if (take.First < at || take.End > run.End || take.Length <= 0)
                        throw new InvalidOperationException("交出的人物不在原户");
                    if (at < take.First) rest.Add(new Members(at, (int)(take.First - at)));
                    at = take.End;
                    count += take.Length;
                }
                if (at < run.End) rest.Add(new Members(at, (int)(run.End - at)));
            }
            if (next != selection.Count) throw new InvalidOperationException("交割身份过期");
            var result = (Cohort)MemberwiseClone();
            result.Units = selection;
            result.People = count;
            if (count == 1)
            {
                long id = selection[0].First;
                result.Seed = PersonalSeed(id);
                (result.Parent, result.Other) = Parents(id);
                result.Ancestry = null;
            }
            if (People - count == 1)
            {
                long survivor = rest[0].First;
                Seed = PersonalSeed(survivor);
                (Parent, Other) = Parents(survivor);
                Ancestry = null;
            }
            result.Rations = Rations * count / People;
            Rations -= result.Rations;
            result.indexed = indexed = null;
            result.ends = ends = null;
            Units = rest;
            People -= count;
            return result;
        }

        internal void ReleaseOwners(AttackType cause)
        {
            var lab = Testing.SimulationLab.Active;
            lab?.Flow("vital.dead.roll", People);
            lab?.Flow("cause.roll." + cause, People);
            ArchiveLoss(this, cause);
            EndLinks(Units);
            var potions = ExternalPotions.PotionWorld.Book;
            if (potions.Lines.Count != 0)
                foreach (var run in Units) potions.RetireDescendants(run.First, run.Length);
            if (Identity != null || BirthAffinity > 0) ExternalPotions.PotionSources.Retire(IdAt(0));
            if (Identity == null) return;
            OpportunityWorld.Current.EndLink(IdAt(0));
            ReleaseEquipment(IdAt(0), this);
            LeaveSeat(IdAt(0), this);
            if (Spouse > 0) ForgetPartner(IdAt(0));
            if (Partner > 0 && World.world.units.get(Partner) is { } partner) YaoBeasts.SpiritBond.Release(partner);
            foreach (var run in Units) Persistence.WorldObjectSaveService.Retire(run.First, run.End);
        }

        /// <summary>按永久编号所在的固定小区间确定伤亡。一次只交割连续段，避免逐人为大城创建对象。</summary>
        internal int ApplyRisk(double probability, long month, long cause, AttackType reason)
        {
            if (People == 0 || !(probability > 0)) return 0;
            if (probability >= 1)
            {
                if (reason == AttackType.Other && TryReform()) return 0;
                int all = People;
                Lose(all, reason);
                return all;
            }
            // 固定区间内随机截取一段。跨页时使用相同起点、相同长度，重排存储不会重抽。
            const int width = 256;
            double expected = probability * width;
            List<Members> hits = null;
            foreach (var run in Units)
            {
                long first = run.First;
                while (first < run.End)
                {
                    long block = first / width;
                    int offset = (int)(first % width);
                    int length = (int)Math.Min(run.End - first, width - offset);
                    int amount = (int)(expected + Mix(block, month, cause) / 4294967296d);
                    if (amount > 0)
                    {
                        int start = (int)(Mix(block, month, cause + 1) % width);
                        // 环绕到区间开头的部分先写，保持 Extract 所需的递增次序。
                        if (start + amount > width) Add(0, start + amount - width);
                        Add(start, Math.Min(width, start + amount));
                    }
                    first += length;

                    void Add(int left, int right)
                    {
                        int at = Math.Max(offset, left);
                        int size = Math.Min(offset + length, right) - at;
                        if (size > 0) (hits ??= new()).Add(new Members(first + (at - offset), size));
                    }
                }
            }
            if (hits == null || reason == AttackType.Other && TryReform()) return 0;
            double supply = Rations;
            var lost = Extract(hits);
            lost.ReleaseOwners(reason);
            Rations = supply;
            return lost.People;
        }

        /// <summary>死亡只除名。原本剩余的全户粮食留给幸存者。</summary>
        internal void Lose(int count, AttackType reason)
        {
            if (count <= 0) return;
            double supply = Rations;
            Take(count).ReleaseOwners(reason);
            Rations = supply;
        }
    }
}
