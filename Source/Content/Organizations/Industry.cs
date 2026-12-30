using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Const;
using Cultiway.Content.Autonomy;
using Cultiway.Content.Components;
using Cultiway.Content.Crafting;
using Cultiway.Content.Extensions;
using Cultiway.Content.Sects;
using Cultiway.Core;
using Cultiway.Core.ActorAI;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Organizations;

/// <summary>一处产业一册。人物、建筑和客货只留原编号。待验批次仍由行坊的原契保管。</summary>
internal sealed class Industry
{
    /// <summary>坊址和掌印人。失去工坊仍保留门内师承和历年收入。</summary>
    public string Facility, Method, Phase;
    public long Building, Keeper, Helper, Trained, CustomerTown;
    /// <summary>客人返程点。原路不通不虚报返乡。</summary>
    public int ReturnTile, Returned, Distant, Cursor, PatronCursor;
    /// <summary>最近一单分账与历代交公、添火的数额。</summary>
    public int First, Final, Rent, Income, Spent;
    /// <summary>阶段截至日期，最近一次到场检查与下一次招徕。</summary>
    public double Due, Checked, Next;
    public ArtStudy Account = new();
    /// <summary>近年口碑和历代实绩。没有订单的年份按日历一次折算。</summary>
    public MarketHistory History;
    /// <summary>本单和上一单共用一个运单位置，换界不复制在途货物。</summary>
    public Consignment Cargo;
    /// <summary>开分号时的总坊及传艺人。分号自己核算后续工价、进项和印信。</summary>
    public long Parent, Instructor;
    /// <summary>有过交割才开此页，记录回验、师承和避乱复业。</summary>
    public WorkshopRecord Record;
    /// <summary>赴约、开工和返程均有在场者，空闲时不占用人手。</summary>
    internal bool Busy => Account.House?.Ticket != null || Phase == "Returning";
}

internal sealed partial class Registry
{
    /// <summary>在宗门原有的驻地轮次中推进。两种设施各限一处，只有建成才分配账页。</summary>
    private void RunShops(Association group, Lodge lodge, double now)
    {
        if (!GeneralSettings.EnableCultibookSystems || WorldboxGame.I.Sects.get(group.Sect) is not { } sect || sect.isRekt()) return;
        double today = WorldCalendar.DayAt(now);
        foreach (string purpose in shopTypes)
        {
            var floor = lodge.Shops?.Find(x => x.Facility == purpose);
            if (floor != null && !floor.Busy && today < floor.Next) continue;
            var building = lodge == group.Home
                ? sect.GetBuildingListOfType(purpose)?.FirstOrDefault(b => ReadyBuilding(group, b))
                : Outlet(group, lodge, purpose, floor);
            if (floor == null)
            {
                if (building == null) continue;
                floor = new Industry { Facility = purpose };
                if (lodge != group.Home) OpenOutlet(group, lodge, floor, today);
                (lodge.Shops ??= new()).Add(floor);
            }
            AgeShop(group, floor, today);
            if (floor.Phase == "Returning")
            {
                ReturnHome(group, lodge, floor, today);
                continue;
            }
            if (floor.Account.House?.Ticket != null)
            {
                Fulfil(group, lodge, floor, building, today);
                continue;
            }
            floor.Next = today + 6;
            if (!ReviewIndustry(group,lodge,floor,building,today)) continue;
            if (building == null || !Accessible(group, lodge) || lodge.Work != null || lodge.Matter is { Settled: false }) continue;
            floor.Building = building.id;
            Offer(group, lodge, floor, building, today);
        }
    }

    private static readonly string[] shopTypes = { SectConst.Foundry, SectConst.Still };

    /// <summary>不把工地、废墟或后来建在原址的另一座楼当成原工坊。</summary>
    private static bool ReadyBuilding(Association group, Building building)
    {
        if (building?.data == null || !building.isUsable() || building.isUnderConstruction() ||
            building.current_tile == null || building.current_tile.isOnFire()) return false;
        building.data.get(BuildingDataKeys.SectID_Long, out long id, -1);
        return id == group.Sect;
    }

    /// <summary>工匠占用只看本门驻地当单，不按世界人口扫人。</summary>
    internal bool OnShift(ActorExtend owner) => owner.sect is { } sect && bySect.TryGetValue(sect.getID(), out long key) &&
        Get(key)?.Sites.Any(branch => branch.Shops?.Any(x => x.Account.House?.Ticket != null &&
            (x.Keeper == owner.Base.id || x.Helper == owner.Base.id)) == true) == true;

