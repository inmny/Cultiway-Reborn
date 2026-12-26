namespace Cultiway.Content.Territories;

/// <summary>每年检查小国人口和同国村庄的安置需求。</summary>
internal static class SettlementSupport
{
    /// <summary>首次在年度检查中发现全国只有一人的年份，跟随国家存档。</summary>
    private const string AloneSince = "Cultiway.Settlement.AloneSince";

    /// <summary>给新建国家和刚经历减员的国家三年恢复时间。</summary>
    private const int GraceYears = 3;

    /// <summary>同国扶持每次派出两人，迁出地至少留足三十名成年人。</summary>
    private const int ReserveAdults = 30;

    /// <summary>低于这个人口的村庄优先获得扶持。</summary>
    private const int SmallVillagePopulation = 20;

    /// <summary>有两座可扶持的小村时暂缓对外建村。</summary>
    private const int PriorityVillageCount = 2;

    /// <summary>沿用原版搬家资格、归属变更和任务清理。</summary>
    private static readonly BehKingCheckNewCityFoundation relocation = new();

    /// <summary>记录单人持续时间，再按移居法则给同国小村派出居民。</summary>
    /// <param name="kingdom">正在进行年度更新的国家。</param>
    internal static void UpdateYear(Kingdom kingdom)
    {
        kingdom.data.get(AloneSince, out int since, -1);
        if (kingdom.getPopulationPeople() == 1)
        {
            if (since < 0) kingdom.data.set(AloneSince, Date.getCurrentYear());
            return;
        }
        if (since >= 0) kingdom.data.set(AloneSince, -1);
        if (!WorldLawLibrary.world_law_civ_migrants.isEnabled() || kingdom.countCities() < 2) return;

        // 优先救助一人村，然后帮仍缺居民的小村。每国每年只派一对，避免重复抽调。
        using var targets = new ListPool<City>();
        foreach (var city in kingdom.getCities())
        {
            int population = city.getPopulationPeople();
            if ((IsSmall(population) || population is >= SmallVillagePopulation and < 22 && city.needSettlers()) && IsSafe(city))
                targets.Add(city);
        }
        if (targets.Count == 0) return;
        targets.Sort((a, b) => a.getPopulationPeople().CompareTo(b.getPopulationPeople()));
        using var sources = relocation.getCityListForExpansion(kingdom);
        foreach (var target in targets)
        {
            var tile = target.getTile();
            if (tile?.region?.island == null) continue;
            foreach (var source in sources)
            {
                if (source == target || !CanSupport(source) || !tile.isSameIsland(source.getTile())) continue;
                if (!FindPair(source, target, out var first, out var second)) continue;
                relocation.moveToCity(first, target);
                relocation.moveToCity(second, target);
                return;
            }
        }
    }

    /// <summary>只统计同一片陆地上有同国城市能派人的小村，远方孤岛不拖累全国。</summary>
    /// <param name="kingdom">准备对外建村的国家。</param>
    internal static bool NeedsPriority(Kingdom kingdom)
    {
        if (kingdom.countCities() <= PriorityVillageCount) return false;
        using var islands = new ListPool<TileIsland>();
        foreach (var city in kingdom.getCities())
        {
            if (!CanSupport(city)) continue;
            var island = city.getTile().region.island;
            if (!islands.Contains(island)) islands.Add(island);
        }

        int count = 0;
        foreach (var city in kingdom.getCities())
        {
            if (!IsSmall(city.getPopulationPeople()) || !IsSafe(city) ||
                !islands.Contains(city.getTile()?.region?.island)) continue;
            if (++count >= PriorityVillageCount) return true;
        }
        return false;
    }

    /// <summary>空村不参与迁居，避免废弃村庄长期占用扶持名额。</summary>
    /// <param name="population">村庄人口。</param>
    private static bool IsSmall(int population) => population is > 0 and < SmallVillagePopulation;

    /// <summary>与年度迁居共用派出地条件，扶持村庄不受对外殖民的六十人门槛限制。</summary>
    /// <param name="city">派出居民的城市。</param>
    private static bool CanSupport(City city) =>
        city.status.population_adults >= ReserveAdults + 2 && !city.needSettlers() &&
        IsSafe(city) && city.getTile()?.region?.island != null;

    /// <summary>只限制持续孤立的国家，人口恢复时立即放行。</summary>
    /// <param name="city">准备自动扩地的村庄。</param>
    internal static bool CanExpand(City city)
    {
        var kingdom = city.kingdom;
        if (kingdom == null || kingdom.isNeutral()) return true;
        kingdom.data.get(AloneSince, out int since, -1);
        return since < 0 || Date.getCurrentYear() - since < GraceYears || kingdom.getPopulationPeople() != 1;
    }

    /// <summary>双方均须远离战斗和占领。</summary>
    /// <param name="city">迁入或迁出的城市。</param>
    private static bool IsSafe(City city) => city.being_captured_by == null && !city.isInDanger();

    /// <summary>优先找现有伴侣，没有时再从单身居民中选择能组建家庭的两人。</summary>
    /// <param name="source">迁出地。</param>
    /// <param name="target">迁入地。</param>
    /// <param name="first">第一名迁居者。</param>
    /// <param name="second">与其同行的居民。</param>
    internal static bool FindPair(City source, City target, out Actor first, out Actor second)
    {
        first = second = null;
        using var singles = new ListPool<Actor>();
        foreach (var actor in source.units)
        {
            if (!CanMove(actor, source, target)) continue;
            if (!actor.hasLover())
            {
                singles.Add(actor);
                continue;
            }
            if (!CanMove(actor.lover, source, target) || !SettlementRules.CanRaiseFamily(actor, actor.lover)) continue;
            first = actor;
            second = actor.lover;
            return true;
        }
        for (var i = 0; i < singles.Count; i++)
        for (var j = i + 1; j < singles.Count; j++)
        {
            if (!SettlementRules.CanRaiseFamily(singles[i], singles[j])) continue;
            first = singles[i];
            second = singles[j];
            return true;
        }
        return false;
    }

    /// <summary>只调动本城可自由行动的平民，不打断玩家操控、乘船和战斗。</summary>
    /// <param name="actor">候选居民。</param>
    /// <param name="source">迁出地。</param>
    /// <param name="target">迁入地。</param>
    private static bool CanMove(Actor actor, City source, City target) =>
        relocation.isPossibleToMoveUnitToCity(actor, target) && actor.city == source &&
        actor.kingdom == target.kingdom && !actor.asset.is_boat && !actor.is_inside_boat && !actor.isWarrior() &&
        !actor.isFighting() && !ControllableUnit.isControllingUnit(actor) &&
        actor.current_tile?.region?.island != null && actor.current_tile.isSameIsland(target.getTile());
}
