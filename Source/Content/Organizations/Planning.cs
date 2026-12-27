using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Autonomy;
using Cultiway.Content.Components;
using Cultiway.Content.Knowledge;
using Cultiway.Content.VillageMilitary;
using Cultiway.Core;
using Cultiway.Core.CollectiveProjects;
using Cultiway.Core.Performance;
using Cultiway.Utils.Extension;
using Newtonsoft.Json;

namespace Cultiway.Content.Organizations;

internal sealed partial class Registry
{
    [JsonIgnore] private int nextGroup;
    [JsonIgnore] private readonly Dictionary<long,int> nextSite=new();
    [JsonIgnore] private readonly Dictionary<long,int> nextMember=new();
    [JsonIgnore] private readonly HashSet<long> pending=new();
    [JsonIgnore] private double nextCheck;
    /// <summary>协调系统归还席位后，优先验收已结束的事务，避免等待整轮驻地巡查。</summary>
    [JsonIgnore] private readonly Queue<(Association Group, Lodge Site, Assignment Order)> receipts = new();

    /// <summary>候选包含本轮所需的纯数值；后台不查人物、资产和世界对象。</summary>
    internal readonly struct Bid(long group,long site,long revision,long worker,long companion,Purpose method,
        int need,int grade,int distance,long contract,int tile,long space)
    {
        internal readonly long Group=group, Site=site, Version=revision, Person=worker, Partner=companion,
            Contract=contract, World=space;
        internal readonly Purpose Method=method;
        internal readonly int Need=need, Grade=grade, Distance=distance, Tile=tile;
        internal long Score=>((long)Need*100+Math.Min(Grade,50))*100-Math.Min(99,Distance);
    }

    /// <summary>同一输入、不同线程完成顺序下，同一分支只交一项工作。</summary>
    internal static int[] Rank(Bid[] items,bool parallel)
    {
        long[] scores=new long[items.Length];
        void Compute(int i)=>scores[i]=items[i].Score;
        if(parallel && items.Length>=128 && !SimulationWorkerPool.Instance.Busy)
            SimulationWorkerPool.Instance.RunIndexed(0,items.Length,Compute);
        else for(int i=0;i<items.Length;i++)Compute(i);
        return Enumerable.Range(0,items.Length).OrderByDescending(i=>scores[i]).ThenBy(i=>items[i].Group)
            .ThenBy(i=>items[i].Site).ThenBy(i=>items[i].Person).ThenBy(i=>items[i].Partner)
            .ThenBy(i=>items[i].Method).ThenBy(i=>items[i].Contract).ToArray();
    }

    /// <summary>只处理这一批驻地，人员窗口按站轮转。集结的结算和迁驻都在主世界提交边界。</summary>
    internal void Tick(double now)
    {
        int countDue = Math.Min(64, receipts.Count);
        for (int i = 0; i < countDue; i++)
        {
            var receipt = receipts.Dequeue();
            var site = receipt.Site;
            if (site.Work != receipt.Order || !Owned(receipt.Group, site)) continue;
            // 暂停的驻地仍由恢复后的正常巡查验收。
            if (site.Space == 0 || Space(site.Space)?.Clock.IsPaused != true) Settle(receipt.Group, site);
        }
        if(now<nextCheck || rotation.Count==0)return;
        nextCheck=now+.4;
        var bids=new List<Bid>();
        int count=Math.Min(rotation.Count,24);
        for(int i=0;i<count;i++)
        {
            if(rotation.Count==0)break;
            if(nextGroup>=rotation.Count)nextGroup=0;
            var g=Get(rotation[nextGroup++]);
            if(g?.Living!=true)continue;
            EnsureHead(g);
            if(!g.Living)continue;
            nextSite.TryGetValue(g.Id,out var start);
            var b=g.Sites[start%g.Sites.Count];
            nextSite[g.Id]=(start+1)%g.Sites.Count;
            if(b.Space>0 && Space(b.Space)?.Clock.IsPaused==true)continue;
            Settle(g,b);
            if(b.Next>Now(b))continue;
            b.Next=Now(b)+Math.Max(6,WorldCalendar.DaySeconds*30);
            Review(g,b,bids);
        }
        if(bids.Count==0)return;
        var items=bids.ToArray();
        pending.Clear();
        foreach(int index in Rank(items,true))
        {
            var bid=items[index];
            var g=Get(bid.Group);
            var b=g?.At(bid.Site);
            if(b==null || g.Revision!=bid.Version || b.Work!=null || pending.Contains(b.Id))continue;
            string subject=bid.Contract>0 && Deals.TryGetValue(bid.Contract,out var c) && bid.Method==Purpose.Trade?
                c.License:null;
            if(Start(g,b,Person(b.Governor),bid.Method,Person(bid.Person),Person(bid.Partner),
                bid.Tile,bid.World,bid.Contract,subject))pending.Add(b.Id);
        }
    }

