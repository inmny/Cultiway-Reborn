using System;
using System.Linq;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.SubWorlds;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using Land = Cultiway.Content.OpportunityWorld.OmenSpace;

namespace Cultiway.Content.Crafting;

/// <summary>行坊的印信和最近一单。字号跟印走，个人的工时、实绩和已领工钱留在本人手记。</summary>
public sealed class TradeHouse
{
    /// <summary>开坊人、前代掌印、代次、交清的客单、历代实收与剩余炉火。</summary>
    public long Founder, Master, Revenue;
    public int Generation, Delivered, AtTransfer, Fire;
    /// <summary>本单编号、主顾与原工位。委托结束后保留最近一次的凭据。</summary>
    public string Ticket, ClientName, Original, Batch, Status;
    public long Client, Space;
    public int Site, Step, Quote, Paid, Units, Loss;
    /// <summary>用当地日历计交期。没有把工钱存在第二本账上。</summary>
    public double Until;
    /// <summary>本单预支为正，保金为负。尾款只找补差额。封存跟随初验后的半成品。</summary>
    public int Front, Inspected;
    public float Grade;
    public bool Locked, Certified;
    /// <summary>只记末次查验，交割时仍查本人原物。</summary>
    public string Sample, Title;
    public int Quantity, Offer;
    public float Dross;

    /// <summary>本坊只记最近一次查验。转手、短缺、掺杂都会让旧报价失效。</summary>
    internal static int Worth(Entity goods)
    {
        var lot=goods.GetComponent<MaterialLot>();
        int grade=(int)goods.GetComponent<ItemLevel>();
        return Math.Max(1,(int)((lot.Units*.04f+grade*.14f+lot.Rank)*(1-Math.Clamp(lot.Impurity,0,.98f))));
    }

    internal string Describe()
    {
        string terms=Locked?"Cultiway.Trade.Protected".Localize():"";
        if(Certified)terms+="Cultiway.Trade.Sealed".Localize();
        if(Front!=0)terms+=string.Format((Front>0?"Cultiway.Trade.Advance":"Cultiway.Trade.Bond").Localize(),Math.Abs(Front));
        if(Sample!=null)
            terms+=" · "+string.Format("Cultiway.Trade.Assay".Localize(),Title,Quantity,(int)(Dross*100),
                Offer>0?string.Format("Cultiway.Trade.Valued".Localize(),Offer):"");
        return terms;
    }
    /// <summary>托管时分离可写的印信和约单。</summary>
    internal TradeHouse Copy() => (TradeHouse)MemberwiseClone();
}

/// <summary>主顾手里只存一张认领凭据。原料、半成品和金钱始终留在自己的包里。</summary>
public sealed class TradeClaim
{
    public string Ticket;
    public long Space;
    public double Until;
    internal TradeClaim Copy() => (TradeClaim)MemberwiseClone();
}

