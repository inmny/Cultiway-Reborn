using System;
using System.Linq;
using System.Collections.Generic;
using Cultiway.Content.Autonomy;
using Cultiway.Content.Components;
using Cultiway.Content.Crafting;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Core.ActorAI;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Organizations;

/// <summary>每处工位最多一件候验。核销后只留累计数与最近的炉印。</summary>
internal sealed class WorkshopRecord
{
    /// <summary>原批与原掌印。下一单之前先结清这一件。</summary>
    public string Batch, Imprint;
    public long Client, Maker;
    /// <summary>返潮日、复验期限、黑榜截止日。</summary>
    public double Due, Until, Banned;
    /// <summary>交货前混入的浊气；只在冷却后显现一次。</summary>
    public float Latent;
    /// <summary>原匠、亲传、遗作所在和迁往的驻地。</summary>
    public long Seal, Disciple, Refuge, Evacuee;
    /// <summary>门内最近八名实际持印人。旁学者不代宗门守谱。</summary>
    public List<long> Keepers;

    /// <summary>久未在本坊动手的持印人离开名册，自己的手记不受影响。</summary>
    /// <param name="person">持印人编号。</param>
    internal void Remember(long person)
    {
        Keepers ??= new();
        Keepers.Remove(person);
        if (Keepers.Count >= 8) Keepers.RemoveAt(0);
        Keepers.Add(person);
    }
    /// <summary>历代实绩与兴亡。</summary>
    public int Visits, Repairs, Paid, Missed, Copies, Recoveries, Moves, Restarts;
    public bool Flawed, Lost, Closed;
    /// <summary>旧档无此页。拒绝负数、无主批号和无期限的锁单。</summary>
    internal bool Valid => double.IsFinite(Due + Until + Banned) && Latent is >= 0 and <= 1 &&
        !(Keepers?.Count > 8) && Visits >= 0 && Repairs >= 0 && Paid >= 0 && (Batch == null || Client > 0 && Maker > 0 && Until >= Due);
}

internal sealed partial class Registry
{
    /// <summary>工位的浊气在冷却后析出。炉印越熟，能挡下的浊气越多。</summary>
    /// <param name="dirty">浊气量。</param>
    /// <param name="clean">清气量。</param>
    /// <param name="skill">已通过回验的件数。</param>
    internal static float Residue(float dirty, float clean, int skill) =>
        Math.Clamp(dirty / (1 + clean + dirty) * .6f - .04f * Math.Clamp(skill, 0, 3), 0, 1);

    /// <summary>验货和追责始终只认同批，转手、消耗、缺席均不猜测责任。</summary>
    /// <param name="actor">现场人物。</param>
    /// <param name="batch">原物批号。</param>
    private static Entity Piece(Actor actor, string batch) => actor.GetExtend().GetItems().FirstOrDefault(x =>
        x.TryGetComponent(out MaterialLot lot) && lot.Batch == batch);

    /// <summary>终验记下当时炉口的实际条件，不预支签收或回验。</summary>
    /// <param name="floor">本处产业工位。</param>
    /// <param name="bearer">当场持货人。</param>
    /// <param name="keeper">掌印工匠。</param>
    /// <param name="at">工坊门前的实际地块。</param>
    private static void MarkProduct(Industry floor, Actor bearer, Actor keeper, WorldTile at)
    {
        var record = floor.Record ??= new();
        var craft = ArtCourse.Read(keeper.GetExtend(), floor.Method)?.Craft;
        record.Latent = Residue(WorldWakanService.GetDirty(at), WorldWakanService.GetClean(at), craft?.Proven ?? 0);
        var item = Piece(bearer, floor.Account.House.Batch);
        if (!item.IsNull) item.GetComponent<MaterialLot>().MakerSeal = craft?.Seal ?? 0;
    }

    /// <summary>从当面签收起算。旧存档中已在返程的货物没有隐患记录。</summary>
    /// <param name="floor">本处产业工位。</param>
    /// <param name="today">主界日历日。</param>
    private static void BeginReview(Industry floor, double today)
    {
        var record = floor.Record ??= new();
        record.Client = floor.Account.House.Client;
        record.Maker = floor.Keeper;
        record.Batch = floor.Account.House.Batch;
        record.Flawed = false;
        record.Due = today + 6;
        record.Until = today + 96;
    }

