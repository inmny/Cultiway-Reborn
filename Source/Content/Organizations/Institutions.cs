using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core;
using Cultiway.Core.Institutions;
using Cultiway.Content.Knowledge;
using Cultiway.Utils.Extension;
using Newtonsoft.Json;

namespace Cultiway.Content.Organizations;

/// <summary>权利不等同于掌握知识。颁授依据、期限和撤销状态随组织保存。</summary>
internal sealed class Entitlement
{
    public long Person, Source, Site;
    public string Title, License;
    public double Until;
    public bool Revoked;
}

/// <summary>从同一轮真实候选中保留可行的替代办法。</summary>
internal sealed class Proposal
{
    public long Person, Partner, Contract, World;
    public Purpose Service;
    public int Priority, Target;
    public string Subject;
}

/// <summary>每条可见记录保留当时的称呼与语义，词句在查看时取得。</summary>
internal sealed class Notice
{
    public long Id, Case, Actor;
    public int Year, Value;
    public string Who, Kind, Subject;
    public bool Restricted;
}

internal sealed partial class Registry
{
    /// <summary>只在制定和核验时读取真实资料。未知值不默认当零处理。</summary>
    private readonly struct Reading(Registry owner, Association group,Lodge site,Proceeding matter)
    {
        internal readonly Registry Owner=owner;
        internal readonly Association Group=group;
        internal readonly Lodge Site=site;
        internal readonly Proceeding Matter=matter;

        internal int? Value(Condition c)
        {
            var actor=Person(Matter.Person(c.Role));
            return Measures.TryGetValue(c.Measure,out var read)? read(this,actor,c.Key):null;
        }
        internal Truth Check(Condition c)=>c?.Check(Value)??Truth.Yes;
    }

    private static readonly Dictionary<string,Func<Reading,Actor,string,int?>> Measures = new()
    {
        ["Danger"]=(r,_,_)=>r.Site.Space==0 && Town(r.Site.City) is { } city ? city.isInDanger()?1:0:null,
        ["Gold"]=(r,_,_)=>r.Site.Gold,
        ["Stock"]=(r,_,k)=>string.IsNullOrEmpty(k)?null:r.Site.Amount(k),
        ["Fame"]=(r,_,_)=>r.Site.Standing,
        ["Support"]=(r,_,_)=>r.Matter.Votes.Values.Where(v=>v>0).Sum(),
        ["Score"]=(r,_,_)=>r.Matter.Score,
        ["Time"]=(r,_,_)=> (int)Math.Max(0,Now(r.Site)-r.Matter.Started),
        ["Present"]=(r,a,_)=>a==null?null:Present(a,r.Site)?1:0,
        ["Rank"]=(_,a,k)=>a==null?null:Scholarship.RankIn(a.GetExtend(),k),
        ["Health"]=(_,a,_)=>a==null?null:(int)(100L*a.getHealth()/Math.Max(1,a.getMaxHealth())),
        ["Merit"]=(r,a,_)=>a!=null && r.Group.Members.TryGetValue(a.id,out var m)?m.Merit:null,
        ["Faithful"]=(r,a,_)=>a==null?null:Faithful(r.Group,a)?1:0,
        ["Qualification"]=(r,a,k)=>a==null?null:QualifiedBy(r.Group,a.id,k,r.Site.Id)?1:0,
        ["Knows"]=(_,a,k)=>a==null?null:Scholarship.Sources(a.GetExtend()).Any(c=>c.Key==k)?1:0,
        ["Done"]=(r,a,k)=>a==null || string.IsNullOrEmpty(k)?null:
            r.Matter.Counts.TryGetValue(a.id,out var counts)&&counts.TryGetValue(k,out int n)?n:0,
        ["Credit"]=(r,a,_)=>a==null?null:r.Matter.Credits[Array.IndexOf(r.Matter.People,a.id)],
        ["Armed"]=(_,a,_)=>a==null?null:a.hasWeapon()?1:0
    };

