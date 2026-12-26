using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Railways;
using Cultiway.Content.VillageDuties;
using Cultiway.Core.Combat.Tactical;
using Cultiway.Core.ControlledTasks;
using Cultiway.Core.Coordination;
using UnityEngine;

namespace Cultiway.Content.VillageMilitary;

/// <summary>村庄小队的例行勤务、整军命令与固定方格阵列，战斗群组继续使用原版 Army。</summary>
public static partial class VillageMilitaryActivities
{
    /// <summary>村庄小队协调群组编号。</summary>
    public const string ProviderId = "cultiway.village.squad";
    /// <summary>统一成员席位；指挥者由稳定编制指定。</summary>
    private const string MemberRole = "member";
    /// <summary>工作月普通勤务。</summary>
    private static CoordinatedActivityDefinitionAsset routine;
    /// <summary>可以打断休息和特殊自主活动的明确军令。</summary>
    private static CoordinatedActivityDefinitionAsset military;
    /// <summary>原版显式战术命令的有效时间与类别。</summary>
    private static readonly Dictionary<long, (CombatDirective directive, double until, int tile)> orders = new();

    /// <summary>登记两个行动定义，复用已有通用协调工作与战斗系统。</summary>
    public static void Init()
    {
        CoordinatedActivityService.RegisterGroupProvider(new Provider());
        routine = Definition("Cultiway.Village.Routine", 250);
        routine.AssemblyTimeoutSeconds = 90;
        routine.MinimumReadyRatio = .5f;
        military = Definition("Cultiway.Village.Military", 8000);
        CoordinatedActivityService.RegisterDefinition(routine);
        CoordinatedActivityService.RegisterDefinition(military);
        RegisterAttackAssembly();
        RegisterMarchChecks();
    }

    /// <summary>运行中的原版军令仍由同一个 Army 执行，另存下协调移动需要的目标。</summary>
    /// <param name="army">收到明确军令的原版军队。</param>
    /// <param name="directive">原版战术指令种类。</param>
    /// <param name="duration">指令持续秒数，零表示持续有效。</param>
    public static void RecordOrder(Army army, CombatDirective directive, float duration)
    {
        var target = directive == CombatDirective.Retreat ? army.getCity()?.getTile() : army.getCaptain()?.current_tile;
        orders[army.id] = (directive, duration > 0 ? World.world.getCurWorldTime() + duration : double.MaxValue, target?.tile_id ?? -1);
        VillageMilitaryService.InvalidateOrders(army.getCity());
    }

    /// <summary>清除跨世界的军令引用。</summary>
    public static void Clear() => orders.Clear();

    /// <summary>国家归属变化后不沿用原国家的持续战术命令。</summary>
    /// <param name="city">变更归属的村庄。</param>
    public static void ClearOrders(City city)
    {
        if (city?.army != null) orders.Remove(city.army.id);
        if (city != null && VillageMilitaryService.FindCachedState(city.id) is { } data)
            BattleDeployment.Release(data, data.Squads);
        VillageMilitaryService.InvalidateOrders(city);
    }

    /// <summary>显式撤退和驻守优先于旧出征目标；进攻仍使用原版指定的区域。</summary>
    /// <param name="city">正在执行军令的村庄。</param>
    private static WorldTile MilitaryTarget(City city)
    {
        bool explicitOrder = TryGetExplicitOrder(city, out var order);
        if (explicitOrder && order.directive != CombatDirective.Attack && order.tile >= 0) return World.world.tiles_list[order.tile];
        if (city.hasAttackZoneOrder()) return city.target_attack_zone.centerTile;
        if (explicitOrder && order.tile >= 0) return World.world.tiles_list[order.tile];
        return city.getTile();
    }

    /// <summary>读取尚未到期的明确军令。</summary>
    /// <param name="city">收到军令的村庄。</param>
    /// <param name="order">军令种类、截止时刻和指定地块。</param>
    private static bool TryGetExplicitOrder(City city, out (CombatDirective directive, double until, int tile) order) =>
        orders.TryGetValue(city.army?.id ?? 0, out order) && World.world.getCurWorldTime() < order.until;

    /// <summary>判断村庄当前是否有实际军令；宣战状态本身不取消休息。</summary>
    /// <param name="city">需要判断作息例外的村庄。</param>
    public static bool IsOrdered(City city)
    {
        if (VillageDutyService.HasEmergency(city)) return true;
        return city.hasArmy() && TryGetExplicitOrder(city, out _);
    }