    /// <summary>先查原件；受浊时由原匠当面耗气返工。逾期从先前入库的工钱赔一金。</summary>
    /// <param name="group">所属宗门。</param>
    /// <param name="site">所在驻地。</param>
    /// <param name="floor">本处产业工位。</param>
    /// <param name="record">本坊回验与师承账页。</param>
    /// <param name="today">主界日历日。</param>
    private bool Inspect(Association group, Lodge site, Industry floor, WorkshopRecord record, double today)
    {
        if (record.Batch == null) return true;
        if (today < record.Due) return false;
        var client = Person(record.Client);
        var maker = Person(record.Maker);
        if (client == null || Where(client) != 0)
        {
            if (today < record.Until) return false;
            record.Missed++;
            record.Batch = null;
            return true;
        }
        var item = Piece(client, record.Batch);
        if (item.IsNull || !MaterialWorkshop.Available(item))
        {
            if (!item.IsNull && today < record.Until) return false;
            record.Missed++;
            record.Batch = null;
            site.Last = "原件不在，回验无据";
            return true;
        }
        ref var lot = ref item.GetComponent<MaterialLot>();
        if (!record.Flawed)
        {
            bool sound = lot.Impurity <= .35f;
            lot.Impurity = Math.Min(1, lot.Impurity + record.Latent);
            record.Flawed = sound && lot.Impurity > .35f;
            if (record.Flawed) Log(group, null, site.Last = "冷炉浮浊，持原件请原匠返工");
        }
        if (record.Flawed)
        {
            if (today >= record.Until)
            {
                if (site.Gold > 0 && floor.Income > floor.Spent)
                {
                    site.Gold--; site.Paid++; floor.Spent++; record.Paid++;
                    Refund(client.id, 1);
                }
                record.Banned = today + 360;
                floor.History.Trust = Math.Max(0, floor.History.Trust - 4);
                floor.History.Broken++;
                record.Batch = null;
                Log(group, null, site.Last = "失信上黑榜，停单一年，历次赔付" + record.Paid + "金");
                return false;
            }
            if (!Free(client) || !Free(maker) || !maker.GetExtend().HasCultisys<Xian>() || !Contains(group, maker) || OnShift(maker.GetExtend()) ||
                !Peace(maker.kingdom, client.kingdom) || !Gather(maker, Foot(client), floor, 9, true) ||
                !WakanResourceService.TrySpend(maker.GetExtend(), 6)) return false;
            lot.Impurity = Math.Min(.35f, lot.Impurity * .25f);
            record.Repairs++;
            ResultArt.Show(PracticeArt.Rework, maker, client);
            Log(group, null, site.Last = maker.getName() + " 自费返工，原批去浊");
        }
        else if (lot.Impurity <= .35f && maker != null && Where(maker) == 0 && Contains(group, maker))
            Recognize(group, site, floor, record, maker, ref lot);
        record.Visits++;
        record.Batch = null;
        record.Flawed = false;
        record.Latent = 0;
        if (record.Visits == 1) Log(group, null, site.Last = client.getName() + " 持原件回验，印契已清");
        return true;
    }

    /// <summary>一门手艺只在本人实际做过的功课上留印。</summary>
    /// <param name="actor">现场人物。</param>
    /// <param name="method">工匠修习的功法编号。</param>
    private static CraftMemory Memory(Actor actor, string method)
    {
        if (actor == null || Where(actor) != 0 || ArtCourse.Read(actor.GetExtend(), method) is not { Days: >= 9 } note)
            return null;
        return note.Craft ??= new();
    }

