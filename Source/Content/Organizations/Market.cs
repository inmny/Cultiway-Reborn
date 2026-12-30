using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Crafting;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Core.ActorAI;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Organizations;

/// <summary>随原有产业保存的近年生意。只留累计数和最近一次对手，不保存每轮报价。</summary>
internal sealed class MarketHistory
{
    public int Trust, Lost, Won, Broken, Restarts, Foreign, Lineage;
    public long Rival;
    public double Last, Decay;
    public bool Cold;
}

/// <summary>运单只认原件。未封金的单子由镖师垫付，脚钱须在签收时支付。</summary>
internal sealed class Consignment
{
    public string Order;
    public long Carrier, Country;
    public int Fee, Advanced, Repaid, Earned;
    public bool Foreign;
    /// <summary>未走海路、未选托款时均为空，旧档沿原有方式结算。</summary>
    public SeaPassage Voyage;
    public WorkDeposit Deposit;
}

internal sealed partial class Registry
{
    /// <summary>报价只在本轮主线程存在，选中之前不支取钱和物。</summary>
    private sealed class OfferSlip(Association g, Lodge b, Industry house, Building shop, WorldTile at,
        Actor lead, Actor aide, Actor patron, Actor agent, TradePractice practice, double day, int quote, int fee, int value)
    {
        internal readonly Association Group = g;
        internal readonly Lodge Site = b;
        internal readonly Industry Floor = house;
        internal readonly Building Building = shop;
        internal readonly WorldTile Door = at;
        internal readonly Actor Keeper = lead, Helper = aide, Buyer = patron, Porter = agent;
        internal readonly TradePractice Art = practice;
        internal readonly double Today = day;
        internal readonly int Price = quote, Fee = fee, Score = value;
        internal SeaPassage Voyage;
        internal Lodge Surety;
        internal long Guild;
    }

    private readonly List<OfferSlip> market = new();

    /// <summary>同一客人在本轮比较总价、脚程和近年签收口碑。分数相等时按永久编号打破平手。</summary>
    internal static int Attraction(int trust, int cost, int distanceSquared) =>
        trust * 4 - cost * 6 - (int)Math.Ceiling(Math.Sqrt(Math.Max(0, distanceSquared)));

    /// <summary>无人签收时逐年淡去，跨过多年只算一次。</summary>
    internal static int Fade(int trust, int years) => Math.Max(0, trust - 2 * Math.Min(6, Math.Max(0, years)));
    private static int Freight(bool foreign) => foreign ? 3 : 2;
    private static int Asking(TradePractice art, Industry floor) => art.Quote(floor.Account.House, floor.History.Trust / 2);

    private static bool Peace(Kingdom a, Kingdom b) => a != null && b != null &&
        (a == b || !a.isEnemy(b) && !b.isEnemy(a));

    /// <summary>原城易主或开战后不再开工。旧存档未登记国别的订单按本国亲送处理。</summary>
    private static bool Passage(Lodge lodge, Industry floor, Actor buyer)
    {
        var nation = Town(lodge.City)?.kingdom;
        var origin = Town(floor.CustomerTown)?.kingdom;
        return nation != null && nation.id == lodge.Controller && origin != null && buyer.kingdom == origin &&
            origin.id == (floor.Cargo?.Country ?? lodge.Controller) && Peace(nation, origin) &&
            (nation == origin || buyer.hasTrait(ActorTraits.ForeignMarket.id));
    }

    private static bool CarrierValid(Actor actor, Industry floor) => Where(actor) == 0 &&
        actor.hasTrait(ActorTraits.Freight.id) && actor.kingdom?.id == floor.Cargo.Country &&
        (!floor.Cargo.Foreign || actor.hasTrait(ActorTraits.ForeignMarket.id));

    /// <summary>认当面交货，最多查原城本轮的二十四人。不能让穷镖师垫自己付不起的钱。</summary>
    private Actor FindPorter(City city, Actor buyer, bool foreign, int price, int offset, double today, bool sea)
    {
        Actor best = null;
        int count = city.units.Count;
        for (int i = 0; i < Math.Min(24, count); i++)
        {
            var p = city.units[(offset % count + i) % count];
            if (p == buyer || sea && !p.hasTrait(ActorTraits.SailTrade.id) || p.kingdom != buyer.kingdom || !p.hasTrait(ActorTraits.Freight.id) ||
                foreign && !p.hasTrait(ActorTraits.ForeignMarket.id) || !Free(p) || p.money < price ||
                MainWorldActorTasks.Instance.Owns(p) || Foot(p)?.zone?.city != city ||
                Toolbox.SquaredDistTile(Foot(p), Foot(buyer)) > 16 || OnShift(p.GetExtend()) ||
                TradePractice.Claim(p.GetExtend()) is { } active && active.Until > today) continue;
            if (best == null || best.id > p.id) best = p;
        }
        return best;
    }