    /// <summary>单个小队的参与资格，直接操控和乘坐状态暂不被接管。</summary>
    /// <param name="actor">本次尝试参加的人物。</param>
    /// <param name="city">所属村庄。</param>
    /// <param name="ordered">是否执行明确军令或紧急防卫。</param>
    /// <param name="assemblyPoint">集结时检查能否走到集合点，出发后检查能否走到军令目标。</param>
    private static bool Eligible(Actor actor, City city, bool ordered, WorldTile assemblyPoint = null) =>
        actor != null && actor.city == city &&
        actor.army == city.army && VillageDutyService.CanPerformMilitaryDuty(actor, ordered) &&
        !actor.is_inside_boat && !actor.isInsideSomething() && !actor.isHungry() &&
        !ControllableUnit.isControllingUnit(actor) && !ControlledTaskOrderService.TryGetActiveOrderId(actor.id, out _) &&
        life.taxi.TaxiManager.getRequestForActor(actor) == null &&
        Cultiway.Core.Pathfinding.PortalManager.GetRequest(actor) == null && actor.ai.task?.flag_boat_related != true &&
        (!ordered || actor.current_tile != null && (assemblyPoint ?? MilitaryTarget(city))?.isSameIsland(actor.current_tile) == true);

    /// <summary>配置与现有协调工作对应的长期席位。</summary>
    /// <param name="id">行动定义编号。</param>
    /// <param name="priority">与其他协调活动竞争时的优先级。</param>
    private static CoordinatedActivityDefinitionAsset Definition(string id, int priority) => new()
    {
        id = id, Priority = priority, Preemptible = true, RecruitmentTimeoutSeconds = 4,
        AssemblyTimeoutSeconds = 30, HeartbeatSeconds = .25f, MinimumReadyCount = 1,
        MinimumReadyRatio = 0, RunningReadinessPolicy = CoordinationRunningReadinessPolicy.Ignore,
        Roles = [new CoordinationRoleDefinition { Id = MemberRole, MinimumCount = 1, MaximumCount = 0,
            MinimumReadyCount = 1, ParticipationMode = CoordinationParticipationMode.Forced,
            AllowLateJoin = true, ParticipantLifetime = CoordinationParticipantLifetime.ActivityBound,
            ExecutionTaskIds = [ActorTasks.CoordinatedActivity.id] }]
    };

    /// <summary>只处理真实小队，休息、领队变化和任务轮换时统一释放旧行动。</summary>
    /// <param name="city">正在安排勤务的村庄。</param>
    /// <param name="data">该村现有编制。</param>
    public static void Update(City city, VillageMilitaryData data)
    {
        bool nationalOrder = National(city, data);
        Respond(city, data, nationalOrder);
        var destinationTile = nationalOrder ? MilitaryTarget(city) : null;
        int target = destinationTile?.tile_id ?? -1;
        if (target != data.MilitaryTarget)
        {
            data.MilitaryTarget = target;
            data.OrderRevision++;
            CancelAttackAssembly(data);
        }
        bool assembling = WaitForAttackAssembly(city, data, destinationTile);

        foreach (var squad in data.Squads)
        {
            bool manual = squad.Battle.Manual;
            if (assembling && !manual) continue;
            bool ordered = manual || nationalOrder || squad.Response != null;
            var members = squad.Members.Keys.Select(id => World.world.units.get(id)).Where(a => Available(a, city, squad, ordered)).ToList();
            var leader = members.FirstOrDefault(a => a.id == squad.Commander);
            if (leader == null) { members.Sort(MilitaryMeritService.Compare); leader = members.FirstOrDefault(); }
            if (leader == null) { VillageMilitaryService.Cancel(squad); continue; }
            if (squad.ActivityId > 0 && squad.Ordered == ordered && squad.OrderRevision == data.OrderRevision && squad.DutyLeader == leader.id &&
                CoordinatedActivityService.TryGetActivityId((ordered ? military : routine).id,
                    new CoordinationGroupKey(ProviderId, city.id, squad.Id), out long current) && current == squad.ActivityId) continue;
            VillageMilitaryService.Cancel(squad);
            squad.Ordered = ordered; squad.DutyLeader = leader.id; squad.OrderRevision = data.OrderRevision;
            squad.NextRoutine = 0;
            if (!ordered && squad.Routine < 0) squad.Routine = (int)((squad.Id + city.id) % 3);
            var destination = manual ? World.world.tiles_list[squad.Battle.Positions[leader.id][0]] :
                ordered ? squad.Response ?? destinationTile : data.DutySites.Select(city, squad, leader);
            squad.TargetTile = destination?.tile_id ?? leader.current_tile.tile_id;
            var initial = members.Select(a => new CoordinationInitialParticipant(a, MemberRole)).ToArray();
            if (CoordinatedActivityService.TryStart(ordered ? military : routine,
                new CoordinationGroupKey(ProviderId, city.id, squad.Id), new Session(city.id, squad.Id), initial, out long activity))
            {
                squad.ActivityId = activity;
                foreach (var actor in members) Activate(actor);
            }
        }
    }

