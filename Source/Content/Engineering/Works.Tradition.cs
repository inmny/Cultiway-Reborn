using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Autonomy;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Crafting;
using Cultiway.Content.Knowledge;
using Cultiway.Core.Chronicles;
using Cultiway.Core;
using Cultiway.Core.Knowledge;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

internal sealed partial class Works
{
    /// <summary>术式只是索引。书、持有人、实物及其可用性都在当地重新核实。</summary>
    internal sealed class Tradition
    {
        public string Work, Branch;
        public long Book, Author, Last;
        public int Keepers, Trials, Losses, Returns, Samples;
        public long First, Proof;
        public int Clues;
        public bool Lost, Equipped, Running, Uncertain;
    }

    internal sealed class Batch
    {
        public long Owner;
        public string Source, Form, Work;
        public int Done;
    }

    public List<Tradition> Arts = new();
    public Batch Job;

    private static IEnumerable<BasicSpellDefinition> Plans(Actor a) =>
        InscribedDevices.Projectable(a.GetExtend()).Where(s => SpellPort.For(s).Independent)
            .Distinct().OrderBy(s => s.Cost).ThenBy(s => s.Id,StringComparer.Ordinal);

    private Tradition Record(string work)
    {
        var art = Arts.Find(a => a.Work == work);
        if (art == null && Arts.Count < 24) Arts.Add(art = new Tradition { Work = work });
        return art;
    }

    /// <summary>月度读数。没有完整清点的地区保留未知，不能仅凭少量样本宣判失传。</summary>
    internal void Census()
    {
        foreach (var a in Arts) { a.Keepers = 0; a.Book = 0; }
        var staff = Town.units.Take(64).Where(a => Mage(Town,a)).OrderBy(a=>a.id).ToArray();
        bool complete = Town.units.Count <= 64;
        foreach (var mage in staff)
        {
            int scanned = 0;
            foreach (var plan in Plans(mage))
            {
                if (++scanned > 24) { complete = false; break; }
                if (Record(plan.Id) is { } art) art.Keepers++;
            }
        }
        var shelves = Town.getBooks().Take(65).ToArray();
        foreach (long id in shelves.Take(64))
        {
            var book = World.world.books.get(id);
            foreach (var page in Volume.Contents(book))
            {
                if (page.Kind != Scholarship.Spell.Key || page.Skill.IsNull || !Scholarship.Valid(page) ||
                    LearnedSpellV4Abilities.PrepaidRecipe(page.Skill,true) is not { } plan ||
                    !SpellPort.For(plan).Independent || Record(plan.Id) is not { } art) continue;
                art.Book = id;
            }
        }
        bool stone = SettlementStock.Available(Town,"stone")>0;
        foreach (var art in Arts)
        {
            Inspect(art,stone);
            art.Uncertain = !complete || shelves.Length > 64;
            if (art.First > 0 && !art.Lost && art.Keepers == 0 && art.Book == 0 && !art.Uncertain)
            {
                art.Lost = true;
                art.Trials = 0;
                art.Proof = 0;
                Remember(art,"LostCraft");
                art.Losses++;
            }
        }
    }

    private void Inspect(Tradition art,bool stone)
    {
        art.Equipped = Base != null && Wear < 60 && art.Keepers > 0 &&
            stone && Store >= 3;
        art.Running = Base != null && Wear < 60 && Etching == art.Work && Store > 0;
    }

    private void Remember(Tradition art,string kind)
    {
        double now = World.world.getCurWorldTime();
        var tile = Town.getTile();
        var stamp = new HistoryStamp(now, WorldCalendar.Year(now), x:tile.x, y:tile.y);
        var subject = SpellV4Catalog.TryGet(art.Work,out var spell) ? spell.Label.Localize() : art.Work;
        var witnesses = new List<Witness> { new("city:"+Town.id,Town.name,"place"),
            new("spell:"+art.Work,subject,"work") };
        if (Hand!=null && kind!="LostCraft") witnesses.Add(WorldChronicle.ActorRef(Hand));
        WorldChronicle.Book.Append(new Fact(stamp,kind,witnesses.ToArray(),subject,major:true));
    }

