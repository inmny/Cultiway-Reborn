using Cultiway.Core.Institutions;
using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Autonomy;
using Cultiway.Content.Components;
using Cultiway.Content.Knowledge;
using Cultiway.Core;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Organizations;

internal sealed partial class Registry
{
    internal bool Indexed(long person,string path)=>byPerson.TryGetValue(person,out var list) &&
        list.Any(id=>Get(id)?.Legacy==path && Get(id).Living);

    internal static Charter Plan(string seed, Purpose goals, string discipline, Entry entry, Succession succession,
        int minimum, int fee, bool sworn)
    {
        var rule=Charter.Patterns[seed].Copy();
        rule.Goals=goals;
        rule.Field=discipline;
        rule.Entry=entry;
        rule.Election=succession;
        rule.Minimum=minimum;
        rule.Fee=fee;
        rule.Sworn=sworn;
        return rule;
    }

    private static bool Eligible(Charter rule,Actor person)=>person?.data!=null && person.isAlive() &&
        !person.isBaby() && person.isSapient() && (string.IsNullOrEmpty(rule.Field) ||
        Scholarship.RankIn(person.GetExtend(),rule.Field)>=rule.Minimum);

    internal Association Found(Actor founder,string name,Charter charter,City town)
    {
        if(charter==null || charter.Goals==Purpose.None || charter.Fee<0 || charter.Minimum<0 ||
            charter.Wage<0 || string.IsNullOrWhiteSpace(name) || name.Length>60 || !Eligible(charter,founder) ||
            town?.kingdom==null || founder.current_tile?.zone?.city!=town || Where(founder)!=0 ||
            Local(town.id).Any(a=>a.Name==name) || !Compatible(founder,charter)) return null;
        var g=Create(name, charter,founder,town,charter.State ? town.kingdom.id:0);
        Enroll(g,g.Home,founder,0);
        Log(g,"UnionFounded",founder.getName()+" 创立 "+name,founder);
        return g;
    }

    private bool Compatible(Actor a,Charter charter)=>string.IsNullOrEmpty(charter.Exclusive) ||
        (charter.Exclusive!="sect" || a.GetExtend().sect==null) && !Of(a).Any(g=>g.Rule.Exclusive==charter.Exclusive);

    internal bool Contains(Association g,Actor actor)
    {
        if (g?.Living!=true || actor?.data==null || !actor.isAlive()) return false;
        if (g.Entrusted) return Office(g, actor.id) != Right.None;
        if (g.Sect>=0) return actor.GetExtend().sect?.getID()==g.Sect;
        if(g.Legacy!=null)
            return actor.kingdom?.id==g.Patron && Society.For(g.Legacy) is { } source &&
                source.Office(actor.GetExtend())!=null && source.Enrolled(actor.GetExtend(),g.Generation);
        return g.Members.ContainsKey(actor.id);
    }

    private Affiliate Enroll(Association g,Lodge b,Actor actor,long sponsor)
    {
        if(g.Members.TryGetValue(actor.id,out var old)) return old;
        var record=new Affiliate { Person=actor.id,Site=b.Id,Joined=WorldCalendar.MonthIndex(World.world.getCurWorldTime()),
            Sponsor=sponsor,Grade="成员",Interest=g.Rule.Goals };
        g.Members.Add(actor.id,record);
        IndexMember(g, actor.id);
        if(g.Members.Count>=2) g.State=Standing.Active;
        g.Revision++;
        return record;
    }

    /// <summary>本人到场后才确认身份、引荐资格与实付学费。原生宗门只由原招募入口办理。</summary>
    internal bool Join(Association g,Lodge b,Actor actor,Actor sponsor)
    {
        if (g?.Entrusted == true)
            return Bound(g) && g.Home == b && Present(actor, b) && Eligible(g.Rule, actor) &&
                sponsor?.id == g.Chief && Present(sponsor, b) && g.Register.Admit(actor);
        if(!Owned(g,b) || !Accessible(g,b) || !Present(actor,b) || !Eligible(g.Rule,actor) || Contains(g,actor) ||
            !Compatible(actor,g.Rule)|| g.Rule.State && actor.kingdom?.id!=g.Patron || g.Legacy!=null) return false;
        if(g.Rule.Entry==Entry.Sponsor && (!Allowed(g,b,sponsor,Right.Invite) || !Present(sponsor,b))) return false;
        if(g.Sect>=0) return WorldboxGame.I.Sects.get(g.Sect)?.TryRecruitExternalMember(sponsor,actor)==true;
        if(g.Rule.Entry==Entry.Exam && g.Rule.Field!=null && Scholarship.RankIn(actor.GetExtend(),g.Rule.Field)<g.Rule.Minimum) return false;
        if(!Deposit(b,actor,g.Rule.Fee)) return false;
        Enroll(g,b,actor,sponsor?.id??0);
        Log(g,null,actor.getName()+" 加入 "+b.Name);
        return true;
    }

