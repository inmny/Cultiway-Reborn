namespace Cultiway.Content.Territories;

/// <summary>游民建国前，核对附近真正能一起定居的族人。</summary>
internal static class SettlementRules
{
    /// <summary>需要配偶的族群至少由三名成年人一起定居。</summary>
    private const int Founders = 3;

    /// <summary>复用原版首村招募范围，人数不足时投靠同族城镇或向同伴靠拢。</summary>
    /// <param name="actor">即将建国或接管中立村庄的游民。</param>
    internal static bool TrySettle(Actor actor)
    {
        if (ControllableUnit.isControllingUnit(actor)) return true;
        if (!CanJoinGroup(actor)) return false;
        if (CanReproduceAlone(actor) || HasFounders(actor, out var leader)) return true;

        // 没有可投靠的城时只朝编号更小的同伴走，避免相互追逐。
        var city = FindHome(actor);
        if (city != null)
        {
            actor.removeFromPreviousFaction();
            actor.joinCity(city);
            actor.setMetasFromCity(city);
        }
        else if (leader != actor && Toolbox.SquaredDistTile(actor.current_tile, leader.current_tile) > 9)
        {
            actor.goTo(leader.current_tile);
        }
        return false;
    }

    /// <summary>首村只能招募周围两圈区块里的同族，人数和可繁衍的组合须同时满足。</summary>
    /// <param name="actor">建国者。</param>
    /// <param name="leader">本地游民集合的目的地。</param>
    private static bool HasFounders(Actor actor, out Actor leader)
    {
        using var group = new ListPool<Actor>();
        group.Add(actor);
        var pair = false;
        leader = actor;
        foreach (var other in Finder.getUnitsFromChunk(actor.current_tile, 2))
        {
            if (other == actor || !actor.isSameSpecies(other) || !CanJoinGroup(other) ||
                other.current_tile?.region?.island == null || !actor.current_tile.isSameIsland(other.current_tile)) continue;
            if (other.getID() < leader.getID()) leader = other;
            if (!pair)
            {
                foreach (var member in group)
                {
                    if (!CanRaiseFamily(member, other)) continue;
                    pair = true;
                    break;
                }
            }
            group.Add(other);
            if (group.Count >= Founders && pair) return true;
        }

        return false;
    }

    /// <summary>只统计原版建村时能被一起收编的成年游民。</summary>
    /// <param name="actor">附近的候选者。</param>
    private static bool CanJoinGroup(Actor actor) =>
        actor.isAlive() && actor.isAdult() && actor.isSapient() && !actor.hasCity() && actor.hasKingdom() &&
        ModClass.I.SubWorldManager?.IsAway(actor) != true &&
        !actor.isKingdomCiv() && !actor.kingdom.asset.is_forced_by_trait && !actor.is_inside_boat;

    /// <summary>无性繁殖等不依赖配偶的族群可以独立延续。</summary>
    /// <param name="actor">准备独立定居的游民。</param>
    private static bool CanReproduceAlone(Actor actor) =>
        !actor.subspecies.needs_mate && (actor.subspecies.hasMetaTag("reproduction_asexual") ||
            actor.subspecies.hasTrait("reproduction_divine") || actor.subspecies.hasTrait("reproduction_soulborne"));

    /// <summary>排除不育、未到生育年龄和已有其他伴侣的组合，保留已有夫妻。</summary>
    /// <param name="first">第一名居民。</param>
    /// <param name="second">第二名居民。</param>
    internal static bool CanRaiseFamily(Actor first, Actor second)
    {
        if (!first.isSameSpecies(second) || !first.canProduceBabies() || !second.canProduceBabies() ||
            !first.isBreedingAge() || !second.isBreedingAge() ||
            first.hasReachedOffspringLimit() || second.hasReachedOffspringLimit()) return false;
        if (CanReproduceAlone(first) || CanReproduceAlone(second)) return true;
        return first.lover == second || (first.canFallInLoveWith(second) && second.canFallInLoveWith(first));
    }

    /// <summary>在原版游民寻城距离内，选择同一片陆地上最近的、愿意接纳自己的同族城市。</summary>
    /// <param name="actor">尚未定居的游民。</param>
    private static City FindHome(Actor actor)
    {
        City best = null;
        float range = SimGlobals.m.nomad_check_far_city_range;
        var bestDistance = range * range;
        foreach (var city in World.world.cities.list)
        {
            if (city.isRekt() || city.isNeutral()) continue;
            var tile = city.getTile();
            if (tile?.region?.island == null) continue;
            var distance = Toolbox.SquaredDistTile(actor.current_tile, tile);
            if (distance > bestDistance || !tile.isSameIsland(actor.current_tile) ||
                !city.isSameSpeciesAsActor(actor) || !city.isPossibleToJoin(actor)) continue;
            best = city;
            bestDistance = distance;
        }
        return best;
    }
}
