using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.KingdomPolicies;
using Cultiway.Content.Railways;
using Cultiway.Content.VillageDuties;
using Cultiway.Core.Combat.Tactical;
using Cultiway.Core.Coordination;
using UnityEngine;

namespace Cultiway.Content.VillageMilitary;

public static partial class VillageMilitaryActivities
{
    /// <summary>进攻集结使用整支军队的群组。</summary>
    private const string AttackAssemblyProviderId = "cultiway.village.attack_assembly";
    /// <summary>给同一支军队的各小队留出走到集合点的时间，单位为模拟秒。</summary>
    private const float AttackAssemblyTimeout = 60f;
    /// <summary>进攻前使用的集合行动。</summary>
    private static CoordinatedActivityDefinitionAsset attackAssembly;

    /// <summary>用既有集合流程等待全军到位，超时后仅统计已到位的成员。</summary>
    private static void RegisterAttackAssembly()
    {
        CoordinatedActivityService.RegisterGroupProvider(new AttackAssemblyProvider());
        attackAssembly = Definition("Cultiway.Village.AttackAssembly", military.Priority);
        attackAssembly.MinimumReadyRatio = 1f;
        attackAssembly.AssemblyTimeoutSeconds = AttackAssemblyTimeout;
        attackAssembly.Roles[0].AllowLateJoin = false;
        CoordinatedActivityService.RegisterDefinition(attackAssembly);
    }

    /// <summary>原版筛选任务时用的是批量检查，只有启动条件能同时取得决策和人物。</summary>
    private static void RegisterMarchChecks()
    {
        Register(true, "warrior_army_follow_leader", "warrior_army_captain_idle_walking_city",
            "warrior_army_captain_waiting", "warrior_army_leader_move_random", "warrior_random_move",
            "warrior_train_with_dummy");
        Register(false, "warrior_army_leader_move_to_attack_target", "check_warrior_transport",
            "check_if_stuck_on_small_land", "city_walking_to_danger_zone");

        static void Register(bool routineMovement, params string[] ids)
        {
            foreach (string id in ids)
            {
                var decision = AssetManager.decisions_library.get(id);
                var original = decision.action_check_launch;
                decision.action_check_launch = actor =>
                    (original == null || original(actor)) && AllowMovement(actor, id, routineMovement);
            }
        }
    }

    /// <summary>保护已分配的阵位和勤务，平时只拦下会抢走队伍的原版闲逛、跟队和操练。</summary>
    /// <param name="actor">准备领取原版任务的人物。</param>
    /// <param name="id">原版任务编号。</param>
    /// <param name="routineMovement">是否为可由小队日常勤务替代的自主行动。</param>
    private static bool AllowMovement(Actor actor, string id, bool routineMovement)
    {
        var city = actor.city;
        if (city == null || !actor.isWarrior()) return true;
        var data = VillageMilitaryService.FindCachedState(city.id);
        if (actor.army != null && actor.army == city.army && data != null &&
            data.Memberships.TryGetValue(actor.id, out var squad) &&
            (CoordinatedActivityService.IsAssignedTo(actor.id, data.AttackAssemblyId) ||
             (squad.Ordered || routineMovement) && CoordinatedActivityService.IsAssignedTo(actor.id, squad.ActivityId))) return false;

        if (id == "city_walking_to_danger_zone" && data?.DistrictArmy == true &&
            data.Memberships.ContainsKey(actor.id) && !National(city, data)) return false;
        if (id is "check_if_stuck_on_small_land" or "city_walking_to_danger_zone") return true;
        if (id is "warrior_army_leader_move_to_attack_target" or "warrior_army_follow_leader" or "check_warrior_transport")
            if (MustWaitForAttackAssembly(actor)) return false;
        return id == "check_warrior_transport" || !VillageDutyService.IsResident(actor) ||
               VillageDutyService.CanPerformMilitaryDuty(actor, IsOrdered(city));
    }

    /// <summary>主动进攻才需要集合。明确的撤退、驻守等指令优先于原版出征目标。</summary>
    /// <param name="city">准备执行军令的村庄。</param>
    private static bool IsAttackOrder(City city)
    {
        if (TryGetExplicitOrder(city, out var order)) return order.directive == CombatDirective.Attack;
        return city.target_attack_zone?.city?.kingdom is { } enemy && city.kingdom?.isEnemy(enemy) == true;
    }