    internal bool Owned(Association g,Lodge b)=>this==Current && g?.Living==true && !g.Entrusted && b!=null && Get(g.Id)==g && g.At(b.Id)==b;

    internal bool Allowed(Association g,Lodge b,Actor actor,Right required)
    {
        if (g?.Entrusted == true)
            return required == Right.Read && g.Home == b && Contains(g, actor);
        if(!Owned(g,b) || !Contains(g,actor) || b.Offline || !Accessible(g,b)) return false;
        if(g.Sect>=0)
        {
            if(actor.HasSectPermission(SectPermissions.ManageSect)) return true;
            return required switch
            {
                Right.Teach=>actor.HasSectPermission(SectPermissions.TeachSectCultibook),
                Right.Invite=>actor.HasSectPermission(SectPermissions.RecruitMember),
                Right.Spend=>actor.HasSectPermission(SectPermissions.ManageTreasure),
                Right.Read=>actor.HasSectPermission(SectPermissions.ReadBasicScripture),
                _=>false
            };
        }
        if(g.Chief==actor.id && (b==g.Home || Present(actor,b))) return true;
        // 首席异地授权仍需上方的到场检查。
        var rights = g.Legacy != null ? g.Rule.Members : Rights(g.Members, 0, actor.id, g.Rule.Members);
        if(g.Legacy!=null && Society.For(g.Legacy).Office(actor.GetExtend())?.authority>=1) rights|=g.Rule.Teachers;
        if(g.Members.TryGetValue(actor.id,out var member) && member.Site==b.Id && member.Courses>=2 &&
            member.Service>=1) rights|=g.Rule.Teachers;
        if(b.Governor==actor.id) rights|=g.Rule.Officers;
        foreach(var office in b.Offices)
            if(office.Person==actor.id && (office.Until<=0 || office.Until>Now(b)) &&
                office.Issuer==g.Chief && (Contains(g,Person(office.Issuer)) || PopulationRegister.InDirectory(office.Issuer))) rights|=office.Rights;
        return (rights&required)==required;
    }

    internal bool Appoint(Association g,Lodge site,Actor by,Actor who,Right rights,double duration,string title)
    {
        if (g==null || g.Sect>=0 || !Allowed(g,site,by,Right.Govern) || by.id!=g.Chief || !Contains(g,who) ||
            !Present(who,site) || !Present(by,site) || duration<0 || double.IsNaN(duration) || double.IsInfinity(duration) ||
            (rights&Right.Govern)!=0) return false;
        site.Offices.RemoveAll(c=>c.Person==who.id);
        if(rights!=Right.None) site.Offices.Add(new Commission { Person=who.id,Issuer=by.id,Rights=rights,
            Until=duration>0?Now(site)+duration:0,Name=title });
        g.Revision++;
        Log(g,null,who.getName()+(rights==Right.None?" 卸任":" 出任 "+title));
        return true;
    }

    private void Remove(Association g,long id)
    {
        if (!g.Members.Remove(id)) return;
        UnindexMember(g, id);
        g.Awards?.RemoveAll(a=>a.Person==id);
        g.Motion?.Ballots.Remove(id);
        foreach(var b in g.Sites)
        {
            b.Offices.RemoveAll(c=>c.Person==id || c.Issuer==id);
            if(b.Governor==id)b.Governor=0;
            if(b.Matter is {Settled:false} c && (c.People.Contains(id)||c.Officer==id))Abort(g,b,Stage.Rejected);
            if(b.Work!=null && (b.Work.Executor==id || b.Work.Partner==id)) Cancel(g,b,"人员离任");
        }
        if(g.Successor==id)g.Successor=0;
        g.Revision++;
    }