    /// <summary>手令按个人目标检查所在岛屿，避免受国家进攻目标干扰。</summary>
    private static bool Available(Actor actor, City city, VillageSquad squad, bool ordered)
    {
        if (!squad.Battle.Manual) return Eligible(actor, city, ordered, squad.Response);
        return actor != null && squad.Battle.Positions.TryGetValue(actor.id, out var cells) &&
               Eligible(actor, city, true, World.world.tiles_list[cells[0]]);
    }

    /// <summary>安全结束旧工作后切换到已经分配的协调席位，避免自然工作长时间不结束。</summary>
    /// <param name="actor">已经取得小队活动席位的人物。</param>
    private static void Activate(Actor actor)
    {
        if (actor.ai.job?.id == ActorJobs.CoordinatedActivity.id || !VillageDutyService.CanChangeAssignment(actor) || actor.timer_action > 0) return;
        string job = null;
        if (!CoordinatedActivityService.TryContinueAssignedJob(actor, ref job)) return;
        actor.cancelAllBeh(); actor.ai.setJob(job);
    }

    /// <summary>把稳定村庄小队适配为已有协调行动群组。</summary>
    private sealed class Provider : ICoordinationGroupProvider
    {
        /// <inheritdoc />
        public string Id => ProviderId;
        /// <inheritdoc />
        public bool IsValid(in CoordinationGroupKey key) => Resolve(key.OwnerId, key.PartitionId, out _, out var squad) && squad.Members.Count > 0;
        /// <inheritdoc />
        public bool Contains(in CoordinationGroupKey key, Actor actor) => actor != null &&
            Resolve(key.OwnerId, key.PartitionId, out _, out var squad) && squad.Members.ContainsKey(actor.id);
        /// <inheritdoc />
        public void CollectMembers(in CoordinationGroupKey key, IList<Actor> output)
        {
            if (!Resolve(key.OwnerId, key.PartitionId, out _, out var squad)) return;
            foreach (long id in squad.Members.Keys) if (World.world.units.get(id) is { } actor && actor.isAlive()) output.Add(actor);
        }
        /// <inheritdoc />
        public Actor ResolveLeader(in CoordinationGroupKey key) => Resolve(key.OwnerId, key.PartitionId, out _, out var squad)
            ? World.world.units.get(squad.DutyLeader) : null;
    }

    /// <summary>由稳定编号解析当前世界中的真实单位。</summary>
    /// <param name="cityId">所属村庄编号。</param>
    /// <param name="squadId">下级小队编号。</param>
    /// <param name="city">解析得到的当前村庄。</param>
    /// <param name="squad">解析得到的当前小队。</param>
    private static bool Resolve(long cityId, int squadId, out City city, out VillageSquad squad)
    {
        city = World.world.cities.get(cityId);
        squad = city == null || !city.isAlive() ? null : VillageMilitaryService.Get(city).Squads.FirstOrDefault(s => s.Id == squadId);
        return squad != null;
    }

