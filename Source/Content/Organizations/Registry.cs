using Cultiway.Core.Institutions;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cultiway.Content.Knowledge;
using Cultiway.Core;
using Cultiway.Core.Chronicles;
using Cultiway.Core.Coordination;
using Cultiway.Core.Persistence;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Utils.Extension;
using Newtonsoft.Json;

namespace Cultiway.Content.Organizations;

/// <summary>全档只有一套组织和协议编号。人口、书籍、物件、军籍和领地继续向各自的保管者查询。</summary>
internal sealed partial class Registry
{
    internal static Registry Current { get; private set; } = new();
    public long Sequence;
    public Dictionary<long,Association> Groups = new();
    public Dictionary<long,Compact> Deals = new();
    [JsonIgnore] private readonly Dictionary<long,List<long>> byTown=new(), byPerson=new(), bySpace=new();
    [JsonIgnore] private readonly Dictionary<long,long> bySect=new();
    [JsonIgnore] private readonly Dictionary<(long,string,int),long> schools=new();
    [JsonIgnore] private readonly List<long> rotation=new();

    internal static void Install(WorldSaveCoordinator saves)
    {
        saves.World.Register(new SaveSection<MapBox,Registry>("organizations","组织与驻地",1,
            _=>{ Current.ReadInbox(int.MaxValue);return Current; }, (_,book)=>Current=book, book=>book.Validate()));
        saves.WorldCleared+=()=>Current=new Registry();
        saves.WorldRestored+=()=>Current.Restore();
        Sect.Changed+=(sect,leader,change)=>Current.SectChange(sect,leader,change);
        Sect.RosterChanged+=(sect,person,joined)=>Current.Roster(sect,person,joined);
        CollectiveProjectsHook();
        Core.SubWorlds.SubWorldManager.Arrived+=a=>Current.ReportArrival(a);
        ActorExtend.HealthLossConfirmed+=(target,source,amount,_)=>
        {
            if(source is Actor actor && target!=null && actor!=target && amount>0 && Listening(actor.id))
                Observe(actor.id,"Strike",null,target.id,amount,Where(actor));
        };
    }