    /// <summary>不接管附体、作战、在外界或已有其他差事的人。</summary>
    private static bool Free(Actor a) => a?.data != null && a.isAlive() && a.isAdult() && a.current_tile != null &&
        Where(a) == 0 && !a.isFighting() && !a.has_attack_target && !a.isInMagnet() && !a.isInsideSomething() &&
        !ControllableUnit.isControllingUnit(a) && !Core.ControlledTasks.ControlledTaskOrderService.TryGetActiveOrderId(a.id, out _) &&
        !SectLectureService.Space(a).Occupied(a.id);

    /// <summary>接班须有本门实际练习。备料可以由另一位愿掌坊的仙路弟子承担。</summary>
    private static TradePractice Specialty(Actor actor, string facility)
    {
        var owner = actor.GetExtend();
        return CultivateMethods.Active(owner)?.Course is ArtCourse { Tradition: TradePractice art } course &&
            art.Facility == facility && ArtCourse.Read(owner, course.Key) is { Days: >= 9 } ? art : null;
    }

    private bool Worker(Association group, Actor actor) => Free(actor) && Contains(group, actor) &&
        actor.hasTrait(ActorTraits.KeepShop.id) && actor.GetExtend().HasCultisys<Xian>() &&
        !OnShift(actor.GetExtend()) && !MainWorldActorTasks.Instance.Owns(actor) &&
        (TradePractice.Claim(actor.GetExtend()) is not { } active || active.Until <= WorldCalendar.Today);

    /// <summary>原版移动中可能提前指向下一格，交接只看脚下。</summary>
    private static WorldTile Foot(Actor actor) => MainWorldActorTasks.Instance.TryGetActorTile(actor.id, out int tile)
        ? World.world.GetTile(tile % MapBox.width, tile / MapBox.width) : null;

    /// <summary>在通商各城轮询客人。每次最多看三城，每城最多看二十四位现场人物。</summary>
    private OfferSlip Customer(Association g, Lodge lodge, City town, Industry floor, Building building,
        WorldTile site, Actor keeper, Actor helper, TradePractice art, double today)
    {
        int quote = Asking(art, floor);
        var towns = World.world.cities.list;
        int start = floor.Cursor % Math.Max(1, towns.Count);
        int offset = floor.PatronCursor;
        if (start + 3 >= towns.Count) floor.PatronCursor = offset > int.MaxValue - 24 ? 0 : offset + 24;
        floor.Cursor = (start + 3) % Math.Max(1, towns.Count);
        for (int k = 0; k < Math.Min(3, towns.Count); k++)
        {
            var source = towns[(start + k) % towns.Count];
            if (source == null || !source.isAlive() || !Peace(town.kingdom, source.kingdom)) continue;
            bool foreign = source.kingdom != town.kingdom;
            int count = source.units.Count;
            for (int i = 0; i < Math.Min(24, count); i++)
            {
                var buyer = source.units[(offset % count + i) % count];
                if (buyer == keeper || buyer == helper || foreign && !buyer.hasTrait(ActorTraits.ForeignMarket.id) ||
                    buyer.city != source || !Free(buyer) || Foot(buyer)?.zone?.city != source || MainWorldActorTasks.Instance.Owns(buyer) ||
                    !buyer.hasTrait(ActorTraits.Commission.id)) continue;
                bool sea = !Foot(buyer).isSameIsland(Foot(keeper));
                bool backed = buyer.hasTrait(ActorTraits.DepositOrder.id);
                if (sea && !buyer.hasTrait(ActorTraits.SailTrade.id) || backed && buyer.money < quote + SealFee) continue;
                Actor porter = null;
                if (!art.Wants(buyer.GetExtend(), 0, today, quote)) continue;
                if (buyer.hasTrait(ActorTraits.EntrustGoods.id) && buyer.money >= quote + Freight(foreign) + (backed ? SealFee : 0))
                    porter = FindPorter(source, buyer, foreign, backed ? 0 : quote, offset, today, sea);
                if (porter == null && !buyer.hasTrait(ActorTraits.VisitFair.id)) continue;
                if (keeper == porter || helper == porter) continue;
                var voyage = sea ? PassageFor(source, town, Foot(porter ?? buyer), Foot(keeper)) : null;
                if (sea && voyage == null) continue;
                int rate = porter == null ? 0 : Freight(foreign);
                int score = Attraction(floor.History.Trust, quote + rate + (backed ? SealFee : 0),
                    Toolbox.SquaredDistTile(Foot(buyer), site));
                var slip = new OfferSlip(g, lodge, floor, building, site, keeper, helper, buyer, porter, art,
                    today, quote, rate, score) { Voyage = voyage };
                if (!backed || SeekSurety(slip)) return slip;
            }
        }
        return null;
    }