    private void EnsureHead(Association g)
    {
        if(g.Sect>=0 || g.Legacy!=null)return;
        if (Person(g.Chief)==null && (g.Chief<=0 || !PopulationRegister.InDirectory(g.Chief)))
        {
            if(g.Chief>0)Remove(g,g.Chief);
            if(g.Members.Count==0){Close(g,0);return;}
            Elect(g);
        }
        if(!Accessible(g,g.Home))
        {
            var other=g.Sites.FirstOrDefault(s=>s!=g.Home && Accessible(g,s) && Present(Person(s.Governor),s));
            if(other!=null && g.Seat!=other.Id)
            {
                g.Seat=other.Id;
                g.Revision++;
                Log(g,"UnionMove","迁驻 "+other.Name,null,other);
            }
            g.State=other==null?Standing.Exile:Standing.Active;
        }
        else if(g.State==Standing.Exile)g.State=Standing.Active;
    }

    private void Review(Association g,Lodge b,List<Bid> bids)
    {
        b.Offline=!Accessible(g,b);
        CheckRelations(g,b);
        if(b.Offline)return;
        Council(g,b);
        if(b.Space>0)
        {
            var room=Space(b.Space);
            if(!Open(room) && b.Autonomy<12)b.Autonomy++;
        }
        if(b.Building>0 && World.world.buildings.get(b.Building)?.isNormal()!=true)b.Building=0;

        b.Offices.RemoveAll(c=>c.Until>0&&c.Until<=Now(b));
        var leader=Person(b.Governor);
        if(!Present(leader,b)||!Allowed(g,b,leader,Right.Dispatch))return;
        if(b.Work!=null)return;
        var city=Town(b.City);
        if(city!=null && b.Building==0 && b.Amount("wood")>=8 && b.Amount("stone")>=4)
            Build(g,b,leader,Works.Plot(city,Buildings.Lodge,city.getTile(),10));
        if (g.Legacy==null && g.Sect<0 && city!=null && g.Members.Count<32 &&
            g.Rule.Entry==Entry.Open && g.Rule.Fee==0 && !g.Rule.Sworn)
        {
            var candidate=city.units.Take(32).FirstOrDefault(a=>Present(a,b) && !a.has_attack_target &&
                !Contains(g,a) && Eligible(g.Rule,a) && Compatible(a,g.Rule) && Of(a).Count()<3 &&
                !ControllableUnit.isControllingUnit(a));
            if(candidate!=null) Join(g,b,candidate,leader);
        }
        var batch=Batch(g,b);
        if(b.Gold<g.Rule.Wage){b.Last="等待经费";return;}
        if(batch.Count==0)return;
        int prior=bids.Count;
        bool defend=city?.isInDanger()==true && Relations(g).Any(d=>d.Alliance && d.Destination==b.Id &&
            !d.Closed && d.Services==Purpose.Escort && d.Deadline>Now(b));
        var active=Relations(g).Where(d=>!d.Closed && !d.Alliance && d.Destination==b.Id && d.Deadline>Now(b)).Take(8).ToArray();
        foreach(var worker in batch)
        {
            var holder=worker.GetExtend();
            int grade=g.Members[worker.id].Merit;
            void Offer(Purpose kind,int need,Actor partner=null,int tile=-1,long space=0)
            {
                if((g.Rule.Goals&kind)==0 || !Work[kind].Qualified(worker))return;
                var deal=active.FirstOrDefault(d=>(d.Services&kind)!=0);
                if(kind==Purpose.Trade && (deal?.License==null || b.Amount(deal.License)==0))return;
                if(kind==Purpose.Trade && deal!=null)
                {
                    var recipient=Get(deal.From)?.At(deal.Origin);
                    var buyer=Person(recipient?.Governor??0);
                    if(!Present(buyer,recipient))return;
                    tile=buyer.current_tile.tile_id;
                }
                int distance=partner==null?0:(int)UnityEngine.Vector2.Distance(worker.current_position,partner.current_position);
                bids.Add(new Bid(g.Id,b.Id,g.Revision,worker.id,partner?.id??0,kind,need+(deal!=null?60:0),grade,
                    b.Space==0?distance:0,deal?.Id??0,tile,space));
            }
            if(city!=null)
            {
                if(CollectiveProjectService.TryGetAssignedProject(holder,out _))Offer(Purpose.Build,90);
                if(holder.HasCultisys<Knight>())Offer(Purpose.Guard,20);
                if(holder.HasCultisys<Magic>() && MagicSpellProgressionService.CanImproveNow(holder))Offer(Purpose.Study,55);
                if(active.Length>0)Offer(Purpose.Trade,35);
                if((g.Rule.Goals&Purpose.Explore)!=0)
                {
                    var room=ModClass.I.SubWorldManager.Worlds.FirstOrDefault(r=>Open(r)&&r.AllowsMember(worker) &&
                        World.world.buildings.get(r.EntranceId)?.current_tile?.zone?.city==city);
                    if(room!=null)Offer(Purpose.Explore,18,space:room.InstanceId);
                }
            }
            bool canInstruct=(g.Rule.Goals&Purpose.Teach)!=0 && Allowed(g,b,worker,Right.Teach);
            foreach(var other in batch)
            {
                if(other==worker)continue;
                if(b.Amount("herbs")>0 && other.getHealth()<other.getMaxHealth())Offer(Purpose.Heal,80,other);
                if(canInstruct && Subject(g,b,worker,other)!=null)
                {
                    Offer(Purpose.Teach,40,other);
                    canInstruct=false;
                }
                if(city!=null && (active.Any(d=>d.Services==Purpose.Escort) || city.isInDanger()))
                    Offer(Purpose.Escort,defend?95:45,other,city.getTile().tile_id);
            }
        }
        if(bids.Count==prior)b.Last="等待合适的人选或任务";
    }

