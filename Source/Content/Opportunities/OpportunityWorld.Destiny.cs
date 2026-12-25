using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

/// <summary>天命只登记当前受到真实来源支持的少数永久身份，降层无须迁移第二份组件。</summary>
internal sealed partial class OpportunityWorld
{
    internal sealed class Destiny
    {
        public string Source;
        public long Site, Since, Until;
        public int Element;
        public double Credit;
        /// <summary>最近得到支持的真实方向、已交付的贡献和开始成人期限的月份。</summary>
        public FortuneUse Direction;
        public int Service;
        public long Maturity, LastHelp = -1;
    }

    public Dictionary<long, Destiny> Chosen = new();

    /// <summary>地域和活跃聚落共同限制席位。大名册只提高容量，不会立即创建人物。</summary>
    private static int PatronLimit => Math.Clamp(16 + FortuneWorld.Current.Country.Count +
        3 * FortuneWorld.Current.Cities.Count + (int)Math.Sqrt(Math.Max(0, Autonomy.PopulationRegister.CensusTotal)) / 8, 24, 1536);

    /// <summary>根据当前真实短缺为一次交付估值。输入不含任何人物对象。</summary>
    internal static int Demand(Epoch age, FortuneUse work) => work switch
    {
        FortuneUse.Discovery when (age & (Epoch.Fracture | Epoch.Famine)) != 0 => 3,
        FortuneUse.Craft when (age & (Epoch.Famine | Epoch.Decline | Epoch.Civil)) != 0 => 3,
        FortuneUse.Study when (age & (Epoch.Schools | Epoch.Renewal)) != 0 => 3,
        FortuneUse.Growth when (age & Epoch.Beasts) != 0 => 3,
        FortuneUse.Breakthrough when (age & Epoch.Golden) != 0 => 3,
        _ => 1
    };

    /// <summary>只在同世界同步交付期间暂存永久编号。最外层结束后按实际交付顺序处理。</summary>
    private readonly List<(long Id, FortuneUse Work)> contributions = new();
    private int awarding;

    private readonly struct AwardScope(OpportunityWorld world) : IDisposable
    {
        public void Dispose()
        {
            if (--world.awarding > 0) return;
            try
            {
                if (!ReferenceEquals(world, Current)) return;
                foreach (var (id, work) in world.contributions)
                {
                    var actor = World.world.units.get(id);
                    if (actor?.data?.id == id && actor.isAlive()) world.Contribute(actor.GetExtend(), work);
                }
            }
            finally { world.contributions.Clear(); }
        }
    }

    private AwardScope AfterAward()
    {
        awarding++;
        return new AwardScope(this);
    }

    /// <summary>已履行的交付或传授才会回流。按身份每月最多一次，同月不能反复捐出取回。</summary>
    internal void Contribute(ActorExtend person, FortuneUse work)
    {
        var actor = person?.Base;
        if (actor?.current_tile == null || !actor.isAlive() || !actor.isAdult() ||
            ModClass.I.SubWorldManager.IsAway(actor)) return;
        if (awarding > 0)
        {
            contributions.Add((actor.id, work));
            return;
        }
        var world = FortuneWorld.Current;
        long month = world.Month;
        actor.data.get("Cultiway.ServiceMonth", out long prior, -1L);
        if (prior == month) return;
        actor.data.set("Cultiway.ServiceMonth", month);
        actor.data.get("Cultiway.Service", out int previous, 0);
        int value = Demand(Evolution.Age, work);
        int service = Math.Min(60, Math.Max(0, previous - (int)Math.Min(60, Math.Max(0, month - prior) / 120)) + value);
        actor.data.set("Cultiway.Service", service);
        Testing.SimulationLab.Active?.Session.Add("omen.contribution." + work);
        Record(person, false, value);
        Fortune.Repay(person, .25 * value);
        if (!Chosen.TryGetValue(actor.id, out var fate))
        {
            // 长期贡献者仍须当地有需求、有资助方。与个人命数共同决定受邀机会。
            if (service < 3 || Chosen.Count >= PatronLimit || world.Heaven.Stock.Value < 1 ||
                world.Land(actor.current_tile)?.Full is not >= .1 ||
                !Regions.TryGetValue(Cell(actor.current_tile), out var tide)) return;
            double fit = 1 + Math.Min(.5, tide.Peak / 24) + (Element(person) == tide.Element ? .25 : 0);
            if (!Fortune.Chance(person, FortuneUse.Discovery, Math.Min(.65, service * .055 * value * fit)) ||
                !Sponsor(actor.id, actor.current_tile, Element(person), actor.getName())) return;
            fate = Chosen[actor.id];
            ActorChronicle.Add(actor, "Mandate", actor.getName());
        }
        else if (Demand(Evolution.Age, fate.Direction) <= value || fate.Direction == work)
            Sustain(person, false);
        fate.LastHelp = month;
        fate.Service += value;
        if (value >= Demand(Evolution.Age, fate.Direction)) fate.Direction = work;
        Testing.SimulationLab.Active?.Session.Add("omen.service." + work);
    }