    /// <summary>三件经回验的作品立派。共同验料的人得亲传，近身求道者可旁学，来历跟着本人走。</summary>
    /// <param name="group">所属宗门。</param>
    /// <param name="site">所在驻地。</param>
    /// <param name="floor">本处产业工位。</param>
    /// <param name="record">本坊回验与师承账页。</param>
    /// <param name="maker">原件终验人。</param>
    /// <param name="lot">本次验过的原件。</param>
    private static void Recognize(Association group, Lodge site, Industry floor, WorkshopRecord record, Actor maker, ref MaterialLot lot)
    {
        var hand = Memory(maker, floor.Method);
        if (hand == null) return;
        hand.Proven++;
        if (hand.Seal == 0 && hand.Proven >= 3)
        {
            hand.Seal = maker.id;
            Log(group, null, site.Last = maker.getName() + " 三作过关，自立「" + (floor.Method + ".Secret").Localize() + "」一脉");
        }
        if (hand.Seal == 0) return;
        if (record.Seal != hand.Seal) record.Keepers?.Clear();
        record.Seal = lot.MakerSeal = hand.Seal;
        record.Remember(maker.id);
        record.Imprint = lot.Form;
        record.Lost = false;
        var aide = Person(floor.Helper);
        if (aide != null && group.Members.ContainsKey(aide.id) && Memory(aide, floor.Method) is { Seal: 0 } pupil)
        {
            pupil.Seal = hand.Seal;
            pupil.Teacher = maker.id;
            pupil.Copied = hand.Copied;
            record.Disciple = aide.id;
            ResultArt.Show(PracticeArt.ByMethod(floor.Method)?.Handover, aide, maker);
            Log(group, null, aide.getName() + " 随炉得传，受印于" + maker.getName());
        }
        if (aide != null && Memory(aide, floor.Method)?.Seal == hand.Seal && group.Members.ContainsKey(aide.id))
            record.Remember(aide.id);
        var observer = WayInsight.Near(maker.GetExtend(), p => p.Base.id != maker.id && p.Base.id != floor.Helper &&
            p.Base.hasTrait(ActorTraits.Seeker.id) && CultivateMethods.Active(p)?.id == floor.Method &&
            ArtCourse.Read(p, floor.Method) is { Days: >= 9 } observed && !(observed.Craft?.Seal > 0));
        if (observer == null) return;
        var copy = Memory(observer.Base, floor.Method);
        if (copy == null || copy.Seal != 0) return;
        copy.Seal = hand.Seal;
        copy.Teacher = maker.id;
        copy.Copied = !maker.hasTrait(ActorTraits.Publisher.id);
        if (copy.Copied) record.Copies++;
        var art = PracticeArt.ByMethod(floor.Method);
        ResultArt.Show(copy.Copied ? art?.Copy : art?.Teach, observer.Base, maker);
        Log(group, null, observer.Base.getName() + (copy.Copied ? " 旁窥炉诀，只得半法" : " 听公开讲诀，学得真传"));
    }

    /// <summary>门内无人再会时失传。有门人带回曾经签收的炉印原件才可重参。</summary>
    /// <param name="group">所属宗门。</param>
    /// <param name="site">所在驻地。</param>
    /// <param name="floor">本处产业工位。</param>
    /// <param name="keeper">掌印工匠。</param>
    private static void Recall(Association group, Lodge site, Industry floor, Actor keeper)
    {
        if (floor.Record is not { Seal: > 0 } record) return;
        var student = Memory(keeper, floor.Method);
        if (student == null) return;
        if (student.Seal == record.Seal)
        {
            if (record.Lost) Log(group, null, site.Last = keeper.getName() + " 携旧诀归门");
            record.Lost = false;
            return;
        }
        if (student.Seal != 0) return;
        bool Knows(long id) => group.Members.ContainsKey(id) && (PopulationRegister.InDirectory(id) ||
            Person(id) is { } actor && ArtCourse.Read(actor.GetExtend(), floor.Method)?.Craft?.Seal == record.Seal);
        if (record.Keepers?.Any(Knows) == true) return;
        if (!record.Lost)
        {
            record.Lost = true;
            floor.History.Trust /= 2;
            Log(group, null, site.Last = "守印人散尽，旧诀失传");
        }
        bool Holds(ActorExtend p) => p.GetItems().Any(e => MaterialWorkshop.Available(e) &&
            e.TryGetComponent(out MaterialLot v) && v.MakerSeal == record.Seal && v.Impurity <= .35f && v.Form == record.Imprint);
        if (!Holds(keeper.GetExtend()) && WayInsight.Near(keeper.GetExtend(), Holds) == null) return;
        if (!WakanResourceService.TrySpend(keeper.GetExtend(), 9)) return;
        student.Seal = record.Seal;
        student.Teacher = record.Seal;
        record.Disciple = keeper.id;
        record.Remember(keeper.id);
        record.Recoveries++;
        record.Lost = false;
        ResultArt.Show(PracticeArt.ByMethod(floor.Method)?.Proven, keeper);
        Log(group, null, site.Last = keeper.getName() + " 据旧作逆参，断脉重续");
    }

