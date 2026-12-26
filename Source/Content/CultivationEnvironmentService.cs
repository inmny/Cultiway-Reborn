using Cultiway.Content.Autonomy;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.Pathfinding;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content;

/// <summary>为环境修炼寻找并评分附近可达的修炼地点。</summary>
public static class CultivationEnvironmentService
{
    /// <summary>环境修炼不会驱使角色进行远距离朝圣的最大搜索半径。</summary>
    public const int SearchRadius = 20;

    /// <summary>只在日常任务开始时比较周边有限地点，住宅有小幅优先权。</summary>
    internal static WorldTile ResolveMeditationSite(ActorExtend actor, WorldTile home)
    {
        if (!actor.HasCultisys<Components.Xian>()) return home;
        return Choose(actor,home,null,false,out _);
    }

    /// <summary>统一有界候选，保留住宅、驻地和特殊可通行地形。</summary>
    private static WorldTile Choose(ActorExtend actor, WorldTile home, CultivationEnvironmentRule rule, bool survey, out float quality, CultibookAsset candidate = null)
    {
        var book = candidate ?? actor.GetMainCultibook();
        int radius = CultivationField.Radius(actor);
        float stay = survey ? PracticeQuote.Duration(actor, GrowthOutlook.Read(actor)) : 0;
        var trip = new PopulationRegister.TripEstimate(actor.Base);
        var comparison = survey ? default : new PracticeQuote.Comparison(actor, book, radius, candidate == null);
        // 每次勘察只捕获一次人物通行能力。当前位置只作能力快照的起点。
        var access = rule == null ? null : PathRequest.CreateMainWorld(actor.Base, home, rule.WalkOnWater,
            rule.WalkOnBlocks, rule.WalkOnLava, 0);
        int residence = actor.sect?.data.ResidenceTileID ?? -1;
        WorldTile best = null;
        var paused = WorkClock.Blocked(actor.Base, typeof(TrainingPlan), out int failed);
        float bestScore = -1;
        float found = 0;

        int inspected = 0;
        void Consider(WorldTile tile)
        {
            if (tile == null || (tile.pos - home.pos).sqrMagnitude > SearchRadius * SearchRadius) return;
            if (paused == WorkClock.Hold.Route && tile.tile_id == failed) return;
            if (rule != null)
            {
                if (!CanUse(actor, rule, tile)) return;
                if (tile != actor.Base.current_tile &&
                    !PortalAwarePathGenerator.CanEnterTarget(access, PathTileSnapshot.Capture(tile))) return;
            }
            else if (!CanMeditateOutside(actor.Base, tile) && (tile != home ||
                actor.Base.getHomeBuilding()?.current_tile != tile || tile.isOnFire())) return;
            inspected++;
            float travel = (float)trip.Days(tile.pos);
            float score;
            if (survey)
            {
                score = Support(actor, rule, tile, radius, stay,
                    travel);
                if (score <= 0) return;
            }
            else
            {
                var quote = comparison.Evaluate(tile, travel: travel);
                // 基础回退保证在岗者可维持修炼，但不能冒充一本尚未改修的书的收益。
                if (quote.Method == null || candidate != null && quote.Book != candidate) return;
                score = quote.Score / (1 + CultivationField.Pressure(tile,
                    quote.Method.EnvironmentRule?.Resource ?? CultivationResources.WorldWakan, quote.Stock));
            }
            found = Mathf.Max(found,score);
            if (tile == home) score *= 1.1f;
            if (tile.tile_id == residence) score *= 1.05f;
            if (score <= bestScore) return;
            bestScore = score;
            best = tile;
        }

        if (!survey && candidate == null)
        {
            int saved = WorkClock.Recall(actor.Base, book?.GetCultivateMethod());
            if ((uint)saved < (uint)WorldWakanService.TileCount) Consider(World.world.tiles_list[saved]);
        }
        Consider(home);
        if (home != actor.Base.current_tile) Consider(actor.Base.current_tile);
        if (residence >= 0 && residence < WorldWakanService.TileCount) Consider(World.world.tiles_list[residence]);
        for (int r = 1; r <= 16; r *= 2)
        foreach (var offset in CultivationField.Ring(r))
        {
            int id = WorldWakanService.GetTileId(home.x + offset.x, home.y + offset.y);
            if (id >= 0) Consider(World.world.tiles_list[id]);
        }
        if (rule != null || book?.GetCultivateMethod()?.EnvironmentRule != null)
            CultivationField.Explore(home.zone, Consider, !survey && GrowthOutlook.Read(actor).Mismatch);
        if (Testing.SimulationLab.Active is { } lab)
        {
            lab.Session.Add("survey.points", inspected);
            lab.Session.Add(candidate != null ? "survey.book" : survey ? "survey.source" : "survey.site");
        }
        quality = found;
        return best;
    }