    private void Validate()
    {
        var ids=new HashSet<long>();
        var vessels = new HashSet<long>();
        if (Waiting == null || Waiting.Any(x => x.Key <= 0 || x.Value <= 0))
            throw new InvalidDataException("托款待领账无效");
        bool Fresh(long id)=>id>0 && id<=Sequence && ids.Add(id);
        foreach(var pair in Groups)
        {
            var g=pair.Value;
            if (g==null || pair.Key!=g.Id || !Fresh(g.Id) || g.Rule==null || g.Home==null ||
                g.Sites.Any(s=>!Fresh(s.Id)||s.Gold<0||s.Stock.Values.Any(n=>n<0)||
                    s.Work is { } task && (!Fresh(task.Id)||task.Site!=s.Id||task.Escrow<0)) ||
                g.Members.Any(m=>m.Key!=m.Value.Person || g.At(m.Value.Site)==null))
                throw new InvalidDataException("组织身份、财产或驻地无效");
            if (g.Entrusted && (g.Members.Count != 0 || g.Sect >= 0 || g.Legacy != null || g.Sites.Count != 1 ||
                g.Home.Work != null || g.Home.Matter != null || g.Home.Gold != 0 || g.Home.Stock.Count != 0))
                throw new InvalidDataException("受托组织出现第二份名册、事务或财产");
            if(g.Statutes?.Count>32 || g.Statutes?.Any(s=>!Sound(s,16))==true || g.Minutes?.Count>48)
                throw new InvalidDataException("制度目录或议事记录无效");
            foreach(var b in g.Sites)
            {
                if (b.Shops != null && (b.Shops.Count > shopTypes.Length ||
                    b.Shops.Any(x => x?.Account == null || !shopTypes.Contains(x.Facility) ||
                        !ValidContract(x) || x.Record?.Valid == false || x.Busy && x.Cargo?.Voyage is { } voyage && !vessels.Add(voyage.Ship) || x.History is { } history && ((uint)history.Trust > 12 || history.Lost < 0 || history.Won < 0) ||
                        x.Cargo is { } cargo && (string.IsNullOrEmpty(cargo.Order) || cargo.Carrier < 0 ||
                            cargo.Carrier == x.Account.House?.Client || (uint)cargo.Fee > 3 ||
                            cargo.Advanced < 0 || cargo.Repaid < 0 || cargo.Repaid > cargo.Advanced ||
                            cargo.Earned < 0 || cargo.Earned > cargo.Fee || x.Account.House == null ||
                            cargo.Advanced > x.Account.House.Paid ||
                            x.Account.House.Ticket != null && cargo.Order != x.Account.House.Ticket) ||
                        x.Income < 0 || x.Spent < 0 || x.Spent > x.Income || x.Cursor < 0 || x.PatronCursor < 0 ||
                        x.Account.House is { } h && (h.Paid < 0 || h.Paid > h.Quote || h.Paid != x.First + x.Final + x.Rent ||
                            (uint)h.Step > 2 || (uint)h.Fire > 6 || h.Space != b.Space || x.Keeper == x.Helper)) ||
                    b.Shops.Select(x => x.Facility).Distinct().Count() != b.Shops.Count))
                    throw new InvalidDataException("产业工位、账目或分成无效");
                if(b.Matter is not { } c)continue;
                if(!Fresh(c.Id)||c.Site!=b.Id||c.People==null||!Sound(c.Rule,c.People.Length)||
                    c.Steps?.Length!=c.Rule.Steps.Length || c.Credits?.Length!=c.People.Length ||
                    c.Names?.Length!=c.People.Length || c.Escrow<0 || c.Escrow>c.Rule.Budget ||
                    c.Escrow!=(c.Settled || c.Stage==Stage.Debate?0:c.Rule.Budget) ||
                    c.People.Distinct().Count()!=c.People.Length || !Enum.IsDefined(typeof(Stage),c.Stage) ||
                    c.Hearings.Count>2*c.People.Length || c.Hearings.Any(h=>(uint)h.Role>=c.People.Length ||
                        h.Against!=c.Person(h.Role)) || c.Hearings.GroupBy(h=>h.Role).Any(rows=>rows.Count()>2) ||
                    c.Breaches.Any(k=>(uint)k.Key>=c.Rule.Clauses.Length || !c.Proofs.Any(p=>p.Id==k.Value)) ||
                    c.Steps.Where((s,i)=>s==null || s.Passed<0 || s.Done<s.Passed || s.Done>c.Rule.Steps[i].Count).Any() ||
                    c.Paid!=null && (c.Paid.Length!=c.People.Length || c.Paid.Any(n=>n<0) || c.Paid.Sum()>c.Rule.Budget) ||
                    c.Proofs.Count>96 || c.Proofs.Any(p=>!Fresh(p.Id)) ||
                    b.Work is {Matter:>0} job && (job.Matter!=c.Id || (uint)job.StepIndex>=c.Steps.Length))
                    throw new InvalidDataException("议案、凭据或托管记录无效");
            }
        }
        foreach(var pair in Deals)
            if (!Fresh(pair.Key)||pair.Value.Id!=pair.Key||pair.Value.Price<0||
                !Groups.ContainsKey(pair.Value.From)||!Groups.ContainsKey(pair.Value.To))
                throw new InvalidDataException("协议档案不完整");
    }

    private void Restore()
    {
        foreach (long id in Waiting.Keys) payees.Enqueue(id);
        foreach(var d in Deals.Values.OrderBy(d=>d.Id)) Connect(d);
        foreach(var g in Groups.Values.OrderBy(g=>g.Id))
        {
            // 首座宗门可用编号零。早期目录中的无宗门标记同样是零。
            if(g.Sect==0 && g.Rule.Exclusive!="sect") g.Sect=-1;
            Index(g);
            foreach (var place in g.Sites)
                if (place.Shops != null)
                    foreach (var shop in place.Shops)
                    {
                        if (!shop.Busy) continue;
                        if (shop.Cargo?.Voyage is { } route) ships.Add(route.Ship, route);
                        if (shop.Cargo?.Deposit is { } d) Get(d.Guild).At(d.Site).Guarantees++;
                    }
            foreach(var b in g.Sites)
            {
                // 旧旅程令牌不跨档。已经交付的阶段不会重做。
                if (b.Work!=null) b.Work.Due=0;
                if(b.Matter is { Settled:false } c && c.Stage!=Stage.Debate)Subscribe(g,b,c);
            }
        }
        if (WorldboxGame.I?.Sects!=null)
            foreach(Sect sect in WorldboxGame.I.Sects)
                if (!sect.isRekt()) Attach(sect);
        // 每档只遍历一次在场者，不让每个旧门派各自扫描全世界。
        foreach(var a in World.world.units.units_only_alive)
            if(a.TryReadExtend(out var owner) && owner.sect is { } sect && !sect.isRekt())
                Roster(sect,a,true);
        foreach(var city in World.world.cities.list)
            if (city.isAlive() && city.kingdom!=null)
                foreach(var source in Society.Schools) source.Import(city);
    }

