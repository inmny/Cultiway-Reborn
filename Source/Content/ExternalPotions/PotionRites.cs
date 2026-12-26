using System;
using System.Collections.Generic;
using Cultiway.Core;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.ExternalPotions;

/// <summary>仅使用真实出生、亲手击杀、国家注销和完整世界年月结算仪式。</summary>
internal static class PotionRites
{
    /// <summary>原版可叠加的基础属性。</summary>
    internal static readonly string[] Stats = { "health", "damage", "speed", "armor" };

    /// <summary>每名高序列人物轮到自己时检查一次。死亡优先于下一次登神结算。</summary>
    internal static void Tick(Actor actor, Drinker p)
    {
        long city = actor.city?.id ?? 0;
        var book = PotionWorld.Book;
        if (p.Active)
        {
            if (p.Path == Pathway.Miracle)
                p.Progress = Math.Min(p.Goal, (int)(WorldCalendar.MonthsSince(p.Started) / 12d));
            if (book.Ascend(actor.id))
            {
                if (p.Path == Pathway.Beast && !actor.hasTrait("chosen_one")) actor.addTrait("chosen_one");
                actor.setStatsDirty();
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
        if (!PotionWorld.Present(actor) || p == null || p.Active || p.Pillar || p.Rank > 1 || p.Digestion != 100 ||
            actor.isFighting() || actor.hasStatus("sleeping") || actor.hasStatus("stunned")) return false;
        if (!p.Divine) book.Manifest(actor.id, p.Path);
        if (!book.Pledge(actor.id, actor.city?.id ?? 0, PotionWorld.Now)) return false;
        if (p.Pillar) actor.setStatsDirty();
        else if (p.Path == Pathway.Life) BuildLine(actor.id);
        return true;
    }

    /// <summary>先收集现存亲缘，再广度遍历，双亲同属血脉也只入队一次。</summary>
    private static void BuildLine(long founder)
    {
        var links = new Dictionary<long,List<long>>();
        var visited = new HashSet<long>();
        void Link(long parent, long child)
        {
            if (parent <= 0) return;
            if (!links.TryGetValue(parent, out var list)) links.Add(parent, list = new());
            list.Add(child);
        }
        foreach (var actor in World.world.units.getSimpleList())
        {
            if (actor?.data == null) continue;
            Link(actor.data.parent_id_1, actor.id);
            Link(actor.data.parent_id_2, actor.id);
            var stack = new Stack<long>();
            stack.Push(actor.id);
            while (stack.Count > 0)
            {
                long id = stack.Pop();
                if (id <= 0 || !visited.Add(id) || !Autonomy.Ancestry.TryParents(id, out var parents)) continue;
                Link(parents.p1, id);
                Link(parents.p2, id);
                stack.Push(parents.p1);
                stack.Push(parents.p2);
            }
        }
        var line = PotionWorld.Book.Lines[founder] = new() { founder };
        var queue = new Queue<long>();
        queue.Enqueue(founder);
        while (queue.Count > 0)
            if (links.TryGetValue(queue.Dequeue(), out var children))
                foreach (long child in children) if (line.Add(child)) queue.Enqueue(child);
    }

    /// <summary>确认死亡后，受害者原件析出前核对阶位及仪式。间接击杀不转嫁给召唤者。</summary>
    internal static void Death(Actor victim)
    {
        var source = victim.attackedBy;
        if (source.isRekt() || !source.isActor() || source.a == victim || !source.a.isAlive()) return;
        var killer = source.a;
        var p = PotionWorld.Get(killer);
        if (p == null || !p.Active || p.Progress >= p.Goal) return;
        var lost = PotionWorld.Get(victim);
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
    }

    /// <summary>只有实际注销的文明才能结算。</summary>
    internal static void Vanished(long kingdom)
    {
        var book = PotionWorld.Book;
        if (!book.LastWars.TryGetValue(kingdom, out long id)) return;
        book.LastWars.Remove(kingdom);
        if (book.People.TryGetValue(id, out var p) && p.Path == Pathway.Calamity && p.Active) p.Progress = 1;
    }
}