    internal bool Leave(Association g,Actor actor)
    {
        if(!Contains(g,actor) || g.Legacy!=null) return false;
        if (g.Entrusted) return g.Register.Resign(actor);
        if(g.Sect>=0) return WorldboxGame.I.Sects.get(g.Sect)?.LeaveSect(actor)==true;
        Remove(g,actor.id);
        if(g.Chief==actor.id) Elect(g);
        return true;
    }

    private static void InstallChief(Association g,Actor actor)
    {
        if (actor != null) InstallChief(g, actor.id, false);
    }

    /// <summary>按永久身份移交主持权。本人换身撤销旧授权，但不增加继任次数。</summary>
    private static void InstallChief(Association g, long id, bool replaced)
    {
        if (id <= 0 || id == g.Chief) return;
        var actor = Person(id);
        long former = g.Chief;
        g.Chief = g.Home.Governor = id;
        g.Successor = 0;
        foreach(var b in g.Sites) b.Offices.RemoveAll(c=>c.Issuer==former);
        g.Revision++;
        if (replaced) return;
        g.Successions++;
        Log(g,"UnionSucceeded",(actor?.getName() ?? "#" + id)+" 继任",actor);
    }

    internal bool Recommend(Association g,Actor by,Actor who)
    {
        if(g==null || g.Entrusted || g.Sect>=0 || g.Legacy!=null || !Contains(g,by)||!Contains(g,who))return false;
        if(g.Rule.Election==Succession.Nominate && by.id==g.Chief) g.Successor=who.id;
        else if(g.Rule.Election==Succession.Ballot) g.Members[by.id].Vote=who.id;
        else return false;
        return true;
    }

    /// <summary>原生组织与独立名册共用任职顺序，同分按任期、永久编号取舍，读档不依赖字典顺序。</summary>
    /// <param name="candidates">由章程筛选的合格提名人。</param>
    /// <param name="priority">按提名、票数、功绩、加入时间和编号依次排序。</param>
    internal static T Successor<T>(IEnumerable<T> candidates,
        Func<T, (bool Nominated, int Votes, double Merit, long Joined, long Id)> priority) =>
        candidates.Select(person => (person, key: priority(person)))
            .OrderByDescending(x => x.key.Nominated).ThenByDescending(x => x.key.Votes)
            .ThenByDescending(x => x.key.Merit).ThenBy(x => x.key.Joined).ThenBy(x => x.key.Id)
            .Select(x => x.person).FirstOrDefault();

    /// <summary>受托组织保留自己的凭据。只从会员原账读取权限，不生成第二份成员。</summary>
    /// <param name="roster">成员的永久编号与原始凭据。</param>
    /// <param name="chief">现任主持。</param>
    /// <param name="person">待核对的人物。</param>
    /// <param name="member">普通成员依章程享有的权利。</param>
    internal static Right Rights<T>(Dictionary<long,T> roster, long chief, long person, Right member) =>
        !roster.ContainsKey(person) ? Right.None : chief == person ? Right.All : member;

    /// <summary>失去在场资格只会缺勤。人口册内仍然在世的首席不会被当作死亡。</summary>
    private void Elect(Association g)
    {
        var tally=new Dictionary<long,int>();
        if(g.Rule.Election==Succession.Ballot)
            foreach(var elector in g.Members.Values)
                if(elector.Vote>0 && Contains(g,Person(elector.Person)))
                    tally[elector.Vote]=tally.TryGetValue(elector.Vote,out var n)?n+1:1;
        var candidate = Successor(g.Members.Values.Where(a => Contains(g, Person(a.Person))),
            a => (a.Person == g.Successor && g.Rule.Election == Succession.Nominate,
                tally.TryGetValue(a.Person, out var votes) ? votes : 0, a.Merit, a.Joined, a.Person));
        if(candidate!=null) InstallChief(g,Person(candidate.Person));
        else { g.Chief=0; g.State=Standing.Dormant; }
    }