    /// <summary>收齐本轮报价才决定归属。排序后仍须排除已被别单占用的人员。</summary>
    private void SettleMarket()
    {
        if (market.Count == 0) return;
        var assigned = new HashSet<long>();
        var winners = new Dictionary<long, OfferSlip>();
        try
        {
            foreach (var bid in market.OrderByDescending(s => s.Score).ThenBy(s => s.Group.Id).ThenBy(s => s.Building.id))
            {
                if (winners.TryGetValue(bid.Buyer.id, out var winner))
                {
                    if (winner.Group != bid.Group && winner.Art == bid.Art)
                    {
                        bid.Floor.History.Lost++;
                        bid.Floor.History.Rival = winner.Group.Id;
                        winner.Floor.History.Won++;
                        winner.Floor.History.Rival = bid.Group.Id;
                        bid.Site.Last = bid.Buyer.getName() + " 改投" + winner.Group.Name + "，本坊未取料";
                        if (bid.Floor.History.Lost == 1) Log(bid.Group, null, bid.Site.Last);
                    }
                    continue;
                }
                if (bid.Floor.Busy || !Owned(bid.Group, bid.Site) || !(bid.Site == bid.Group.Home ? ReadyBuilding(bid.Group, bid.Building) : Hall(bid.Site) == bid.Building) ||
                    assigned.Contains(bid.Keeper.id) || assigned.Contains(bid.Helper.id) || assigned.Contains(bid.Buyer.id) ||
                    bid.Porter != null && assigned.Contains(bid.Porter.id) ||
                    !bid.Art.Wants(bid.Buyer.GetExtend(), 0, bid.Today, bid.Price + bid.Fee)) continue;
                if (!Secure(bid)) continue;
                Accept(bid);
                assigned.Add(bid.Buyer.id);
                assigned.Add(bid.Keeper.id);
                assigned.Add(bid.Helper.id);
                if (bid.Porter != null) assigned.Add(bid.Porter.id);
                winners.Add(bid.Buyer.id, bid);
            }
        }
        finally { market.Clear(); }
    }

    /// <summary>旧坊从读档日开始计闲年。三年无签收，余火熄灭。账和掌印仍归原宗门。</summary>
    private static void AgeShop(Association group, Industry floor, double day)
    {
        var h = floor.History ??= new MarketHistory
        {
            Last = day,
            Decay = day,
            Trust = Math.Min(6, floor.Returned) * 2
        };
        const int year = TimeScales.DaysPerMonth * TimeScales.MonthsPerYear;
        int years = (int)((day - h.Decay) / year);
        if (years > 0)
        {
            h.Trust = Fade(h.Trust, years);
            h.Decay += years * year;
        }
        if (floor.Busy || h.Cold || floor.Account.House == null || day - h.Last < 3 * year) return;
        h.Trust = 0;
        h.Cold = true;
        floor.Account.House.Fire = 0;
        Log(group, null, floor.Method.Localize() + "三年无人签收，封炉留印");
    }

    /// <summary>同一份凭据限制双方再接活。只在实际交割或中止时释放。</summary>
    private static void Reserve(Industry floor, Actor buyer, Actor porter, double until)
    {
        if (floor.Cargo == null)
        {
            if (TradePractice.Claim(buyer.GetExtend()) is { } legacy) legacy.Until = until;
            return;
        }
        var claim = new TradeClaim { Ticket = floor.Cargo.Order, Space = 0, Until = until };
        buyer.GetExtend().GetOrAddComponent<CultivationPracticeState>().Claim = claim;
        if (porter != null) porter.GetExtend().GetOrAddComponent<CultivationPracticeState>().Claim = claim.Copy();
    }

    private static void Release(Industry floor)
    {
        if (floor.Cargo is not { } cargo) return;
        void Clear(long id)
        {
            if (Person(id)?.GetExtend() is { } owner && TradePractice.Claim(owner)?.Ticket == cargo.Order)
                owner.GetComponent<CultivationPracticeState>().Claim = null;
        }
        Clear(floor.Account.House.Client);
        Clear(cargo.Carrier);
    }

    /// <summary>停工不倒扣已领的工钱。可返还的货仍要由本人送回，不从原城补造。</summary>
    private static void Withdraw(Association group, Lodge lodge, Industry floor, Actor buyer, Actor courier, double day)
    {
        var shop = floor.Account.House;
        bool retained = buyer != null && TradePractice.Claim(buyer.GetExtend())?.Ticket == shop.Ticket;
        TradePractice.Close(floor.Account, shop, buyer?.GetExtend(), day >= shop.Until ? "Late" : "Away");
        if (retained && Where(buyer) == 0 && (floor.Cargo is { Carrier: 0, Voyage: not null } ||
            courier != null && Where(courier) == 0 && TradePractice.Claim(courier.GetExtend())?.Ticket == floor.Cargo.Order))
        {
            StartReturn(floor, buyer, courier, day);
            lodge.Last = "封炉退件，已付" + shop.Paid + "金，原批待返";
            Log(group, null, lodge.Last);
        }
        else Interrupt(group, lodge, floor, "停工收契");
    }