    /// <summary>按实际路程给往返各留路期，最短半年，最长两年。工期从三人到齐重新起算。</summary>
    internal static double TravelDays(int squaredDistance) =>
        Math.Min(720, 180 + 24 * Math.Ceiling(Math.Sqrt(Math.Max(0, squaredDistance))));

    /// <summary>先择掌印与帮工，再核实客料。未中标前不封金、不搬料。</summary>
    private void Offer(Association g, Lodge lodge, Industry floor, Building building, double today)
    {
        var town = Town(lodge.City);
        if (town?.kingdom == null || g.Roster.Count < 2) return;
        var old = Person(floor.Keeper);
        if (old == null && floor.Keeper > 0 && PopulationRegister.InDirectory(floor.Keeper)) return;
        bool retained = Contains(g, old) && old.hasTrait(ActorTraits.KeepShop.id) && AssignedHere(g, lodge, old);
        Actor keeper = retained ? old : null;
        var apprentice = Person(floor.Trained);
        if (keeper == null && Worker(g, apprentice) && AssignedHere(g, lodge, apprentice) && Specialty(apprentice, floor.Facility) != null) keeper = apprentice;
        Actor helper = null;
        int offset = (int)(today / 6 % g.Roster.Count);
        for (int i = 0; i < Math.Min(32, g.Roster.Count); i++)
        {
            var candidate = Person(g.Roster[(offset + i) % g.Roster.Count]);
            if (candidate == keeper || !Worker(g, candidate) || !AssignedHere(g, lodge, candidate)) continue;
            if (keeper == null && Specialty(candidate, floor.Facility) != null) keeper = candidate;
            else helper ??= candidate;
            if (keeper != null && helper != null) break;
        }
        if (!Worker(g, keeper) || helper == null || Specialty(keeper, floor.Facility) is not { } art) return;
        var site = World.world.GetTile(building.current_tile.x, building.current_tile.y - 1);
        if (site == null || !site.main_type.ground || site.Type.block || site.isOnFire() ||
            !keeper.current_tile.isSameIsland(site) || !helper.current_tile.isSameIsland(site)) return;
        Recall(g,lodge,floor,keeper);
        if (Customer(g,lodge,town,floor,building,site,keeper,helper,art,today) is { } slip) market.Add(slip);
    }

