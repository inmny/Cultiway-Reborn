using Cultiway.Const;
using System.Collections.Generic;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.ExternalPotions;

/// <summary>只在游戏已确认击杀、遗迹采集、城际交货时转交主材。</summary>
internal static class PotionSources
{
    /// <summary>给读档、回到主世界和恢复人口留出时间。只复查缺席者。</summary>
    private static readonly Queue<(long id, double due)> missing = new();
    private static readonly HashSet<long> pending = new();

    /// <summary>换世界不保留上个世界的编号。</summary>
    internal static void Clear()
    {
        missing.Clear();
        pending.Clear();
    }

    /// <summary>只在主世界找不到原主时排入一次复查。</summary>
    internal static void CheckLater(long id)
    {
        if (pending.Add(id)) missing.Enqueue((id, PotionWorld.Now + 60));
    }

    /// <summary>已离场但仍登记在人口名册或小世界的单位保留全部物品。</summary>
    internal static void RecoverMissing()
    {
        if (ModClass.I.WorldSaves.Restoring) return;
        var book = PotionWorld.Book;
        for (int i = 0; i < 16 && missing.Count > 0 && missing.Peek().due <= PotionWorld.Now; i++)
        {
            long id = missing.Dequeue().id;
            pending.Remove(id);
            var actor = World.world.units.get(id);
            if (actor != null && !actor.isRekt() && actor.isAlive() || ModClass.I.SubWorldManager?.HasVisitor(id) == true ||
                Autonomy.PopulationRegister.InDirectory(id)) continue;
            Forget(id);
            book.Lines.Remove(id);
            book.Depart(id);
            book.Drop(id, -1);
        }
    }

    /// <summary>放弃旧身体尚未完成的追踪和拾取任务。</summary>
    internal static void Forget(long id)
    {
        PotionHeist.Plans.Remove(id);
        PotionSearch.Forget(id);
        PotionRivalry.Forget(id);
        PotionRites.Forget(id);
        PotionRaid.Forget(id);
    }

    /// <summary>旧档中的在世生物首次绑定一次，已携带主材的生物沿用原编号。</summary>
    internal static void Restore()
    {
        foreach (var pair in PotionWorld.Book.People)
            if (pair.Value.Path == Pathway.Life && (pair.Value.Active ||
                pair.Value.Divine && !PotionWorld.Book.Lines.ContainsKey(pair.Key)))
                PotionRites.BuildLine(pair.Key);
        var summoned = new System.Collections.Generic.HashSet<long>();
        foreach (var guard in PotionWorld.Book.Guards.Values) summoned.Add(guard.Unit);
        foreach (var actor in World.world.units.getSimpleList())
        {
            if (PotionWorld.Has(actor))
            {
                actor.setStatsDirty();
                if (actor.data.hasFlag(Cultiway.Content.Const.ContentActorDataKeys.IsFlying_flag))
                    PotionFlight.TakeOff(actor);
            }
            if (!summoned.Contains(actor.id)) Born(actor);
        }
        foreach (int tile in PotionWorld.Book.Ground.Keys) PotionSearch.Mark(tile);
        foreach (long id in PotionWorld.Book.Packs.Keys)
            if (World.world.units.get(id) == null) CheckLater(id);
    }

    /// <summary>符合条件的特殊生物在出生时领取原件。没有剩余特性就不携带。</summary>
    internal static void Born(Actor actor)
    {
        if (PotionEffects.Summoning || !GeneralSettings.EnableSkillSystems || actor?.data == null || !actor.isAlive() || actor.asset.civ ||
            PotionWorld.Has(actor) || PotionWorld.Book.Packs.ContainsKey(actor.id)) return;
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

    /// <summary>先结算争夺原件，再处理现场拾取。非智慧猎手只吞猎物身上的原件。</summary>
    internal static void Death(Actor victim)
    {
        var book = PotionWorld.Book;
        PotionRites.Death(victim);
        if (GeneralSettings.EnableSkillSystems && PotionRebirth.TryReturn(victim)) return;
        book.Lines.Remove(victim.id);
        if (book.Lines.Count != 0) book.RetireDescendants(victim.id, 1);
        Forget(victim.id);
        book.Depart(victim.id);
        if (!book.People.ContainsKey(victim.id) && !book.Packs.ContainsKey(victim.id)) return;
        var tile = victim.current_tile;
        if (ModClass.I.SubWorldManager?.IsAway(victim) == true) tile = null;
        if (tile != null && !PotionSearch.Safe(tile))
            tile = System.Array.Find(tile.neighboursAll, PotionSearch.Safe) ?? tile;
        int start = tile != null && book.Ground.TryGetValue(tile.tile_id, out var pile) ? pile.Count : 0;
        var source = victim.attackedBy;
        var killer = !source.isRekt() && source.isActor() && source.a != victim && source.a.isAlive() ? source.a : null;
        var winner = PotionWorld.Get(killer);
        var before = winner?.Rank == 1 ? PotionTitle.Read(killer.id, winner) : default;
        book.Drop(victim.id, tile?.tile_id ?? -1, killer?.id ?? 0);
        if (winner?.Rank == 1) PotionTitle.Announce(killer, before);
        if (tile == null) return;
        if (killer != null)
        {
            if (winner?.Wild == false || winner == null && killer.isSapient()) PotionSearch.Collect(killer, tile);
            else PotionWildlife.Eat(killer, tile, start);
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
        PotionWorld.Book.Discover(actor.city.id, path, rank, actor.id);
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