    /// <summary>主图出资时就锁定额度。跨界只能使用带走的这一份，不能向两界重复请领。</summary>
    internal bool Sponsor(long person, WorldTile ground, int element, string source, long site = 0)
    {
        if (person <= 0 || Chosen.Count >= PatronLimit || Chosen.ContainsKey(person) || ground == null) return false;
        var f = FortuneWorld.Current;
        var land = f.Land(ground);
        if (land == null || land.Full < .1 || f.Heaven.Stock.Value < 1) return false;
        double credit = land.Stock.Take(Math.Min(6, land.Stock.Value * .15)) + f.Heaven.Stock.Take(6);
        Chosen.Add(person, new Destiny
        {
            Source = source,
            Direction = site > 0 ? FortuneUse.Study : FortuneUse.Breakthrough,
            Element = element,
            Site = site,
            Credit = credit,
            Since = f.Month,
            Until = f.Month + 120
        });
        Testing.SimulationLab.Active?.Session.Add("omen.mandate");
        return true;
    }

    /// <summary>进阶和传道可以延续未散尽的天命。每次续期都要有新的实际供给。</summary>
    internal void Sustain(ActorExtend person, bool advance)
    {
        var f = FortuneWorld.Current;
        var actor = person.Base;
        if (ModClass.I.SubWorldManager?.IsAway(actor) == true) return;
        if (Chosen.TryGetValue(actor.id, out var fate))
        {
            if (fate.Until <= f.Month || fate.Credit <= 0 || fate.Until >= f.Month + 180) return;
            double extra = f.Land(actor.current_tile)?.Stock.Take(Math.Min(2, Math.Max(0, 18 - fate.Credit))) ?? 0;
            fate.Credit += extra;
            if (extra > 0) fate.Until = Math.Min(f.Month + 180, fate.Until + 12);
            return;
        }
        if (!advance || actor.current_tile == null || !Regions.TryGetValue(Cell(actor.current_tile), out var tide) ||
            tide.Peak < 6 || tide.Loss == tide.Peak || tide.Element != Element(person)) return;
        if (Sponsor(actor.id, actor.current_tile, tide.Element, actor.getName()))
            ActorChronicle.Add(actor, "Mandate", actor.getName());
    }

    internal void Release(ActorExtend actor)
    {
        BeforeLoot(actor.Base);
        ReleaseMandate(actor);
    }

    /// <summary>原版致死时先移交战利品再调用死亡逻辑，两处都只取仍在原持有人身上的物件。</summary>
    internal void BeforeLoot(Actor person)
    {
        if (person?.data == null) return;
        if (sides.TryGetValue(person.id,out var side) && Sites.TryGetValue(side.Site,out var site) && site.Lot > 0)
            Spill(site,person.GetExtend());
    }

    private void ReleaseMandate(ActorExtend actor)
    {
        if (!Chosen.Remove(actor.Base.id, out var fate)) return;
        if (fate.Credit <= 0) return;
        var successor = actor.GetApprentices().Where(p => p.Base != null && p.Base.isAlive() &&
            p.Base.id != actor.Base.id && !Chosen.ContainsKey(p.Base.id) && Element(p) == fate.Element)
            .OrderByDescending(p => p.GetMainCultibookMastery()).ThenBy(p => p.Base.id).FirstOrDefault();
        if (successor == null || fate.Until <= FortuneWorld.Current.Month)
        {
            FortuneWorld.Current.Heaven.Stock.RefillAndMeasure(fate.Credit * .5);
            return;
        }
        fate.Credit *= .6;
        fate.Service = 0;
        fate.Maturity = 0;
        Testing.SimulationLab.Active?.Session.Add("omen.inherited");
        Chosen.Add(successor.Base.id, fate);
        ActorChronicle.Add(successor.Base, "Mandate", fate.Source, person: actor.Base);
    }

    /// <summary>当地有大势时，从出生段取确切编号。其他人不展开，不增加活动名额。</summary>
    internal long Newborn(WorldTile home, long first, long end, long species, long month, int adult)
    {
        if (home == null || first >= end || !Regions.TryGetValue(Cell(home), out var region) || region.Peak < 3 ||
            region.Peak == region.Loss || Chosen.Count >= PatronLimit) return 0;
        int period = (int)Math.Max(64, 2048 / (1 + region.Peak));
        var sample = new Core.ActorAI.FortuneMembers(period, species, month, 73,
            World.world.map_stats.life_dna, Math.Min(.75, region.Peak * .03));
        long selected = first + sample.Offset(first);
        if (selected >= end || !Sponsor(selected, home, region.Element, null)) return 0;
        var fate = Chosen[selected];
        fate.Maturity = fate.Since + 12L * Math.Clamp(adult, 1, 100);
        fate.Until = fate.Maturity + 120;
        fate.Direction = FortuneUse.Study;
        Testing.SimulationLab.Active?.Session.Add("omen.born");
        return selected;
    }

    /// <summary>没有活动身体的真死也要清账，只归还余量，不寻找虚假的继承人。</summary>
    internal void RetireSupport(long person)
    {
        if (Chosen.Remove(person, out var support))
            FortuneWorld.Current.Heaven.Stock.RefillAndMeasure(support.Credit * .5);
    }

    private void Expire(FortuneWorld world)
    {
        foreach (var fate in Chosen.Values)
            if (world.Month > Math.Max(fate.Maturity, Math.Max(fate.LastHelp, fate.Since)) + 24 &&
                Demand(Evolution.Age, fate.Direction) == 1)
                fate.Credit = Math.Max(0, fate.Credit - .04);
        foreach (var pair in Chosen.Where(p => p.Value.Credit <= 0 || p.Value.Until <= world.Month).ToArray())
        {
            world.Heaven.Stock.RefillAndMeasure(pair.Value.Credit * .5);
            Chosen.Remove(pair.Key);
        }
    }
}