    private void Index(Association g)
    {
        if (g.Sect>=0) bySect[g.Sect]=g.Id;
        if (g.Legacy!=null) schools[(g.Patron,g.Legacy,g.Generation)]=g.Id;
        if (!g.Living) return;
        if (!g.Entrusted) rotation.Add(g.Id);
        foreach(var b in g.Sites) Locate(g,b);
        foreach(long id in g.Members.Keys) IndexMember(g, id);
    }

    private static void Add(Dictionary<long,List<long>> table,long key,long id)
    {
        if(key<=0) return;
        if(!table.TryGetValue(key,out var entries)) table.Add(key,entries=new());
        if(!entries.Contains(id)) entries.Add(id);
    }

    private void Locate(Association g,Lodge b)
    {
        if (b.Space>0) Add(bySpace,b.Space,g.Id);
        else Add(byTown,b.City,g.Id);
    }

    internal Association Get(long id)=>Groups.TryGetValue(id,out var g) ? g : null;
    internal IEnumerable<Association> Local(long city,long space=0)
    {
        if (!(space==0?byTown:bySpace).TryGetValue(space==0?city:space,out var entries)) yield break;
        foreach(long id in entries)
            if (Get(id) is { Living:true } g && g.Sites.Any(b=>b.Space==space && (space>0 || b.City==city))) yield return g;
    }
    internal IEnumerable<Association> Of(Actor person)
    {
        if(person?.data==null || !byPerson.TryGetValue(person.id,out var ids)) yield break;
        foreach(long id in ids)
            if (Get(id) is { Living:true } g && Contains(g,person)) yield return g;
    }

    internal static Actor Person(long id)=>id>0 && World.world.units.get(id) is { } a && a.isAlive() ? a:null;
    internal static City Town(long id)=>id>0 && World.world.cities.get(id) is { } c && c.isAlive()?c:null;
    internal static SubWorldRuntime Space(long id)=>id<=0?null:ModClass.I.SubWorldManager.FindRuntime(id);
    internal static long Where(Actor actor)=>ModClass.I.SubWorldManager.TryGetVisitor(actor.id,out long id,out _) ? id:0;
    internal static bool Present(Actor actor,Lodge b)=>b!=null && actor?.data!=null && actor.isAlive() &&
        Where(actor)==b.Space && (b.Space>0 || actor.current_tile?.zone?.city?.id==b.City);
    internal static double Now(Lodge b)=>b.Space>0 ? Space(b.Space)?.Clock.LocalTime??0 : World.world.getCurWorldTime();

    private Association Create(string name,Charter charter,Actor founder,City town,long patron, bool entrusted = false)
    {
        var g=new Association { Id=++Sequence,Name=name,Rule=charter.Copy(),Founder=founder?.id??0,
            Chief=founder?.id??0,Patron=patron,Entrusted=entrusted,Founded=WorldCalendar.Year(World.world.getCurWorldTime()) };
        var site=Site(town,0,g.Chief);
        g.Seat=site.Id;
        g.Sites.Add(site);
        Groups.Add(g.Id,g);
        Index(g);
        return g;
    }

    private Lodge Site(City city,long room,long manager)=>new()
    {
        Id=++Sequence,City=city?.id??0,Space=room,Controller=city?.kingdom?.id??0,
        Governor=manager,Name=room==0 ? city?.name??"行营" : "异界驻地 "+room
    };

    private static void Log(Association g,string kind,string note,Actor subject=null,Lodge b=null)
    {
        b??=g.Home;
        int year=WorldCalendar.Year(World.world.getCurWorldTime());
        if(g.Events.Count>=16) g.Events.RemoveAt(0);
        g.Events.Add(year+" 年  "+note);
        if(kind==null) return;
        var parties=new List<Witness> { new("organization:"+g.Id,g.Name,"group") };
        if(subject!=null) parties.Add(WorldChronicle.ActorRef(subject));
        if(b.City>0) parties.Add(new Witness("city:"+b.City,b.Name,"place"));
        var tile=Town(b.City)?.getTile();
        var stamp=new HistoryStamp(World.world.getCurWorldTime(),year,b.Space,Now(b),tile?.x??-1,tile?.y??-1);
        WorldChronicle.Book.Append(new Fact(stamp,kind,parties.ToArray(),g.Name,major:true,reason:note));
    }

