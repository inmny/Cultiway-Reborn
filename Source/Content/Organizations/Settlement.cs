using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Autonomy;
using Cultiway.Core;
using Cultiway.Utils.Extension;
using Newtonsoft.Json;

namespace Cultiway.Content.Organizations;

internal sealed partial class Registry
{
    private const int Bond = 2, SealFee = 1;

    /// <summary>只让同城、与双方及镖师均无隶属关系的商会盖印。报价时不冻结银钱。</summary>
    private bool SeekSurety(OfferSlip bid)
    {
        if (bid.Buyer.money < bid.Price + bid.Fee + SealFee) return false;
        foreach (var guild in Local(bid.Buyer.city.id))
        {
            if (guild == bid.Group || (guild.Rule.Goals & Purpose.Trade) == 0 ||
                Contains(guild,bid.Buyer) || Contains(guild,bid.Porter) ||
                Contains(guild,bid.Keeper) || Contains(guild,bid.Helper)) continue;
            foreach (var site in guild.Sites)
            {
                if (site.City != bid.Buyer.city.id || site.Space != 0 || site.Gold < Bond ||
                    Person(site.Governor) is not { } steward || !Present(steward,site) ||
                    !steward.hasTrait(ActorTraits.Underwrite.id) || Contains(bid.Group,steward) ||
                    !Allowed(guild,site,steward,Right.Spend)) continue;
                bid.Surety = site;
                bid.Guild = guild.Id;
                return true;
            }
        }
        return false;
    }

    /// <summary>只在选中后一次占船、封金。前一份中标单可能刚占用了同一笔保金。</summary>
    private bool Secure(OfferSlip bid)
    {
        if (bid.Surety != null && !SeekSurety(bid)) return false;
        if (bid.Voyage is { } route)
        {
            if (Chartered(route.Ship)) return false;
            ships.Add(route.Ship,route);
        }
        if (bid.Surety != null)
        {
            bid.Buyer.spendMoney(bid.Price + bid.Fee + SealFee);
            bid.Surety.Gold -= Bond;
            bid.Surety.Guarantees++;
            bid.Surety.Last = "封金作保，承保" + bid.Group.Name + "工契";
        }
        return true;
    }

    /// <summary>离界、入册或钱袋已满，保留原人名下待领款。每轮最多找八人。</summary>
    public Dictionary<long,int> Waiting = new();
    [JsonIgnore] private readonly Queue<long> payees = new();

    private void Refund(long id, int amount)
    {
        if (Person(id) is { } person && Where(person) == 0)
        {
            int paid = Math.Min(amount, Math.Max(0,99999 - person.money));
            if (paid > 0) person.addMoney(paid);
            amount -= paid;
        }
        if (amount <= 0) return;
        if (!Waiting.TryGetValue(id,out int debt)) payees.Enqueue(id);
        Waiting[id] = debt + amount;
    }

    private void PayWaiting()
    {
        for (int i = Math.Min(8,payees.Count); i > 0; i--)
        {
            long id = payees.Dequeue();
            int amount = Waiting[id];
            Waiting.Remove(id);
            if (Person(id) != null || PopulationRegister.InDirectory(id)) Refund(id,amount);
        }
    }

    internal static int Indemnity(int paid, int pledged, bool lost) => lost ? Math.Min(paid,pledged) : 0;

    /// <summary>成功收印费，退件返余额，失镖另从保金赔已付工价。脚钱由原件签收处支取。</summary>
    private static void FinishContract(Industry floor, bool success, bool broken)
    {
        var cargo = floor.Cargo;
        var shop = floor.Account.House;
        if (cargo?.Voyage is { } route) Current.ReleaseShip(route);
        if (cargo?.Deposit is not { Settled:false } funds) return;
        funds.Settled = true;
        funds.Commission = success ? SealFee : 0;
        funds.Refund = funds.Balance - funds.Commission;
        funds.Balance = 0;
        funds.Compensated = Indemnity(shop.Paid, funds.Pledge, broken && cargo.Carrier > 0);
        Current.Refund(shop.Client, funds.Refund + funds.Compensated);
        var guild = Current.Get(funds.Guild);
        var site = guild.At(funds.Site);
        site.Guarantees--;
        site.Gold += funds.Pledge - funds.Compensated + funds.Commission;
        site.Income += funds.Commission;
        site.Last = success ? "原货签收，解押收印金" : "销契退还" + funds.Refund + "金，保银赔付" + funds.Compensated + "金";
        Log(guild,null,site.Last);
    }