    /// <summary>余下的铭刻可用于比对，不能凭索引授予术式。复现仍需有人学会原术、取料并完成两次校验。</summary>
    private void Inscribe()
    {
        var plan = Plans(Hand).Where(p=>p.Role is BasicSpellRole.Attack or BasicSpellRole.Control)
            .OrderByDescending(p=>p.Id == Etching).FirstOrDefault();
        if (plan == null || Record(plan.Id) is not { } art || Store < 3 ||
            !art.Lost && art.Trials >= 2 && Etching == plan.Id && art.Author == Hand.id) return;
        // 缺失的内容必须先从实际传人或书章学回。残存的同源铭刻只能少走一次测量。
        bool trace = art.Lost && art.Trials==0 && Base.isNormal() && Etching==plan.Id;
        if (!Send(trace ? 2 : 3,0,()=>SettlementStock.Withdraw(Town,"stone",1)==1)) return;
        if (trace) art.Clues++;
        if (art.Proof != Hand.id) art.Trials = 0;
        art.Proof = Hand.id;
        art.Author = Hand.id;
        art.Last = WorldCalendar.MonthIndex(World.world.getCurWorldTime());
        art.Trials++;
        if (art.Trials < 2) return;
        if (art.Lost)
        {
            art.Lost = false;
            art.Returns++;
            Remember(art,"RestoredCraft");
        }
        else if (art.First == 0)
        {
            art.First = Hand.id;
            Remember(art,"ProvenCraft");
        }
        Etching = plan.Id;
        Power = Hand.GetExtend().GetPowerLevel();
        Revision++;
    }

    private static bool CanProcess(MaterialLot lot) => lot.Form=="Whole" && lot.Rank<=4 && lot.Parent==null;

    /// <summary>选材取决于材料实际能做的工序。保存来源批号，中断期间不复制背包，交付时重查原件。</summary>
    private void Process()
    {
        var owner = Hand.GetExtend();
        if (Job != null && Job.Owner != Hand.id)
        {
            var maker = World.world.units.get(Job.Owner);
            if (Mage(Town,maker) && Plans(maker).Any(s=>s.Id==Job.Work) &&
                maker.GetExtend().GetItems().Any(i=>i.TryGetComponent(out MaterialLot lot) && lot.Batch==Job.Source)) return;
            Job = null;
        }
        var stock = owner.GetItems().Take(32).Where(MaterialWorkshop.Available)
            .Where(i=>i.HasComponent<MaterialLot>()).ToArray();
        if (Job == null)
        {
            if (stock.Length == 0) return;
            var plan = Plans(Hand).OrderByDescending(s=>s.Id==Etching).FirstOrDefault();
            if (plan == null) return;
            foreach (var item in stock)
            {
                // 自主开工只处理未加工且没有专属去向的普通原料。成品和边料由持有人决定下一道工序。
                ref var lot = ref item.GetComponent<MaterialLot>();
                if (!CanProcess(lot)) continue;
                var known = Arts.Find(a=>a.Work==plan.Id)?.Branch;
                var cut = MaterialWorkshop.Options(item).Where(step=>step.Main>0)
                    .OrderByDescending(step=>step.Form==known).FirstOrDefault();
                if (cut.Shape == null) continue;
                lot.Batch ??= Guid.NewGuid().ToString("N");
                Job = new Batch { Owner=Hand.id, Source=lot.Batch, Form=cut.Form, Work=plan.Id };
                break;
            }
        }
        if (Job == null) return;
        var input = stock.FirstOrDefault(i=>i.GetComponent<MaterialLot>().Batch==Job.Source);
        if (input.IsNull || !MaterialWorkshop.Options(input).Any(c=>c.Form==Job.Form) ||
            !Plans(Hand).Any(p=>p.Id==Job.Work)) { Job=null; return; }
        if (Job.Done < 2)
        {
            if (Send(4,0,()=>true)) Job.Done++;
            return;
        }
        if (!Send(4,0,()=>MaterialWorkshop.TryProcess(Hand,input,Job.Form,out _))) return;
        if (Record(Job.Work) is { } art)
        {
            if (art.Branch!=null && art.Branch!=Job.Form && art.Samples==1) Remember(art,"ChangedCraft");
            art.Samples++;
            art.Branch = Job.Form;
            art.Last = WorldCalendar.MonthIndex(World.world.getCurWorldTime());
        }
        Products++;
        Job = null;
    }
}
