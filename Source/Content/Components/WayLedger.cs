using System;
using System.Collections.Generic;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Components;

/// <summary>随人保存的同修经历。未分心走第二条路的人不分配。</summary>
internal struct ParallelPractice : IComponent
{
    /// <summary>实修记录。外部调用只持有账册，不长期持有组件引用。</summary>
    internal WayLedger Ledger;
}

/// <summary>一个体系或一卷功法占去的工夫，不重复保存境界或资源。</summary>
public sealed class WayStudy
{
    /// <summary>体系编号或实际修法编号。</summary>
    public string Id;

    /// <summary>按有效修炼月份累计。</summary>
    public float Months;

    /// <summary>真正指点此路的原版人物编号。</summary>
    public long Teacher;

    /// <summary>实物交割或寄念成形，不能换算成入账修为。</summary>
    public int Deeds;

    /// <summary>只在比对互证时将两次已成实绩折作一路经历。</summary>
    [Newtonsoft.Json.JsonIgnore]
    internal float Evidence => Months + Deeds * .5f;
}

/// <summary>本人两门功夫的交替印证，方向由当次出手决定。</summary>
public sealed class WayBond
{
    /// <summary>最初亲练的两路，顺序不影响匹配。</summary>
    public string First, Second;

    /// <summary>两边投入都足够时才算一次。</summary>
    public int Turns;

    /// <summary>实战、挡劫或实作中用过、奏效、落空的次数和接连失误。</summary>
    public int Worked, Missed, Faults;

    /// <summary>最近一次真实出手，方便读者核对发生了什么。</summary>
    public string LastUse;

    /// <summary>听来的底本与亲自写就的版本不同，藏经处只认确实收下的卷册。</summary>
    public string Guide, Written;

    /// <summary>祖师、授法者和实际收书的宗门。</summary>
    public long Founder, Teacher, Shelf = -1;

    /// <summary>所据版本的代数与当日已有的亲证次数。</summary>
    public int Generation, AtReading;

    /// <summary>同修成色只看本人的交替、亲证与反例。世代和抄书次数不顶替其中任何一项。</summary>
    [Newtonsoft.Json.JsonIgnore]
    public int Depth =>
        Turns <= 0 ? 0 :
        Faults >= 3 || Turns < (Guide == null ? 3 : 2) ? 1 :
        Turns < 6 || Worked < 3 ? 2 :
        Turns < 12 || Worked < 8 ? 3 : 4;
}

/// <summary>只有人物自己练过的路才有投入记录。编号随存档，运行时资产留在各自登记处。</summary>
public sealed partial class WayLedger
{
    /// <summary>由本人确定的主路。未定时随实际进境和投入取舍。</summary>
    public string Main;

    /// <summary>正在访求的路、实际所听的课，二者都不算已入门。</summary>
    public string Wish, Lesson;

    /// <summary>授业人、听讲次数与下次能受业的本界日期。</summary>
    public long Guide;

    /// <summary>尚未完成的同师听讲次数。</summary>
    public int Heard;

    public double NextLesson;

    /// <summary>本人确实投入过的工夫。</summary>
    public List<WayStudy> Studies = new();

    /// <summary>确实交替过的修法，未见过的组合不分配。</summary>
    public List<WayBond> Links = new();

    /// <summary>本人取舍。</summary>
    public WayPace Pace;

    /// <summary>已经护在身上的余力，使用一次便从这里扣掉。</summary>
    public float Ward;

    /// <summary>问道有了新结果才在安全换工时评估著述。</summary>
    public bool CanWrite;

    /// <summary>条件不足时在下一个本界月再查。</summary>
    public double NextBook;

    /// <summary>自然冲关实际借力的次数、受护的风雷与失败次数。</summary>
    public int Assisted, Sheltered, Setbacks;

    /// <summary>双丹同照后才有的第二处神魂寄托。</summary>
    public TwinSoul Twin;