    /// <summary>每个演员只属于一个小队活动，上级只计算军令和阵列锚点。</summary>
    private sealed class Session : ICoordinatedActivitySession
    {
        /// <summary>所属村庄。</summary>
        private readonly long cityId;
        /// <summary>所属小队。</summary>
        private readonly int squadId;
        /// <summary>到场操练的下次经验结算时刻。</summary>
        private double nextPractice;
        /// <summary>动作按画面时间留出间隔，高倍速下也能看清挥击。</summary>
        private float nextDrillAnimation;
        /// <summary>只在赶路期间生效，到岗后不扣减本次勤务时间。</summary>
        private readonly double travelUntil = World.world.getCurWorldTime() + 90;
        /// <summary>本班实际到过的巡逻点，换班时随行动一起释放。</summary>
        private List<WorldTile> patrolStops;
        /// <summary>队长到达当前岗点的模拟时刻，途中为负数。</summary>
        private double patrolArrival = -1;
        /// <summary>建立一份不持有永久游戏对象引用的会话。</summary>
        /// <param name="cityId">所属村庄编号。</param>
        /// <param name="squadId">本次行动的小队编号。</param>
        public Session(long cityId, int squadId) { this.cityId = cityId; this.squadId = squadId; }
        /// <inheritdoc />
        public void CollectCandidates(in CoordinatedActivityView activity, CoordinationRoleDefinition role, IList<CoordinationCandidate> output)
        {
            if (!Resolve(cityId, squadId, out var city, out var squad)) return;
            foreach (long id in squad.Members.Keys)
                if (World.world.units.get(id) is { } a && Available(a, city, squad, squad.Ordered)) output.Add(new CoordinationCandidate(a, 0));
        }
        /// <inheritdoc />
        public bool IsParticipantValid(in CoordinatedActivityView activity, in CoordinationParticipantView participant, Actor actor)
            => Resolve(cityId, squadId, out var city, out var squad) && squad.Members.ContainsKey(actor.id) && Available(actor, city, squad, squad.Ordered);
        /// <inheritdoc />
        public void OnStageChanged(in CoordinationUpdateContext context) => Refresh(context.Controller);
        /// <inheritdoc />
        public CoordinationSessionResult Update(in CoordinationUpdateContext context)
        {
            if (!Resolve(cityId, squadId, out var city, out var squad) || squad.Ordered != (squad.Battle.Manual || squad.Response != null || National(city, VillageMilitaryService.Get(city))) ||
                squad.OrderRevision != VillageMilitaryService.Get(city).OrderRevision ||
                !squad.Ordered && !VillageDutyService.IsWorkMonth(city)) return CoordinationSessionResult.Complete;
            if (squad.Battle.Contact is { } contact && !contact.Active(city, context.Now))
                squad.Battle.Contact = null;
            if (squad.Battle.Contact != null) patrolArrival = -1;
            if (!squad.Ordered && squad.Battle.Contact == null && ShiftEnded(city, squad, context))
                return CoordinationSessionResult.Complete;
            squad.Battle.Sample(squad, context.Controller);
            Refresh(context.Controller);
            if (!squad.Ordered && squad.Battle.Contact == null && squad.Routine == 0 && squad.NextRoutine > 0)
            {
                bool experience = context.Now >= nextPractice;
                bool animate = Time.unscaledTime >= nextDrillAnimation;
                if (experience) nextPractice = context.Now + 5;
                if (animate) nextDrillAnimation = Time.unscaledTime + .8f;
                if (experience || animate)
                    foreach (var p in context.Controller.View.Participants)
                    {
                        if (!p.Ready || World.world.units.get(p.ActorId) is not { } actor || actor.isFighting() ||
                            actor.is_moving || !VillageDutyService.CanPerformMilitaryDuty(actor, false)) continue;
                        if (experience) actor.addExperience(1);
                        if (animate) actor.punchTargetAnimation((Vector3)actor.current_position + new Vector3(squad.Heading.x, squad.Heading.y));
                    }
            }
            return CoordinationSessionResult.Continue;
        }

