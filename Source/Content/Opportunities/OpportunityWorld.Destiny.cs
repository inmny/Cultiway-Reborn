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
    }

    public Dictionary<long, Destiny> Chosen = new();

    /// <summary>主图出资时就锁定额度。跨界只能使用带走的这一份，不能向两界重复请领。</summary>
    internal bool Sponsor(long person, WorldTile ground, int element, string source, long site = 0)
    {
        if (person <= 0 || Chosen.Count >= 128 || Chosen.ContainsKey(person) || ground == null) return false;
        var f = FortuneWorld.Current;
        var land = f.Land(ground);
        if (land == null || land.Full < .1 || f.Heaven.Stock.Value < 1) return false;
        double credit = land.Stock.Take(Math.Min(6, land.Stock.Value * .15)) + f.Heaven.Stock.Take(6);
        Chosen.Add(person, new Destiny
        {
            Source = source,
            Element = element,
            Site = site,
            Credit = credit,
            Since = f.Month,
            Until = f.Month + 120
        });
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
            if (fate.Until >= f.Month + 180) return;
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
        Chosen.Add(successor.Base.id, fate);
        ActorChronicle.Add(successor.Base, "Mandate", fate.Source, person: actor.Base);
    }

    /// <summary>当地有大势时，从出生段取确切编号。其他人不展开，不增加活动名额。</summary>
    internal void Newborn(WorldTile home, long first, long end, long species, long month)
    {
        if (home == null || first >= end || !Regions.TryGetValue(Cell(home), out var region) || region.Peak < 9 ||
            region.Peak == region.Loss || Chosen.Count >= 128) return;
        var sample = new Core.ActorAI.FortuneMembers(8192, species, month, 73,
            World.world.map_stats.life_dna, Math.Min(.75, region.Peak * .03));
        long selected = first + sample.Offset(first);
        if (selected < end) Sponsor(selected, home, region.Element, null);
    }

    private void Expire(FortuneWorld world)
    {
        foreach (var pair in Chosen.Where(p => p.Value.Credit <= 0 || p.Value.Until <= world.Month).ToArray())
        {
            world.Heaven.Stock.RefillAndMeasure(pair.Value.Credit * .5);
            Chosen.Remove(pair.Key);
        }
    }
}
