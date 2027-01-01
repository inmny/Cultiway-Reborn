using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Organizations;

/// <summary>团体选择哪些事务，实际执行还要检查技能、场地、出勤和库存。</summary>
[Flags]
internal enum Purpose
{
    None=0, Teach=1, Study=2, Guard=4, Escort=8, Build=16, Explore=32, Trade=64, Heal=128
}

/// <summary>职权与本领分开。授权只能在颁发它的机构和驻地使用。</summary>
[Flags]
internal enum Right
{
    None=0, Read=1, Teach=2, Invite=4, Dispatch=8, Spend=16, Sign=32, Govern=64, All=127
}

internal enum Succession { Merit, Nominate, Ballot }
internal enum Entry { Open, Sponsor, Exam }
internal enum Standing { Gathering, Active, Exile, Dormant, Dissolved, Absorbed }

/// <summary>预设只填初值，分家时复制当时有效的章程，之后独立修订。</summary>
internal sealed class Charter
{
    public Purpose Goals;
    public Entry Entry;
    public Succession Election;
    public string Field, Exclusive;
    public bool State, Sworn, Restricted;
    public int Minimum, Fee, Wage=1;
    public Right Members=Right.Read, Teachers=Right.Teach, Officers=Right.Dispatch|Right.Invite|Right.Spend;

    internal Charter Copy() => (Charter)MemberwiseClone();

    internal static readonly Dictionary<string,Charter> Patterns = new()
    {
        ["Academy"]=new() { Goals=Purpose.Teach|Purpose.Study|Purpose.Build, Field="Magic", Entry=Entry.Exam,
            Election=Succession.Ballot, Restricted=true },
        ["Order"]=new() { Goals=Purpose.Guard|Purpose.Escort|Purpose.Teach, Field="Knight", Entry=Entry.Sponsor,
            Election=Succession.Nominate, Sworn=true },
        ["Sect"]=new() { Goals=Purpose.Study|Purpose.Teach|Purpose.Heal, Exclusive="sect", Entry=Entry.Sponsor,
            Field="Xian", Restricted=true },
        ["Guild"]=new() { Goals=Purpose.Trade|Purpose.Escort|Purpose.Explore, Election=Succession.Ballot }
    };
}

/// <summary>具名成员的额外关系。原宗门和王国教职的等级、贡献仍向原资料查询。</summary>
internal sealed class Affiliate
{
    public long Person, Joined, Site, Sponsor, Vote;
    public int Merit, Service, Courses;
    public Purpose Interest;
    public bool Pledged;
    public string Grade, Qualification;
    /// <summary>最后一门在总坊完成交割的手艺，不因其他弟子后来接单而抹去。</summary>
    public string Workshop;
    public long Instructor;
}

/// <summary>长期职务或临时委托。任期以签发地时钟为准。</summary>
internal sealed class Commission
{
    public long Person, Issuer;
    public Right Rights;
    public string Name;
    public double Until;
}

/// <summary>驻地只持有已经实际交付的公产。城仓、宗门宝库、书架和专属实物仍由原系统保管。</summary>
internal sealed class Lodge
{
    public long Id, City, Space, Governor, Building, Controller, Version;
    public string Name;
    public int Gold, Income, Paid, Lessons, Journeys, Deliveries, Drills, Papers, Saved;
    public int Standing, Autonomy;
    public long LastAssembly=-1;
    public bool Independent, Offline;
    public double Next;
    public long LastReport;
    public List<Commission> Offices=new();
    public List<long> Books=new();
    public Dictionary<string,int> Stock=new();
    /// <summary>驻地按需开卷，只有一项在议或在办。结案后留摘要，下一项不继承旧授权。</summary>
    public Core.Institutions.Proceeding Matter;
    public List<Proposal> Options;
    /// <summary>驻地实际开办的工坊，按建筑用途分别保留一份账。</summary>
    public List<Industry> Shops;
    /// <summary>由未销工契恢复，出保期间不能把原驻地拆给别家。</summary>
    [Newtonsoft.Json.JsonIgnore] internal int Guarantees;
    public Assignment Work;
    public string Last, Focus;
    public int Amount(string item) => Stock.TryGetValue(item,out int n) ? n : 0;
}

/// <summary>成员和驻地以稳定编号相连，分支可独立掌握设施、预算和人员。</summary>
internal sealed class Association
{
    public long Id, Origin, Founder, Patron, Founded, Revision, Seat, Successor, Heir;
    public long Sect=-1, Chief;
    public int Generation;
    public string Name, Legacy;
    /// <summary>人员与财物由原有名册保管，禁止普通调度替它选举或派工。</summary>
    public bool Entrusted;
    /// <summary>只绑定本世界的原账。换档不沿用旧引用。</summary>
    [Newtonsoft.Json.JsonIgnore] internal IRegister Register;
    public Charter Rule;
    public Standing State;
    public Dictionary<long,Affiliate> Members=new();
    public List<Lodge> Sites=new();
    public List<string> Events=new();
    [Newtonsoft.Json.JsonIgnore] internal readonly List<long> Roster=new();
    [Newtonsoft.Json.JsonIgnore] internal readonly Dictionary<long,int> Positions=new();
    internal void Track(long id)
    {
        if(Positions.ContainsKey(id))return;
        Positions[id]=Roster.Count;
        Roster.Add(id);
    }
    internal void Forget(long id)
    {
        if(!Positions.TryGetValue(id,out int i))return;
        long last=Roster[Roster.Count-1];
        Positions[last]=i;
        Roster[i]=last;
        Roster.RemoveAt(Roster.Count-1);
        Positions.Remove(id);
    }
    /// <summary>按需要保存本会核准的版本和实际签发的权益。</summary>
    public List<Core.Institutions.Procedure> Statutes;
    public List<Entitlement> Awards;
    public List<Notice> Minutes;
    public Resolution Motion;
    public int Successions, Splits, Reforms, Breaches;
    internal Lodge Home => Sites.Find(b=>b.Id==Seat);
    internal Lodge At(long id) => Sites.Find(b=>b.Id==id);
    internal bool Living => State is not (Standing.Absorbed or Standing.Dissolved);
}

/// <summary>每人至多一票，决议绑定提出时的章程版本与具体分支。</summary>
internal sealed class Resolution
{
    public long Author, Site, Version;
    public Purpose Proposal;
    public Dictionary<long,bool> Ballots=new();
}

/// <summary>同一项目的执行、资源预留与验收凭证。不会序列化行为回调或人物对象。</summary>
internal sealed class Assignment
{
    public long Matter;
    public int StepIndex;
    public long Id, Executor, Partner, Target, Site, Space, Client, Contract, Version, Project;
    public int Step, Escrow;
    public Purpose Kind;
    public string Resource, Subject;
    public double Due;
}

/// <summary>协议只在有来往的双方之间存在，押金从出资驻地转出。</summary>
internal sealed class Compact
{
    public long Id, From, To, Origin, Destination;
    public Purpose Services;
    public int Price, Trust;
    public bool Closed, Fulfilled, Hostile, Alliance;
    public string License;
    public double Deadline;
}
