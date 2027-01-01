using System;
using Cultiway.Core.ActorFiltering;
using Cultiway.Core.Persistence;

namespace Cultiway.Content.Autonomy;

public static partial class People
{
    /// <summary>同一次快照中的身份和归属。访问主图、洞天和在途居民都使用永久编号。</summary>
    public readonly struct PersonRef
    {
        /// <summary>世界换档后自动失效。</summary>
        private readonly PersonSnapshot snapshot;
        /// <summary>人物编号。</summary>
        public readonly long Id;
        /// <summary>绑定只读快照，读取时不产生原版人物。</summary>
        public PersonRef(PersonSnapshot snapshot, long id)
        {
            this.snapshot = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
            Id = id;
        }
        /// <summary>缺少、未知和实际零值仍按查询规则区分。</summary>
        public object Read(string field) => snapshot.Read(Id, field);
    }

    /// <summary>主线程取得限定范围的计算输入。每次至多处理一页数量的成员，可横跨页边界。</summary>
    public static NumberWork PrepareNumbers(City city, long first, int count, string field) =>
        PopulationRegister.PrepareNumbers(city, first, count, field);

    /// <summary>只保留输入副本和提交条件。计算可以在后台，交付必须回到游戏线程。</summary>
    public sealed class NumberWork
    {
        private readonly int[] input;
        private readonly long first;
        private readonly Func<int[], bool> publish;
        private int[] result;

        /// <summary>拍下本次输入及其归属版本。</summary>
        internal NumberWork(long first, int[] input, Func<int[], bool> publish)
        {
            this.first = first;
            this.input = input;
            this.publish = publish;
        }

        /// <summary>在纯数值副本上执行。调用方传入的规则不访问原版对象。</summary>
        public void Evaluate(Func<long, int, int> rule)
        {
            result = null;
            var output = new int[input.Length];
            for (int i = 0; i < output.Length; i++) output[i] = rule(first + i, input[i]);
            result = output;
        }

        /// <summary>旧结果、已移动的成员和重复提交全部拒绝。</summary>
        public bool Commit()
        {
            var values = result;
            result = null;
            return values != null && publish(values);
        }
    }
}

internal static partial class PopulationRegister
{
    /// <summary>分页与活动名册分别检验，保护读计算期间的写入和所有权变更。</summary>
    internal static People.NumberWork PrepareNumbers(City city, long first, int count, string field)
    {
        if (count > PersonPages.Width || !NumericField(field) || !Registered(city, first, count)) return null;
        var book = Local(city);
        var snapshot = Publish(city, new[] { field }, first, count);
        var values = new int[count];
        for (int i = 0; i < count; i++)
        {
            var person = new People.PersonRef(snapshot, first + i);
            if (person.Read(field) is not int number) return null;
            values[i] = number;
        }
        long version = book.Revision;
        long columns = Pages.Revision;
        return new People.NumberWork(first, values, output => !snapshot.Expired && city.isAlive() &&
            Local(city) == book && book.Revision == version && Pages.Revision == columns &&
            ChangeNumbers(city, first, field, output));
    }

    /// <summary>一个家庭被拆开结算后，只有相邻、资料等价且无独立托管状态的成员才能重新共用进度。</summary>
    private static bool Compatible(Cohort a, Cohort b)
    {
        if (a.BirthAffinity != 0 || b.BirthAffinity != 0 || a.Units[a.Units.Count - 1].End > b.Units[0].First ||
            a.Invalid || b.Invalid || a.MedicineFormula != null || b.MedicineFormula != null ||
            a.OtherFormulas != null || b.OtherFormulas != null || a.Progress != null || b.Progress != null ||
            a.Discipline != null || b.Discipline != null ||
            a.LessonBook != null || b.LessonBook != null || a.LessonDepth != 0 || b.LessonDepth != 0 ||
            a.Identity != null || b.Identity != null || a.Sections != null || b.Sections != null ||
            a.Person != 0 || b.Person != 0 || a.Origin != 0 || b.Origin != 0 || a.Ancestry != null || b.Ancestry != null ||
            a.RecoveryDay != b.RecoveryDay || a.Timers != null || b.Timers != null || a.ArchivedAt.HasValue || b.ArchivedAt.HasValue || a.Clock != b.Clock ||
            a.SectId > 0 || b.SectId > 0 || a.Spouse != 0 || b.Spouse != 0 || a.Partner != 0 || b.Partner != 0 ||
            a.Children != 0 || b.Children != 0 || a.HasDeadline || b.HasDeadline || a.Wounds != 0 || b.Wounds != 0 ||
            a.PoisonTicks != 0 || b.PoisonTicks != 0 || a.SlowedUntil != 0 || b.SlowedUntil != 0 ||
            a.Study != 0 || b.Study != 0 || a.Wakan != 0 || b.Wakan != 0 || a.Year != b.Year || a.Adult != b.Adult ||
            a.Lifespan != b.Lifespan || a.Immortal != b.Immortal || a.Home != b.Home || a.Parent != b.Parent ||
            a.Other != b.Other || a.Clan != b.Clan || a.Species != b.Species || a.Subspecies != b.Subspecies ||
            a.Nutrition != b.Nutrition || a.BirthCost != b.BirthCost || a.Edition != b.Edition || a.Shortfall != b.Shortfall || a.Hunger != b.Hunger ||
            a.Rations / a.People != b.Rations / b.People) return false;
        if (a.Forms == b.Forms) return true;
        if (a.Forms == null || b.Forms == null || a.Forms.Length != b.Forms.Length) return false;
        for (int i = 0; i < a.Forms.Length; i++)
        {
            var x = a.Forms[i];
            var y = b.Forms[i];
            if (x.Sex != y.Sex || x.Head != y.Head || x.Skin != y.Skin || x.Shade != y.Shade ||
                x.Style != y.Style || x.Vocabulary != y.Vocabulary) return false;
        }
        return true;
    }

    /// <summary>按永久编号排定资源次序。差异页按编号索引，合并成员区间不修改个人属性。</summary>
    private static void OrderMembers(Census book)
    {
        var rows = book.Residents;
        rows.RemoveAll(row => row.People == 0);
        if (rows.Count < 2) return;
        rows.Sort((left, right) => left.Units[0].First.CompareTo(right.Units[0].First));
        int kept = 1;
        for (int i = 1; i < rows.Count; i++)
        {
            var previous = rows[kept - 1];
            var next = rows[i];
            if (!Compatible(previous, next))
            {
                rows[kept++] = next;
                continue;
            }
            previous.People = checked(previous.People + next.People);
            int last = previous.Units.Count - 1;
            var left = previous.Units[last];
            if (left.End == next.Units[0].First)
            {
                previous.Units[last] = new Members(left.First, checked(left.Length + next.Units[0].Length));
                for (int j = 1; j < next.Units.Count; j++) previous.Units.Add(next.Units[j]);
            }
            else previous.Units.AddRange(next.Units);
            previous.Rations += next.Rations;
        }
        rows.RemoveRange(kept, rows.Count - kept);
        book.InvalidateMembers();
    }
}
