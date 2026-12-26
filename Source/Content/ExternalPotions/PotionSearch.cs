using System;
using System.Collections.Generic;
using ai.behaviours;
using Cultiway.Const;
using ai;
using Cultiway.Content.Exploration;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.ExternalPotions;

/// <summary>换工作时选择本城可达的药材，沿原版寻路前往。途中被打断不会凭空收货。</summary>
internal static class PotionSearch
{
    /// <summary>本轮准备前往的实际物品或采集点。零建筑编号表示遗物。</summary>
    private readonly struct Goal(int tile, long building)
    {
        /// <summary>目标地块。</summary>
        internal readonly int Tile = tile;
        /// <summary>原始建筑编号，采集点消失后不能换取别的资源。</summary>
        internal readonly long Building = building;
    }
    /// <summary>在途目标，切换世界后作废。</summary>
    private static readonly Dictionary<long, Goal> goals = new();
    /// <summary>同一处药材只派一人。超时后允许其他居民接手。</summary>
    private static readonly Dictionary<int, (long actor, double until)> claims = new();
    /// <summary>按预约时间回收被战斗等事件中断的目标。</summary>
    private static readonly Queue<(long actor, int tile, double until)> expiry = new();
    /// <summary>按顺序少量检查落点，不在每个单位移动时扫描世界。</summary>
    private static readonly Queue<int> locations = new();
    /// <summary>同一格多件物品共用一次检查。</summary>
    private static readonly HashSet<int> marked = new();
    /// <summary>仅从原版居民允许采集的野生资源中找材料。</summary>
    private static readonly BuildingList[] sources = { BuildingList.Flora, BuildingList.Food, BuildingList.Hives, BuildingList.Minerals };

    /// <summary>重新读取存档前忘记所有旧路线。</summary>
    internal static void Clear()
    {
        goals.Clear();
        expiry.Clear();
        claims.Clear();
        locations.Clear();
        marked.Clear();
    }

    /// <summary>把落点放入低频轮询。</summary>
    internal static void Mark(int tile)
    {
        if (marked.Add(tile)) locations.Enqueue(tile);
    }

    /// <summary>落点必须是没有燃烧的可行走陆地。</summary>
    internal static bool Safe(WorldTile tile) => tile?.Type != null && tile.Type.ground &&
        !tile.Type.block && !tile.Type.liquid && !tile.Type.wall && !tile.isOnFire();

    /// <summary>只有身在现场的成年居民可捡取，带回本城后交付，符合自身下一阶的材料先留在药袋。</summary>
    internal static bool Collect(Actor actor, WorldTile tile)
    {
        if (!PotionWorld.Present(actor) || !actor.asset.civ || actor.isBaby() || actor.city?.isAlive() != true ||
            Math.Abs(actor.current_tile.x - tile.x) > 1 || Math.Abs(actor.current_tile.y - tile.y) > 1 ||
            actor.hasStatus("sleeping") || actor.hasStatus("stunned")) return false;
        var book = PotionWorld.Book;
        if (!book.PickUp(actor.id, tile.tile_id)) return false;
        if (!PotionWorld.Has(actor) && PotionAffinity.Strength(actor) >= PotionAffinity.Threshold &&
            PotionWorld.AvailableForWork(actor) && !actor.isStarving() && Randy.randomChance(.35f))
            PotionAffinity.Choose(actor);
        ReturnGoods(actor);
        return true;
    }

    /// <summary>回到本城时将多余物品交仓。玩家亲手调制的瓶子始终随身。</summary>
    internal static void ReturnGoods(Actor actor)
    {
        var book = PotionWorld.Book;
        if (actor.city == null || actor.current_tile?.zone?.city != actor.city ||
            !book.Packs.TryGetValue(actor.id, out var bag)) return;
        var p = PotionWorld.Get(actor);
        int next = p == null || p.Rank <= 1 ? -1 : (int)p.Path * 10 + p.Rank - 1;
        for (int i = bag.Count - 1; i >= 0; i--)
        {
            var item = bag[i];
            if (item.Keep || item.Pending ||
                p != null && p.Rank <= 1 && item.Key % 10 <= 1 &&
                item.Key / 10 == (int)(p.Divine ? p.Partner : p.Path) ||
                item.Key == next && book.Held(actor.id, p.Path, p.Rank - 1, item.Bottled) == item) continue;
            book.Deposit(actor.id, actor.city.id, item);
        }
    }

