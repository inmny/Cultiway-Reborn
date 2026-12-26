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
        /// <summary>真实晋级次数、开始受助后的累计支出。继承时重置个人记录。</summary>
        public int Advances;
        public double Invested;
        /// <summary>其中已兑现的吐纳资助。与随机偏转分账，同用本人的余额。</summary>
        public double TrainingSpent;
        /// <summary>授助方向与灵根契合度。破境所需的吐纳也属于本人的准备。</summary>
        internal float Affinity(ActorExtend actor, FortuneUse purpose)
        {
            bool aligned = purpose == Direction || purpose == FortuneUse.Practice && Direction == FortuneUse.Breakthrough;
            return (aligned ? 1f : .65f) * (OpportunityWorld.Element(actor) == Element ? 1f : .6f);
        }

        /// <summary>只有发生真实收益后才核销。</summary>
        internal double Pay(double cost, FortuneUse purpose)
        {
            double paid = Math.Clamp(cost, 0, Math.Max(0, Credit));
            Credit -= paid;
            Invested += paid;
            Core.Testing.ExperimentSession.Current?.Add("omen.invested." + purpose, paid);
            return paid;
        }

        /// <summary>有供给且实际在岗时，改善兑换效率。上限同时受实收、天数和现有余额约束。</summary>
        internal float Extra(ActorExtend owner, float intake, float maximum, float days)
        {
            float rate = Affinity(owner, FortuneUse.Practice);
            return Math.Min(intake * 1.5f * rate, maximum * Math.Min(days / 100f, (float)(Credit * .5)));
        }

        public long Maturity, LastHelp = -1;
    }

    public Dictionary<long, Destiny> Chosen = new();

    /// <summary>检查当前世界的在册权益。跨界后不再借用主图地脉或赞助。</summary>
    internal Destiny PracticeSupport(ActorExtend person)
    {
        Actor actor = person.Base;
        if (!Chosen.TryGetValue(actor.id, out var support) || support.Credit <= 0 ||
            support.Until <= FortuneWorld.Current.Month || !actor.isAlive() ||
            ModClass.I.SubWorldManager?.IsAway(actor) == true) return null;
        return support;
    }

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
        int service = Math.Min(60, Math.Max(0, previous - (int)Math.Min(60, Math.Max(0, month - prior) / 240)) + value);
        actor.data.set("Cultiway.Service", service);
        Testing.SimulationLab.Active?.Session.Add("omen.contribution." + work);
        Record(person, false, value);
        Fortune.Repay(person, .25 * value);
        if (!Chosen.TryGetValue(actor.id, out var fate))
        {
            Nominate(person, work, service);
            return;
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
        Nominees.Remove(person);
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
            if (fate.Until <= f.Month || fate.Credit <= 0) return;
            if (advance)
            {
                fate.Advances++;
                Testing.SimulationLab.Active?.Session.Add("omen.supportedAdvance");
            }
            if (fate.Until >= Math.Max(f.Month, fate.Maturity) + 180) return;
            double extra = f.Land(actor.current_tile)?.Stock.Take(Math.Min(2, Math.Max(0, 18 - fate.Credit))) ?? 0;
            fate.Credit += extra;
            if (extra > 0) fate.Until = Math.Min(Math.Max(f.Month, fate.Maturity) + 180, fate.Until + 12);
            return;
        }
        if (!advance || actor.current_tile == null || !Regions.TryGetValue(Cell(actor.current_tile), out var tide) ||
            tide.Loss == tide.Peak) return;
        if (tide.Peak * (.8 + .4 * tide.Affinity(Element(person))) < 6)
        {
            Nominate(person, FortuneUse.Breakthrough, 3);
            return;
        }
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
        Nominees.Remove(actor.Base.id);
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
        Nominees.Remove(successor.Base.id);
        fate.Advances = 0;
        fate.Invested = 0;
        fate.TrainingSpent = 0;
        fate.Service = 0;
        fate.Maturity = 0;
        Testing.SimulationLab.Active?.Session.Add("omen.inherited");
        Chosen.Add(successor.Base.id, fate);
        ActorChronicle.Add(successor.Base, "Mandate", fate.Source, person: actor.Base);
    }

    /// <summary>单个实体与批量名册沿用相同的取号方法。</summary>
    internal bool Newborn(WorldTile home, long id, long species, long month, int adult) =>
        Births(home, id, id + 1, species, month, adult).Any();

    /// <summary>在有席位和实际供给时沿永久编号前进。每次直接跳到下一位，批次边界不重置余数。</summary>
    internal IEnumerable<long> Births(WorldTile home, long first, long end, long species, long month, int adult)
    {
        if (first >= end || home == null) yield break;
        var stats = Testing.SimulationLab.Active?.Session;
        stats?.Add("omen.birth.pool", end - first);
        if (Chosen.Count >= PatronLimit || !Regions.TryGetValue(Cell(home), out var region)) yield break;
        double strength = Math.Max(region.Bloom, region.Wild) / (1 + region.Loss * .1);
        if (strength <= 0) yield break;
        int period = (int)Math.Max(64, 2048 / (1 + strength));
        var sample = new Core.ActorAI.FortuneMembers(period, species, month, 73,
            World.world.map_stats.life_dna, Math.Min(.75, strength * .03));
        stats?.Add("omen.birth.ready", end - first);
        for (long next = first; next < end;)
        {
            int skip = sample.Offset(next);
            if (skip >= end - next) yield break;
            long selected = next + skip;
            next = selected + 1;
            if (Chosen.ContainsKey(selected)) continue;
            if (!Sponsor(selected, home, region.Element, null)) yield break;
            var fate = Chosen[selected];
            fate.Maturity = fate.Since + 12L * Math.Clamp(adult, 1, 100);
            fate.Until = fate.Maturity + 120;
            fate.Direction = FortuneUse.Study;
            stats?.Add("omen.born");
            yield return selected;
        }
    }

    /// <summary>没有活动身体的真死也要清账，只归还余量，不寻找虚假的继承人。</summary>
    internal void RetireSupport(long person)
    {
        Nominees.Remove(person);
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
            Testing.SimulationLab.Active?.Session.Add("omen.expired");
            Chosen.Remove(pair.Key);
        }
    }
}