    /// <summary>勘察、授业及驻地比较只读已知地块。基础法没有地形门槛，不给额外的地利分。</summary>
    internal static float Support(ActorExtend actor, CultivationEnvironmentRule rule, WorldTile tile, int radius,
        float stay, float travel = 0)
    {
        if (rule?.Resource == null || !IsCandidateUsable(actor, rule, tile)) return 0;
        var resource = new CultivationResourceContext(actor, tile.x, tile.y, radius);
        float available = rule.Resource.GetAvailable(in resource);
        if (available <= 0) return 0;
        float match = rule.AtStock(actor, tile, available, true);
        if (match <= 0) return 0;
        float price = rule.Price(match, 0, rule.Load?.Invoke(actor) ?? 0);
        float rate = rule.MultiplierAt(actor, tile, match);
        float capacity = PracticeQuote.Value(available, price,
            PracticeQuote.Demand(available, price, rate, 1), stay, travel,
            tile.isOnFire() || tile.Type.damage_units ? .5f : 0);
        return match * Mathf.Clamp01(capacity / 6) /
            (1 + CultivationField.Pressure(tile, rule.Resource, available));
    }

    /// <summary>当前位置也需通过地形和归属检查。合法露天地点可以回退为基础吐纳。</summary>
    internal static bool CanUse(ActorExtend actor, CultivationEnvironmentRule rule, WorldTile tile)
    {
        if (tile?.Type == null || tile.zone?.city?.kingdom?.isEnemy(actor.Base.kingdom) == true) return false;
        return CanMeditateOutside(actor.Base, tile) || rule != null && IsCandidateUsable(actor, rule, tile);
    }

    internal static bool CanMeditateOutside(Actor actor, WorldTile tile)
    {
        if (tile?.Type == null || tile.Type.block || tile.Type.lava || tile.Type.damage_units ||
            tile.hasBuilding() || tile.IsWater() || tile.isOnFire() || tile.region == null ||
            actor.current_tile?.region == null || !actor.current_tile.isSameIsland(tile)) return false;
        Kingdom owner = tile.zone?.city?.kingdom;
        return owner == null || actor.kingdom?.isEnemy(owner) != true;
    }

    /// <summary>取得可开工的地点；无合格落点时返回空。</summary>
    public static WorldTile ResolveSite(ActorExtend actor, CultivateMethodAsset method)
    {
        if (actor?.Base?.current_tile == null || method?.EnvironmentRule == null ||
            ModClass.I.SubWorldManager?.IsAway(actor.Base) == true)
            return actor?.Base?.current_tile;

        return Choose(actor, actor.Base.current_tile, method.EnvironmentRule,false,out _);
    }

    /// <summary>按同一批候选比较可达到的修行价值。仅在选书时使用，不参与实际付款。</summary>
    internal static float Prospect(ActorExtend owner, CultibookAsset book)
    {
        Choose(owner, owner.Base.current_tile, book?.GetCultivateMethod()?.EnvironmentRule, false, out float result, book);
        return result;
    }

    /// <summary>为功法生成计算附近最佳环境质量，不改变角色当前寻路目标。</summary>
    public static float ResolveBestNearbyQuality(ActorExtend actor, CultivationEnvironmentRule rule)
    {
        if (actor?.Base?.current_tile == null || rule == null) return 0f;
        if (!actor.HasCultisys<Components.Xian>() || ModClass.I.SubWorldManager?.IsAway(actor.Base) == true) return 0;
        Choose(actor,actor.Base.current_tile,rule,true,out float quality);
        return quality;
    }

    /// <summary>检查地块是否满足露天要求及该方式声明的移动和危险约束。</summary>
    internal static bool IsCandidateUsable(
        ActorExtend actor,
        CultivationEnvironmentRule rule,
        WorldTile tile)
    {
        if (tile?.Type == null) return false;
        if (rule.PreferOutdoors && tile.hasBuilding()) return false;
        if (tile.IsWater() && !rule.WalkOnWater) return false;
        if (tile.Type.block && !rule.WalkOnBlocks) return false;
        if (tile.Type.lava && (!rule.WalkOnLava || actor.Base.asset.die_in_lava && !actor.Base.isImmuneToFire())) return false;
        if (tile.Type.damage_units && !rule.AllowDamagingTerrain) return false;
        if (tile.isOnFire() && !actor.Base.isImmuneToFire() && !rule.AllowDamagingTerrain) return false;
        return true;
    }
}
