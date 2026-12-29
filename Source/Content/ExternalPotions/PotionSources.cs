using Cultiway.Const;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.ExternalPotions;

/// <summary>只在游戏已确认击杀、遗迹采集、城际交货时转交主材。</summary>
internal static class PotionSources
{
    /// <summary>旧档中的在世生物首次绑定一次，已携带主材的生物沿用原编号。</summary>
    internal static void Restore()
    {
        var summoned = new System.Collections.Generic.HashSet<long>();
        foreach (var guard in PotionWorld.Book.Guards.Values) summoned.Add(guard.Unit);
        foreach (var actor in World.world.units.getSimpleList())
        {
            if (PotionWorld.Has(actor)) actor.setStatsDirty();
            if (!summoned.Contains(actor.id)) Born(actor);
        }
        foreach (int tile in PotionWorld.Book.Ground.Keys) PotionSearch.Mark(tile);
    }

    /// <summary>符合条件的特殊生物在出生时领取原件。没有剩余特性就不携带。</summary>
    internal static void Born(Actor actor)
    {
        if (PotionEffects.Summoning || !GeneralSettings.EnableSkillSystems || actor?.data == null || !actor.isAlive() || actor.asset.civ ||
            PotionWorld.Book.Packs.ContainsKey(actor.id)) return;
        Pathway? path = actor.asset.id switch
        {
            "druid" or "fairy" => Pathway.Life,
            "dragon" or "zombie_dragon" => Pathway.Beast,
            "cold_one" or "fire_elemental" => Pathway.Calamity,
            "demon" or "evil_mage" => Pathway.Demon,
            "skeleton" or "tumor_monster_unit" or "mush_unit" => Pathway.Chaos,
            "white_mage" or "ghost" => Pathway.Miracle,
            _ => null
        };
        if (path.HasValue) PotionWorld.Book.Carry(actor.id, path.Value, Rank());
    }

    /// <summary>同一地点只结算一次。非智慧猎手只吞猎物身上的原件，居民仍需走近。</summary>
    internal static void Death(Actor victim)
    {
        var book = PotionWorld.Book;
        PotionRites.Death(victim);
        book.Lines.Remove(victim.id);
        PotionHeist.Plans.Remove(victim.id);
        PotionSearch.Forget(victim.id);
        if (!book.People.ContainsKey(victim.id) && !book.Packs.ContainsKey(victim.id)) return;
        var tile = victim.current_tile;
        if (ModClass.I.SubWorldManager?.IsAway(victim) == true) tile = null;
        if (tile != null && !PotionSearch.Safe(tile))
            tile = System.Array.Find(tile.neighboursAll, PotionSearch.Safe) ?? tile;
        int start = tile != null && book.Ground.TryGetValue(tile.tile_id, out var pile) ? pile.Count : 0;
        book.Drop(victim.id, tile?.tile_id ?? -1);
        if (tile == null) return;
        var source = victim.attackedBy;
        if (!source.isRekt() && source.isActor() && source.a != victim)
        {
            if (source.a.isSapient()) PotionSearch.Collect(source.a, tile);
            else PotionWildlife.Eat(source.a, tile, start);
        }
        if (book.Ground.ContainsKey(tile.tile_id)) PotionSearch.Mark(tile.tile_id);
    }

    /// <summary>仅限遗迹节点交付了实物的那次收获，普通资源和进出传送门不触发。</summary>
    internal static void Explore(Actor actor)
    {
        if (!GeneralSettings.EnableSkillSystems || ModClass.I.WorldSaves.Restoring ||
            actor.city?.isAlive() != true || !actor.asset.civ) return;
        var path = PotionWorld.Get(actor)?.Path ?? (Pathway)Randy.randomInt(0, (int)Pathway.Miracle + 1);
        var p = PotionWorld.Get(actor);
        int rank = p != null && p.Rank is >= 1 and <= 7 && Randy.randomBool() ? System.Math.Max(1, p.Rank - 1) : Rank();
        PotionWorld.Book.Discover(actor.city.id, path, rank);
    }

    /// <summary>狩猎和遗迹优先发现低阶主材，目标阶找不到原件时不复制。</summary>
    private static int Rank()
    {
        int rare = Randy.randomInt(0, 128);
        if (rare < 12) return 1 + (int)System.Math.Sqrt(rare * 3);
        int roll = Randy.randomInt(0, 6);
        return roll < 3 ? 9 : roll < 5 ? 8 : 7;
    }

    /// <summary>有实际交货的商路才调剂主材，保留出货城最后一份。</summary>
    internal static void Trade(long from, long to)
    {
        if (GeneralSettings.EnableSkillSystems && !ModClass.I.WorldSaves.Restoring)
            PotionWorld.Book.Trade(from, to);
    }
}