    /// <summary>集结完成前拦下原版的主动进军和搭船出征。</summary>
    /// <param name="actor">准备从原版入口出征的人物。</param>
    private static bool MustWaitForAttackAssembly(Actor actor)
    {
        var city = actor?.city;
        if (city == null || actor.army == null || actor.army != city.army || !IsAttackOrder(city) ||
            !KingdomPolicyService.Has(city, KingdomPolicyCard.ArmyOrganization)) return false;

        var state = VillageMilitaryService.FindCachedState(city.id);
        if (state != null && state.Memberships.TryGetValue(actor.id, out var team) && team.Battle.Manual) return false;
        return state == null || state.AssembledOrderRevision != state.OrderRevision ||
               state.MilitaryTarget != MilitaryTarget(city)?.tile_id;
    }

    /// <summary>结束上一条军令的集合，释放已经分配的岗位和移动。</summary>
    /// <param name="data">持有集合行动的村庄记录。</param>
    internal static void CancelAttackAssembly(VillageMilitaryData data)
    {
        if (data.AttackAssemblyId <= 0) return;
        CoordinatedActivityService.Cancel(data.AttackAssemblyId);
        data.AttackAssemblyId = 0;
    }

    /// <summary>一次进攻先由一份整军行动安排集合，再把成员交回平时的小队军令。</summary>
    /// <param name="city">准备出征的村庄。</param>
    /// <param name="data">全军的编制和军令版本。</param>
    /// <param name="destination">当前军令要去的地点。</param>
    private static bool WaitForAttackAssembly(City city, VillageMilitaryData data, WorldTile destination)
    {
        if (destination == null || city.army == null || !IsAttackOrder(city))
        {
            CancelAttackAssembly(data);
            data.AssembledOrderRevision = -1;
            return false;
        }
        if (data.AssembledOrderRevision == data.OrderRevision) return false;
        if (data.AttackAssemblyId > 0) return true;

        if (data.Squads.All(s => s.Members.Count == 0 || s.Battle.Manual)) return false;
        foreach (var squad in data.Squads) if (!squad.Battle.Manual) VillageMilitaryService.Cancel(squad);
        var captain = city.army.getCaptain();
        var captainTile = captain != null && VillageDutyService.CanChangeAssignment(captain) ? captain.current_tile : null;
        var point = FindAttackAssemblyPoint(city, captainTile);
        if (point == null) return true;

        var leaders = data.Memberships.Keys.Where(id => !data.Memberships[id].Battle.Manual).Select(World.world.units.get)
            .Where(actor => Eligible(actor, city, true, point) && VillageDutyService.CanChangeAssignment(actor)).ToList();
        var leader = leaders.FirstOrDefault(actor => actor == captain);
        if (leader == null)
        {
            leaders.Sort(MilitaryMeritService.Compare);
            leader = leaders.FirstOrDefault();
        }
        if (leader == null) return true;

        var group = new CoordinationGroupKey(AttackAssemblyProviderId, city.id);
        var session = new AttackAssemblySession(city, data.OrderRevision, leader.id, point, destination);
        if (CoordinatedActivityService.TryStart(attackAssembly, group, session, null, out long activity))
            data.AttackAssemblyId = activity;
        return true;
    }

    /// <summary>优先在同一陆地上的军营旁选集合点，远征部队可在统领所在陆地集合。</summary>
    /// <param name="city">部队所属村庄。</param>
    /// <param name="captainTile">原版统领当前所在位置。</param>
    private static WorldTile FindAttackAssemblyPoint(City city, WorldTile captainTile)
    {
        var center = city.getTile();
        if (RailTrackRoutePlanner.IsSafeGround(captainTile) && (center == null || !center.isSameIsland(captainTile)))
            return FindOpenAssemblyTile(captainTile);
        if (center?.region?.island == null) return null;

        var barracks = city.getBuildingOfType("type_barracks", pLimitIsland: center.region.island);
        return FindOpenAssemblyTile(barracks?.current_tile ?? center) ??
               (barracks != null ? FindOpenAssemblyTile(center) : null) ??
               FindOpenAssemblyTile(captainTile);
    }

    /// <summary>选择离参照点最近的同陆地空地，避开建筑、墙、水和危险地面。</summary>
    /// <param name="origin">军营、村中心或统领的位置。</param>
    private static WorldTile FindOpenAssemblyTile(WorldTile origin)
    {
        if (origin?.region?.island == null) return null;
        WorldTile best = null;
        int closest = int.MaxValue;
        for (int dy = -8; dy <= 8; dy++)
        for (int dx = -8; dx <= 8; dx++)
        {
            int distance = dx * dx + dy * dy;
            if (distance >= closest) continue;
            var tile = World.world.GetTile(origin.x + dx, origin.y + dy);
            if (!RailTrackRoutePlanner.IsSafeGround(tile) || !tile.isSameIsland(origin) ||
                tile.building != null && !tile.building.asset.flora) continue;
            best = tile;
            closest = distance;
        }
        return best;
    }