/// <summary>按材料工坊已有的工序开单。工坊只决定谁在何处为何人工作，按哪一件货付多少钱。</summary>
internal sealed partial class TradePractice(string facility, string first, string finish, int rate, int minimum, MaterialStructure need,
    PracticeArt.Hand cue) : ArtPractice
{
    /// <summary>三门共用取单、验收与传印。每一门声明两道原工序、工价、成数、用途与画法。</summary>
    internal static readonly TradePractice Metal = new(Cultiway.Const.SectConst.Foundry, "Ingot", "Tempered", 6, 80, MaterialStructure.Mineral, PracticeArt.Hammer);
    internal static readonly TradePractice Pulp = new(Cultiway.Const.SectConst.Foundry, "Thread", "Paper", 4, 78, MaterialStructure.Writable, PracticeArt.Pulp);
    internal static readonly TradePractice Sap = new(Cultiway.Const.SectConst.Still, "Extract", "Refined", 5, 65, MaterialStructure.None, PracticeArt.Dew);
    /// <summary>固定工位只认用途，价目和验货沿用这门手艺本身。</summary>
    internal string Facility => facility;
    internal int Quote(TradeHouse house, int recent = int.MaxValue) => Price(rate, Math.Min(recent, house?.Delivered ?? 0));
    internal override ActorTrait Consent => ActorTraits.KeepShop;

    /// <summary>换界撤回当地凭据，已验收的钱和已交出的半成品不倒转。</summary>
    internal static void Leave(ActorExtend actor, double delta)
    {
        if (!actor.HasComponent<CultivationPracticeState>()) return;
        ref var state = ref actor.GetComponent<CultivationPracticeState>();
        state.Claim = null;
        if (state.Arts == null) return;
        foreach (var page in state.Arts.Values)
            if (page.House is { Ticket: not null } house) Close(page, house, null, "Away");
    }

    /// <summary>实绩提高议价，每三单多一金，最多加三金。只认已交清的客单。</summary>
    internal static int Price(int rate, int delivered) => rate + Math.Min(3, delivered / 3);
    /// <summary>首款向下取整，尾款按已实收抵扣。</summary>
    internal static int Instalment(int price, int paid, bool last) => last ? price - paid : price / 3;

    /// <summary>验成数与工序要求，验收与试算共用。</summary>
    internal static bool Enough(int units, int minimum, float impurity) => units >= minimum && impurity <= .35f;

    /// <summary>取实际库存中有明确来源的一批。已有成品不再囤积。</summary>
    internal Entity Stock(ActorExtend owner)
    {
        Entity choice = default;
        foreach (var piece in owner.GetItems())
        {
            if (!piece.TryGetComponent(out MaterialLot lot)) continue;
            if (lot.Form == finish) return default;
            if (!choice.IsNull || string.IsNullOrEmpty(lot.Batch) || lot.Form != "Whole" || lot.Units < 95) continue;
            if (MaterialWorkshop.Options(piece).Any(c => c.Form == first)) choice = piece;
        }
        return choice;
    }

    /// <summary>不替未在场者接活，不重复承接一份主材。</summary>
    internal static TradeClaim Claim(ActorExtend person) =>
        person != null && person.TryGetComponent(out CultivationPracticeState state) ? state.Claim : null;

    internal bool Wants(ActorExtend client, long space, double day, int price) =>
        client.Base.hasTrait(ActorTraits.Commission.id) && !client.Base.isFighting() && client.Base.money >= price &&
        (Claim(client) is not { } ticket || ticket.Space != space || day >= ticket.Until) && !Stock(client).IsNull;

    /// <summary>客人当面等候一小段，遇战斗、受控、已有长动作或在洞天中不改原安排。</summary>
    private static void WaitAtCounter(Actor customer, long space)
    {
        if (space != 0 || customer == null || customer.isFighting() || ControllableUnit.isControllingUnit(customer)) return;
        float wait = Math.Min(3f, 24 * WorldCalendar.DaySeconds);
        if (customer.timer_action < wait) customer.makeWait(wait);
    }

    /// <summary>先检验已有约单，空闲才找附近主顾，无客时允许为自己加工一批。</summary>
    internal bool Work(ActorExtend worker, ArtStudy page, int rank, bool commit)
    {
        if (Organizations.Registry.Current.OnShift(worker)) return false;
        if (!OpportunityWorld.Station(worker.Base, out var land, out int at)) return false;
        double day = WorldCalendar.DayAt(land.Time);
        if (page.House is { Ticket: not null } active)
            return Continue(worker, page, active, land, at, day, rank, commit);
        int price = Quote(page.House);
        var customer = WayInsight.Near(worker, p => !p.Base.hasTrait(ActorTraits.DepositOrder.id) && Wants(p, land.Id, day, price));
        if (customer == null && Claim(worker) is { } other && other.Space == land.Id && day < other.Until) return false;
        var item = Stock(customer ?? worker);
        if (item.IsNull) return false;
        // 第一次挂匾与耗尽炉火后重开都要本人出气。无人下单且无自用需要时不消耗。
        int cost = page.House is { Fire: > 0 } ? 0 : 6;
        if (worker.GetCultisys<Xian>().wakan < cost) return false;
        if (!commit) return true;
        if (cost > 0 && !WakanResourceService.TrySpend(worker, cost)) return false;
        var shop = page.House ??= new() { Founder = worker.Base.id, Generation = 1 };
        if (cost > 0) shop.Fire = 6;
        page.Paid += cost;
        Book(page, shop, customer ?? worker, item, land.Id, at, day, customer == null ? 0 : price);
        if (page.Begun == 1) ActorChronicle.Add(worker.Base, "TradeOpen", shop.ClientName, rank: shop.Quote);
        WaitAtCounter(customer?.Base, land.Id);
        ResultArt.Show(PracticeArt.Contract, worker.Base, customer?.Base);
        return true;
    }

    /// <summary>行坊与驻地共用同一份批号、交期和凭据。原料不离出料人。</summary>
    internal static void Book(ArtStudy page, TradeHouse shop, ActorExtend client, Entity item, long space, int at, double day, int quote)
    {
        shop.Ticket = Guid.NewGuid().ToString("N");
        shop.Client = client.Base.id;
        shop.ClientName = client.Base.getName();
        shop.Space = space;
        shop.Site = at;
        shop.Until = day + 180;
        var lot = item.GetComponent<MaterialLot>();
        shop.Batch = shop.Original = lot.Batch;
        shop.Units = lot.Units;
        shop.Step = shop.Paid = shop.Loss = 0;
        shop.Front=shop.Inspected=0;
        shop.Certified=shop.Locked=false;
        shop.Quote = quote;
        shop.Status = "Booked";
        client.GetOrAddComponent<CultivationPracticeState>().Claim = new()
        { Ticket = shop.Ticket, Space = shop.Space, Until = shop.Until };
        page.Begun++;
        page.Next = page.Days + 4;
    }

    /// <summary>每步重读同一客人、工位、批号、原料、工钱与交期，条件不齐时允许等到交期。</summary>
    private bool Continue(ActorExtend worker, ArtStudy page, TradeHouse shop, Land land, int at, double day, int rank, bool commit)
    {
        bool own = worker.Base.id == shop.Client;
        var client = own ? worker : WayInsight.Near(worker, p => p.Base.id == shop.Client);
        bool stopped = shop.Space != land.Id || day >= shop.Until;
        if (!stopped && (client == null || client.Base.isFighting() ||
            (land.Center(at) - land.Center(shop.Site)).sqrMagnitude > 16)) return false;
        return Process(worker, client, page, shop, stopped, rank, commit, null);
    }

    /// <summary>每道工序只处理原批。终验时有公共工位才从尾款中分出一金，核收后一次入账。</summary>
    internal bool Process(ActorExtend worker, ActorExtend client, ArtStudy page, TradeHouse shop,
        bool stopped, int rank, bool commit, Action<int> collect, ActorExtend bearer = null, WorkDeposit deposit = null)
    {
        bool own = worker.Base.id == shop.Client;
        bool revoked = Claim(client)?.Ticket != shop.Ticket || !own && !client.Base.hasTrait(ActorTraits.Commission.id);
        // 出料人保有委托权，现场持件人出示原物并垫付本段工钱。
        bearer ??= client;
        var item = stopped || revoked ? default : bearer.GetItems().FirstOrDefault(x =>
            x.TryGetComponent(out MaterialLot lot) && lot.Batch == shop.Batch);
        if (item.IsNull)
        {
            if (commit)
            {
                Close(page, shop, client, stopped ? "Late" : revoked ? "Away" : "Lost");
                ResultArt.Show(cue.Lost, worker.Base);
            }
            return true;
        }
        if(shop.Certified && item.GetComponent<MaterialLot>() is var goods &&
            (goods.Units!=shop.Units || goods.Impurity>shop.Grade+.00001f))
        {
            if(commit)Close(page,shop,client,"Rejected");
            return true;
        }
        bool last = shop.Step == 1;
        string form = last ? finish : first;
        int due = Instalment(shop.Quote, shop.Paid, last);
        int coins = due - (last ? shop.Front : 0);
        int share = last && collect != null && due > 0 ? 1 : 0;
        if ((deposit?.Balance ?? bearer.Base.money) < coins || coins<0 || worker.Base.money > 99999 - (coins - share)) return false;
        var cut = MaterialWorkshop.Permitted(item,shop.Ticket).FirstOrDefault(op => op.Form == form);
        if (cut.Shape == null || worker.GetCultisys<Xian>().wakan < 3) return false;
        if (!commit) return true;
        using var payment = WakanResourceService.BeginAbility(worker, 3);
        if (payment == null || !MaterialWorkshop.ProcessOrder(worker.Base, bearer, item, form, out var product,shop.Ticket)) return false;
        payment.Commit();
        page.Paid += 3;
        shop.Fire--;
        shop.Step++;
        var made = product.GetComponent<MaterialLot>();
        bool accepted = made.Parent == shop.Batch && made.Form == form && made.Units == cut.Main &&
            made.Units + made.Loss == shop.Units && Enough(made.Units, minimum, made.Impurity) && (!last || made.Supports(need));
        shop.Batch = made.Batch;
        shop.Units = made.Units;
        shop.Loss += made.Loss;
        if (!accepted)
        {
            Close(page, shop, client, "Rejected");
            ResultArt.Show(cue.Lost, worker.Base);
            return true;
        }
        // 材料工坊已将原件替换为实际成品。验收一段当场结一段，未做部分不提前收钱。
        if (due > 0)
        {
            if (deposit == null) bearer.Base.spendMoney(coins);
            else deposit.Balance -= coins;
            worker.Base.addMoney(coins - share);
            if(last)shop.Front=0;
            if (share > 0) collect(share);
            shop.Paid += due;
            shop.Revenue += due;
            page.Benefit += due - share;
        }
        page.Reviewed++;
        ResultArt.Show(last ? cue : cue.Study, worker.Base);
        if (!last)
        {
            if(shop.Certified)shop.Grade=made.Impurity;
            if(shop.Locked)Stamp(product,shop);
            shop.Status = "Half";
            if (!own) WaitAtCounter(client.Base, shop.Space);
            page.Next = page.Days + Math.Max(3, (9 - rank) / Workload.Proficiency(worker.Base, finish));
            return true;
        }
        if (!own)
        {
            shop.Delivered++;
            page.Effective++;
            if (page.Effective == 1 || shop.Master > 0 && shop.Generation > 1 && shop.Delivered == shop.AtTransfer + 1)
                ActorChronicle.Add(worker.Base, "TradeDone", shop.ClientName, rank: shop.Paid, person: client.Base);
            ResultArt.Show(PracticeArt.Receipt, worker.Base, bearer.Base);
        }
        Workload.Complete(worker.Base, finish);
        page.Completed++;
        page.Last = shop.Paid;
        Close(page, shop, client, "Done");
        return true;
    }

    /// <summary>只撤本单，不碰后来委托别人的新批次。</summary>
    internal static void Close(ArtStudy page, TradeHouse house, ActorExtend client, string reason)
    {
        if (client != null && Claim(client)?.Ticket == house.Ticket)
            client.GetComponent<CultivationPracticeState>().Claim = null;
        house.Ticket = null;
        house.Status = reason;
        page.Next = page.Days + 9;
        if (reason != "Done") page.Missed++;
    }

    /// <summary>空坊才能传印。接手人先独立做成一单，才能把原字号再传下去。</summary>
    internal override bool Entrust(ActorExtend owner, ArtCourse course, bool commit)
    {
        var page = ArtCourse.Read(owner, course.Key);
        if (page?.House is not { Ticket: null } shop || shop.Delivered <= shop.AtTransfer) return false;
        var pupil = Successor(owner, course, p => ArtCourse.Read(p, course.Key) is { House: null });
        if (pupil == null) return false;
        if (!commit) return true;
        shop.Generation++;
        shop.AtTransfer = shop.Delivered;
        shop.Master = owner.Base.id;
        shop.Status = "Inherited";
        ArtCourse.Read(pupil, course.Key).House = shop;
        page.House = null;
        ActorChronicle.Add(pupil.Base, "TradeHeir", owner.Base.getName(), rank: shop.Generation, person: owner.Base);
        ResultArt.Show(course.Gesture.Handover, pupil.Base, owner.Base);
        return true;
    }

    /// <summary>人物志只读已确认的牌号、原约、批次与收支。</summary>
    internal override string Describe(ActorExtend owner, string key)
    {
        var note = ArtCourse.Read(owner,key);
        string skill = note?.Craft is { } art ? (art.Seal == 0 ? "学艺" : art.Copied ? "旁学" :
            art.Seal == owner.Base.id ? "开派名匠" : "炉诀传人") +
            (art.Seal > 0 ? " · " + (key+".Secret").Localize() : "") + " · 回验" + art.Proven + "件 · " : "";
        if (note?.House is not { } shop) return skill + "Cultiway.Trade.Idle".Localize();
        string stage = shop.Ticket != null && PracticeShares.Today(owner) >= shop.Until ? "Late" : shop.Status;
        return skill + string.Format("Cultiway.Trade.Account".Localize(), (key + ".House").Localize(), shop.Generation,
            ("Cultiway.Trade." + stage).Localize(), shop.ClientName, shop.Paid, shop.Quote, shop.Revenue, shop.Fire, shop.Units)+shop.Describe();
    }
}