    internal static bool QualifiedBy(Association g,long id,string title,long siteId=0)=>g.Living && g.Members.ContainsKey(id) && g.Awards?.Any(x=>
        x.Person==id && (siteId==0 || siteId==x.Site) && !x.Revoked && x.Title==title && g.At(x.Site) is { } site &&
        (x.Until<=0 || Now(site)<x.Until))==true;

    internal bool RevokeAward(Association g,Lodge b,Actor by,long source)
    {
        if(!Allowed(g,b,by,Right.Govern)||!Present(by,b)||
           g.Awards?.Find(x=>x.Site==b.Id && x.Source==source && !x.Revoked) is not { } entry)return false;
        entry.Revoked=true;
        Note(g,b,"Withdrawn",by,entry.Title);
        return true;
    }

    /// <summary>复制条款时绝不保留编辑中的数组。反序列化仅识别定义内的值。</summary>
    internal static Procedure CopyRule(Procedure rule) =>
        JsonConvert.DeserializeObject<Procedure>(JsonConvert.SerializeObject(rule));

    internal static bool Sound(Procedure rule,int count)=>rule!=null &&
        rule.Valid(count,Measures.ContainsKey,Recognized) && rule.Steps.All(s=>
            (!TryService(s.Action,out var purpose) || (Work[purpose].Pair ? s.Partner>=0 && s.Actor!=s.Partner : s.Partner<0)) &&
            (s.Action is not ("Test" or "Sustain") || s.Verify!=null));

    private static readonly Dictionary<string,Purpose> Services=WorkKeys();
    private static Dictionary<string,Purpose> WorkKeys()=>Enum.GetValues(typeof(Purpose)).Cast<Purpose>()
        .Where(x=>x!=Purpose.None).ToDictionary(x=>x.ToString());

    internal static bool PairRequired(string action)=>TryService(action,out var kind)&&Work[kind].Pair;

    internal bool Withdraw(Association g,Lodge b,Actor actor)
    {
        if(!Owned(g,b)||b.Matter is not {Settled:false} c || !Present(actor,b) ||
            c.Stage is Stage.Contested or Stage.Decided ||
            !(c.Stage==Stage.Debate && c.Author==actor.id) && !Allowed(g,b,actor,Right.Govern))return false;
        Abort(g,b,Stage.Rejected);
        return true;
    }

    internal static bool TryService(string key,out Purpose purpose)=>Services.TryGetValue(key,out purpose);
    internal static IEnumerable<string> ActivitiesList()=>Work.Keys.Select(s=>s.ToString()).Concat(Observations).OrderBy(s=>s);
    private static bool Recognized(string key)=>TryService(key,out var kind)?Work.ContainsKey(kind):Observations.Contains(key);

    /// <summary>直接从本届代表的起点取人，不从名册头部扫描到该处。</summary>
    private static IEnumerable<long> Constituency(Association g,long turn)
    {
        int n=g.Roster.Count;
        int first=n>1024?(int)(turn%n):0;
        for(int i=0;i<Math.Min(n,1024);i++)yield return g.Roster[(first+i)%n];
    }

