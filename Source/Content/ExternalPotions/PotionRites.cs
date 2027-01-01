using System;
using System.Collections.Generic;
using Cultiway.Core;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.ExternalPotions;

/// <summary>仅使用真实出生、亲手击杀、国家注销和完整世界年月结算仪式。</summary>
internal static partial class PotionRites
{
    /// <summary>原版可叠加的基础属性。</summary>
    internal static readonly string[] Stats = { "health", "damage", "speed", "armor" };

    /// <summary>每名高序列人物轮到自己时检查一次。死亡优先于下一次登神结算。</summary>
    internal static void Tick(Actor actor, Drinker p)
    {
        long city = actor.city?.id ?? 0;
        var book = PotionWorld.Book;
        if (!PotionWorld.Present(actor) || PotionWorld.Get(actor) != p) return;
        if (p.Active)
        {
            int before = p.DisplayProgress;
            if (p.Path == Pathway.Miracle)
                p.Progress = Math.Min(p.Goal, Math.Max(p.Progress, (int)((WorldCalendar.Today + p.DayBias -
                    (p.StartedDay ?? WorldCalendar.DayAt(p.Started))) / 360d)));
            if (before < p.Goal && p.Progress >= p.Goal) PotionSociety.Witness(actor.id, "Fulfill");
            if (book.Ascend(actor.id))
            {
                // 补上达到目标至实际登神之间出生的孩子，之后只需随出生和死亡更新。
                if (p.Path == Pathway.Life) BuildLine(actor.id);
                Forget(actor.id);
                PotionRivalry.Forget(actor.id);
                if (p.Path == Pathway.Beast && !actor.hasTrait("chosen_one")) actor.addTrait("chosen_one");
                actor.setStatsDirty();
                PotionTitle.Announce(actor);
            }
            return;
        }
        if (!PotionWorld.AvailableForWork(actor) || actor.isStarving()) return;
        if (city > 0 && actor.current_tile?.zone?.city == actor.city) book.StoreExtra(actor.id, city, p);
        if (p.Rank > 1 || p.Pillar || p.Digestion != 100) return;
        Begin(actor);
    }

    /// <summary>先报到，再锁定神权。已有生命后代只作为传递血脉的节点。</summary>
    internal static bool Begin(Actor actor)
    {
        var book = PotionWorld.Book;
        var p = PotionWorld.Get(actor);
        if (!PotionWorld.Present(actor) || PotionRivalry.InDuel(actor.id) || p == null || p.Wild || p.Active || p.Pillar || p.Rank > 1 || p.Digestion != 100 ||
            p.FrenzyUntil > PotionWorld.Now ||
            actor.isFighting() || actor.hasStatus("sleeping") || actor.hasStatus("stunned")) return false;
        var before = PotionTitle.Read(actor.id, p);
        if (!p.Divine) book.Manifest(actor.id, p.Path);
        bool pledged = book.Pledge(actor.id, actor.city?.id ?? 0, PotionWorld.Now);
        // 唯一性显现时就能成为天使之王，即使暂时凑不齐仪式的另外两份。
        PotionTitle.Announce(actor, before);
        if (!pledged) return false;
        if (book.SocietyOf(actor.id) == null) PotionCongregation.Found(actor);
        PotionSociety.Witness(actor.id, p.Pillar ? "Confluence" : "Consecrate");
        if (p.Pillar) actor.setStatsDirty();
        else if (p.Path == Pathway.Life) BuildLine(actor.id);
        return true;
    }

    /// <summary>从本人和已登记的血脉向下查到每一代。在场、城册和已故中间世代共用亲缘索引，旧人不补计。</summary>
    internal static void BuildLine(long founder)
    {
        var lines = PotionWorld.Book.Lines;
        if (!lines.TryGetValue(founder, out var line)) lines.Add(founder, line = new());
        line.Add(founder);
        var descendants = new Autonomy.PopulationRegister.Descendants(includeHistory: true);
        var queue = new Queue<long>(line);
        while (queue.Count > 0)
            foreach (long child in descendants.Children(queue.Dequeue()))
                if (line.Add(child)) queue.Enqueue(child);
    }

    /// <summary>确认死亡后，受害者原件析出前核对阶位及仪式。间接击杀不转嫁给召唤者。</summary>
    internal static void Death(Actor victim)
    {
        var source = victim.attackedBy;
        if (source.isRekt() || !source.isActor() || source.a == victim || !source.a.isAlive()) return;
        var killer = source.a;
        var p = PotionWorld.Get(killer);
        if (p == null || !p.Active || p.Progress >= p.Goal) return;
        if (Organizations.Registry.Where(killer) != Organizations.Registry.Where(victim)) return;
        var lost = PotionWorld.Get(victim);
        int before = p.Progress;
        switch (p.Path)
        {
            case Pathway.Beast when victim.asset.id == "crabzilla" && victim.getHealth() <= 0:
            case Pathway.Chaos when lost?.Active == true:
                p.Progress = 1;
                break;
            case Pathway.Demon when lost?.Rank == 1 && p.Witnesses.Add(victim.id):
                for (int i = 0; i < Stats.Length; i++) p.Spoils[i] += Math.Max(0, victim.stats[Stats[i]]) * .1f;
                p.Progress++;
                killer.setStatsDirty();
                break;
            case Pathway.Calamity when victim.asset.civ && victim.kingdom != null && victim.kingdom != killer.kingdom:
                // 末位居民死亡后必须等原版确认灭国。排除同一国家仍有其他在世居民的情况。
                if (victim.kingdom.countUnits() > 1) break;
                foreach (var unit in World.world.units.getSimpleList())
                    if (unit != victim && unit.kingdom == victim.kingdom && unit.asset.civ && unit.isAlive()) return;
                PotionWorld.Book.LastWars[victim.kingdom.id] = killer.id;
                break;
        }
        if (before != p.Progress) PotionSociety.Witness(killer.id, "Fulfill", victim.id);
    }

    /// <summary>只有实际注销的文明才能结算。</summary>
    internal static void Vanished(long kingdom)
    {
        var book = PotionWorld.Book;
        if (!book.LastWars.TryGetValue(kingdom, out long id)) return;
        book.LastWars.Remove(kingdom);
        if (book.People.TryGetValue(id, out var p) && p.Path == Pathway.Calamity && p.Active && p.Progress == 0)
        {
            p.Progress = 1;
            PotionSociety.Witness(id, "Fulfill");
        }
    }
}