    /// <summary>断供、失城或毁坊时只转移掌印人。须在同岛的本门会馆实地落脚，不搬库存和账目。</summary>
    /// <param name="g">所属宗门。</param>
    /// <param name="source">原驻地。</param>
    /// <param name="floor">本处产业工位。</param>
    /// <param name="record">本坊回验与师承账页。</param>
    private bool Evacuate(Association g, Lodge source, Industry floor, WorkshopRecord record)
    {
        var master = Person(floor.Keeper);
        if (source != g.Home || record.Refuge > 0 || !Contains(g, master) || !Free(master) ||
            !g.Members.TryGetValue(master.id, out var member) || OnShift(master.GetExtend())) return false;
        foreach (var target in g.Sites)
        {
            if (target == source || target.Space != 0 || !Accessible(g, target) || Hall(target) is not { } hall ||
                Town(target.City)?.isInDanger() != false || !Peace(master.kingdom, Town(target.City)?.kingdom) ||
                target.Shops?.Any(x => x.Facility != floor.Facility || x.Busy) == true) continue;
            var gate = World.world.GetTile(hall.current_tile.x, hall.current_tile.y - 1);
            if (gate == null || !gate.main_type.ground || gate.Type.block || !gate.isSameIsland(Foot(master))) continue;
            if (!Gather(master, gate, floor, 9, true)) return false;
            if (Foot(master)?.zone?.city?.id != target.City) continue;
            member.Site = target.Id;
            record.Refuge = target.Id;
            record.Evacuee = master.id;
            record.Moves++;
            var local = target.Shops?.Find(x => x.Facility == floor.Facility);
            if (local == null)
            {
                local = new Industry
                {
                    Facility = floor.Facility,
                    Parent = source.Id,
                    Instructor = master.id,
                    Keeper = master.id,
                    Building = hall.id,
                    Method = floor.Method
                };
                (target.Shops ??= new()).Add(local);
                AgeShop(g, local, WorldCalendar.Today);
            }
            local.Record ??= new();
            local.Record.Closed = true;
            g.Revision++;
            Log(g, null, target.Last = master.getName() + " 携诀避兵，投奔" + target.Name + "，只身不携库金");
            return true;
        }
        return false;
    }

    /// <summary>先清旧责，再决定迁坊或重新开市。按原驻地的低频轮次处理。</summary>
    /// <param name="g">所属宗门。</param>
    /// <param name="site">所在驻地。</param>
    /// <param name="floor">本处产业工位。</param>
    /// <param name="building">当前可用的工坊。</param>
    /// <param name="today">主界日历日。</param>
    private bool ReviewIndustry(Association g, Lodge site, Industry floor, Building building, double today)
    {
        var town = Town(site.City);
        if (floor.Record is not { } record) return town?.isInDanger() != true;
        bool ready = Inspect(g, site, floor, record, today);
        bool cut = floor.CustomerTown > 0 && Town(floor.CustomerTown) is { } customer &&
            town?.kingdom != null && !Peace(town.kingdom, customer.kingdom);
        bool travelling = record.Refuge == 0 && g.Sites.Count > 1 && MainWorldActorTasks.Instance.Owns(Person(floor.Keeper));
        if (building == null || !Accessible(g, site) || town?.isInDanger() == true || cut && (!record.Closed || travelling))
        {
            if (!record.Closed)
            {
                record.Closed = true;
                if (floor.Account.House != null) floor.Account.House.Fire = 0;
                Log(g, null, site.Last = "旧路断供，熄火护印");
            }
            Evacuate(g, site, floor, record);
            return false;
        }
        // 仅断掉远方货源时，允许下一轮改接本地订单。
        return ready && today >= record.Banned;
    }
}