        /// <summary>队长抵达且至少半队就位才开始计时，巡逻只在分配的区域内换点。</summary>
        /// <param name="city">本队所在村庄。</param>
        /// <param name="squad">执行日常勤务的小队。</param>
        /// <param name="context">当前时刻及到场情况。</param>
        private bool ShiftEnded(City city, VillageSquad squad, in CoordinationUpdateContext context)
        {
            var leader = World.world.units.get(squad.DutyLeader);
            var target = World.world.tiles_list[squad.TargetTile];
            bool arrived = leader?.current_tile != null && (squad.Routine == 1
                ? Toolbox.SquaredDistVec2Float(leader.current_position, target.posV3) <= 1.25f * 1.25f
                : Toolbox.SquaredDistTile(leader.current_tile, target) <= 4);
            if (squad.NextRoutine == 0)
            {
                if (!arrived || context.Controller.View.Stage != CoordinatedActivityStage.Running ||
                    !context.Controller.MeetsReadinessRequirements) return context.Now >= travelUntil;
                // 相邻小队即使同时到岗也会错开换班。
                squad.NextRoutine = context.Now + (squad.Routine == 0 ? 30 : 24) + squad.Id * 7L % 11;
            }
            if (context.Now >= squad.NextRoutine) return true;
            if (squad.Routine != 1) return false;
            if (!arrived || leader.isFighting() || squad.Battle.Routed)
            {
                patrolArrival = -1;
                return false;
            }

            // 每站至少停两秒，半队未归位时等到六秒。无路可走则守住当前岗点直到换班。
            if (patrolStops != null && patrolStops[patrolStops.Count - 1] == target) return false;
            if (patrolArrival < 0) patrolArrival = context.Now;
            double waited = context.Now - patrolArrival;
            if (waited < 2 || waited < 6 && !context.Controller.MeetsReadinessRequirements) return false;
            patrolStops ??= new List<WorldTile>();
            patrolStops.Add(target);
            var next = VillageMilitaryService.Get(city).DutySites.NextPatrol(city, leader.current_tile, patrolStops);
            if (next != null && DutySites.InGuardArea(city, squad, next)) squad.TargetTile = next.tile_id;
            patrolArrival = -1;
            return false;
        }

        /// <inheritdoc />
        public CoordinationParticipantResult TickParticipant(in CoordinationParticipantContext context) => CoordinationParticipantResult.Continue;
        /// <inheritdoc />
        public string ResolvePresentationLocaleKey(in CoordinatedActivityView activity, in CoordinationParticipantView participant)
            => Resolve(cityId, squadId, out _, out var squad) ? "Cultiway.Village.Task." + (squad.Ordered ? "Orders" : squad.Routine.ToString()) : "Cultiway.Village.Title";
        /// <inheritdoc />
        public void OnEnded(in CoordinatedActivityResult result)
        {
            var squad = VillageMilitaryService.FindCachedSquad(cityId, squadId);
            if (squad == null || squad.ActivityId != result.ActivityId) return;
            squad.ActivityId = 0;
            if (!squad.Ordered && result.Reason is CoordinatedActivityEndReason.Completed or CoordinatedActivityEndReason.AssemblyTimedOut)
                squad.Routine = (squad.Routine + 1) % 3;
        }

