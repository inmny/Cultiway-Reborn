using System;
using System.Collections.Generic;
using ai.behaviours;
using Cultiway.Const;

namespace Cultiway.Content.ExternalPotions;

/// <summary>只有尚缺仪式原件的序列一和真神查询城仓。战争走原版国王议案，独袭须本人到场。</summary>
internal static class PotionRaid
{
    /// <summary>临时行动只保留编号，重新载入时按实际归属和库存再决定。</summary>
    private static readonly Dictionary<long, (long city, long building, double until)> orders = new();
    /// <summary>限制少数高位者的城仓查询频率。</summary>
    private static readonly Dictionary<long, double> retry = new();

    /// <summary>换图清理尚未结束的行动。</summary>
    internal static void Clear() { orders.Clear(); retry.Clear(); }

    /// <summary>旧身体不能继续调货或袭仓。</summary>
    internal static void Forget(long id) { orders.Remove(id); retry.Remove(id); }

    /// <summary>只寻找实有库存，忽略其他单位的私人物品、仪式和教会公仓。</summary>
    private static bool HasStock(long id, Drinker p, long city)
    {
        var b = PotionWorld.Book;
        var path = p.Divine ? p.Partner : p.Path;
        return b.Needed(id, p, 0) > 0 && b.Stock(city, path, 0) > 0 ||
            b.Needed(id, p, 1) > 0 && b.Available(0, city, path, 1) > 0;
    }

    /// <summary>调取后按实物重算称号，重复到达不重复播报。</summary>
    private static void Take(Actor a, Drinker p, long city)
    {
        var before = PotionTitle.Read(a.id, p);
        if (PotionWorld.Book.Requisition(a.id, city)) PotionTitle.Announce(a, before);
    }

    /// <summary>同国优先调取，缺货时选最近的异国目标。城池易主后重新核对。</summary>
    internal static bool Seek(Actor a, Drinker p)
    {
        if (p.Active || p.Pillar || p.Wild || !a.isSapient() || a.city == null || a.kingdom == null ||
            a.city.kingdom != a.kingdom || a.ai == null) return false;
        if (a.ai.job == ActorJobs.PotionRaid && orders.ContainsKey(a.id)) return true;
        if (!PotionWorld.AvailableForWork(a) || a.isStarving() || a.is_ai_frozen ||
            retry.TryGetValue(a.id, out double at) && at > PotionWorld.Now) return false;
        retry[a.id] = PotionWorld.Now + 30;
        orders.Remove(a.id);
        var book = PotionWorld.Book;
        Take(a, p, a.city.id);
        if (book.Needed(a.id, p, 0) + book.Needed(a.id, p, 1) == 0) return false;
        City target = null;
        float distance = float.MaxValue;
        void Visit(long id)
        {
            if (id == a.city.id || !HasStock(a.id, p, id)) return;
            var city = World.world.cities.get(id);
            if (city == null || !city.isAlive() || city.kingdom == null || !city.kingdom.isAlive()) return;
            if (city.kingdom == a.kingdom) { Take(a, p, id); return; }
            if (city.getTile() is not { } tile) return;
            float d = a.current_tile.distanceTo(tile);
            if (d < distance) { target = city; distance = d; }
        }
        foreach (long id in book.Stores.Keys) Visit(id);
        // 调货可能取空药架，先复制仅有成品的城号。
        if (book.Shelves.Count > 0)
            foreach (long id in new List<long>(book.Shelves.Keys))
                if (!book.Stores.ContainsKey(id)) Visit(id);
        if (target == null || !HasStock(a.id, p, target.id) || a.ai.job == ActorJobs.PotionRivalry ||
            a.ai.job == ActorJobs.PotionSearch || a.ai.job == ActorJobs.SettleDistrict ||
            !VillageDuties.VillageDutyService.CanChangeAssignment(a)) return false;

        var king = a.kingdom.king;
        var war = AssetManager.plots_library.get("new_war");
        if (war != null && king != null && king.isAlive() && king.hasPlot() && king.plot.isSameType(war) &&
            king.plot.target_kingdom == target.kingdom) return false;
        if (king != null && king.isAlive() && !king.hasPlot() && war != null && war.checkIsPossible(king) &&
            DiplomacyHelpers.getWarTarget(a.kingdom) == target.kingdom)
        {
            World.world.plots.tryStartPlot(king, war, false);
            return false;
        }
        foreach (var building in target.stockpiles)
        {
            if (!building.isUsable() || building.isUnderConstruction() || building.current_tile == null ||
                !PotionFlight.CanReach(a, building.current_tile)) continue;
            orders[a.id] = (target.id, building.id, PotionWorld.Now + 60 + distance * 2);
            retry[a.id] = PotionWorld.Now + 90;
            a.cancelAllBeh();
            a.ai.setJob(ActorJobs.PotionRaid.id);
            return true;
        }
        return false;
    }

    /// <summary>独袭须接近仓库并造成实际损伤。被拦截、目标毁坏或物品先被取走都不会发货。</summary>
    internal sealed class Step(bool arrived) : BehaviourActionActor
    {
        /// <inheritdoc/>
        public override BehResult execute(Actor a)
        {
            if (!GeneralSettings.EnableSkillSystems || !PotionWorld.Present(a) || !PotionWorld.AvailableForWork(a) ||
                !orders.TryGetValue(a.id, out var order) || PotionWorld.Now > order.until ||
                PotionWorld.Get(a) is not { Active: false, Pillar: false } p || p.FrenzyUntil > PotionWorld.Now ||
                a.kingdom == null || a.city?.kingdom != a.kingdom || !HasStock(a.id, p, order.city)) return BehResult.Stop;
            var city = World.world.cities.get(order.city);
            if (city == null || !city.isAlive() || city.kingdom == null || city.kingdom == a.kingdom) return BehResult.Stop;
            var b = World.world.buildings.get(order.building);
            if (b == null || !b.isUsable() || b.isUnderConstruction() || !city.stockpiles.Contains(b) ||
                b.current_tile == null || !PotionFlight.CanReach(a, b.current_tile)) return BehResult.Stop;
            if (!arrived)
            {
                a.beh_tile_target = b.current_tile;
                return BehResult.Continue;
            }
            orders.Remove(a.id);
            if (!a.current_tile.isSameIsland(b.current_tile) || a.current_tile.distanceTo(b.current_tile) > 2) return BehResult.Stop;
            int hp = b.getHealth();
            b.getHit(Math.Max(1, a.stats["damage"]), pAttackType: AttackType.Weapon, pAttacker: a);
            if (b.getHealth() < hp && PotionWorld.Present(a) && city.isAlive() && city.kingdom != a.kingdom &&
                PotionWorld.Get(a) == p && HasStock(a.id, p, city.id))
                Take(a, p, city.id);
            return BehResult.Stop;
        }
    }
}