    /// <summary>提交提案，锁定角色、版本、议事范围与评价方式。直接决定也保留签署与依据。</summary>
    internal Proceeding Propose(Association g,Lodge b,Actor author,Procedure rule,long[] people,bool automatic)
    {
        if(!Owned(g,b)||!Accessible(g,b)||b.Work!=null||b.Matter is {Settled:false}||
            !Contains(g,author)||!Present(author,b)||people==null || !Sound(rule,people.Length) ||
            rule.Award!=null && string.IsNullOrWhiteSpace(rule.Award) ||
            people.Distinct().Count()!=people.Length || people.Any(p=>!Contains(g,Person(p))) ||
            rule.Steps.Any(s=>TryService(s.Action,out var kind)&&(g.Rule.Goals&kind)==0))return null;
        var c=new Proceeding
        {
            Id=++Sequence,Site=b.Id,Author=author.id,Rule=CopyRule(rule),Version=b.Version,People=people.ToArray(),
            Names=people.Select(p=>Person(p).getName()).ToArray(),Started=Now(b),Due=Now(b)+rule.Term,
            Credits=new int[people.Length],Steps=rule.Steps.Select(_=>new Progress()).ToArray(),Auto=automatic
        };
        if(new Reading(this,g,b,c).Check(rule.Admission)!=Truth.Yes)return null;
        // 常务由在地负责人签署。议事按此时在地的有权代表计票，旧票不因人员调动改变权重。
        IEnumerable<long> members = rule.Consent==Consent.Director ? new[]{b.Governor} :
            Constituency(g,c.Id);
        foreach(long id in members)
        {
            var a=Person(id);
            if(!Present(a,b)||!Contains(g,a))continue;
            if(rule.Consent==Consent.Review && (people.Contains(id)||id==author.id||!Allowed(g,b,a,Right.Teach)))continue;
            int value=rule.Consent==Consent.Weighted ? 1+Math.Clamp(g.Members[id].Merit,0,50):1;
            c.Electors[id]=value;
            c.TotalVotes+=value;
        }
        if(c.Electors.Count<rule.Quorum || c.TotalVotes<=0)return null;
        b.Matter=c;
        Note(g,b,"Propose",author,rule.Title,rule.Edition);
        return c;
    }

    /// <summary>协商改稿需另立编号。旧案继续有效，直到新版通过全部提案检查。</summary>
    internal Proceeding AmendDraft(Association g,Lodge b,Actor author,Procedure revision,long[] people)
    {
        if(!Owned(g,b)||b.Matter is not {Stage:Stage.Debate} prior || revision==null ||
            prior.Rule.Private && !revision.Private || !Present(author,b) ||
            !(prior.People.Contains(author.id) || prior.Electors.ContainsKey(author.id)))return null;
        if(people==null || !Sound(revision,people.Length))return null;
        var copy=CopyRule(revision);
        copy.Edition=prior.Rule.Edition+1;
        b.Matter=null;
        try
        {
            var next=Propose(g,b,author,copy,people,false);
            if(next==null)return null;
            next.Previous=prior.Id;
            prior.Stage=Stage.Rejected;
            Note(g,b,"Revise",author,copy.Title,copy.Edition);
            return next;
        }
        finally { b.Matter??=prior; }
    }

    /// <summary>从实际失败与履约情况提出修改。须经在地有权者确认，旧案和个人收益保持不变。</summary>
    internal static Procedure RevisionOf(Proceeding c)
    {
        var copy=CopyRule(c.Rule);
        copy.Edition++;
        for(int i=0;i<copy.Steps.Length;i++)
        {
            var s=copy.Steps[i];
            s.Target=-1;s.Contract=s.World=0;
            if(c.Steps[i].Failed>0)s.Retry=Math.Min(8,s.Retry+1);
        }
        if(c.Hearings.Count>0 || c.Breaches.Count>0)copy.RequireSeal=true;
        if(c.Stage==Stage.Expired)copy.Term*=1.25;
        return copy;
    }

    /// <summary>义务与分配绑定具名签署者，表决同意不代替本人立约。</summary>
    internal bool Seal(Association g,Lodge b,Actor actor)
    {
        if(!Owned(g,b)||b.Matter is not {Stage:Stage.Debate} c || !Present(actor,b)||
            !Contains(g,actor)||!c.People.Contains(actor.id)||c.Seals.Contains(actor.id)||Now(b)>=c.Due)return false;
        c.Seals.Add(actor.id);
        Note(g,b,"Seal",actor,c.Rule.Title);
        return true;
    }