        /// <summary>更新已有成员的位置指令，整军行动投影到同一个实际统领。</summary>
        /// <param name="controller">当前小队活动的位置和到场状态控制器。</param>
        private void Refresh(ICoordinatedActivityController controller)
        {
            if (!Resolve(cityId, squadId, out var city, out var squad)) return;
            var leader = World.world.units.get(squad.DutyLeader);
            if (leader == null || !leader.isAlive()) return;
            var data = VillageMilitaryService.Get(city);
            var armyLeader = squad.Ordered && squad.Response == null ? city.army?.getCaptain() : null;
            if (armyLeader != null && data.Memberships.TryGetValue(armyLeader.id, out var owner) && owner.Battle.Manual)
                armyLeader = null;
            var anchor = armyLeader != null && Eligible(armyLeader, city, true) ? armyLeader : leader;
            var target = World.world.tiles_list[squad.TargetTile];
            Vector2 direction = (Vector2)target.posV3 - anchor.current_position;
            if (direction.sqrMagnitude > 2)
            {
                if (squad.Ordered && squad.Response == null) data.ArmyHeading = direction; else squad.Heading = direction;
            }
            Vector2 heading = squad.Ordered && squad.Response == null ? data.ArmyHeading : squad.Heading;
            int leaderSlot = squad.Members.TryGetValue(leader.id, out int value) ? value : 0;
            var occupied = new HashSet<int> { anchor.current_tile.tile_id };
            foreach (var p in controller.View.Participants)
            {
                var actor = World.world.units.get(p.ActorId);
                if (actor == null) continue;
                Activate(actor);
                if (squad.Battle.Routed && city.getTile() is { } home && home.isSameIsland(actor.current_tile))
                {
                    controller.SetPlacement(actor.id, CoordinationPlacementOrder.AtTile(home.tile_id, default, 2f,
                        holdPosition: true, suspendWhileInCombat: true));
                    continue;
                }
                if (squad.Battle.Manual)
                {
                    if (!squad.Battle.Positions.TryGetValue(actor.id, out var cells)) continue;
                    bool clear = true;
                    foreach (int cell in cells)
                        if (!BattleDeployment.Open(World.world.tiles_list[cell], actor.current_tile)) { clear = false; break; }
                    controller.SetDomainReady(actor.id, clear);
                    controller.SetPlacement(actor.id, CoordinationPlacementOrder.AtTile(clear ? cells[0] : actor.current_tile.tile_id,
                        default, .5f, holdPosition: true, suspendWhileInCombat: true));
                    continue;
                }
                if (squad.Battle.Contact?.Slot(actor, World.world.getCurWorldTime()) is { } slotTile &&
                    HoldsSlot(data, squad, actor.id))
                {
                    controller.SetDomainReady(actor.id, true);
                    controller.SetPlacement(actor.id, CoordinationPlacementOrder.AtTile(slotTile.tile_id, default, .55f,
                        holdPosition: true, suspendWhileInCombat: true));
                    continue;
                }
                if (squad.Ordered && data.TowerParty is { } party && TowerTarget(actor) != null)
                {
                    var offset = SafeOffset(party.Approach, Vector2Int.zero, occupied);
                    controller.SetDomainReady(actor.id, true);
                    controller.SetPlacement(actor.id, CoordinationPlacementOrder.AtTile(party.Approach.tile_id, offset, 1f));
                    continue;
                }
                if (actor == anchor)
                {
                    controller.SetDomainReady(actor.id, true);
                    controller.SetPlacement(actor.id, CoordinationPlacementOrder.AtTile(target.tile_id, default, 1.25f,
                        holdPosition: true, suspendWhileInCombat: true));
                }
                else
                {
                    var offset = squad.Ordered && anchor == armyLeader
                        ? BattleDeployment.Offset(data, actor.id, anchor.id)
                        : actor == leader ? Vector2Int.zero : VillageRectangularFormationPlanner.MemberOffset(data.Policy, squad.Members[actor.id], leaderSlot);
                    offset = VillageRectangularFormationPlanner.Orient(offset, heading);
                    if (squad.Ordered && !HoldsSlot(data, squad, actor.id))
                    {
                        // 低士气时队尾只跟随本队，不强制返回精确格位。
                        controller.SetDomainReady(actor.id, true);
                        controller.SetPlacement(actor.id, CoordinationPlacementOrder.FollowActor(leader.id,
                            Vector2Int.zero, 3f, 2f, true));
                        continue;
                    }
                    offset = SafeOffset(anchor.current_tile, offset, occupied);
                    controller.SetDomainReady(actor.id, true);
                    controller.SetPlacement(actor.id, CoordinationPlacementOrder.FollowActor(anchor.id, offset,
                        squad.Ordered ? .55f : 1f, 1.5f, true));
                }
            }
        }

    }

    /// <summary>障碍旁只尝试十二个邻点，找不到时就收拢到阵列中心。</summary>
    /// <param name="center">领队或固定集合点所在的地块。</param>
    /// <param name="desired">固定槽位对应的理想偏移。</param>
    /// <param name="occupied">本轮已经采用的格子。</param>
    private static Vector2Int SafeOffset(WorldTile center, Vector2Int desired, HashSet<int> occupied)
    {
        for (int i = 0; i < 13; i++)
        {
            int radius = (i + 3) / 4;
            var delta = i == 0 ? Vector2Int.zero : (i % 4) switch
            { 0 => Vector2Int.up * radius, 1 => Vector2Int.right * radius,
              2 => Vector2Int.down * radius, _ => Vector2Int.left * radius };
            var offset = desired + delta;
            var tile = World.world.GetTile(center.x + offset.x, center.y + offset.y);
            if (!RailTrackRoutePlanner.IsSafeGround(tile) || !tile.isSameIsland(center) ||
                tile.building != null && !tile.building.asset.flora || !occupied.Add(tile.tile_id)) continue;
            return offset;
        }
        return Vector2Int.zero;
    }
}
