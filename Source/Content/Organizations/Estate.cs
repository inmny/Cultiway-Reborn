using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Autonomy;
using Cultiway.Core;
using Cultiway.Core.CollectiveProjects;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Organizations;

internal sealed partial class Registry
{
    /// <summary>所有者变化时冻结原地支取。失去交通不清除内界身份，断开的分支只能用当地权限。</summary>
    private static bool Accessible(Association g,Lodge b)
    {
        if(b.Space!=0) return Space(b.Space) is { Evacuating:false } room && !room.Clock.IsPaused;
        if(b.City==0) return g.Sect>=0;
        return Town(b.City)?.kingdom?.id==b.Controller && (!g.Rule.State || g.Patron==b.Controller);
    }

    private static bool Open(SubWorldRuntime room)=>room!=null && !room.Evacuating && !room.Clock.IsPaused &&
        room.EntranceId>0 && World.world.buildings.get(room.EntranceId)?.isUsable()==true;

    /// <summary>分支的设立依赖当地实际存在的受命人。远行中的名册不构成隔空授权。</summary>
    internal Lodge Branch(Association g,Actor signer,Actor resident,City town,long space)
    {
        if (g==null || signer==null || !Present(signer,g.Home) || !Allowed(g,g.Home,signer,Right.Govern) || !Contains(g,resident) ||
            !g.Members.ContainsKey(resident.id) || resident.id==g.Chief ||
            g.Sites.Count>=32 || Where(resident)!=space || g.Sites.Any(b=>b.Space==space &&
            (space>0 || b.City==town?.id))) return null;
        if(space>0)
        {
            var room=Space(space);
            if(!Open(room) || !room.AllowsMember(resident) ||
                room.Port!=null && room.Port.Owner!=resident.kingdom?.id) return null;
            town=null;
        }
        else if(town?.kingdom==null || resident.current_tile?.zone?.city!=town ||
                g.Rule.State && g.Patron!=town.kingdom.id) return null;
        var branch=Site(town,space,resident.id);
        branch.LastReport=WorldCalendar.MonthIndex(World.world.getCurWorldTime());
        g.Sites.Add(branch);
        Locate(g,branch);
        g.Members[resident.id].Site=branch.Id;
        g.Revision++;
        Log(g,"UnionBranch",resident.getName()+" 建立 "+branch.Name,resident,branch);
        return branch;
    }

    /// <summary>实付入学费、成员捐款和协议押金共用分支账本。</summary>
    private static bool Deposit(Lodge b,Actor a,int sum)
    {
        if(sum<0 || a.money<sum || b.Gold>int.MaxValue-sum) return false;
        if(sum>0) a.spendMoney(sum);
        b.Gold+=sum;
        b.Income+=sum;
        return true;
    }

    internal bool Donate(Association g,Lodge b,Actor donor,int amount)=>
        Owned(g,b) && amount>0 && Accessible(g,b) && Present(donor,b) && Contains(g,donor) && Deposit(b,donor,amount);

    /// <summary>城市批准后才将城市实物转入独立账。已预订货运的余量仍归原运输任务。</summary>
    internal int Grant(Association g,Lodge b,Actor officer,string item,int amount)
    {
        if(!Owned(g,b) || b.Space!=0 || !Accessible(g,b) || !Present(officer,b) ||
            Town(b.City) is not { } town || amount<=0 || string.IsNullOrEmpty(item) ||
            AssetManager.resources.get(item)==null || town.leader!=officer && town.kingdom.king!=officer) return 0;
        int taken=SettlementStock.Withdraw(town,item,Math.Min(1000,amount));
        if(item=="gold") { b.Gold+=taken; b.Income+=taken; }
        else if(taken>0)b.Stock[item]=b.Amount(item)+taken;
        if(taken>0) Log(g,null,town.name+" 拨付 "+taken+" 份物资");
        return taken;
    }

    internal Building Build(Association g,Lodge b,Actor manager,WorldTile parcel)
    {
        if(!Allowed(g,b,manager,Right.Spend)||!Present(manager,b)||b.Space!=0 ||
            b.Building>0 && World.world.buildings.get(b.Building)?.isNormal()==true ||
            b.Amount("wood")<8 || b.Amount("stone")<4 ||
            !Works.Site(Town(b.City),parcel,Buildings.Lodge)) return null;
        var hall=World.world.buildings.addBuilding(Buildings.Lodge.id,parcel);
        if(hall==null)return null;
        b.Stock["wood"]-=8;
        b.Stock["stone"]-=4;
        b.Building=hall.id;
        b.Version++;
        Log(g,"UnionHall",b.Name+" 兴建会馆",manager,b);
        return hall;
    }

