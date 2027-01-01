using System;
using System.Collections.Generic;
using ai.behaviours;
using Cultiway.Const;
using ai;
using Cultiway.Content.Exploration;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.ExternalPotions;

/// <summary>非凡者感应同途径遗物，普通采集限本城。统一沿原版寻路前往，抵达时再取原件。</summary>
internal static partial class PotionSearch
{
    /// <summary>本轮准备前往的实际物品或采集点。零建筑编号表示遗物。</summary>
    private readonly struct Goal(int tile, long building, PotionItem original = null)
    {
        /// <summary>目标地块。</summary>
        internal readonly int Tile = tile;
        /// <summary>原始建筑编号，采集点消失后不能换取别的资源。</summary>
        internal readonly long Building = building;
        /// <summary>预约的是当时看见的原件。旧任务不会接管后来落在同格的新物品。</summary>
        internal readonly PotionItem Original = original;
    }
    /// <summary>在途目标，切换世界后作废。</summary>
    private static readonly Dictionary<long, Goal> goals = new();
    /// <summary>同一处药材只派一人。超时后允许其他居民接手。</summary>
    private static readonly Dictionary<int, (long actor, double until)> claims = new();
    /// <summary>一次追寻结束后留出恢复原有行为的时间。</summary>
    private static readonly Dictionary<long, double> retry = new();
    /// <summary>按预约时间回收被战斗等事件中断的目标。</summary>
    private static readonly SortedSet<(double until, long actor, int tile)> expiry = new();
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
        retry.Clear();
        expiry.Clear();
        claims.Clear();
        locations.Clear();
        marked.Clear();
        landings.Clear();
    }

    /// <summary>把落点放入低频轮询。</summary>
    internal static void Mark(int tile)
    {
        PotionWorld.Book.DateGround(tile, Core.WorldCalendar.Today);
        if (marked.Add(tile)) locations.Enqueue(tile);
    }

    /// <summary>落点必须是没有燃烧的可行走陆地。</summary>
    internal static bool Safe(WorldTile tile) => tile?.Type != null && tile.Type.ground &&
        !tile.Type.block && !tile.Type.liquid && !tile.Type.wall && !tile.Type.damage_units &&
        !tile.Type.lava && !tile.isOnFire();

    /// <summary>非凡者只捡同途径原件，野生生物偶遇时还能吞噬异途径原件。</summary>
    internal static bool Collect(Actor actor, WorldTile tile, bool pull = false)
    {
        if (!GeneralSettings.EnableSkillSystems || ModClass.I.WorldSaves.Restoring || !PotionWorld.Present(actor) ||
            tile == null || (uint)tile.tile_id >= World.world.tiles_list.Length || World.world.tiles_list[tile.tile_id] != tile ||
            actor.hasStatus("sleeping") || actor.hasStatus("stunned")) return false;
        var book = PotionWorld.Book;
        var p = PotionWorld.Get(actor);
        bool remote = !Within(actor.current_tile, tile, 1);
        if (remote && (!pull || p == null || !Within(actor.current_tile, tile, Reach(p)) ||
            !Permitted(actor, tile, p))) return false;
        if (p?.Wild == true || p == null && !actor.isSapient())
            return PotionWildlife.Eat(actor, tile, attractedOnly: remote);
        if (actor.isBaby()) return false;
        var before = PotionTitle.Read(actor.id, p);
        if (!book.PickUp(actor.id, tile.tile_id)) return false;
        ReturnGoods(actor);
        if (p?.Rank == 1) PotionTitle.Announce(actor, before);
        return true;
    }

    /// <summary>回到本城时将多余物品交仓。玩家亲手调制的瓶子始终随身。</summary>
    internal static void ReturnGoods(Actor actor)
    {
        var book = PotionWorld.Book;
        if (!PotionWorld.Present(actor) || !actor.isSapient() || actor.city?.isAlive() != true ||
            actor.current_tile.zone?.city != actor.city ||
            !book.Packs.TryGetValue(actor.id, out var bag)) return;
        var p = PotionWorld.Get(actor);
        int next = p == null || p.Rank <= 1 ? -1 : (int)p.Path * 10 + p.Rank - 1;
        var society = book.SocietyOf(actor.id);
        for (int i = bag.Count - 1; i >= 0; i--)
        {
            var item = bag[i];
            if (item.Keep || item.Pending || item.Key % 10 == 0 ||
                p?.Divine == true && item.Key == (int)p.Path * 10 + 1 ||
                society != null && (item.Key % 10 > 1 || item.Key == next) ||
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
        while (expiry.Count > 0 && expiry.Min.until <= PotionWorld.Now)
        {
            var due = expiry.Min;
            expiry.Remove(due);
            if (!claims.TryGetValue(due.tile, out var claim) || claim.until != due.until || claim.actor != due.actor) continue;
            Release(due.actor);
        }
        int count = Math.Min(16, locations.Count);
        int births = 2;
        double day = Core.WorldCalendar.Today;
        // 用完活化名额就留给下轮从下一处继续，防止海上的落点一直占用前两个名额。
        for (int i = 0; i < count && births > 0; i++)
        {
            int id = locations.Dequeue();
            marked.Remove(id);
            if (!book.Ground.ContainsKey(id) || (uint)id >= World.world.tiles_list.Length)
            {
                landings.Remove(id);
                continue;
            }
            var tile = World.world.tiles_list[id];
            if (!TryNearby(tile, tile))
                foreach (var neighbour in tile.neighboursAll)
                    if (TryNearby(neighbour, tile)) break;
            if (book.Ground.TryGetValue(id, out var pile))
                AgePile(tile, pile, day, ref births);
            if (book.Ground.ContainsKey(id))
            {
                if (marked.Add(id)) locations.Enqueue(id);
            }
            else
            {
                landings.Remove(id);
                if (claims.TryGetValue(id, out var taken) && goals.TryGetValue(taken.actor, out var goal) &&
                    goal.Building == 0) Release(taken.actor);
            }
        }
    }

    private static bool TryNearby(WorldTile near, WorldTile target)
    {
        if (near == null) return false;
        foreach (var actor in near._units)
        {
            // 已派人前往的任务由抵达行为完成，以便接着返城。
            if (goals.TryGetValue(actor.id, out var goal) && goal.Tile == target.tile_id) continue;
            if (Collect(actor, target)) return true;
        }
        return false;
    }

    /// <summary>放弃旧任务时只撤销自己的预约，不影响后来接手的人。</summary>
    private static void Release(long actor)
    {
        if (!goals.TryGetValue(actor, out var goal)) return;
        goals.Remove(actor);
        if (claims.TryGetValue(goal.Tile, out var claim) && claim.actor == actor)
        {
            claims.Remove(goal.Tile);
            expiry.Remove((claim.until, actor, goal.Tile));
        }
    }

    /// <summary>死亡后立即开放目标，避免尸体继续占用预约。</summary>
    internal static void Forget(long id)
    {
        Release(id);
        retry.Remove(id);
    }

    private static bool Reserve(Actor actor, Goal goal, double seconds)
    {
        double until = PotionWorld.Now + seconds;
        if (claims.TryGetValue(goal.Tile, out var prior))
        {
            if (prior.until > PotionWorld.Now) return false;
            Release(prior.actor);
        }
        if (goals.ContainsKey(actor.id)) return false;
        goals[actor.id] = goal;
        claims[goal.Tile] = (actor.id, until);
        expiry.Add((until, actor.id, goal.Tile));
        return true;
    }

    /// <summary>感应同途径原件，无需国家视野。一次最多检查六十四个落点，仅预约可实际前往的一个。</summary>
    internal static void Attract(Actor actor, Drinker p)
    {
        var book = PotionWorld.Book;
        if (!PotionWorld.Present(actor) || p == null || PotionWorld.Get(actor) != p || p.Wild && actor.isSapient()) return;
        // 飞过海面时暂时不在稳定地块，不能让寻物抢走仍在进行的追击。
        var job = actor.ai?.job;
        if (job == ActorJobs.PotionRitualHunt || job == ActorJobs.PotionRivalry || job == ActorJobs.PotionRaid) return;
        if (!p.Wild && book.Packs.ContainsKey(actor.id)) ReturnGoods(actor);
        double now = PotionWorld.Now;
        if (goals.ContainsKey(actor.id))
        {
            if (actor.ai?.job == ActorJobs.PotionSearch || actor.ai?.task == ActorTasks.PotionSearch) return;
            Release(actor.id);
        }
        if (book.Ground.Count == 0 || retry.TryGetValue(actor.id, out double until) && now < until ||
            actor.ai == null || actor.is_ai_frozen || actor.isHungry() || p.FrenzyUntil > now ||
            !PotionWorld.AvailableForWork(actor) || actor.ai.job == ActorJobs.PotionSearch ||
            actor.ai.task == ActorTasks.PotionSearch || actor.ai.job == ActorJobs.SettleDistrict ||
            actor.ai.job == ActorJobs.PotionActing || actor.ai.job == ActorJobs.PotionHeist ||
            !p.Wild && (actor.city?.isInDanger() == true || actor.isWarrior() && actor.city?.hasAttackZoneOrder() == true) ||
            !VillageDuties.VillageDutyService.CanChangeAssignment(actor)) return;
        retry[actor.id] = now + 5;
        // 只有落点轮询推进队列，寻物不能跳过正在等待活化的地块。
        int count = 64;
        WorldTile best = null;
        float score = float.MaxValue;
        foreach (int id in locations)
        {
            if (--count < 0) break;
            if (!book.Ground.TryGetValue(id, out var pile) || claims.ContainsKey(id) || (uint)id >= World.world.tiles_list.Length) continue;
            var tile = World.world.tiles_list[id];
            if (!Matches(p, pile)) continue;
            float distance = actor.current_tile.distanceTo(tile);
            if (distance >= score || Approach(actor, tile, p) == null) continue;
            best = tile;
            score = distance;
        }
        if (best == null) return;
        if (Within(actor.current_tile, best, Reach(p)) && Collect(actor, best, pull: true)) return;
        retry[actor.id] = now + 20;
        var original = book.Ground[best.tile_id].Find(item => p.Draws(item.Key));
        if (original == null || !Reserve(actor, new Goal(best.tile_id, 0, original), 25 + score * 2)) return;
        actor.cancelAllBeh();
        actor.ai.setJob(ActorJobs.PotionSearch.id);
    }

    private static bool Matches(Drinker p, List<PotionItem> pile)
    {
        foreach (var item in pile) if (p.Draws(item.Key)) return true;
        return false;
    }

    /// <summary>同途径的远程牵引也不能让居民跨境抢走敌国境内的原件。</summary>
    private static bool Permitted(Actor actor, WorldTile tile, Drinker p)
    {
        var owner = tile.zone?.city?.kingdom;
        return p.Wild || owner == null || actor.kingdom == null || !actor.kingdom.isEnemy(owner);
    }

    /// <summary>危险时期不占用人员，首次入门检查灵性强度。换工时小概率安排，避免影响日常生产。</summary>
    internal static bool Select(Actor actor)
    {
        if (!GeneralSettings.EnableSkillSystems || !actor.asset.civ || actor.kingdom == null || !actor.isSapient()) return false;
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
        return Reserve(actor, new Goal(id, target.building.id), 25);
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
        if (p?.Divine == true) return null;
        bool need = p == null || p.Rank <= 1 || !book.HasMaterial(actor.id, actor.city.id, p.Path, rank);
        if (p?.Rank == 1 && book.Available(actor.id, actor.city.id, p.Path, 1) >= 2) return null;
        string first = null, second = null;
        if (!need)
        {
            var formula = PotionFormula.For(actor, p.Path, rank);
            if (formula.first.Available(actor) < formula.first.Count) first = formula.first.Resource;
            if (formula.second.Available(actor) < formula.second.Count) second = formula.second.Resource;
            if (first == null && second == null) return null;
        }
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
                claim.actor != pActor.id) return BehResult.Stop;
            if (claim.until <= PotionWorld.Now || !GeneralSettings.EnableSkillSystems ||
                !PotionWorld.Present(pActor) || !PotionWorld.AvailableForWork(pActor) || pActor.needsFood() && pActor.isStarving() ||
                pActor.city?.isInDanger() == true)
            {
                Release(pActor.id);
                return BehResult.Stop;
            }
            var tile = World.world.tiles_list[goal.Tile];
            WorldTile destination = tile;
            bool valid = goal.Building == 0
                ? PotionWorld.Get(pActor) is { } p && (destination = Approach(pActor, tile, p)) != null &&
                    PotionWorld.Book.Ground.TryGetValue(goal.Tile, out var pile) &&
                    goal.Original != null && pile.Contains(goal.Original) && p.Draws(goal.Original.Key)
                : !pActor.isWarrior() && pActor.city != null && Safe(tile) && tile.zone?.city == pActor.city &&
                    tile.building?.id == goal.Building && Harvestable(tile.building);
            if (!valid)
            {
                Release(pActor.id);
                return BehResult.Stop;
            }
            if (!arrived)
            {
                pActor.beh_tile_target = destination;
                if (goal.Building != 0) pActor.beh_building_target = tile.building;
                return BehResult.Continue;
            }
            Release(pActor.id);
            if (goal.Building == 0)
            {
                if (!Collect(pActor, tile, pull: true) || pActor.city == null || pActor.current_tile.zone?.city == pActor.city) return BehResult.Stop;
                pActor.beh_tile_target = pActor.city.getTile();
                return pActor.beh_tile_target != null ? BehResult.Continue : BehResult.Stop;
            }
            if (pActor.current_tile != tile) return BehResult.Stop;
            if (pActor.beh_building_target != tile.building) return BehResult.Stop;
            new BehExtractResourcesFromBuilding().execute(pActor);
            return BehResult.Stop;
        }
    }

    /// <summary>在外地拾取后必须亲自返城，途中被打断则继续随身携带。</summary>
    internal sealed class Deliver : BehaviourActionActor
    {
        /// <inheritdoc/>
        public override BehResult execute(Actor pActor)
        {
            if (PotionWorld.Present(pActor)) ReturnGoods(pActor);
            return BehResult.Continue;
        }
    }
}
