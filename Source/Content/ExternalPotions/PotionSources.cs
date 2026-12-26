using Cultiway.Const;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.ExternalPotions;

/// <summary>只在游戏已确认击杀、遗迹采集、城际交货时转交主材。</summary>
internal static class PotionSources
{
    /// <summary>已服药者只析出本人原件。没有文明击杀者时原件散落，等待以后发现。</summary>
    internal static void Death(Actor victim)
    {
        bool drinker = PotionWorld.Has(victim);
        Pathway? path = victim.asset.id switch
        {
            "druid" or "fairy" => Pathway.Life,
            "dragon" or "zombie_dragon" => Pathway.Beast,
            "cold_one" or "fire_elemental" => Pathway.Calamity,
            "demon" or "evil_mage" => Pathway.Demon,
            "skeleton" or "tumor_monster_unit" or "mush_unit" => Pathway.Chaos,
            "white_mage" or "ghost" => Pathway.Miracle,
            _ => null
        };
        if (!drinker && (!path.HasValue || !GeneralSettings.EnableSkillSystems)) return;
        var source = victim.attackedBy;
        var killer = !source.isRekt() && source.isActor() ? source.a : null;
        long city = killer != null && killer != victim && killer.isAlive() && killer.asset.civ &&
                    killer.city?.isAlive() == true ? killer.city.id : 0;
        if (drinker) PotionWorld.Book.Release(victim.id, city);
        else if (city > 0) Find(city, path.Value);
    }

    /// <summary>仅限遗迹节点交付了实物的那次收获，普通资源和进出传送门不触发。</summary>
    internal static void Explore(Actor actor)
    {
        if (!GeneralSettings.EnableSkillSystems || ModClass.I.WorldSaves.Restoring ||
            actor.city?.isAlive() != true || !actor.asset.civ) return;
        var path = PotionWorld.Get(actor)?.Path ?? (Pathway)Randy.randomInt(0, (int)Pathway.Miracle + 1);
        Find(actor.city.id, path);
    }

    /// <summary>狩猎和遗迹优先发现低阶主材，目标阶找不到原件时不复制。</summary>
    private static void Find(long city, Pathway path)
    {
        int roll = Randy.randomInt(0, 6);
        PotionWorld.Book.Discover(city, path, roll < 3 ? 9 : roll < 5 ? 8 : 7);
    }

    /// <summary>有实际交货的商路才调剂主材，保留出货城最后一份。</summary>
    internal static void Trade(long from, long to)
    {
        if (GeneralSettings.EnableSkillSystems && !ModClass.I.WorldSaves.Restoring)
            PotionWorld.Book.Trade(from, to);
    }
}