    /// <summary>同地签约。委托款先由委托方托管，到达、验收或解约时只交割一次。</summary>
    internal Compact Sign(Association client,Lodge from,Actor first,Association provider,Lodge to,Actor second,
        Purpose service,int price,string license,double term)
    {
        if(!Allowed(client,from,first,Right.Sign)||!Allowed(provider,to,second,Right.Sign)||
            first==second || client==provider || !Present(first,from)||!Present(second,to) ||
            from.Space!=to.Space || from.City!=to.City || price<0 || price>from.Gold || term<=0 ||
            service==Purpose.None || (service & provider.Rule.Goals)!=service ||
            double.IsNaN(term) || double.IsInfinity(term) || second.kingdom!=null && first.kingdom?.isEnemy(second.kingdom)==true ||
            !Work.ContainsKey(service) || (service==Purpose.Trade ?
                string.IsNullOrEmpty(license)||AssetManager.resources.get(license)==null : !string.IsNullOrEmpty(license)) ||
            Relations(client).Any(d=>d.Hostile && (d.To==provider.Id || d.From==provider.Id) && d.Deadline>Now(from) || !d.Closed && d.From==client.Id && d.To==provider.Id && d.Services==service)) return null;
        var contract=new Compact { Id=++Sequence,From=client.Id,To=provider.Id,Origin=from.Id,Destination=to.Id,
            Price=price,Services=service,License=license,Deadline=Now(from)+term };
        from.Gold-=price;
        Deals.Add(contract.Id,contract);
        Connect(contract);
        Log(client,"UnionTreaty","与 "+provider.Name+" 签约，托管 "+price+" 金",first,from);
        Log(provider,null,client.Name+" 发布委托");
        return contract;
    }

    private bool End(Compact contract,bool accepted)
    {
        if(contract==null || contract.Closed || !Deals.TryGetValue(contract.Id,out var active) || active!=contract)return false;
        var client=Get(active.From);
        var provider=Get(active.To);
        var sender=client.At(active.Origin);
        var payee=provider.At(active.Destination);
        if(sender==null||payee==null)return false;
        active.Fulfilled=accepted;
        active.Closed=true;
        Archive(client);
        Archive(provider);
        if(accepted)
        {
            payee.Gold+=active.Price;
            payee.Income+=active.Price;
            sender.Paid+=active.Price;
            active.Trust++;
        }
        else
        {
            sender.Gold+=active.Price;
            active.Trust--;
            if(!active.Alliance)provider.Breaches++;
        }
        Log(provider,"UnionDelivery",accepted?"委托验收，实收 "+active.Price+" 金":"委托失效，退回 "+active.Price+" 金");
        return true;
    }

    /// <summary>合并须双方首席到场，原驻地和财物完整转移。原分支的授权随约定终止。</summary>
    internal bool Merge(Association receiving,Actor a,Association source,Actor b)
    {
        if(receiving==null||source==null||receiving==source || receiving.Sect>=0 || source.Sect>=0 || receiving.Legacy!=null || source.Legacy!=null ||
            !Allowed(receiving,receiving.Home,a,Right.Govern) || !Allowed(source,source.Home,b,Right.Govern) ||
            !Present(a,receiving.Home) || !Present(b,receiving.Home) ||
            receiving.Sites.Count+source.Sites.Count>32 || source.Sites.Any(s=>s.Work!=null || s.Matter is {Settled:false}) ||
            source.Members.Keys.Any(id=>Person(id) is not { } member || !Eligible(receiving.Rule,member) ||
                receiving.Rule.State && member.kingdom?.id!=receiving.Patron ||
                !receiving.Members.ContainsKey(id) && !Compatible(member,receiving.Rule)) ||
            Relations(source).Any(d=>!d.Closed && (d.From==source.Id || d.To==source.Id)))return false;
        Close(source,receiving.Id);
        foreach(var bld in source.Sites)
        {
            bld.Offices.Clear();
            bld.Governor=0;
            bld.Version++;
            receiving.Sites.Add(bld);
            Locate(receiving,bld);
        }
        foreach(var m in source.Members.Values)
        {
            if(!receiving.Members.ContainsKey(m.Person))
                Enroll(receiving,receiving.At(m.Site),Person(m.Person),a.id);
            byPerson[m.Person].Remove(source.Id);
        }
        source.Members.Clear();
        source.Positions.Clear();
        source.Roster.Clear();
        source.Sites.Clear();
        var grave=Site(null,0,0);
        source.Sites.Add(grave);
        source.Seat=grave.Id;
        receiving.Revision++;
        return true;
    }

    /// <summary>原公共工程按验收回执入账，组织不能凭提案或任务开始领取战功。</summary>
    private static void CollectiveProjectsHook()
    {
        CollectiveProjectService.Completed+=(job,executor)=>
        {
            if(Person(executor) is not { } member || member.current_tile?.zone?.city is not { } city ||
                job.Owner.ProviderId!="worldbox.city" || city.id!=job.Owner.OwnerId)return;
            foreach(var g in Current.Of(member))
            {
                var b=g.Sites.Find(s=>s.Work is { Kind:Purpose.Build } w && w.Executor==executor &&
                    w.Project==job.ProjectId && s.City==city.id);
                if(b==null)continue;
                Current.Finish(g,b,"工程验收");
                break;
            }
        };
    }
}