    /// <summary>集合行动用同一份现役名册，包含所有下级营队。</summary>
    private sealed class AttackAssemblyProvider : ICoordinationGroupProvider
    {
        /// <inheritdoc />
        public string Id => AttackAssemblyProviderId;

        /// <inheritdoc />
        public bool IsValid(in CoordinationGroupKey key) =>
            World.world.cities.get(key.OwnerId) is { } city && city.isAlive() && city.hasArmy();

        /// <inheritdoc />
        public bool Contains(in CoordinationGroupKey key, Actor actor) => actor?.city?.id == key.OwnerId &&
            VillageMilitaryService.FindCachedState(key.OwnerId)?.Memberships.ContainsKey(actor.id) == true;

        /// <inheritdoc />
        public void CollectMembers(in CoordinationGroupKey key, IList<Actor> output)
        {
            var data = VillageMilitaryService.FindCachedState(key.OwnerId);
            if (data == null) return;
            foreach (long id in data.Memberships.Keys)
                if (World.world.units.get(id) is { } actor && actor.isAlive()) output.Add(actor);
        }

        /// <inheritdoc />
        public Actor ResolveLeader(in CoordinationGroupKey key) => World.world.cities.get(key.OwnerId)?.army?.getCaptain();
    }

    /// <summary>保持固定集合点，统领和队员到位后才放行本次进攻。</summary>
    private sealed class AttackAssemblySession(City city, long orderRevision, long leaderId, WorldTile point,
        WorldTile destination) : ICoordinatedActivitySession
    {
        /// <summary>按出征方向布置阵位，集合时统领走动也不会带动其他人的集合点。</summary>
        private readonly Vector2 heading = (Vector2)(destination.posV3 - point.posV3);

        /// <inheritdoc />
        public void CollectCandidates(in CoordinatedActivityView activity, CoordinationRoleDefinition role,
            IList<CoordinationCandidate> output)
        {
            var data = VillageMilitaryService.FindCachedState(city.id);
            if (data == null) return;
            foreach (long id in data.Memberships.Keys)
            {
                var actor = World.world.units.get(id);
                if (!data.Memberships[id].Battle.Manual && Eligible(actor, city, true, point)) output.Add(new CoordinationCandidate(actor, 0));
            }
        }

        /// <inheritdoc />
        public bool IsParticipantValid(in CoordinatedActivityView activity, in CoordinationParticipantView participant,
            Actor actor) => Eligible(actor, city, true, point);

        /// <inheritdoc />
        public void OnStageChanged(in CoordinationUpdateContext context) { }

        /// <inheritdoc />
        public CoordinationSessionResult Update(in CoordinationUpdateContext context)
        {
            var data = VillageMilitaryService.FindCachedState(city.id);
            if (data == null || data.OrderRevision != orderRevision || !IsAttackOrder(city) ||
                MilitaryTarget(city) != destination) return CoordinationSessionResult.Complete;
            if (!RailTrackRoutePlanner.IsSafeGround(point) || point.building != null && !point.building.asset.flora ||
                !Eligible(World.world.units.get(leaderId), city, true, point)) return CoordinationSessionResult.Fail;

            var view = context.Controller.View;
            if (view.Stage == CoordinatedActivityStage.Running)
            {
                if (!view.Participants.Any(p => p.ActorId == leaderId && p.Ready)) return CoordinationSessionResult.Fail;
                data.AssembledOrderRevision = orderRevision;
                data.NextUpdate = 0;
                return CoordinationSessionResult.Complete;
            }

            var occupied = new HashSet<int> { point.tile_id };
            foreach (var participant in view.Participants)
            {
                var actor = World.world.units.get(participant.ActorId);
                var offset = actor.id == leaderId ? Vector2Int.zero : SafeOffset(point,
                    VillageRectangularFormationPlanner.Orient(
                        BattleDeployment.Offset(data, actor.id, leaderId), heading), occupied);
                context.Controller.SetPlacement(actor.id, CoordinationPlacementOrder.AtTile(point.tile_id, offset, .55f));
                Activate(actor);
            }
            return CoordinationSessionResult.Continue;
        }

        /// <inheritdoc />
        public CoordinationParticipantResult TickParticipant(in CoordinationParticipantContext context) =>
            CoordinationParticipantResult.Continue;

        /// <inheritdoc />
        public string ResolvePresentationLocaleKey(in CoordinatedActivityView activity,
            in CoordinationParticipantView participant) => "Cultiway.Village.Task.AttackAssembly";

        /// <inheritdoc />
        public void OnEnded(in CoordinatedActivityResult result)
        {
            var data = VillageMilitaryService.FindCachedState(result.Group.OwnerId);
            if (data?.AttackAssemblyId == result.ActivityId) data.AttackAssemblyId = 0;
        }
    }
}
