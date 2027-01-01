using System;
using System.Linq;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Crafting;

/// <summary>只有封过的货有此印。凭据撤销、离界或到期就不再占着货。交给原坊时凭原契号解印。</summary>
public struct CargoSeal : IComponent
{
    /// <summary>出料人的永久编号、委托编号和主世界期限。</summary>
    public long Client;
    public string Ticket;
    public double Until;

    internal static bool Free(Entity item,string authority=null)
    {
        if(!item.TryGetComponent(out CargoSeal seal) || seal.Ticket==authority || seal.Ticket==null ||
           WorldCalendar.DayAt(World.world.getCurWorldTime())>=seal.Until)return true;
        // 离线时不能用暂缺的现场身份解开有效货印。
        var guest=World.world.units.get(seal.Client);
        return guest!=null && (!guest.TryGetExtend(out var p)||TradePractice.Claim(p)?.Ticket!=seal.Ticket);
    }
}

internal sealed partial class TradePractice
{
    /// <summary>只认本人的在手工契。宗门签收、船费和商会托款留在原来的驻地账上。</summary>
    internal static bool Counter(ActorExtend owner,out ArtStudy page,out ActorExtend guest,out Entity goods)
    {
        page=null;guest=null;goods=default;
        var method=CultivateMethods.Active(owner);
        if(method?.Course is not ArtCourse {Tradition:TradePractice} ||
            (page=ArtCourse.Read(owner,method.id))?.House is not {Ticket:not null,Space:0} ticket ||
            ticket.Client==owner.Base.id || !OpportunityWorld.Station(owner.Base,out var land,out _) || land.Id!=0 ||
            WorldCalendar.DayAt(land.Time)>=ticket.Until)return false;
        guest=WayInsight.Near(owner,p=>p.Base.id==ticket.Client && p.Base.hasTrait(ActorTraits.Commission.id) &&
            !p.Base.isFighting() && Claim(p)?.Ticket==ticket.Ticket);
        if(guest==null)return false;
        goods=guest.GetItems().FirstOrDefault(i=>i.TryGetComponent(out MaterialLot lot)&&lot.Batch==ticket.Batch);
        return !goods.IsNull;
    }

    /// <summary>锁货认原件。初验后由原工序续到半成品，终验品不带印。</summary>
    internal static bool Lock(ActorExtend owner,bool commit)
    {
        if(!Counter(owner,out var note,out _,out var goods)||!MaterialWorkshop.Available(goods))return false;
        if(commit)
        {
            var house=note.House;
            house.Locked=true;
            Stamp(goods,house);
        }
        return true;
    }

    private static void Stamp(Entity item,TradeHouse house)
    {
        var seal=new CargoSeal{Client=house.Client,Ticket=house.Ticket,Until=house.Until};
        if(item.HasComponent<CargoSeal>())item.GetComponent<CargoSeal>()=seal;
        else item.AddComponent(seal);
    }

    /// <summary>提前借支或先交保金都当面过钱。没有凭空可取的银钱，尾款只收实际差额。</summary>
    internal static bool Margin(ActorExtend owner,bool commit,int advance)
    {
        if(!Counter(owner,out var note,out var guest,out _)||note.House is not {Quote:>0} house)return false;
        if(advance==0)
        {
            if(house.Front==0)return false;
            advance=-house.Front;
        }
        else if(house.Front!=0 || !guest.Base.hasTrait(ActorTraits.Underwrite.id) ||
            advance>house.Quote-house.Quote/3)return false;
        var from=advance>0?guest.Base:owner.Base;
        var to=advance>0?owner.Base:guest.Base;
        int value=Math.Abs(advance);
        if(from.money<value||to.money>99999-value)return false;
        if(!commit)return true;
        from.spendMoney(value);
        to.addMoney(value);
        house.Front+=advance;
        return true;
    }

    /// <summary>一次核验记录实际工序。封存后，不符约的分量或污染变化会在下一次验收时拒收。</summary>
    internal static bool Inspect(ActorExtend owner,bool commit,bool seal)
    {
        if(!Counter(owner,out var page,out _,out var item))return false;
        var house=page.House;
        var lot=item.GetComponent<MaterialLot>();
        if(lot.Units!=house.Units || lot.Impurity>.35f || (seal ? house.Certified : house.Inspected>house.Step))return false;
        if(commit)
        {
            house.Inspected=house.Step+1;
            if(seal){house.Certified=true;house.Grade=lot.Impurity;}
        }
        return true;
    }

    /// <summary>毁约要先退还借支，保金已在客人手中不再索回，失信者留下真实运债。</summary>
    internal static bool BreakWord(ActorExtend owner,bool commit)
    {
        if(!Counter(owner,out var page,out var buyer,out _))return false;
        if(page.House.Front>0&&!Margin(owner,commit,0))return false;
        if(!commit)return true;
        var debt=Qiyun.Read(owner,out _);
        debt.Burden+=9;
        owner.GetOrAddComponent<Qiyun>()=debt;
        Close(page,page.House,buyer,"Reneged");
        return true;
    }
}