    private bool ValidContract(Industry floor)
    {
        var cargo = floor.Cargo;
        if (cargo?.Voyage is { } route && !route.Valid()) return false;
        if (cargo?.Deposit is not { } d) return true;
        var shop = floor.Account.House;
        return shop != null && Get(d.Guild)?.At(d.Site) != null && d.Settled != floor.Busy &&
            d.Pledge == Bond && (uint)d.Compensated <= Bond && (uint)d.Commission <= SealFee &&
            cargo.Advanced == 0 && d.Total == shop.Quote + cargo.Fee + SealFee &&
            d.Balance >= 0 && d.Refund >= 0 && (d.Settled ? d.Balance == 0 : d.Refund + d.Commission + d.Compensated == 0) &&
            (long)d.Balance + d.Refund + d.Commission + shop.Paid + cargo.Earned == d.Total;
    }

    /// <summary>最近一次验货的弟子已经在他城定居时，沿用本门已有的立支权限。木石和营建仍须当地筹措。</summary>
    private void Expand(Association g,Lodge site)
    {
        if (site != g.Home || g.Sect < 0 || site.Shops == null || g.Sites.Count >= 32) return;
        foreach (var floor in site.Shops)
        {
            if (floor.Busy || floor.History?.Cold != false || !g.Members.TryGetValue(floor.Trained,out var member) ||
                member.Site != site.Id || member.Workshop != floor.Facility || Person(member.Person) is not { } envoy ||
                envoy.city == null || envoy.city.id == site.City || !Peace(Town(site.City)?.kingdom,envoy.city.kingdom) ||
                !Worker(g,envoy) || !Allowed(g,site,envoy,Right.Spend)) continue;
            if (Branch(g,Person(g.Chief),envoy,envoy.city,0) != null) break;
        }
    }

    private static Building Hall(Lodge site) => site.Building > 0 && World.world.buildings.get(site.Building) is { } hall &&
        hall.asset == Buildings.Lodge && hall.isUsable() && !hall.isUnderConstruction() &&
        hall.current_tile?.zone?.city?.id == site.City && !hall.current_tile.isOnFire() ? hall : null;

    private static bool AssignedHere(Association group, Lodge site, Actor actor)
    {
        if (group.Sites.Count == 1) return true;
        if (group.Members.TryGetValue(actor.id,out var member) && member.Site != group.Home.Id)
            return member.Site == site.Id;
        var local = group.Sites.Find(s => s.Space == 0 && s.City == actor.city?.id);
        return (local ?? group.Home) == site;
    }

    /// <summary>一馆开一号。须有总坊签收实绩，且由亲自验过料的弟子携艺坐镇。</summary>
    private Building Outlet(Association g,Lodge site,string purpose,Industry existing)
    {
        var hall = Hall(site);
        if (existing != null || hall == null) return hall;
        if (site.Shops?.Count > 0 || Person(site.Governor) is not { } governor || !Present(governor,site) ||
            !Worker(g,governor) || Specialty(governor,purpose) == null) return null;
        var source = g.Home.Shops?.Find(s => s.Facility == purpose);
        return source is { Returned: > 0 } && g.Members.TryGetValue(governor.id,out var member) &&
            member.Workshop == purpose && member.Instructor > 0 ? hall : null;
    }

    private static void OpenOutlet(Association g,Lodge site,Industry floor,double today)
    {
        var source = g.Home.Shops.Find(s => s.Facility == floor.Facility);
        floor.Parent = g.Home.Id;
        floor.Instructor = g.Members[site.Governor].Instructor;
        floor.Keeper = site.Governor;
        floor.History = new MarketHistory { Trust = source.History.Trust / 2, Last = today, Decay = today };
        site.Last = Person(site.Governor).getName() + " 奉总坊炉印，在" + site.Name + "分灯开市，另立新账";
        Log(g,null,site.Last);
    }
}