    private List<Actor> Batch(Association g,Lodge b)
    {
        var result=new List<Actor>();
        nextMember.TryGetValue(b.Id,out int start);
        int count=g.Members.Count;
        if(count==0)return result;
        var ids=g.Roster.GetRange(start%count,Math.Min(12,count-start%count));
        nextMember[b.Id]=(start+ids.Count)%count;
        foreach(long id in ids)
        {
            var a=Person(id);
            if(a==null && !PopulationRegister.InDirectory(id)) { Remove(g,id); continue; }
            if(Available(g,b,a))result.Add(a);
        }
        return result;
    }

    /// <summary>成立提议只来自有往来的本地成年人。商会、研究会、护卫团可以取不同目标组合。</summary>
    internal void Convene(City city)
    {
        long month=WorldCalendar.MonthIndex(World.world.getCurWorldTime());
        city.data.get("cw.assembly",out long last,-1L);
        if(month==last)return;
        city.data.set("cw.assembly",month);
        if(city.kingdom==null || city.isInDanger() || Local(city.id).Any(g=>g.Legacy==null && g.Sect<0))return;
        foreach(var a in city.units.Take(32))
        {
            if(a==null || !a.isAlive() || a.isBaby() || a.money<4 || !a.TryGetExtend(out var owner) ||
                a.current_tile?.zone?.city!=city || Where(a)!=0 || ControllableUnit.isControllingUnit(a))continue;
            var contact=Interaction.Contact.Read(a);
            var friend=Person(contact.Last);
            if(friend==null || friend.city!=city || friend.isBaby() || friend.kingdom!=city.kingdom ||
                friend.current_tile?.zone?.city!=city || Where(friend)!=0 || ControllableUnit.isControllingUnit(friend))continue;
            var charter=Charter.Patterns["Guild"].Copy();
            if(owner.HasCultisys<Magic>())charter.Goals|=Purpose.Teach|Purpose.Study;
            if(owner.HasCultisys<Knight>())charter.Goals|=Purpose.Guard;
            var guild=Found(a,city.name+"行会",charter,city);
            if(guild==null)continue;
            Donate(guild,guild.Home,a,4);
            Join(guild,guild.Home,friend,a);
            return;
        }
    }
}