    /// <summary>与实际支持者绑定的主张。每位成员仅一票，过期决议重新提议。</summary>
    internal bool Vote(Association g,Lodge b,Actor voter,Purpose proposal,bool support)
    {
        if(!Owned(g,b) || !Accessible(g,b) || !Contains(g,voter) || !g.Members.ContainsKey(voter.id) || proposal==Purpose.None || !Present(voter,b))return false;
        if(g.Motion==null || g.Motion.Version!=g.Revision)
            g.Motion=new Resolution { Site=b.Id,Version=g.Revision,Proposal=proposal,Author=voter.id };
        var m=g.Motion;
        if(m.Proposal!=proposal || m.Site!=b.Id || m.Ballots.ContainsKey(voter.id)) return false;
        m.Ballots.Add(voter.id,support);
        if(support)g.Members[voter.id].Interest=proposal;
        int yes=m.Ballots.Values.Count(a=>a);
        if(yes>g.Members.Count/2)
        {
            g.Rule.Goals=proposal;
            g.Reforms++;
            g.Revision++;
            g.Motion=null;
            Log(g,"UnionReform",yes+" 票通过新章程",voter,b);
        }
        else if(m.Ballots.Count-yes>g.Members.Count/2 || m.Ballots.Count==g.Members.Count)
        {
            b.Autonomy=Math.Min(12,b.Autonomy+yes);
            g.Motion=null;
            Log(g,null,b.Name+" 的提案未获多数支持");
        }
        return true;
    }

    /// <summary>地方独立时整座驻地原地换约，只转移明确跟随的实际成员。</summary>
    internal Association Separate(Association g,Lodge b,Actor caller,string name)
    {
        if(!Owned(g,b)|| b==g.Home || b.Governor!=caller?.id || !Contains(g,caller) || !Present(caller,b) ||
            g.Sect>=0 || g.Legacy!=null || b.Work!=null || b.Matter is {Settled:false} || b.Guarantees>0 || b.Autonomy<2 || string.IsNullOrWhiteSpace(name) ||
            Relations(g).Any(d=>!d.Closed && (d.Origin==b.Id || d.Destination==b.Id))) return null;
        var followers=g.Members.Values.Where(a=>a.Site==b.Id && (a.Interest==g.Members[caller.id].Interest ||
            a.Person==caller.id) && a.Person!=g.Chief && Contains(g,Person(a.Person))).ToArray();
        if (!followers.Any(a=>a.Person==caller.id))return null;
        var child=new Association { Id=++Sequence,Origin=g.Id,Chief=caller.id,Founder=caller.id,Name=name,
            Rule=g.Rule.Copy(),Founded=WorldCalendar.Year(World.world.getCurWorldTime()),Seat=b.Id,State=Standing.Active };
        child.Rule.Goals=g.Members[caller.id].Interest;
        child.Rule.State=false;
        g.Sites.Remove(b);
        b.Offices.Clear();
        b.Autonomy=0;
        b.Independent=true;
        b.Version++;
        child.Sites.Add(b);
        foreach(var a in followers) { Remove(g,a.Person); child.Members.Add(a.Person,a); }
        foreach(var a in g.Members.Values) if(a.Site==b.Id) a.Site=g.Seat;
        Groups.Add(child.Id,child);
        Index(child);
        g.Splits++;
        g.Revision++;
        Log(g,"UnionSplit",b.Name+" 独立为 "+name,caller,b);
        Log(child,"UnionFounded","由 "+g.Name+" 分立",caller);
        return child;
    }

    private void Close(Association g,long heir)
    {
        if(!g.Living)return;
        foreach(var b in g.Sites)
        {
            Abort(g,b,Stage.Rejected);
            Cancel(g,b,"组织停办");
            if (b.Shops == null) continue;
            foreach (var floor in b.Shops)
                if (floor.Busy) Interrupt(g, b, floor, "宗门解散");
        }
        foreach(var d in Relations(g).Where(d=>!d.Closed && (d.From==g.Id || d.To==g.Id)).ToArray()) End(d,false);
        rotation.Remove(g.Id);
        foreach(var id in g.Members.Keys)
            if(byPerson.TryGetValue(id,out var entries))entries.Remove(g.Id);
        g.Heir=heir;
        g.State=heir>0?Standing.Absorbed:Standing.Dissolved;
        g.Revision++;
        Log(g,"UnionEnded",heir>0?"并入 "+Get(heir).Name:"解散");
    }
}