    /// <summary>确认中选后才交接实物、接印和写入工契。</summary>
    private void Accept(OfferSlip slip)
    {
        var g = slip.Group;
        var lodge = slip.Site;
        var floor = slip.Floor;
        var building = slip.Building;
        var site = slip.Door;
        var keeper = slip.Keeper;
        var helper = slip.Helper;
        var buyer = slip.Buyer;
        var porter = slip.Porter;
        var art = slip.Art;
        double today = slip.Today;
        int price = slip.Price, rate = slip.Fee;
        var account = floor.Account;
        var shop = account.House ??= new TradeHouse { Generation = 1, Founder = keeper.id };
        if (floor.Keeper != 0 && keeper.id != floor.Keeper)
        {
            if (keeper.id == floor.Trained) floor.History.Lineage++;
            else floor.History.Trust /= 2;
            shop.Master = floor.Keeper;
            shop.Generation++;
            shop.AtTransfer = shop.Delivered;
            Log(g, null, keeper.getName() + " 接掌" + building.asset.id.Localize() + "，旧账仍归本门");
            ActorChronicle.Add(keeper, "TradeHeir", building.asset.id.Localize(), rank: shop.Generation);
        }
        if (lodge != g.Home && lodge.Governor == 0 && Allowed(g,lodge,keeper,Right.Spend))
        {
            lodge.Governor = keeper.id;
            g.Members[keeper.id].Site = lodge.Id;
            g.Revision++;
        }
        floor.Keeper = keeper.id;
        floor.Helper = helper.id;
        floor.Method = CultivateMethods.Active(keeper.GetExtend()).id;
        floor.CustomerTown = buyer.city.id;
        floor.ReturnTile = Foot(buyer).tile_id;
        floor.First = floor.Final = floor.Rent = 0;
        var item = art.Stock(buyer.GetExtend());
        TradePractice.Book(account, shop, buyer.GetExtend(), item, 0, site.tile_id, today, price);
        floor.Cargo = new Consignment
        {
            Order = shop.Ticket,
            Carrier = porter?.id ?? 0,
            Fee = rate,
            Country = buyer.kingdom.id,
            Foreign = buyer.kingdom.id != lodge.Controller
        };
        if (porter != null)
        {
            porter.GetExtend().AddSpecialItem(item);
            ResultArt.Show(PracticeArt.Contract, porter, buyer);
        }
        floor.Cargo.Voyage = slip.Voyage;
        if (slip.Surety != null)
            floor.Cargo.Deposit = new WorkDeposit { Guild = slip.Guild, Site = slip.Surety.Id,
                Total = price + rate + SealFee, Balance = price + rate + SealFee, Pledge = Bond };
        floor.Due = TravelDays(Toolbox.SquaredDistTile(buyer.current_tile, site)) + (slip.Voyage == null ? 0 : 720);
        Reserve(floor, buyer, porter, shop.Until = today + floor.Due);
        floor.Phase = "Inbound";
        floor.Checked = today;
        lodge.Last = buyer.city.name + " · " + (porter == null ? buyer.getName() + " 携料赴" : porter.getName() + " 押镖赴") + building.asset.id.Localize() + "，约" + shop.Quote + "金" + (slip.Surety != null ? "，商会押印" : "") + (slip.Voyage != null ? "，包舟渡海" : "");
        Log(g, null, lodge.Last);
        ResultArt.Show(PracticeArt.Contract, buyer);
    }

    /// <summary>保存目的地，不保存寻路句柄。只让本人沿真实路径进场，返程也须亲自到达。</summary>
    private static bool Gather(Actor actor, WorldTile point, Industry floor, float distance, bool toDock = false)
    {
        if (!Free(actor)) return false;
        bool Arrived() => Foot(actor) is { } foot && Toolbox.SquaredDistTile(foot, point) <= distance &&
            (toDock || floor.Phase != "Returning" || foot.zone?.city?.id == floor.CustomerTown);
        if (Arrived())
        {
            if (actor.timer_action < 1f) actor.makeWait(1f);
            return true;
        }
        var trips = MainWorldActorTasks.Instance;
        string token = floor.Account.House?.Ticket;
        var record = floor.Record;
        if (!trips.Owns(actor) && actor.current_tile.isSameIsland(point))
            trips.TryJourney(actor, point, false, _ => { }, Arrived, () => Where(actor) == 0 &&
                (token != null ? floor.Account.House.Ticket == token : floor.Phase == "Returning" ||
                    toDock && !floor.Busy && (record?.Flawed == true || record is { Closed:true, Refuge:0 })));
        return false;
    }