    /// <summary>赞成、反对与保留意见有独立记录。通过后仍须有权者落实预算。</summary>
    internal bool Decide(Association g,Lodge b,Actor voter,bool yes)
    {
        if(!Owned(g,b)||b.Matter is not {Stage:Stage.Debate} c || !Present(voter,b) ||
            !Contains(g,voter)||Now(b)>=c.Due||c.Version!=b.Version||!c.Electors.TryGetValue(voter.id,out int weight)||
            c.Votes.ContainsKey(voter.id))return false;
        c.Votes.Add(voter.id,yes?weight:-weight);
        Note(g,b,yes?"Agree":"Object",voter,c.Rule.Title,weight);
        int threshold=c.Rule.Consent==Consent.Unanimous?c.TotalVotes:c.TotalVotes/2+1;
        if(-c.Votes.Values.Where(v=>v<0).Sum()>c.TotalVotes-threshold)Abort(g,b,Stage.Rejected);
        return true;
    }

    internal bool Ratify(Association g,Lodge b,Actor officer)
    {
        if(!Owned(g,b)||b.Matter is not {Stage:Stage.Debate} c||!Present(officer,b)||
            !Allowed(g,b,officer,Right.Dispatch)||c.Version!=b.Version||Now(b)>=c.Due||
            c.Votes.Count<c.Rule.Quorum || c.Votes.Values.Where(v=>v>0).Sum()<
            (c.Rule.Consent==Consent.Unanimous?c.TotalVotes:c.TotalVotes/2+1)||
            c.Rule.RequireSeal && c.People.Any(id=>!c.Seals.Contains(id)) ||
            c.Rule.Clauses.Any(x=>!c.Seals.Contains(c.Person(x.Actor)))||
            c.Rule.Budget>b.Gold|| c.Rule.Budget>0 && !Allowed(g,b,officer,Right.Spend) ||
            c.People.Any(id=>!Contains(g,Person(id)))||new Reading(this,g,b,c).Check(c.Rule.Admission)!=Truth.Yes)return false;
        c.Officer=officer.id;
        c.Stage=Stage.Running;
        c.Started=Now(b);
        c.Due=c.Started+c.Rule.Term;
        b.Gold-=c.Rule.Budget;
        c.Escrow=c.Rule.Budget;
        Subscribe(g,b,c);
        Note(g,b,"Adopt",officer,c.Rule.Title,c.Escrow);
        return true;
    }

    /// <summary>已核准的规则可以修订、传抄。跨组织不带原签署人、凭据、授权、具体合约和已付款。</summary>
    internal bool Adopt(Association g,Lodge b,Actor actor,Association source,Procedure rule)
    {
        if(!Owned(g,b)||!Present(actor,b)||!Allowed(g,b,actor,Right.Govern)||source?.Living!=true || Get(source.Id)!=source ||
          rule==null||source!=g && (rule.Private || source.Statutes?.Contains(rule)!=true || !Contains(source,actor)) ||
          !Sound(rule,16) || rule.Steps.Any(s=>s.Contract!=0 || s.World!=0 || s.Target!=-1))return false;
        var current=g.Statutes??=new();
        var earlier=current.LastOrDefault(s=>s.Title==rule.Title);
        var frozen=CopyRule(rule);
        frozen.Edition=Math.Max(frozen.Edition,(earlier?.Edition??0)+1);
        if(current.Count>=32)current.RemoveAt(0);
        current.Add(frozen);
        Note(g,b,earlier==null?"Enact":"Revise",actor,frozen.Title,frozen.Edition);
        return true;
    }

    private void Note(Association g,Lodge b,string kind,Actor actor,string subject,int value=0)
    {
        var log=g.Minutes??=new();
        if(log.Count>=48)log.RemoveAt(0);
        log.Add(new Notice{Id=++Sequence,Case=b.Matter?.Id??0,Actor=actor?.id??0,
            Who=actor?.getName()??g.Name,Kind=kind,Subject=subject,Value=value,
            Restricted=b.Matter?.Rule.Private==true || g.Statutes?.Any(s=>s.Private && s.Title==subject)==true,Year=WorldCalendar.Year(World.world.getCurWorldTime())});
    }
}