    private void Roster(Sect sect,Actor actor,bool joined)
    {
        if(!bySect.TryGetValue(sect.getID(),out long id))
        {
            if(!joined)return;
            id=Attach(sect).Id;
        }
        if(Get(id) is not { Living:true } g)return;
        if (joined) Enroll(g,g.Home,actor,0);
        else Remove(g,actor.id);
    }

    internal Association Attach(Sect sect)
    {
        if (bySect.TryGetValue(sect.getID(),out var id)) return Get(id);
        var founder=sect.GetLeaderActor();
        var g=Create(sect.name,Charter.Patterns["Sect"],founder,sect.GetHomeCity()??founder?.city,0);
        g.Sect=sect.getID();
        g.State=Standing.Active;
        g.Founder=sect.data.FounderActorID;
        g.Founded=WorldCalendar.Year(sect.data.FoundedTime);
        bySect[sect.getID()]=g.Id;
        if(founder!=null) Enroll(g,g.Home,founder,0);

        return g;
    }

    private void SectChange(Sect sect,Actor actor,Sect.Transition phase)
    {
        if (phase==Sect.Transition.Ended)
        {
            if(bySect.TryGetValue(sect.getID(),out long id)) Close(Get(id),0);
            return;
        }
        var g=Attach(sect);
        if(phase==Sect.Transition.Succeeded) InstallChief(g,actor);
        if(phase==Sect.Transition.Founded)
        {
            g.Chief=g.Home.Governor=actor.id;
            g.Name=sect.name;
            Log(g,null,actor.getName()+" 开宗立派");
        }
    }

    /// <summary>旧王国按原届次一次绑定到稳定编号。既有成员继续用原职务，旧储备只可由原教学服务消费。</summary>
    internal Association National(City city,string field,int generation,long head,long office,long branch,Actor member)
    {
        var patron=city.kingdom;
        var key=(patron.id,field,generation);
        if(schools.TryGetValue((patron.id,field,generation-1),out long previous) && Get(previous)?.Living==true)
            Close(Get(previous),0);
        if (!schools.TryGetValue(key,out long id))
        {
            if (Town(head) is not { } baseCity || baseCity.kingdom!=patron) return null;
            var rules=Charter.Patterns[Society.For(field).Pattern].Copy();
            rules.State=true;
            var org=Create(patron.name+" · "+("Cultiway.Society."+field).Localize(),rules,Person(office),baseCity,patron.id);
            org.Legacy=field;
            org.Generation=generation;
            org.State=Standing.Active;
            schools[key]=id=org.Id;
        }
        var g=Get(id);
        if (!g.Living) return null;

        Lodge Binding(City where,long governor)
        {
            var b=g.Sites.Find(t=>t.City==where.id && t.Space==0);
            if (b==null)
            {
                b=Site(where,0,governor);
                g.Sites.Add(b);
                Locate(g,b);
            }
            b.Governor=governor;
            return b;
        }
        if (Town(head) is { } town && town.kingdom==patron) g.Seat=Binding(town,office).Id;
        var node=branch>0 && city.id!=head?Binding(city,branch):g.Home;
        if (member!=null) Enroll(g,node,member,0).Site=node.Id;
        if(Person(office) is { } chief)
        {
            Enroll(g,g.Home,chief,0).Site=g.Seat;
            if(g.Chief!=office)InstallChief(g,chief);
        }
        else g.Chief=0;
        if(Person(branch) is { } teacher) Enroll(g,node,teacher,0);
        return g;
    }

    internal Association Chartered(long nation,string field,int generation)=>
        schools.TryGetValue((nation,field,generation),out long id)?Get(id):null;
}

/// <summary>把实际到场的长期成员和当地主持交给已有的多人活动系统。</summary>
internal sealed class OrganizationGroup : ICoordinationGroupProvider
{
    public string Id=>"cultiway.organization";
    public bool IsValid(in CoordinationGroupKey key)=>Registry.Current.Get(key.OwnerId)?.Living==true;
    public bool Contains(in CoordinationGroupKey key,Actor actor)=>Registry.Current.Contains(Registry.Current.Get(key.OwnerId),actor);
    public Actor ResolveLeader(in CoordinationGroupKey key)=>Registry.Person(Registry.Current.Get(key.OwnerId)?.Chief??0);
    public void CollectMembers(in CoordinationGroupKey key,IList<Actor> output)
    {
        if(Registry.Current.Get(key.OwnerId) is not { Living:true } g) return;
        foreach(var p in g.Roster.Take(64))
            if(Registry.Person(p) is { } a && Contains(key,a)) output.Add(a);
    }
}
