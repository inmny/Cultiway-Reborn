using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core;
using Newtonsoft.Json;

namespace Cultiway.Content.Organizations;

internal sealed partial class Registry
{
    [JsonIgnore] private readonly Dictionary<long,List<long>> adjacent=new();

    internal IEnumerable<Compact> Relations(Association g)
    {
        if(g==null || !adjacent.TryGetValue(g.Id,out var ids))yield break;
        for(int i=ids.Count-1;i>=0;i--)
            if(Deals.TryGetValue(ids[i],out var d))yield return d;
    }

    private IEnumerable<(Association Group,Lodge Site)> Providers(City town,Actor actor)
    {
        foreach(var g in Of(actor))
        {
            if((g.Rule.Goals&Purpose.Guard)==0 || g.Rule.Sworn && !Faithful(g,actor) ||
                !g.Members.TryGetValue(actor.id,out var m) || m.Service<=0)continue;
            var b=g.At(m.Site);
            if(b?.City==town.id && b.Space==0 && Present(actor,b) && Accessible(g,b))yield return (g,b);
        }
    }

    /// <summary>军队保有原有编制、征召和服役名额。履职记录只影响合格者的顺序。</summary>
    internal HashSet<long> Reserves(City town,List<Actor> candidates)
    {
        var ids=new HashSet<long>();
        foreach(var a in candidates)
            if(Providers(town,a).Any())ids.Add(a.id);
        return ids;
    }

    internal void Enlisted(City town,Actor actor)
    {
        foreach(var (g,b) in Providers(town,actor))
        {
            bool supply=b.Amount("wheat")>0 && actor.getNutrition()<actor.getMaxNutrition();
            if(supply)
            {
                actor.addNutritionFromEating(20);
                b.Stock["wheat"]--;
            }
            Log(g,null,actor.getName()+(supply?" 应征入伍，领取一份口粮":" 应征入伍"));
            return;
        }
    }

    private void Connect(Compact d)
    {
        Add(adjacent,d.From,d.Id);
        Add(adjacent,d.To,d.Id);
    }

    // 条款过期后仍保留近期记录。旧事可在编年史查阅。
    private void Archive(Association g)
    {
        foreach(var old in Relations(g).Where(t=>t.Closed).Skip(24).ToArray())
        {
            adjacent[old.From].Remove(old.Id);
            adjacent[old.To].Remove(old.Id);
            Deals.Remove(old.Id);
        }
    }

    /// <summary>只有拥有者才能许可一部私学作品。守望协定在地方遇险时调动签约方。</summary>
    internal Compact Ally(Association first,Lodge home,Actor a,Association second,Lodge local,Actor b,string work)
    {
        if(work!=null && MagicWebManager.Instance?.OwnsEdition(first.Id,work)!=true)return null;
        var service=work!=null?Purpose.Teach:Purpose.Escort;
        var treaty=Sign(first,home,a,second,local,b,service,0,null,360d*WorldCalendar.DaySeconds);
        if(treaty==null)return null;
        treaty.Alliance=true;
        treaty.License=work;
        return treaty;
    }

    internal bool Revoke(Association caller,Actor actor,Compact d)
    {
        if(d==null || d.Closed || caller==null || caller.Id!=d.From && caller.Id!=d.To)return false;
        var b=caller.At(caller.Id==d.From?d.Origin:d.Destination);
        if(!Present(actor,b)||!Allowed(caller,b,actor,Right.Sign))return false;
        return Break(d);
    }

    private bool Break(Compact d)
    {
        d.Hostile=true;
        var provider=Get(d.To);
        var destination=provider.At(d.Destination);
        if(destination.Work?.Contract==d.Id) Cancel(provider,destination,"协议中止");
        else End(d,false);
        Log(Get(d.From),"UnionConflict","中止与 "+provider.Name+" 的协议");
        return true;
    }

    private void CheckRelations(Association g,Lodge b)
    {
        foreach(var d in Relations(g).Where(d=>!d.Closed && d.Origin==b.Id).ToArray())
        {
            var other=Get(d.To)?.At(d.Destination);
            var a=Person(b.Governor);
            var partner=Person(other?.Governor??0);
            if(a?.kingdom!=null && partner?.kingdom!=null && a.kingdom.isEnemy(partner.kingdom))Break(d);
            else if(d.Deadline<=Now(b))End(d,d.Alliance);
        }
    }