    /// <summary>走火后暂时守一，痊愈回到自主选择。</summary>
    public bool Retreat;

    /// <summary>最近练满半月的路、当前在练的路。</summary>
    public string Last, Pursuing;

    /// <summary>仙道本次实修、上一次练满半月的版本和本次投入。</summary>
    public string Page, LastPage;

    /// <summary>本次连续运转这一篇所积的有效月数。</summary>
    public float InPage;

    /// <summary>未满半月的投入、积压的负担、康复月数。</summary>
    public float Interval, Stress, Mending;

    /// <summary>当前道伤和一生累计失控次数。</summary>
    public int Scars, Fractures;

    /// <summary>两路共用一笔经历，调换主次不重领印证。</summary>
    internal WayBond Tie(string a, string b)
    {
        foreach (var bond in Links)
            if (bond.First == a && bond.Second == b || bond.Second == a && bond.First == b)
                return bond;
        return null;
    }

    /// <summary>找不到时从零起算。</summary>
    internal WayStudy Find(string id)
    {
        foreach (var line in Studies)
            if (line.Id == id)
                return line;
        return null;
    }

    /// <summary>只接受有界的实数、唯一的路名和现存的登记。</summary>
    internal bool Valid()
    {
        if (Studies == null || Studies.Count > Ways.StudyLimit ||
            Main != null && Core.Progression.ProgressionService.GetRegistered(Main) == null) return false;
        if (!double.IsFinite(NextBook) || Heard is < 0 or > 2 || (Heard > 0) != (Lesson != null) ||
            Heard > 0 && Guide <= 0 ||
            !double.IsFinite(NextLesson) ||
            Wish != null && Core.Progression.ProgressionService.GetRegistered(Wish) == null ||
            Lesson != null && Core.Progression.ProgressionService.GetRegistered(Lesson) == null) return false;
        if (!(Ward >= 0 && Ward <= 90) || !(InPage >= 0 && InPage <= Ways.TimeLimit)) return false;
        if (Assisted is < 0 or > 100000 || Sheltered is < 0 or > 100000 || Setbacks is < 0 or > 100000 ||
            Twin != null && !Twin.Valid()) return false;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in Studies)
            if (line == null || string.IsNullOrEmpty(line.Id) || line.Id.Length > 256 ||
                line.Deeds is < 0 or > 100000 ||
                !(line.Months >= 0 && line.Months <= Ways.TimeLimit) || !seen.Add(line.Id))
                return false;
        if (Page != null && !seen.Contains(Page) || LastPage != null && !seen.Contains(LastPage)) return false;
        if (Links == null || Links.Count > 24 || (byte)Pace > (byte)WayPace.Force ||
            Scars is < 0 or > 4 || Fractures is < 0 or > 100000 || !(Interval >= 0 && Interval < .5f) ||
            !(Stress >= 0 && Stress <= 100) || !(Mending >= 0 && Mending < 6) ||
            Last != null && !seen.Contains(Last) || Pursuing != null && !seen.Contains(Pursuing)) return false;
        foreach (var bond in Links)
            if (bond == null || bond.First == bond.Second || !seen.Contains(bond.First) ||
                !seen.Contains(bond.Second) ||
                bond.Turns is < 0 or > 100000 || bond.Worked is < 0 or > 100000 || bond.Missed is < 0 or > 100000 ||
                bond.Faults is < 0 or > 3 || bond.Generation is < 0 or > 1000 || bond.AtReading < 0 ||
                bond.AtReading > bond.Worked || bond.Shelf < -1 || bond.Shelf >= 0 && bond.Written == null ||
                (bond.Generation > 0) != (bond.Guide != null || bond.Written != null) ||
                bond.Guide != null && (bond.Guide.Length == 0 || bond.Teacher <= 0) ||
                bond.Generation > 0 && bond.Founder <= 0 || Tie(bond.First, bond.Second) != bond)
                return false;
        return true;
    }
}