    /// <summary>路过落点也能拾取。每轮最多检查十六处。</summary>
    internal static void PickUpNearby()
    {
        var book = PotionWorld.Book;
        while (expiry.Count > 0 && expiry.Peek().until <= PotionWorld.Now)
        {
            var due = expiry.Dequeue();
            if (!claims.TryGetValue(due.tile, out var claim) || claim.until != due.until || claim.actor != due.actor) continue;
            claims.Remove(due.tile);
            if (goals.TryGetValue(due.actor, out var current) && current.Tile == due.tile) goals.Remove(due.actor);
        }
        int count = Math.Min(16, locations.Count);
        for (int i = 0; i < count; i++)
        {
            int id = locations.Dequeue();
            marked.Remove(id);
            if (!book.Ground.ContainsKey(id) || (uint)id >= World.world.tiles_list.Length) continue;
            var tile = World.world.tiles_list[id];
            foreach (var actor in tile._units)
                if (Collect(actor, tile)) break;
            if (book.Ground.ContainsKey(id)) Mark(id);
        }
    }

    /// <summary>危险时期不占用人员，首次入门检查灵性强度。换工时小概率安排，避免影响日常生产。</summary>
    internal static bool Select(Actor actor)
    {
        if (!GeneralSettings.EnableSkillSystems || !actor.asset.civ || actor.kingdom == null) return false;
        var p = PotionWorld.Get(actor);
        bool carrying = PotionWorld.Book.Packs.ContainsKey(actor.id);
        if (!carrying && p == null && PotionAffinity.Strength(actor) < PotionAffinity.Threshold) return false;
        if (!PotionWorld.Present(actor) || !PotionWorld.AvailableForWork(actor)) return false;
        if (carrying) ReturnGoods(actor);
        if (actor.city?.isAlive() != true || actor.isWarrior() || actor.isBaby() || actor.isStarving() ||
            goals.ContainsKey(actor.id)) return false;
        if (p == null ? PotionAffinity.Strength(actor) < PotionAffinity.Threshold : p.Digestion < 100 || p.Pillar || p.Active) return false;
        if (!Randy.randomChance(.25f) || actor.city.isInDanger() ||
            p == null && (Cultisyses.HasAnyCultisys(actor.GetExtend()) || PotionWorld.Book.Packs.ContainsKey(actor.id))) return false;
        int rank = Math.Max(1, (p?.Rank ?? 10) - 1);
        var book = PotionWorld.Book;
        if (p != null && p.Rank > 1 && book.Ready(actor.id, actor.city.id, p.Path, rank) != null) return false;
        var target = Find(actor, p, rank);
        if (target == null) return false;
        int id = target.tile_id;
        double until = PotionWorld.Now + 25;
        goals[actor.id] = new Goal(id, book.Ground.ContainsKey(id) ? 0 : target.building.id);
        claims[id] = (actor.id, until);
        expiry.Enqueue((actor.id, id, until));
        return true;
    }