    private static void StartReturn(Industry floor, Actor buyer, Actor courier, double today)
    {
        floor.Phase = "Returning";
        var shop = floor.Account.House;
        floor.Due = today + TravelDays(Toolbox.SquaredDistTile(World.world.tiles_list[shop.Site],
            World.world.tiles_list[floor.ReturnTile])) + (floor.Cargo?.Voyage == null ? 0 : 720);
        if (floor.Cargo != null) Reserve(floor, buyer, courier, floor.Due);
    }

    /// <summary>旧契失效，货仍在现实中的持有人处，未签的脚钱不得入账。</summary>
    private static void Interrupt(Association group, Lodge lodge, Industry floor, string why)
    {
        var shop = floor.Account.House;
        if (shop.Ticket != null) TradePractice.Close(floor.Account, shop, Person(shop.Client)?.GetExtend(), "Away");
        FinishContract(floor, false, true);
        Release(floor);
        if (floor.History is { } h) { h.Broken++; h.Trust = Math.Max(0, h.Trust - 2); }
        floor.Phase = shop.Status == "Done" ? "Interrupted" : shop.Status;
        floor.Next = WorldCalendar.Today + 30;
        lodge.Last = why + "，实付" + shop.Paid + "金，未收脚钱";
        Log(group, null, lodge.Last);
    }

    /// <summary>实物回到货主手里才算签收。原物、垫款、运费在同一次现场操作中交割。</summary>
    private static void ReturnHome(Association group, Lodge lodge, Industry floor, double today)
    {
        var shop = floor.Account.House;
        var buyer = Person(shop.Client);
        var way = floor.Cargo;
        bool delegated = way?.Carrier > 0;
        var bearer = delegated ? Person(way.Carrier) : buyer;
        if (today >= floor.Due || buyer != null && (Where(buyer) != 0 || buyer.city?.id != floor.CustomerTown) ||
            bearer != null && Where(bearer) != 0)
        {
            Interrupt(group, lodge, floor, "返程中断");
            return;
        }
        if (buyer == null || bearer == null) return;
        var item = bearer.GetExtend().GetItems().FirstOrDefault(x =>
            x.TryGetComponent(out MaterialLot lot) && lot.Batch == shop.Batch);
        if (item.IsNull || delegated && (TradePractice.Claim(bearer.GetExtend())?.Ticket != way.Order ||
            TradePractice.Claim(buyer.GetExtend())?.Ticket != way.Order || !CarrierValid(bearer, floor)) ||
            !delegated && !buyer.hasTrait(ActorTraits.VisitFair.id))
        {
            Interrupt(group, lodge, floor, "原件或运契失效");
            return;
        }
        if ((uint)floor.ReturnTile >= World.world.tiles_list.Length) { Interrupt(group, lodge, floor, "原城失联"); return; }
        var point = World.world.tiles_list[floor.ReturnTile];
        if (!Cross(group, lodge, floor, bearer, true)) return;
        if (!Gather(bearer, point, floor, 4)) return;
        if (delegated)
        {
            if (!Gather(buyer, point, floor, 4) || Toolbox.SquaredDistTile(Foot(buyer), Foot(bearer)) > 16) return;
            int freight = shop.Status == "Done" ? way.Fee : 0;
            int total = way.Advanced + freight;
            if (!MaterialWorkshop.Available(item) || (way.Deposit?.Balance ?? buyer.money) < total || bearer.money > 99999 - total) return;
            buyer.GetExtend().AddSpecialItem(item);
            if (way.Deposit == null) buyer.spendMoney(total);
            else way.Deposit.Balance -= total;
            bearer.addMoney(total);
            way.Repaid = way.Advanced;
            way.Earned = freight;
            ResultArt.Show(PracticeArt.Receipt, bearer, buyer);
        }
        FinishContract(floor, shop.Status == "Done", false);
        Release(floor);
        var history = floor.History;
        if (shop.Status == "Done")
        {
            floor.Returned++;
            if (floor.Record is { Closed:true } record)
            {
                record.Closed = false;
                record.Restarts++;
                Log(group,null,lodge.Name+" 首批复产，原件签收");
            }
            BeginReview(floor,today);
            if (lodge == group.Home && group.Members.TryGetValue(floor.Helper,out var taught))
            {
                taught.Workshop = floor.Facility;
                taught.Instructor = floor.Keeper;
            }
            if (way?.Foreign == true) history.Foreign++;
            if (history.Cold)
            {
                history.Restarts++;
                Log(group, null, floor.Method.Localize() + "旧印重开，首批已还");
            }
            history.Cold = false;
            history.Last = history.Decay = today;
            history.Trust = Math.Min(12, history.Trust + 2);
        }
        else { history.Broken++; history.Trust = Math.Max(0, history.Trust - 2); }
        floor.Phase = shop.Status;
        floor.Next = today + 6;
        lodge.Last = buyer.getName() + " 验收" + shop.Units + "份，坊誉" + history.Trust +
            (delegated ? "，脚钱" + way.Earned + "金" : "");
        Log(group, null, lodge.Last);
    }
}