    /// <summary>当事人到齐才累计现场工时。离开、停钟、读档断点都不能补领离场期间的工钱。</summary>
    private void Fulfil(Association g, Lodge lodge, Industry floor, Building building, double today)
    {
        var page = floor.Account;
        var shop = page.House;
        var buyer = Person(shop.Client);
        var keeper = Person(floor.Keeper);
        var helper = Person(floor.Helper);
        double elapsed = Math.Max(0, today - floor.Checked);
        floor.Checked = today;
        var cargo = floor.Cargo;
        var courier = cargo?.Carrier > 0 ? Person(cargo.Carrier) : null;
        var bearer = cargo?.Carrier > 0 ? courier : buyer;
        if (building?.id != floor.Building || Town(lodge.City)?.isInDanger() == true || !Accessible(g, lodge) || today >= shop.Until ||
            buyer != null && (Where(buyer) != 0 || buyer.city?.id != floor.CustomerTown || !Passage(lodge, floor, buyer) ||
                TradePractice.Claim(buyer.GetExtend())?.Ticket != shop.Ticket || !buyer.hasTrait(cargo?.Carrier > 0 ? ActorTraits.EntrustGoods.id : ActorTraits.VisitFair.id) ||
                !buyer.hasTrait(ActorTraits.Commission.id)) ||
            courier != null && (!CarrierValid(courier, floor) || TradePractice.Claim(courier.GetExtend())?.Ticket != shop.Ticket) ||
            keeper != null && (!Contains(g, keeper) || !keeper.hasTrait(ActorTraits.KeepShop.id) ||
                CultivateMethods.Active(keeper.GetExtend())?.id != floor.Method) ||
            helper != null && (!Contains(g, helper) || !helper.hasTrait(ActorTraits.KeepShop.id)))
        {
            Withdraw(group: g, lodge, floor, buyer, courier, today);
            return;
        }
        if (buyer == null || bearer == null || keeper == null || helper == null || Specialty(keeper, floor.Facility) is not { } art ||
            !helper.GetExtend().HasCultisys<Xian>()) return;
        var site = World.world.tiles_list[shop.Site];
        if (site.Type.block || !site.main_type.ground || site.isOnFire()) return;
        if (!Cross(g, lodge, floor, bearer, false)) return;
        bool present = Gather(bearer, site, floor, 9) & Gather(keeper, site, floor, 9) & Gather(helper, site, floor, 9);
        if (!present) return;
        if (floor.Phase == "Inbound")
        {
            if (shop.Fire == 0)
            {
                // 只能动用本坊已缴入驻地的盈余。有财权的掌印人可用一金添火，余下仍须本人运气。
                bool reinvest = floor.Income > floor.Spent && lodge.Gold > 0 && Allowed(g, lodge, keeper, Right.Spend);
                int cost = reinvest ? 3 : 6;
                if (!WakanResourceService.TrySpend(keeper.GetExtend(), cost)) return;
                if (reinvest) { lodge.Gold--; floor.Spent++; }
                shop.Fire = 6;
                page.Paid += cost;
            }
            Reserve(floor, buyer, courier, shop.Until = today + 180);
            floor.Phase = "Working";
            lodge.Last = helper.getName() + " 备料，" + keeper.getName() + " 掌火";
            ResultArt.Show(PracticeArt.Contract, keeper, bearer);
            return;
        }
        // 亲传缩短工期，旁听者只能得半分火候。
        var skill = ArtCourse.Read(keeper.GetExtend(),floor.Method)?.Craft;
        page.Days += Math.Min(elapsed, 4) * (skill?.Seal > 0 ? skill.Copied ? 1.1 : 1.2 : 1);
        if (page.Days < page.Next || lodge.Gold == int.MaxValue) return;
        bool last = shop.Step == 1;
        var actor = last ? keeper : helper;
        int before = shop.Paid;
        bool acted = art.Process(actor.GetExtend(), buyer.GetExtend(), page, shop, false,
            actor.GetExtend().GetCultisys<Xian>().CurrLevel, true, amount =>
            {
                lodge.Gold += amount;
                lodge.Income += amount;
                floor.Income += amount;
                floor.Rent = amount;
            }, bearer.GetExtend(), cargo?.Deposit);
        if (!acted) return;
        if (cargo != null && courier != null && cargo.Deposit == null) cargo.Advanced = shop.Paid;
        int wage = shop.Paid - before;
        if (wage > 0)
        {
            if (g.Members.TryGetValue(actor.id, out var member)) member.Service++;
            if (last) floor.Final = wage - floor.Rent;
            else
            {
                floor.First = wage;
                floor.Trained = helper.id;
                lodge.Last = helper.getName() + " 初验领" + wage + "金，待" + keeper.getName() + "终验";
            }
        }
        if (shop.Ticket != null) return;
        if (shop.Status == "Done")
        {
            MarkProduct(floor,bearer,keeper,site);
            if (floor.CustomerTown != lodge.City) floor.Distant++;
            lodge.Deliveries++;
            lodge.Last = building.asset.id.Localize() + " · " + helper.getName() + " " + floor.First + "金，" +
                keeper.getName() + " " + floor.Final + "金，入库" + floor.Rent + "金";
        }
        else lodge.Last = "原批或成数有误，已验付" + shop.Paid + "金";
        Log(g, null, lodge.Last);
        StartReturn(floor, buyer, courier, today);
    }

}
