using System;
using System.Collections.Generic;
using Cultiway.Content.VillageMilitary;

namespace Cultiway.Content.VillageDuties;

/// <summary>按本村及相邻无主区域的真实火情限员，仍由原版任务找火点、提水和灭火。</summary>
internal sealed class VillageFireResponse
{
    /// <summary>原版灭火决策。</summary>
    private static DecisionAsset decision;
    /// <summary>保留原版及其他模组的启动条件。</summary>
    private static DecisionAction original;
    /// <summary>已在途中或获准领取任务的本村居民。</summary>
    private readonly HashSet<long> responders = new();
    /// <summary>每个起火区域取一个实际火点估算路程。</summary>
    private readonly List<WorldTile> targets = new();
    /// <summary>复用本轮候选名单，避免火势持续时反复分配。</summary>
    private readonly List<(int rank, int distance, Actor actor)> candidates = new();
    /// <summary>火情持续时限制重新排班的频率。</summary>
    private double nextCheck;

    /// <summary>原版逐人决策只允许本轮入选者领取灭火任务。</summary>
    internal static void Init()
    {
        decision = AssetManager.decisions_library.get("put_out_fire");
        original = decision.action_check_launch;
        decision.action_check_launch = actor => actor.city != null &&
            VillageMilitaryService.FindCachedState(actor.city.id)?.FireResponse is { } team &&
            team.responders.Contains(actor.id) && Available(actor) && original(actor);
    }

    /// <summary>小火派二至四人，每多两格火增派一人，最多十六人，同时给小村留人。</summary>
    /// <param name="fires">当前燃烧的地格数。</param>
    /// <param name="adults">村庄成年人数量。</param>
    internal static int Limit(int fires, int adults) => fires <= 0 || adults <= 0 ? 0 :
        Math.Min(Math.Max(1, adults / 4), Math.Min(16, 2 + (fires - 1) / 2));

    /// <summary>排除战斗、军令、玩家控制、运输和自身着火的人。</summary>
    /// <param name="actor">本轮候选居民。</param>
    private static bool Available(Actor actor) =>
        VillageDutyService.IsResident(actor) && actor.isAdult() && actor.current_tile != null &&
        !actor.hasStatus("burning") && actor.isDecisionEnabled(decision.decision_index) &&
        (!actor.isWarrior() || !VillageMilitaryActivities.IsOrdered(actor.city) &&
            (VillageMilitaryService.FindCachedState(actor.city.id)?.Memberships.TryGetValue(actor.id, out var squad) != true ||
             !squad.Battle.Manual && squad.ActivityId == 0)) &&
        VillageDutyService.CanChangeAssignment(actor);

    /// <summary>先核实火势，再保留正在救火的人，最后按空闲程度和距离补足缺额。</summary>
    /// <param name="city">本轮检查的村庄。</param>
    /// <param name="state">村庄的临时记录。</param>
    /// <param name="now">当前模拟时刻。</param>
    internal static void Update(City city, VillageMilitaryData state, double now)
    {
        var team = state.FireResponse ??= new VillageFireResponse();
        if (now < team.nextCheck) return;
        team.nextCheck = now + .5;
        team.targets.Clear();
        int fires = 0;
        void Count(TileZone zone)
        {
            int count = WorldBehaviourActionFire.countFires(zone);
            if (count == 0) return;
            fires += count;
            foreach (var tile in zone.tiles)
                if (tile != null && tile.isOnFire())
                {
                    team.targets.Add(tile);
                    break;
                }
        }
        foreach (var zone in city.zones) Count(zone);
        foreach (var zone in city.neighbour_zones)
            if (zone.city == null) Count(zone);

        int limit = Limit(fires, city.status.population_adults);
        // 满员时只复核已派出的居民，不必每半秒给整座城市重新排队。
        if (limit > 0 && team.responders.Count == limit && team.StillActive(city)) return;
        team.responders.Clear();
        var candidates = team.candidates;
        foreach (var actor in city.units)
        {
            bool active = actor.ai?.task?.is_fireman == true;
            if (limit == 0 || actor.city != city || !Available(actor) || !active && !original(actor))
            {
                if (active && actor.city == city && VillageDutyService.CanChangeAssignment(actor)) actor.cancelAllBeh();
                continue;
            }
            bool idle = actor.citizen_job == null && !actor.isCarryingResources() && actor.timer_action <= 0 &&
                actor.ai.job?.id is null or "decision" or "unit_citizen" &&
                actor.ai.task?.id is null or "make_decision" or "city_idle_walking" or "random_move" or "wait";
            int distance = int.MaxValue;
            foreach (var center in team.targets)
                distance = Math.Min(distance, Toolbox.SquaredDistTile(center, actor.current_tile));
            candidates.Add((active ? 0 : idle ? 1 : 2, distance, actor));
        }
        candidates.Sort((a, b) => a.rank != b.rank ? a.rank.CompareTo(b.rank) :
            a.distance != b.distance ? a.distance.CompareTo(b.distance) : a.actor.id.CompareTo(b.actor.id));
        foreach (var (rank, _, actor) in candidates)
        {
            if (team.responders.Count >= limit)
            {
                if (rank != 0) break;
                actor.cancelAllBeh();
                continue;
            }
            team.responders.Add(actor.id);
            // 空闲者立即出发，忙碌者只在下一次自主决策时补位。
            if (rank != 1) continue;
            actor.setDecisionCooldown(decision);
            actor.setTask(decision.id);
        }
        candidates.Clear();
        if (fires == 0 && !city.isCityUnderDangerFire()) state.FireResponse = null;
    }

    /// <summary>离村、转岗或接到军令后重新分配空出的名额。</summary>
    /// <param name="city">出动人员所属村庄。</param>
    private bool StillActive(City city)
    {
        foreach (long id in responders)
        {
            var actor = World.world.units.get(id);
            if (actor?.city != city || actor.ai?.task?.is_fireman != true || !Available(actor)) return false;
        }
        return true;
    }
}