    /// <summary>旅客带回分支消息。断路期间的分会不借总部的人员、经费或任务。</summary>
    private void ReportArrival(Actor actor)
    {
        if(actor?.data==null)return;
        Observe(actor.id,Where(actor)==0?"Return":"Depart",space:Where(actor));
        foreach(var g in Of(actor))
        {
            if(!g.Members.TryGetValue(actor.id,out var member) || g.At(member.Site) is not { } origin)continue;
            var destination=g.Sites.Find(b=>Present(actor,b));
            if(destination==null || destination==origin)continue;
            origin.LastReport=destination.LastReport=WorldCalendar.MonthIndex(World.world.getCurWorldTime());
            if(origin.Space!=destination.Space)
                Log(g,null,actor.getName()+" 抵达 "+destination.Name+"，带来 "+origin.Name+" 的消息");
        }
    }

    /// <summary>意见按实际履职、驻地困难与本人的取向形成，投票延用同一入口。</summary>
    private void Council(Association g,Lodge b)
    {
        if(g.Sect>=0||g.Legacy!=null)return;
        long month=WorldCalendar.MonthIndex(Now(b));
        if(b.LastAssembly>=month)return;
        b.LastAssembly=month;
        if(g.Motion is { } motion && motion.Version!=g.Revision)g.Motion=null;
        var leader=Person(b.Governor);
        if(!Present(leader,b) || !Contains(g,leader))return;
        if(g.Motion==null && b.Gold<g.Rule.Wage && b.Amount("wood")>0 &&
            (g.Rule.Goals&Purpose.Trade)==0 && Relations(g).Any(d=>d.Fulfilled))
            Vote(g,b,leader,g.Rule.Goals|Purpose.Trade,true);
        if(g.Motion is not { } m || m.Site!=b.Id)return;
        var n=g.Roster.Count;
        for(int i=0;i<Math.Min(12,n) && g.Motion==m;i++)
        {
            long id=g.Roster[(int)((Math.Abs(month)*12+i)%n)];
            if(m.Ballots.ContainsKey(id) || !Present(Person(id),b))continue;
            var member=g.Members[id];
            bool support=(member.Interest&m.Proposal)==member.Interest ||
                member.Service==0 && (member.Interest&m.Proposal)!=0;
            Vote(g,b,Person(id),m.Proposal,support);
        }
    }

    /// <summary>本地具名成员过半、能自给、确有施政记录才可自治。建国还须由非首都的城主本人办理。</summary>
    internal bool Mandate(Association g,Lodge b,Actor leader,bool realm)
    {
        if(!Owned(g,b)||!Present(leader,b)||!Contains(g,leader)||g.Legacy!=null || g.Sect>=0 || g.Rule.State ||
            leader.id!=b.Governor || !Accessible(g,b) || b.Standing<3 || b.Gold<Math.Max(1,g.Rule.Wage*2) ||
            b.Work!=null || b.Building<=0 && b.Space==0 || b.Space==0 && World.world.buildings.get(b.Building)?.isUsable()!=true)
            return false;
        var voters=g.Members.Values.Where(m=>m.Site==b.Id && Contains(g,Person(m.Person)) && Present(Person(m.Person),b)).ToArray();
        if(voters.Length<3 || voters.Count(m=>m.Service>0 || m.Person==leader.id)<=voters.Length/2)return false;
        if(!realm)
        {
            if(b.Independent)return false;
            b.Independent=true;
            b.Autonomy=Math.Max(2,b.Autonomy);
            Log(g,"UnionCharter",b.Name+" 获准自治",leader,b);
            return true;
        }
        var city=Town(b.City);
        if(b.Space!=0 || city==null || city.leader!=leader || leader.isKing() || city.isCapitalCity() ||
            city.isGettingCaptured() || city.isInDanger() || !b.Independent || b!=g.Home || g.Chief!=leader.id ||
            voters.Count(m=>Person(m.Person).city==city)<=city.units.Count/2)return false;
        var realmObject=city.makeOwnKingdom(leader);
        if(realmObject==null || city.kingdom!=realmObject)return false;
        g.Patron=b.Controller=realmObject.id;
        g.Rule.State=true;
        Log(g,"UnionRealm",city.name+" 拥立 "+leader.getName()+" 建立 "+realmObject.name,leader,b);
        return true;
    }
}