    /// <summary>只查本城、同岛且当前能看见的目标。已有主材时改找缺失的辅料。</summary>
    private static WorldTile Find(Actor actor, Drinker p, int rank)
    {
        var book = PotionWorld.Book;
        var origin = actor.current_tile;
        var sight = SightSystem.For(actor.kingdom);
        double now = PotionWorld.Now;
        bool Free(WorldTile tile) => Safe(tile) && tile.zone?.city == actor.city && tile.isSameIsland(origin) &&
            sight.Visible.Contains(tile.zone.id) && (!claims.TryGetValue(tile.tile_id, out var claim) || claim.until <= now);
        bool seekingRelic = p != null && p.Rank <= 1;
        var wanted = p?.Divine == true ? p.Partner : p?.Path;
        bool need = p == null || seekingRelic || !book.HasMaterial(actor.id, actor.city.id, p.Path, rank);
        bool needAuthority = seekingRelic && book.Available(actor.id, actor.city.id, wanted.Value, 0) == 0;
        bool needRank = !seekingRelic || book.Available(actor.id, actor.city.id, wanted.Value, 1) < (p.Divine ? 1 : 2);
        string first = null, second = null;
        if (!need)
        {
            var formula = PotionFormula.For(actor, p.Path, rank);
            if (formula.first.Available(actor) < formula.first.Count) first = formula.first.Resource;
            if (formula.second.Available(actor) < formula.second.Count) second = formula.second.Resource;
            if (first == null && second == null) return null;
        }
        // 在本人附近找遗物，不读取远方或迷雾中的坐标作为目的地。
        if (need && book.Ground.Count > 0)
        {
            for (int y = origin.y - 10; y <= origin.y + 10; y++)
            for (int x = origin.x - 10; x <= origin.x + 10; x++)
            {
                var tile = World.world.GetTile(x, y);
                if (tile == null || !book.Ground.TryGetValue(tile.tile_id, out var pile) || !Free(tile)) continue;
                foreach (var item in pile)
                    if ((!wanted.HasValue || item.Key / 10 == (int)wanted.Value) &&
                        (needRank && item.Key % 10 == rank || needAuthority && item.Key % 10 == 0)) return tile;
            }
        }
        // 神权只从原件取得，真神不会为了配对神权反复采集自己的材料。
        if (!needRank || p?.Divine == true) return null;
        // 复用城市的分类索引，限制本轮查看的区块数。
        int budget = 24;
        WorldTile closest = null;
        float best = 32f;
        foreach (var zone in actor.city.zones.LoopRandom())
        {
            if (--budget < 0) break;
            if (!sight.Visible.Contains(zone.id)) continue;
            foreach (var category in sources)
            {
                var list = zone.getHashset(category);
                if (list == null) continue;
                foreach (var node in list)
                {
                    if (!Harvestable(node) || node.current_tile.isTargeted() || !Free(node.current_tile)) continue;
                    float distance = origin.distanceTo(node.current_tile);
                    if (distance >= best) continue;
                    foreach (var resource in node.asset.resources_given)
                    {
                        var path = PotionWorld.Recipe(resource.id);
                        if (need ? path == null || p != null && p.Path != path :
                            resource.id != first && resource.id != second) continue;
                        best = distance;
                        closest = node.current_tile;
                        break;
                    }
                }
            }
        }
        return closest;
    }

    /// <summary>不碰农田和房屋，果树只在有产出时摘取。</summary>
    private static bool Harvestable(Building node) => node?.asset?.resources_given != null &&
        !node.asset.wheat && node.isUsable() && node.current_tile?.building == node &&
        (node.asset.building_type != BuildingType.Building_Fruits || node.hasResourcesToCollect());

    /// <summary>在出发和实际抵达时各查一次目标归属和现场状态。</summary>
    internal sealed class Visit(bool arrived) : BehaviourActionActor
    {
        /// <inheritdoc/>
        public override BehResult execute(Actor pActor)
        {
            if (!goals.TryGetValue(pActor.id, out var goal) || !claims.TryGetValue(goal.Tile, out var claim) ||
                claim.actor != pActor.id || claim.until <= PotionWorld.Now || !GeneralSettings.EnableSkillSystems ||
                !PotionWorld.Present(pActor) || !PotionWorld.AvailableForWork(pActor) || pActor.isStarving() ||
                pActor.isWarrior() || pActor.city == null || pActor.city.isInDanger()) return BehResult.Stop;
            var tile = World.world.tiles_list[goal.Tile];
            if (!Safe(tile) || tile.zone?.city != pActor.city ||
                (goal.Building == 0 ? !PotionWorld.Book.Ground.ContainsKey(goal.Tile) :
                    tile.building?.id != goal.Building || !Harvestable(tile.building))) return BehResult.Stop;
            if (!arrived)
            {
                pActor.beh_tile_target = tile;
                if (goal.Building != 0) pActor.beh_building_target = tile.building;
                return BehResult.Continue;
            }
            claims.Remove(goal.Tile);
            goals.Remove(pActor.id);
            if (pActor.current_tile != tile) return BehResult.Stop;
            if (goal.Building == 0) return Collect(pActor, tile) ? BehResult.Continue : BehResult.Stop;
            if (pActor.beh_building_target != tile.building) return BehResult.Stop;
            return new BehExtractResourcesFromBuilding().execute(pActor);
        }
    }
}
