using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    /// <summary>凭已发生的贡献应选。跨月只存永久身份、原地和事实，不把活动人物引用写入存档。</summary>
    internal sealed class Nomination
    {
        public int Cell, Service;
        public long Month;
        public FortuneUse Work;
    }

    public Dictionary<long, Nomination> Nominees = new();
    public long LastPatronReview = -1;

    /// <summary>地区候选在提交时才核对本人和支持方。避免把活人、物件或组织暴露给工作线程。</summary>
    private void Nominate(ActorExtend person, FortuneUse work, int service)
    {
        if (service < 2) return;
        long id = person.Base.id;
        if (!Nominees.TryGetValue(id, out var offer))
        {
            if (Nominees.Count >= Math.Min(2048, PatronLimit * 4)) return;
            Nominees[id] = offer = new Nomination();
        }
        if (service >= offer.Service || offer.Month + 24 <= FortuneWorld.Current.Month) offer.Work = work;
        offer.Service = Math.Max(offer.Service, service);
        offer.Cell = Cell(person.Base.current_tile);
        offer.Month = FortuneWorld.Current.Month;
        Testing.SimulationLab.Active?.Session.Add("omen.nominated");
    }

    // 共享工作池只看这份值快照，每个位置恰好由一个线程计算。
    private readonly struct Candidate(long id, int cell, int merit, int need, double match, double bias)
    {
        internal readonly long Id = id;
        internal readonly int Cell = cell, Merit = merit, Need = need;
        internal readonly double Match = match, Bias = bias;
        internal FortuneBid Bid(long seed)
        {
            double talent = Qiyun.Potential(seed, Id) / 100d;
            double score = (1 + Math.Sqrt(Merit)) * (.75 + .25 * talent) * (1 + .4 * Match) * (1 + .2 * (Need - 1));
            return new FortuneBid(Id, score, Bias);
        }
    }

    /// <summary>每季按贡献所在地评一次。只在有新功绩时竞争一次，无钱或暂时离场则等到期。</summary>
    internal void ReviewSponsors(FortuneWorld world)
    {
        if (Nominees.Count == 0 || world.Month < LastPatronReview + 3 && LastPatronReview >= 0) return;
        LastPatronReview = world.Month;
        long seed = World.world.map_stats.life_dna;
        var inputs = new List<Candidate>(Nominees.Count);
        foreach (long id in Nominees.Keys.ToArray())
        {
            var entry = Nominees[id];
            if (Chosen.ContainsKey(id) || world.Month - entry.Month > 24)
            {
                Nominees.Remove(id);
                continue;
            }
            if (Chosen.Count >= PatronLimit || world.Heaven.Stock.Value < 1) continue;
            var actor = World.world.units.get(id);
            if (actor?.data?.id != id || !actor.isAlive() || !actor.isAdult() || actor.current_tile == null ||
                ModClass.I.SubWorldManager.IsAway(actor) || Cell(actor.current_tile) != entry.Cell ||
                !Regions.TryGetValue(entry.Cell, out var tide) || !actor.TryReadExtend(out var person) ||
                world.Land(actor.current_tile)?.Full is not >= .1) continue;
            double fit = tide.Affinity(Element(person)) * Qiyun.Aptitude(seed, id, (int)entry.Work);
            inputs.Add(new Candidate(id, entry.Cell, entry.Service, Demand(Evolution.Age, entry.Work),
                fit, new Fortune(person, FortuneUse.Discovery).Influence));
        }
        if (inputs.Count == 0) return;
        inputs.Sort((a,b) => a.Cell != b.Cell ? a.Cell.CompareTo(b.Cell) : a.Id.CompareTo(b.Id));
        var snapshot = inputs.ToArray();
        var bids = new FortuneBid[snapshot.Length];
        Core.ActorAI.PersonBatch.Compute(snapshot.Length, 64, snapshot.Length >= 256 ? Environment.ProcessorCount : 1,
            (first,end) => { for (int i=first;i<end;i++) bids[i]=snapshot[i].Bid(seed); });
        for (int start=0;start<snapshot.Length && Chosen.Count<PatronLimit;)
        {
            int end=start+1;
            while (end<snapshot.Length && snapshot[end].Cell==snapshot[start].Cell) end++;
            var race = FortuneBid.Rank(new ArraySegment<FortuneBid>(bids,start,end-start),seed,
                snapshot[start].Cell,world.Month,71);
            // 同一份贡献只参加本轮，下一次真实贡献可以重新进入。失败不扣资助方余额。
            var entry = Nominees[race.Selected];
            for (int j=start;j<end;j++) Nominees.Remove(snapshot[j].Id);
            start=end;
            var actor=World.world.units.get(race.Selected);
            if (actor?.current_tile == null || !actor.TryReadExtend(out var person) || !actor.isAlive() ||
                Cell(actor.current_tile)!=entry.Cell || world.Heaven.Stock.Value<1 ||
                world.Land(actor.current_tile)?.Full is not >= .1) continue;
            var tide=Regions[entry.Cell];
            double fit=tide.Affinity(Element(person));
            double chance=Math.Min(.6, .07*entry.Service*(.85+.3*fit)*Qiyun.Aptitude(seed,actor.id,(int)entry.Work));
            Testing.SimulationLab.Active?.Session.Add("omen.service.ready");
            var attempt = new Fortune(person, FortuneUse.Discovery);
            bool pass = attempt.Test(chance,out bool changed);
            bool granted = pass && Sponsor(actor.id,actor.current_tile,Element(person),actor.getName());
            attempt.Settle(changed && (!pass || granted) || granted && race.Selected != race.Neutral && attempt.Influence > 0);
            if (!granted) continue;
            var fate=Chosen[actor.id];
            fate.Direction=entry.Work;
            fate.Service=entry.Service;
            fate.LastHelp=world.Month;
            Testing.SimulationLab.Active?.Session.Add("omen.service."+entry.Work);
            ActorChronicle.Add(actor,"Mandate",actor.getName());
        }
    }
}
