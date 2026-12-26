using System;
using ai.behaviours;
using Cultiway.Core;

namespace Cultiway.Content.Territories;

/// <summary>国王与城主共用全国的殖民间隔，派出居民前优先照顾小村。</summary>
internal static class ColonyService
{
    /// <summary>国家上次成功建村的世界时间，按原始位存入存档的长整数栏。</summary>
    private const string LastColonyTime = "Cultiway.Settlement.LastColonyTime";

    /// <summary>全国两次殖民之间须经过两个完整日历年。</summary>
    private const int IntervalMonths = 24;

    /// <summary>派出居民的村庄须建成满十年。</summary>
    private const int MinimumAgeMonths = 120;

    /// <summary>能组织殖民的最低成年人口。</summary>
    private const int MinimumAdults = 60;

    /// <summary>给城主挂上原版的殖民决策，保留成年、战争和世界法则检查。</summary>
    internal static void Init()
    {
        const string decisionId = "king_check_new_city_foundation";
        var leader = AssetManager.professions.get(UnitProfession.Leader);
        if (!leader.hasDecision(decisionId))
        {
            leader.addDecision(decisionId);
            leader.linkDecisions();
        }
        var decision = AssetManager.decisions_library.get(decisionId);
        var original = decision.action_check_launch;
        decision.action_check_launch = actor => original(actor) && Ready(actor.kingdom) &&
            (actor.isKing() || actor.isCityLeader() && CanSend(actor.city));

        // 有国籍但没有所属村庄的居民仍可重建首村，已有城镇时由国王或城主组织殖民。
        var local = AssetManager.decisions_library.get("build_civ_city_here");
        var canBuildHere = local.action_check_launch;
        local.action_check_launch = actor => canBuildHere(actor) && CanFoundLocally(actor);
    }

    /// <summary>允许玩家操控的单位和已经失去全部村庄的国家就地建村。</summary>
    /// <param name="actor">准备就地建村的居民。</param>
    internal static bool CanFoundLocally(Actor actor) =>
        ControllableUnit.isControllingUnit(actor) || actor.kingdom?.countCities() == 0;

    /// <summary>检查全国冷却，按日历累计月份，避免跨年或调整日长后提前放行。</summary>
    /// <param name="kingdom">准备殖民的国家。</param>
    private static bool Ready(Kingdom kingdom)
    {
        if (kingdom == null || !kingdom.hasCapital()) return false;
        kingdom.data.get(LastColonyTime, out long bits, -1L);
        return bits == -1L || WorldCalendar.MonthsSince(BitConverter.Int64BitsToDouble(bits)) >= IntervalMonths;
    }

    /// <summary>只有人口充足且已经稳定发展的城市才可派出居民。</summary>
    /// <param name="city">准备派出居民的城市。</param>
    private static bool CanSend(City city) =>
        city != null && city.status.population_adults >= MinimumAdults &&
        WorldCalendar.MonthsSince(city.data.created_time) >= MinimumAgeMonths &&
        !city.needSettlers() && !city.isGettingCaptured() && !city.isInDanger() && city.getTile()?.region?.island != null;

    /// <summary>重新核对发起人，筛选派出城市，再按原版顺序尝试陆路和海路。</summary>
    /// <param name="task">原版建城任务，沿用其选址和家庭迁居流程。</param>
    /// <param name="actor">国王可调度全国，城主只调度本城。</param>
    internal static BehResult TryFound(BehKingCheckNewCityFoundation task, Actor actor)
    {
        var kingdom = actor.kingdom;
        if (!actor.isAdult() || ModClass.I.SubWorldManager?.IsAway(actor) == true || !Ready(kingdom) || kingdom.hasEnemies() ||
            !WorldLawLibrary.world_law_kingdom_expansion.isEnabled() ||
            SettlementSupport.NeedsPriority(kingdom)) return BehResult.Stop;

        using var sources = new ListPool<City>();
        if (actor.isKing())
        {
            foreach (var city in kingdom.getCities())
                if (CanSend(city) && HasSettlers(task, city)) sources.Add(city);
            sources.Shuffle();
        }
        else if (actor.isCityLeader() && actor.city?.kingdom == kingdom && CanSend(actor.city) && HasSettlers(task, actor.city))
        {
            sources.Add(actor.city);
        }
        if (sources.Count == 0) return BehResult.Stop;

        var finder = World.world.city_zone_helper.city_place_finder;
        finder.recalc();
        if (!finder.hasPossibleZones()) return BehResult.Stop;
        var site = task.findZoneForExpansion(actor, sources, out var source);
        if (site == null || site.hasCity() || !TerritoryService.CanFound(site)) return BehResult.Stop;

        var colony = World.world.cities.buildNewCity(actor, site);
        kingdom.data.set(LastColonyTime, BitConverter.DoubleToInt64Bits(World.world.getCurWorldTime()));
        task.moveSomeUnitsToNewCity(colony, source);
        return BehResult.Continue;
    }

    /// <summary>新村还未创建，用空目的地排除无归属者，再确认至少有三名能实际迁居的本城居民。</summary>
    /// <param name="task">提供原版迁居资格检查。</param>
    /// <param name="city">派出居民的城市。</param>
    private static bool HasSettlers(BehKingCheckNewCityFoundation task, City city)
    {
        int count = 0;
        foreach (var resident in city.units)
            if (resident.city == city && task.isPossibleToMoveUnitToCity(resident, null) && ++count >= 3)
                return true;
        return false;
    }
}
