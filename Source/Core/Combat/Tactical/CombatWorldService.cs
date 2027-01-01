using Cultiway.Core.Visuals.ActorActions;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using ai;
using Cultiway.Content;
using Cultiway.Const;
using Cultiway.Core.Performance;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Impacts;
using Cultiway.Patch;
using Cultiway.Utils.Extension;
using HarmonyLib;
using strings;
using UnityEngine;

namespace Cultiway.Core.Combat.Tactical;

/// <summary>
/// 维护当前世界的战斗运行时，并衔接主线程采样、工作线程规划和主线程提交。
/// </summary>
public static partial class CombatWorldService
{
    private static readonly Dictionary<long, CombatActorRuntime> ActorStates = new();
    private static readonly Dictionary<CombatGroupKey, CombatGroupRuntime> GroupStates = new();
    private static readonly List<CombatGroupProviderEntry> GroupProviders = new();
    private const int MapChunkTileSize = 16;
    private static bool initialized;
    private static double nextGlobalCleanupAt;

    /// <summary>固定容量敌方候选表中的排序数据。</summary>
    private struct EnemyCandidateEntry
    {
        internal readonly BaseSimObject Object;
        internal readonly long Id;
        internal bool Visible;
        internal readonly int Priority;
        internal readonly float Severity;
        internal readonly float DistanceSquared;

        internal EnemyCandidateEntry(
            BaseSimObject obj,
            long id,
            bool visible,
            int priority,
            float severity,
            float distanceSquared)
        {
            Object = obj;
            Id = id;
            Visible = visible;
            Priority = priority;
            Severity = severity;
            DistanceSquared = distanceSquared;
        }
    }

    private readonly struct ImmediateActionChoice
    {
        internal readonly CombatActionCandidate Candidate;
        internal readonly CombatActionUse Use;
        internal readonly float Score;
        internal readonly int Priority;

        internal ImmediateActionChoice(
            CombatActionCandidate candidate,
            CombatActionUse use,
            float score, int priority)
        {
            Priority = priority;
            Candidate = candidate;
            Use = use;
            Score = score;
        }
    }

    /// <summary>注册世界清理回调。该方法由 Content 初始化阶段调用一次。</summary>
    public static void Initialize()
    {
        if (initialized) return;
        initialized = true;
        PatchMapBox.RegisterActionOnClearWorld(ClearWorldState);
        ActorExtend.HealthLossConfirmed += OnExchangeHealthLost;
        ActorActivityPresentationRegistry.Register(TryResolveTaskPresentation, 1000);
        RegisterGroupProvider(ArmyCombatGroupProvider.Instance, int.MinValue);
        // 在模组加载阶段把整条战术链预先编译，避免游戏内首次调用时触发
        // Unity Mono 机器码生成的编译断言（详见 TacticalCompileWarmup 注释）。
        TacticalCompileWarmup.Run();
    }

    /// <summary>注册一个来源无关战术群组提供者；高优先级提供者先解析角色。</summary>
    public static void RegisterGroupProvider(ICombatGroupProvider provider, int priority = 0)
    {
        if (provider == null) throw new ArgumentNullException(nameof(provider));
        if (string.IsNullOrWhiteSpace(provider.Id))
            throw new ArgumentException("战术群组提供者缺少 ID", nameof(provider));
        for (var i = 0; i < GroupProviders.Count; i++)
        {
            if (GroupProviders[i].Provider.Id == provider.Id)
                throw new InvalidOperationException($"战术群组提供者重复注册: {provider.Id}");
        }

        GroupProviders.Add(new CombatGroupProviderEntry(provider, priority));
        GroupProviders.Sort((left, right) =>
        {
            int byPriority = right.Priority.CompareTo(left.Priority);
            return byPriority != 0
                ? byPriority
                : string.CompareOrdinal(left.Provider.Id, right.Provider.Id);
        });
    }

    /// <summary>
    /// 验证所有会决定新旧战斗层归属的 Actor 前缀已经安装；任一缺失时整体关闭新系统。
    /// </summary>
    public static void ValidateCriticalPatches()
    {
        string[] methods =
        [
            nameof(Actor.b2_checkCurrentEnemyTarget),
            nameof(Actor.b3_findEnemyTarget),
            nameof(Actor.b6_0_updateDecision),
            nameof(Actor.tryToAttack),
            nameof(Actor.tryToUseAdvancedCombatAction)
        ];
        for (int i = 0; i < methods.Length; i++)
        {
            var original = AccessTools.Method(typeof(Actor), methods[i]);
            Patches patches = original == null ? null : Harmony.GetPatchInfo(original);
            bool installed = false;
            if (patches != null)
            {
                for (int prefixIndex = 0; prefixIndex < patches.Prefixes.Count; prefixIndex++)
                {
                    HarmonyLib.Patch prefix = patches.Prefixes[prefixIndex];
                    if (prefix.owner != "inmny.cultiway" ||
                        prefix.PatchMethod?.DeclaringType != typeof(PatchActor))
                        continue;
                    installed = true;
                    break;
                }
            }

            if (installed) continue;
            TacticalCombatSettings.DisableForCriticalFailure(
                $"缺少 Actor.{methods[i]} 的战术前缀");
            return;
        }
    }

    /// <summary>清除不参与存档的观察、士气、指令、计划和动作冷却。</summary>
    public static void ClearWorldState()
    {
        CombatBatchDispatch.Clear();
        ActorStates.Clear();
        watchers.Clear();
        openings = new();
        threatened = new();
        GroupStates.Clear();
        CombatSpatialAwarenessIndex.Clear();
        nextGlobalCleanupAt = 0d;
        CombatDiagnostics.Reset();
    }

    /// <summary>
    /// 关闭接管时释放已经进入战术任务的角色；保留攻击目标供原版逻辑继续处理。
    /// </summary>
    internal static void ReleaseTakeovers()
    {
        if (World.world?.units != null)
        {
            using var actorIds = new ListPool<long>(ActorStates.Keys);
            for (int i = 0; i < actorIds.Count; i++)
            {
                Actor actor = World.world.units.get(actorIds[i]);
                if (!actor.isRekt() && IsEngaged(actor)) ReleaseActorTakeover(actor);
            }
        }

        ActorStates.Clear();
        watchers.Clear();
        openings = new();
        threatened = new();
        GroupStates.Clear();
        CombatSpatialAwarenessIndex.Clear();
        nextGlobalCleanupAt = 0d;
    }

    /// <summary>判断指定角色是否由新战斗层接管自主战斗。</summary>
    public static bool ShouldTakeOver(Actor actor)
    {
        return TacticalCombatSettings.Enabled &&
               !actor.isRekt() &&
               ModClass.I.SubWorldManager?.IsAway(actor) != true &&
               !Core.ActorAI.AerialActors.Owns(actor) &&
               actor.current_tile != null &&
               !actor.under_forces &&
               !actor.isInMagnet() &&
               (ControllableUnit.count() == 0 || !ControllableUnit.isControllingUnit(actor));
    }

    /// <summary>判断直接 tryToAttack 调用是否属于战术层负责的敌对攻击。</summary>
    internal static bool ShouldExecuteImmediateAttack(Actor actor, BaseSimObject target)
    {
        return ShouldTakeOver(actor) && CanEngageTarget(actor, target);
    }

    /// <summary>返回角色当前是否处在由战术层维持的战斗任务中。</summary>
    public static bool IsEngaged(Actor actor)
    {
        return actor != null &&
               ActorStates.TryGetValue(actor.getID(), out CombatActorRuntime runtime) &&
               runtime.IsEngaged;
    }

    /// <summary>
    /// 返回任务栏应显示的粗粒度战术活动及该活动的开始时间。
    /// 内部任务仍保持为战术交战，避免展示变化重置行为和路径。
    /// </summary>
    public static bool TryGetDisplayedActivity(
        Actor actor,
        out CombatActivityPresentation activity,
        out double startedAt)
    {
        activity = default;
        startedAt = 0d;
        if (actor == null ||
            !ActorStates.TryGetValue(actor.getID(), out CombatActorRuntime runtime) ||
            !runtime.IsEngaged)
            return false;

        double now = CurrentTime;
        activity = ResolveDisplayedActivity(actor, runtime, now);
        if (activity.Movement == CombatActivityMovement.None &&
            activity.Action == CombatActivityAction.None)
            return false;
        SetDisplayedActivity(runtime, activity, now);
        startedAt = runtime.DisplayedActivityStartedAt;
        return true;
    }

    /// <summary>把战术移动与即时动作适配到统一角色活动展示注册表。</summary>
    private static bool TryResolveTaskPresentation(
        Actor actor,
        out ActorActivityPresentationSegment segment)
    {
        if (!TryGetDisplayedActivity(actor, out CombatActivityPresentation activity, out double startedAt))
        {
            segment = default;
            return false;
        }

        string movementKey = activity.Movement switch
        {
            CombatActivityMovement.Observe => "Task.Unit.Cultiway.TacticalCombat.Movement.Observe",
            CombatActivityMovement.Advance => "Task.Unit.Cultiway.TacticalCombat.Movement.Advance",
            CombatActivityMovement.Reposition => "Task.Unit.Cultiway.TacticalCombat.Movement.Reposition",
            CombatActivityMovement.Regroup => "Task.Unit.Cultiway.TacticalCombat.Movement.Regroup",
            CombatActivityMovement.Retreat => "Task.Unit.Cultiway.TacticalCombat.Movement.Retreat",
            CombatActivityMovement.Assist => "Task.Unit.Cultiway.TacticalCombat.Movement.Assist",
            CombatActivityMovement.Protect => "Task.Unit.Cultiway.TacticalCombat.Movement.Protect",
            CombatActivityMovement.Hold => "Task.Unit.Cultiway.TacticalCombat.Movement.Hold",
            _ => string.Empty
        };
        string actionKey = activity.Action switch
        {
            CombatActivityAction.Ready => "Task.Unit.Cultiway.TacticalCombat.Action.Ready",
            CombatActivityAction.PrepareAttack => "Task.Unit.Cultiway.TacticalCombat.Action.PrepareAttack",
            CombatActivityAction.PrepareDefense => "Task.Unit.Cultiway.TacticalCombat.Action.PrepareDefense",
            CombatActivityAction.PrepareControl => "Task.Unit.Cultiway.TacticalCombat.Action.PrepareControl",
            CombatActivityAction.PrepareSupport => "Task.Unit.Cultiway.TacticalCombat.Action.PrepareSupport",
            CombatActivityAction.Attack => "Task.Unit.Cultiway.TacticalCombat.Action.Attack",
            CombatActivityAction.Defend => "Task.Unit.Cultiway.TacticalCombat.Action.Defend",
            CombatActivityAction.Control => "Task.Unit.Cultiway.TacticalCombat.Action.Control",
            CombatActivityAction.Support => "Task.Unit.Cultiway.TacticalCombat.Action.Support",
            _ => string.Empty
        };
        if (string.IsNullOrEmpty(movementKey))
        {
            movementKey = actionKey;
            actionKey = null;
        }

        segment = new ActorActivityPresentationSegment(movementKey, actionKey, startedAt);
        return !string.IsNullOrEmpty(movementKey);
    }

    /// <summary>
    /// 角色离开战术接管条件时释放自主计划，但保留冷却、观察以及外部仍可能使用的攻击目标。
    /// </summary>
    public static void ReleaseActorTakeover(Actor actor)
    {
        if (actor == null) return;
        if (ActorStates.TryGetValue(actor.getID(), out CombatActorRuntime runtime)) runtime.Exchange = null;
        if (runtime != null && (runtime.Plan != null || runtime.IsEngaged))
        {
            runtime.Plan = null;
            runtime.IsEngaged = false;
            runtime.Techniques = default;
            Watch(actor, runtime, 0);
            ClearStance(runtime);
            runtime.ExternalTargetDirty = false;
            runtime.NextPlanAt = 0d;
            runtime.NextActionAttemptAt = 0d;
            runtime.TargetPathFailures = 0;
            runtime.LastProgressAt = CurrentTime;
            runtime.LastProgressPosition = actor.current_position;
            actor.beh_actor_target = null;
            ResetDisplayedActivity(runtime);
            runtime.TouchRevision();
            CombatMovementService.Clear(
                actor,
                runtime,
                stopMovement: true,
                clearBearing: true);
        }
    }

    /// <summary>
    /// 为普通模拟路径同步执行一次到期规划。未到规划时间时只维持现有计划。
    /// </summary>
    public static bool PlanSynchronously(Actor actor)
    {
        if (!ShouldTakeOver(actor)) return IsEngaged(actor);
        return PlanOwned(actor);
    }

    /// <summary>普通批次与协作批次在相同入口准备战术快照，只在执行阶段选择调度方式。</summary>
    /// <param name="actor">已经核实战术接管权的人物。</param>
    private static bool PlanOwned(Actor actor)
    {
        CombatPlanningWorkItem item = PrepareOwned(actor);
        if (item == null) return IsEngaged(actor);
        item.Plan();
        item.Commit();
        return IsEngaged(actor);
    }

    /// <summary>
    /// 在 b2 阶段推进既有计划，必要时执行动作或触发无进展恢复。
    /// 返回 true 表示本帧已经出手或原地等待，应阻止后续 AI 行为；移动中的计划返回 false。
    /// </summary>
    public static bool TickExecution(Actor actor, float elapsed) =>
        ShouldTakeOver(actor) && ExecutePlan(actor, elapsed);

    /// <summary>主动参加同场协作时由该行动暂管出手权。</summary>
    internal static Func<Actor,bool> Coordinating;

    /// <summary>批次已经取得执行权，直接推进同一份战斗计划。</summary>
    private static bool ExecutePlan(Actor actor, float elapsed)
    {
        if (actor.isInWaterAndCantAttack())
        {
            if (IsEngaged(actor)) LeaveCombatInWater(actor);
            return false;
        }
        if (Coordinating?.Invoke(actor)==true) return true;
        if (!ActorStates.TryGetValue(actor.getID(), out CombatActorRuntime runtime))
        {
            if (actor.attack_target.isRekt()) return false;
            runtime = GetOrCreateActorState(actor);
        }

        if (CombatControl.Incapacitated(actor))
        {
            runtime.RecoveringControl = true;
            runtime.LastProgressAt = CurrentTime;
            return true;
        }
        if (runtime.RecoveringControl)
        {
            runtime.RecoveringControl = false;
            runtime.NextActionAttemptAt = 0;
            runtime.Exchange = null;
            RequestMovementRefresh(runtime, clearBearing: true);
            CombatControl.Trace(actor, null, "Recovered", 0);
        }
        ImportExternalTarget(actor, runtime);
        double instant = CurrentTime;
        if ((actor.has_attack_target || runtime.IsEngaged) && TryLinkedTechnique != null &&
            !ActorActionControl.IsBusy(actor.id) && actor.TryReadExtend(out var linked) && TryLinkedTechnique(linked))
        {
            // 独立法体仍按原计划检查并发资格。成功占用身体的动作不会被第二次接管。
            TryCastSpellVolley(actor, runtime, CurrentTime);
            runtime.LastProgressAt = CurrentTime;
            runtime.ActiveActionUse = CombatActionUse.Offense;
            runtime.ActionPresentationUntil = CurrentTime + TacticalCombatSettings.ActionPresentationDuration;
            return true;
        }
        if (runtime.ChoosingExchange || runtime.Exchange != null && TickExchange(actor, runtime, instant)) return true;
        if (instant >= runtime.NextRelay && TryRelay(actor, runtime, instant)) return true;
        // 站位提交时若正在蓄势，到离手的第一拍仍可以沿这一份有效计划换位。
        if (runtime.Plan is { HasEnemy: true, MovementCommand: CombatMovementCommand.Move } moving &&
            moving.PrimaryEnemy.Object == actor.attack_target && actor.attack_target is Actor opponent &&
            CurrentTime >= runtime.NextFootworkAt && !opponent.isRekt() && PrefersTechniques(actor.GetExtend(), opponent) &&
            CanEngageTarget(actor, opponent) && TryMoveWithLearnedStep(actor, runtime, moving, CurrentTime)) return true;
        if (instant >= runtime.NextSpellVolleyAt) TryCastSpellVolley(actor, runtime, instant);
        if (CombatMovementService.Tick(actor, runtime, instant))
        {
            runtime.LastProgressAt = CurrentTime;
            return true;
        }

        CombatPlan plan = runtime.Plan;
        if (plan == null || !plan.HasEnemy)
            return false;

        BaseSimObject enemy = plan.PrimaryEnemy.Object;
        if (!CanEngageTarget(actor, enemy))
        {
            RequestMovementRefresh(runtime, clearBearing: true);
            return false;
        }

        if (actor.attack_timer > 0f)
        {
            runtime.LastProgressAt = CurrentTime;
            return false;
        }

        UpdateProgress(actor, enemy, runtime);
        if (plan.ActionSequence.Length == 0) return false;
        double now = CurrentTime;
        if (now < runtime.NextActionAttemptAt) return false;

        bool attempted = false;
        bool hostileAttempted = false;
        bool pressureFirst = plan.Intent is not (CombatIntent.Protect or CombatIntent.Disengage);
        int passes = pressureFirst ? 2 : 1;
        for (int pass = 0; pass < passes; pass++)
        {
            for (int i = 0; i < plan.ActionSequence.Length; i++)
            {
                CombatPlannedAction plannedAction = plan.ActionSequence[i];
                CombatActionCandidate candidate = plannedAction.Candidate;
                if (candidate.Profile.CanCastConcurrently) continue;
                bool hostile = plannedAction.Use is
                    CombatActionUse.Offense or CombatActionUse.Control;
                if (pressureFirst && (pass == 0) != hostile) continue;

                BaseSimObject actionTarget = ResolveActionTarget(actor, plan, plannedAction);
                if (actionTarget.isRekt() ||
                    !IsWithinPlannedActionRange(actor, plan, plannedAction, actionTarget))
                    continue;

                attempted = true;
                hostileAttempted |= hostile;
                var context = new CombatActionExecutionContext(
                    actor.GetExtend(),
                    enemy,
                    actionTarget,
                    plannedAction.Use,
                    actionTarget.GetSimPos());
                CombatExecutionStatus result = CombatActionService.Execute(candidate, context);
                CombatDiagnostics.RecordExecution(result);
                if (result != CombatExecutionStatus.Started) continue;

                runtime.NextActionAttemptAt = 0d;
                runtime.TargetPathFailures = 0;
                runtime.LastProgressAt = now;
                runtime.ActiveActionUse = plannedAction.Use;
                runtime.ActionPresentationUntil = now +
                                                  TacticalCombatSettings.ActionPresentationDuration;
                if (i > 0) CombatDiagnostics.RecordFallbackActionStarted();

                bool protectPause = !hostile && plan.Intent == CombatIntent.Protect;
                return ApplyActionMovementConstraint(
                    actor,
                    runtime,
                    candidate,
                    now,
                    protectPause);
            }
        }

        if (hostileAttempted) CombatDiagnostics.RecordMissedHostileOpportunity();
        if (attempted)
        {
            runtime.NextActionAttemptAt = now + ResolveActionRetryDelay(actor, runtime.Revision);
            RequestDecisionRefresh(runtime);
        }

        return false;
    }

    private static bool ApplyActionMovementConstraint(
        Actor actor,
        CombatActorRuntime runtime,
        CombatActionCandidate action,
        double now,
        bool forceBriefPause)
    {
        if (forceBriefPause)
        {
            CombatMovementService.PauseBriefly(actor, runtime, now);
            return true;
        }

        switch (action.Profile.MovementMode)
        {
            case CombatActionMovementMode.BriefStop:
                CombatMovementService.PauseBriefly(actor, runtime, now);
                return true;
            case CombatActionMovementMode.StationaryDuringRecovery:
                if (action.Profile.RecoveryMode == CombatActionRecoveryMode.SharedAttack)
                    CombatMovementService.LockUntilRecovery(actor, runtime, now);
                else
                    CombatMovementService.PauseBriefly(actor, runtime, now);
                return true;
            default:
                return false;
        }
    }

    /// <summary>供平滑移动入口查询战术动作是否暂时冻结位移。</summary>
    internal static bool ShouldPauseMovement(Actor actor)
    {
        long id = actor.getID();
        return CombatControl.BlocksMovement(actor) ||
               ActorActionControl.StopsMovement(id) ||
               ActorStates.Count != 0 && ActorStates.TryGetValue(id, out CombatActorRuntime runtime) &&
               CombatMovementService.ShouldPause(runtime, CurrentTime);
    }

    /// <summary>让短促原地动作共用已有的世界时间停步记录，不建立另一套移动控制。</summary>
    /// <param name="actor">正在完成动作的角色。</param>
    /// <param name="duration">动作所需的剩余世界时间。</param>
    public static void HoldMovementForAction(Actor actor, float duration)
    {
        CombatActorRuntime runtime = GetOrCreateActorState(actor);
        runtime.MovementPausedUntil = Math.Max(runtime.MovementPausedUntil,
            CurrentTime + CombatNumeric.ToDouble(duration));
    }

    /// <summary>在格子边界落实战术层请求的平滑停步。</summary>
    internal static bool TryCompletePendingMovementStop(Actor actor)
    {
        return ActorStates.TryGetValue(actor.getID(), out CombatActorRuntime runtime) &&
               runtime.IsEngaged &&
               CombatMovementService.TryCompletePendingStopAtBoundary(actor, runtime);
    }

    /// <summary>
    /// 给协作模拟器准备一份主线程快照。返回 null 表示本轮无需重新规划。
    /// </summary>
    public static CombatPlanningWorkItem PreparePlanning(Actor actor) => ShouldTakeOver(actor) ? PrepareOwned(actor) : null;

    /// <summary>按当前仇恨和实际感知时钟判断，完整快照只为本轮能够规划的人物生成。</summary>
    /// <param name="actor">当前人物。</param>
    internal static CombatPlanningWorkItem PrepareOwned(Actor actor)
    {
        if (actor._update_done || actor._beh_skip && !IsEngaged(actor)) return null;
        // 进食、撤离等任务可能已禁止选敌，必须先释放挡住日常行为的交战状态。
        if (actor.isInWaterAndCantAttack())
        {
            if (IsEngaged(actor)) LeaveCombatInWater(actor);
            return null;
        }
        if (CombatControl.Incapacitated(actor) || actor.hasTag("frozen_ai") ||
            !actor.isAllowedToLookForEnemies() || actor._has_status_strange_urge)
            return null;

        double now = CurrentTime;
        ActorStates.TryGetValue(actor.getID(), out CombatActorRuntime runtime);
        if (runtime != null) ImportExternalTarget(actor, runtime);

        // 已在执行有效目标且尚未到期时，无需重复解析敌我、群组和全套候选。
        if (runtime is { ExternalTargetDirty: false, IsEngaged: true } && now < runtime.NextPlanAt &&
            actor._aggression_targets.Count == 0 && runtime.Plan?.PrimaryEnemy.Object == actor.attack_target &&
            !actor.attack_target.isRekt()) return null;
        bool active = HasActivePlanningReason(actor, runtime, now);
        if (active && runtime != null && !runtime.ExternalTargetDirty && now < runtime.NextPlanAt)
            return null;

        List<BaseSimObject> primaryCandidates = null;
        if (!active)
        {
            if (actor._timeout_targets > 0f) return null;
            actor._timeout_targets = ResolveDormantProbeInterval(actor);

            long probeStartedAt = StartPlanningMeasurement();
            EnemyFinderData enemyData = EnemiesFinder.findEnemiesFrom(
                actor.current_tile,
                actor.kingdom);
            primaryCandidates = enemyData.list;
            bool nearbyThreat = primaryCandidates.Count == 0 &&
                                CombatSpatialAwarenessIndex.HasRelevantThreat(actor, now);
            RecordPlanningMeasurement(
                "b3_findEnemyTarget.dormant_probe",
                probeStartedAt,
                primaryCandidates.Count);
            if (!nearbyThreat &&
                primaryCandidates.Count == 0 &&
                actor._aggression_targets.Count == 0)
                return null;
        }

        if (runtime == null)
        {
            runtime = GetOrCreateActorState(actor);
            ImportExternalTarget(actor, runtime);
        }

        runtime.ExternalTargetDirty = false;
        runtime.TouchRevision();
        CombatPlanningSnapshot snapshot = BuildSnapshot(
            actor,
            runtime,
            now,
            primaryCandidates);
        return new CombatPlanningWorkItem(actor, snapshot);
    }

    /// <summary>
    /// 供原版或其他 Mod 的直接 tryToAttack 调用使用；不启动自主规划，但沿用统一执行副作用。
    /// </summary>
    internal static bool TryExecuteImmediate(
        ActorExtend caster,
        BaseSimObject target,
        Action killAction,
        float bonusAreaEffect,
        bool doChecks)
    {
        Actor actor = caster.Base;
        if (ActorStates.TryGetValue(actor.id, out var choosing) && choosing.ChoosingExchange) return false;
        if (CombatControl.Incapacitated(actor)) return false;
        if (doChecks &&
            (actor.isInWaterAndCantAttack() || !actor.isAttackPossible()))
            return false;

        using var candidates = new ListPool<CombatActionCandidate>();
        using var choices = new ListPool<ImmediateActionChoice>();
        bool techniques = PrefersTechniques(caster, target);
        CombatActionService.Collect(caster, target, null, 1f, null, candidates);
        for (int i = 0; i < candidates.Count; i++)
        {
            CombatActionCandidate candidate = candidates[i];
            if (!candidate.IsReady) continue;
            CombatActionUse use;
            if (candidate.Profile.HasPurpose(CombatActionPurpose.Offense))
                use = CombatActionUse.Offense;
            else if (candidate.Profile.HasPurpose(CombatActionPurpose.Control))
                use = CombatActionUse.Control;
            else
                continue;
            BaseSimObject actionTarget = candidate.Profile.TargetMode ==
                                         ActiveAbilityTargetMode.Self
                ? actor
                : target;
            if (!IsWithinImmediateActionRange(actor, target, actionTarget, candidate))
                continue;
            float score = candidate.Profile.Power +
                          candidate.Profile.Control +
                          candidate.Profile.Utility +
                          candidate.Profile.BaseWeight * 0.1f;
            var history = choosing?.Techniques ?? default;
            if (techniques && candidate.IsTechnique && !candidate.ContactTechnique) score *= history.Variety(candidate);
            choices.Add(new ImmediateActionChoice(candidate, use, score, techniques ? history.Priority(candidate) : 0));
        }

        if (choices.Count == 0) return false;
        choices.Sort((left, right) => left.Priority == right.Priority
            ? right.Score.CompareTo(left.Score) : right.Priority.CompareTo(left.Priority));

        for (int i = 0; i < choices.Count; i++)
        {
            ImmediateActionChoice choice = choices[i];
            CombatActionCandidate candidate = choice.Candidate;
            BaseSimObject actionTarget = candidate.Profile.TargetMode ==
                                         ActiveAbilityTargetMode.Self
                ? actor
                : target;
            var context = new CombatActionExecutionContext(
                caster,
                target,
                actionTarget,
                choice.Use,
                actionTarget.GetSimPos(),
                killAction,
                bonusAreaEffect);
            CombatExecutionStatus result = CombatActionService.Execute(candidate, context);
            CombatDiagnostics.RecordExecution(result);
            if (result != CombatExecutionStatus.Started) continue;

            CombatActorRuntime runtime = GetOrCreateActorState(actor);
            ApplyActionMovementConstraint(actor, runtime, candidate, CurrentTime, false);
            if (i > 0) CombatDiagnostics.RecordFallbackActionStarted();
            return true;
        }

        CombatDiagnostics.RecordMissedHostileOpportunity();
        return false;
    }

    /// <summary>记录一次攻击尝试，包括最终无效或零伤害的攻击。</summary>
    public static void RecordAttackAttempt(BaseSimObject attacker, Actor target)
    {
        if (!TacticalCombatSettings.Enabled ||
            attacker.isRekt() ||
            !attacker.isActor() ||
            target.isRekt())
            return;
        Actor source = attacker.a;
        double now = CurrentTime;
        CombatActorRuntime sourceRuntime = GetOrCreateActorState(source);
        CombatObservation observation = CombatObservationService.RecordAttempt(
            sourceRuntime,
            source,
            target,
            now);
        PublishObservationToGroup(source, observation, now);

        CombatActorRuntime targetRuntime = GetOrCreateActorState(target);
        CombatObservation incomingObservation = CombatObservationService.ObserveVisible(
            targetRuntime,
            target,
            source,
            now);
        RecordIncomingThreat(
            source,
            target,
            targetRuntime,
            incomingObservation,
            0.2f,
            now);
        targetRuntime.Morale = Mathf.Clamp01(targetRuntime.Morale - 0.005f);
    }

    /// <summary>
    /// 记录已经启动但尚未结算的敌对动作。该入口只更新威胁关系，不增加命中尝试统计。
    /// </summary>
    public static void RecordThreateningAction(Actor attacker, Actor target)
    {
        if (!TacticalCombatSettings.Enabled ||
            attacker.isRekt() ||
            target.isRekt() ||
            attacker == target)
            return;

        double now = CurrentTime;
        CombatActorRuntime attackerRuntime = GetOrCreateActorState(attacker);
        CombatObservation observation = CombatObservationService.ObserveVisible(
            attackerRuntime,
            attacker,
            target,
            now);
        PublishObservationToGroup(attacker, observation, now);

        CombatActorRuntime targetRuntime = GetOrCreateActorState(target);
        CombatObservation incomingObservation = CombatObservationService.ObserveVisible(
            targetRuntime,
            target,
            attacker,
            now);
        RecordIncomingThreat(
            attacker,
            target,
            targetRuntime,
            incomingObservation,
            0.2f,
            now);
    }

    /// <summary>记录攻击的最终伤害结算，用于更新认知、士气和重新选策。</summary>
    public static void RecordDamageOutcome(
        BaseSimObject attacker,
        Actor target,
        float damage,
        bool ineffective)
    {
        if (!TacticalCombatSettings.Enabled ||
            attacker.isRekt() ||
            !attacker.isActor() ||
            target == null)
            return;
        Actor source = attacker.a;
        double now = CurrentTime;
        CombatActorRuntime sourceRuntime = GetOrCreateActorState(source);
        CombatObservation observation = CombatObservationService.RecordOutcome(
            sourceRuntime,
            source,
            target,
            Mathf.Max(0f, damage),
            ineffective,
            now);
        PublishObservationToGroup(source, observation, now);

        CombatActorRuntime targetRuntime = GetOrCreateActorState(target);
        float maxHealth = Mathf.Max(1f, target.getMaxHealth());
        float pressure = Mathf.Clamp01(Mathf.Max(0f, damage) / maxHealth);
        CombatObservation incomingObservation = CombatObservationService.ObserveVisible(
            targetRuntime,
            target,
            source,
            now);
        RecordIncomingThreat(
            source,
            target,
            targetRuntime,
            incomingObservation,
            Mathf.Clamp01(0.2f + pressure),
            now);
        targetRuntime.Morale = Mathf.Clamp01(
            targetRuntime.Morale - pressure * 0.45f - (ineffective ? 0f : 0.01f));
        sourceRuntime.Morale = Mathf.Clamp01(
            sourceRuntime.Morale + (damage > 0f ? 0.015f : -0.005f));
    }

    /// <summary>通知战斗层某角色的寻路失败，并在重复失败后更换目标。</summary>
    public static bool ReportPathFailure(Actor actor)
    {
        if (!ShouldTakeOver(actor) ||
            !ActorStates.TryGetValue(actor.getID(), out CombatActorRuntime runtime) ||
            !runtime.IsEngaged)
            return false;

        CombatDiagnostics.RecordPathFailure();
        runtime.TargetPathFailures++;
        if (runtime.TargetPathFailures >= 3 && runtime.Plan?.HasEnemy == true)
        {
            runtime.IgnoredTargetId = runtime.Plan.PrimaryEnemy.Id;
            runtime.IgnoreCurrentTargetUntil = CurrentTime + 3d;
            runtime.Plan = null;
            Watch(actor, runtime, 0);
            ClearStance(runtime);
            actor.clearAttackTarget();
            CombatMovementService.Clear(
                actor,
                runtime,
                stopMovement: true,
                clearBearing: true);
            runtime.TargetPathFailures = 0;
        }

        RequestMovementRefresh(runtime, clearBearing: false);
        return true;
    }

    /// <summary>移除角色运行时，避免死亡或销毁后的引用继续存活。</summary>
    public static void RemoveActor(Actor actor)
    {
        if (actor == null) return;
        long id = actor.getID();
        if (ActorStates.TryGetValue(id, out var current)) Watch(actor, current, 0);
        ActorStates.Remove(id);
        WakeObservers(id);
        watchers.Remove(id);
    }

    /// <summary>判断具体动作的独立冷却是否结束。</summary>
    public static bool IsActionReady(Actor actor, CombatActionKey key)
    {
        if (actor == null || !ActorStates.TryGetValue(actor.getID(), out CombatActorRuntime runtime)) return true;
        if (runtime.Techniques.BasicAttackAfter > 0d && key.ProviderId == PhysicalCombatActionProvider.ProviderId &&
            CurrentTime < runtime.Techniques.BasicAttackAfter) return false;
        return !runtime.Cooldowns.TryGetValue(key, out double readyAt) || readyAt <= CurrentTime;
    }

    /// <summary>为具体动作写入独立冷却，不影响同资产上的其他能力实例。</summary>
    public static void StartActionCooldown(
        Actor actor,
        CombatActionKey key,
        float duration)
    {
        if (actor == null || duration <= 0f) return;
        CombatActorRuntime runtime = GetOrCreateActorState(actor);
        double readyAt = CurrentTime + duration;
        if (!runtime.Cooldowns.TryGetValue(key, out double current) || current < readyAt)
            runtime.Cooldowns[key] = readyAt;
    }

    /// <summary>设置军队临时战斗指令；持续时间小于等于零表示保持到外部再次修改。</summary>
    public static void SetDirective(
        Army army,
        CombatDirective directive,
        float durationSeconds = 0f)
    {
        if (army == null) return;
        var provider = ArmyCombatGroupProvider.Instance;
        var key = new CombatGroupKey(provider.Id, army.id);
        CombatGroupRuntime runtime = GetOrCreateGroupState(key, provider);
        runtime.Directive = directive;
        runtime.DirectiveExpiresAt = durationSeconds > 0f
            ? CurrentTime + durationSeconds
            : double.MaxValue;
        RequestGroupReplan(
            runtime,
            clearPlans: directive == CombatDirective.Retreat,
            stopMovement: directive == CombatDirective.Retreat);
    }

    internal static void Commit(Actor actor, CombatPlanningSnapshot snapshot, CombatPlan plan)
    {
        // 诊断轨迹只在主线程提交阶段写入，避免所有规划工作线程争用同一把锁。
        CombatDiagnostics.RecordPlan(snapshot, plan);
        if (!ShouldTakeOver(actor) ||
            actor._update_done ||
            actor._beh_skip && !IsEngaged(actor) ||
            !ActorStates.TryGetValue(actor.getID(), out CombatActorRuntime runtime) ||
            runtime.Revision != snapshot.Revision)
        {
            CombatDiagnostics.RecordCommit(false);
            return;
        }

        if (Vector2.Distance(actor.current_position, snapshot.Position) > 2f)
        {
            RequestDecisionRefresh(runtime);
            CombatDiagnostics.RecordCommit(false);
            return;
        }

        if (plan?.HasEnemy == true &&
            (snapshot.CommittedTargetId == 0 ||
             plan.PrimaryEnemy.Id != snapshot.CommittedTargetId ||
             !HasValidHostileBindings(plan)))
        {
            CombatDiagnostics.RecordTargetBindingMismatch();
            RequestDecisionRefresh(runtime);
            CombatDiagnostics.RecordCommit(false);
            return;
        }

        CombatDiagnostics.RecordCommit(true);

        double now = CurrentTime;
        CombatPlan previousPlan = runtime.Plan;
        runtime.Plan = plan;
        runtime.NextPlanAt = now + ResolvePlanInterval(actor, snapshot.HighFidelity, snapshot.Revision);
        if (plan == null ||
            !plan.HasEnemy ||
            !CanEngageTarget(actor, plan.PrimaryEnemy.Object))
        {
            UpdateArmyRout(actor, default, true);
            if (runtime.IsEngaged &&
                previousPlan?.HasEnemy == true &&
                previousPlan.PrimaryEnemy.Object == actor.attack_target &&
                !actor.attack_target.isRekt() &&
                CanEngageTarget(actor, actor.attack_target))
            {
                if (runtime.LostContactSince <= 0d) runtime.LostContactSince = now;
                if (now - runtime.LostContactSince < TacticalCombatSettings.LostContactGrace)
                {
                    runtime.Plan = previousPlan;
                    runtime.NextPlanAt = now + 0.2d;
                    return;
                }
            }

            LeaveCombat(actor, runtime);
            actor._timeout_targets = Mathf.Max(
                actor._timeout_targets,
                ResolveDormantProbeInterval(actor));
            return;
        }

        BaseSimObject enemy = plan.PrimaryEnemy.Object;
        runtime.LostContactSince = 0d;
        // 第一次接手撤销旧差事，交锋期间由运行时持有执行权，无须持续向原版派发占位任务。
        if (!runtime.IsEngaged && actor.hasTask()) actor.cancelAllBeh();
        runtime.IsEngaged = true;
        Watch(actor, runtime, enemy.getID());
        UpdateStance(runtime, plan);
        actor.setAttackTarget(enemy);
        actor.beh_actor_target = enemy;
        RallyCompanion?.Invoke(actor);

        if (UpdateArmyRout(actor, plan.Outcome, false))
        {
            runtime.Plan = null;
            CombatMovementService.Clear(
                actor,
                runtime,
                stopMovement: true,
                clearBearing: false);
            return;
        }

        if (ActorActionControl.StopsMovement(actor.id) || CombatControl.BlocksMovement(actor) ||
            FlyingStep?.Invoke(actor) == true) return;
        if (snapshot.PreferTechniques && plan.MovementCommand == CombatMovementCommand.Move)
        {
            RememberFlank(runtime, plan, actor.current_position);
            if (TryMoveWithLearnedStep(actor, runtime, plan, now)) return;
        }
        CombatMovementService.Apply(actor, runtime, snapshot, plan, now);
    }

    private static bool CanReachAirborneTarget(Actor actor)
    {
        if (actor.hasRangeAttack() || actor.hasSpells()) return true;
        ActorExtend caster = actor.GetExtend();
        using var handles = new ListPool<ActiveAbilityHandle>();
        ActiveAbilityService.Collect(caster, handles);
        for (int i = 0; i < handles.Count; i++)
        {
            ActiveAbilityHandle handle = handles[i];
            if ((ActiveAbilityService.GetChannels(caster, handle) & ActiveAbilityChannel.Combat) == 0)
                continue;
            ActiveAbilityTacticalProfile tactical =
                ActiveAbilityService.ResolveTacticalProfile(caster, handle, actor);
            if (tactical.Offensive <= 0f && tactical.Control <= 0f) continue;
            float reach = Mathf.Max(
                ActiveAbilityService.ResolveRange(caster, handle),
                ActiveAbilityService.ResolveEffectRadius(caster, handle));
            if (reach > 2f) return true;
        }

        return false;
    }

    private static CombatPlanningSnapshot BuildSnapshot(
        Actor actor,
        CombatActorRuntime runtime,
        double now,
        IReadOnlyList<BaseSimObject> primaryCandidates)
    {
        bool highFidelity = IsHighFidelity(actor);
        int enemyCap = highFidelity ? 12 : 6;
        // Self 不在 Allies 中，因此友军上限必须比敌军少一，双方局部样本才代表相同规模。
        int allyCap = enemyCap - 1;
        int positionCap = highFidelity ? 16 : 8;
        RemoveExpiredRuntimeEntries(runtime, now);
        RecoverActorMorale(runtime, now);
        CleanupStaleGroupStates(now);

        TryGetExistingGroupState(actor, out CombatGroupRuntime armyRuntime);
        CombatDirective directive = ResolveDirective(actor, armyRuntime, now);
        float selfPower = ResolveActualPower(actor);
        var snapshot = new CombatPlanningSnapshot
        {
            ActorId = actor.getID(),
            Revision = runtime.Revision,
            Position = actor.current_position,
            HealthRatio = ResolveHealthRatio(actor),
            StaminaRatio = actor.data.stamina / Mathf.Max(1f, actor.getMaxStamina()),
            ManaRatio = actor.data.mana / Mathf.Max(1f, actor.getMaxMana()),
            SelfPower = selfPower,
            Morale = runtime.Morale,
            Aggression = Mathf.Clamp01(actor.stats["personality_aggression"]),
            Rationality = Mathf.Clamp(actor.stats["personality_rationality"], -1f, 1f),
            FormationCohesion = 1f,
            CurrentTargetId = runtime.CurrentTargetId,
            CurrentActionKey = runtime.Plan?.PrimaryAction?.Key,
            CurrentActionUse = runtime.Plan?.PrimaryActionUse ?? CombatActionUse.None,
            CurrentStanceKey = runtime.StanceTargetId == runtime.CurrentTargetId
                ? runtime.StanceActionKey
                : null,
            CurrentIntent = runtime.Plan?.Intent ?? CombatIntent.None,
            CanReachAirborneTarget = CanReachAirborneTarget(actor),
            CanRetreat = CanRetreat(actor),
            HighFidelity = highFidelity,
            GroupRouted = armyRuntime?.Routed ?? false,
            Directive = directive
        };

        long threatStartedAt = StartPlanningMeasurement();
        Dictionary<long, CombatThreatContext> threatContexts = CollectRelevantThreats(
            actor,
            runtime,
            armyRuntime,
            now);
        RecordPlanningMeasurement(
            "b3_findEnemyTarget.snapshot_threats",
            threatStartedAt,
            threatContexts.Count);

        long enemyStartedAt = StartPlanningMeasurement();
        List<BaseSimObject> enemyObjects = CollectEnemyObjects(
            actor,
            runtime,
            armyRuntime,
            threatContexts,
            directive,
            enemyCap,
            now,
            primaryCandidates,
            out int scannedEnemies,
            out HashSet<long> visibleEnemyIds);
        RecordPlanningMeasurement(
            "b3_findEnemyTarget.snapshot_enemies",
            enemyStartedAt,
            scannedEnemies);
        if (enemyObjects.Count == 0) return snapshot;

        long allyGroupStartedAt = StartPlanningMeasurement();
        armyRuntime = ResolveGroupState(actor, now);
        directive = ResolveDirective(actor, armyRuntime, now);
        snapshot.GroupRouted = armyRuntime?.Routed ?? false;
        snapshot.Directive = directive;
        long preferredThreatenedAllyId = ResolvePreferredThreatenedAllyId(
            threatContexts,
            actor.getID());
        using var nearbyAllies = new ListPool<Actor>();
        CollectNearbyCombatAllies(
            actor,
            nearbyAllies,
            allyCap,
            preferredThreatenedAllyId,
            out int scannedAllies);
        for (int i = 0; i < enemyObjects.Count; i++)
        {
            if (enemyObjects[i].isActor()) nearbyAllies.Remove(enemyObjects[i].a);
        }

        CombatantSnapshot[] allies = BuildAllySnapshots(actor, nearbyAllies);
        snapshot.FormationCohesion = ResolveFormationCohesion(snapshot.Position, allies);
        RecordPlanningMeasurement(
            "b3_findEnemyTarget.snapshot_allies_army",
            allyGroupStartedAt,
            scannedAllies);

        long actionStartedAt = StartPlanningMeasurement();
        CombatantSnapshot[] enemies = BuildEnemySnapshots(
            actor,
            runtime,
            armyRuntime,
            enemyObjects,
            visibleEnemyIds,
            threatContexts,
            snapshot.Obstacles,
            now);
        snapshot.Enemies = enemies;
        snapshot.Allies = allies;

        float hostilePower = 0f;
        for (int i = 0; i < enemies.Length; i++) hostilePower += enemies[i].EstimatedPower;
        float threatRatio = hostilePower / Mathf.Max(0.01f, selfPower);
        snapshot.WeaponDistance = WeaponDistance?.Invoke(actor.GetExtend()) ?? 0f;
        if (runtime.Plan is { ClosingForStrike: true, PositioningProfile: { } close })
            snapshot.PreviousStrikeRange = close.MaxRange;
        int actionCap = highFidelity ? 16 : 8;
        if (!CombatPlanner.TrySelectPrimaryEnemy(
                snapshot,
                out CombatantSnapshot committedEnemy,
                PriorityOpponent?.Invoke(actor)?.id ?? 0))
            return snapshot;

        Actor committedAlly = ResolvePreferredAlly(
            allies,
            committedEnemy.ThreatenedAllyId);
        CombatActionCandidate[] actionArray = CollectPlanningActions(
            actor,
            committedEnemy,
            committedAlly,
            threatRatio,
            nearbyAllies,
            actionCap,
            runtime);
        snapshot.PreferTechniques = PrefersTechniques(actor.GetExtend(), committedEnemy.Object);
        ReadFootwork(snapshot, runtime, committedEnemy, actionArray, now, visibleEnemyIds.Contains(committedEnemy.Id),
            snapshot.PreferTechniques && ReadRoutes(actor, runtime));
        snapshot.Techniques = runtime.Techniques;
        snapshot.Actions = actionArray;
        snapshot.CommittedTargetId = committedEnemy.Id;

        Vector2 engagementBearing = CombatMovementService.ResolveEngagementBearing(
            actor,
            runtime,
            committedEnemy);
        CombatPositionCandidate[] positions = BuildPositionCandidates(
            actor,
            committedEnemy,
            allies,
            enemies,
            actionArray,
            snapshot.Obstacles,
            engagementBearing,
            positionCap,
            snapshot.PreferTechniques,
            snapshot.TargetLead,
            directive,
            armyRuntime?.Routed ?? false);
        snapshot.Positions = positions;
        RecordPlanningMeasurement(
            "b3_findEnemyTarget.snapshot_actions_positions",
            actionStartedAt,
            actionArray.Length + positions.Length + snapshot.Obstacles.Length);
        return snapshot;
    }

    /// <summary>收集此人实际拥有的能力，为有限规划保留关键用途和轮换位置。</summary>
    /// <param name="actor">自主交战的人物。</param>
    /// <param name="enemy">已确定的敌人。</param>
    /// <param name="preferredAlly">本轮优先援助的人物。</param>
    /// <param name="threatRatio">附近威胁与自身能力的比例。</param>
    /// <param name="nearbyAllies">已收集的附近友军。</param>
    /// <param name="cap">单次规划最多采用的能力数。</param>
    /// <param name="runtime">主线程维护的个人轮换记录。</param>
    private static CombatActionCandidate[] CollectPlanningActions(
        Actor actor,
        CombatantSnapshot enemy,
        Actor preferredAlly,
        float threatRatio,
        IReadOnlyList<Actor> nearbyAllies,
        int cap,
        CombatActorRuntime runtime)
    {
        using var actions = new ListPool<CombatActionCandidate>();
        if (!enemy.Object.isRekt())
        {
            CombatActionService.Collect(
                actor.GetExtend(),
                enemy.Object,
                preferredAlly,
                threatRatio,
                nearbyAllies,
                actions);
        }

        return LimitActions(actions, cap, ref runtime.ActionCandidateOffset);
    }

    /// <summary>
    /// 合并个人受袭、战斗群组共享与同国近邻的近期威胁。结果按攻击者去重，避免同一目标重复进入快照。
    /// </summary>
    private static Dictionary<long, CombatThreatContext> CollectRelevantThreats(
        Actor actor,
        CombatActorRuntime runtime,
        CombatGroupRuntime armyRuntime,
        double now)
    {
        var result = new Dictionary<long, CombatThreatContext>();
        AddRelevantThreats(
            actor,
            runtime.IncomingThreats,
            CombatThreatSource.Personal,
            float.MaxValue,
            now,
            result,
            allowPersonalHostility: true);

        if (armyRuntime != null)
        {
            AddRelevantThreats(
                actor,
                armyRuntime.SharedThreats,
                CombatThreatSource.Group,
                TacticalCombatSettings.GroupAssistRadius,
                now,
                result,
                allowPersonalHostility: false);
        }

        using var nearbySignals = new ListPool<CombatThreatSignal>();
        CombatSpatialAwarenessIndex.CopyRelevantThreats(actor, now, nearbySignals);
        for (int i = 0; i < nearbySignals.Count; i++)
        {
            CombatThreatSignal signal = nearbySignals[i];
            var candidate = new CombatThreatContext(
                signal,
                CombatThreatSource.NearbyAlly);
            if (!result.TryGetValue(signal.AttackerId, out CombatThreatContext current) ||
                ShouldReplaceThreat(current, candidate))
                result[signal.AttackerId] = candidate;
        }

        return result;
    }

    /// <summary>筛选指定来源中仍新鲜、合法且位于响应半径内的威胁。</summary>
    private static void AddRelevantThreats(
        Actor actor,
        IReadOnlyDictionary<CombatThreatKey, CombatThreatSignal> source,
        CombatThreatSource threatSource,
        float radius,
        double now,
        IDictionary<long, CombatThreatContext> output,
        bool allowPersonalHostility)
    {
        float radiusSquared = radius * radius;
        foreach (CombatThreatSignal signal in source.Values)
        {
            if (!IsUsableThreatSignal(actor, signal, allowPersonalHostility, now)) continue;
            if (radius < float.MaxValue)
            {
                float victimDistance = Toolbox.SquaredDistVec2Float(
                    actor.current_position,
                    signal.VictimPosition);
                float attackerDistance = Toolbox.SquaredDistVec2Float(
                    actor.current_position,
                    signal.AttackerPosition);
                if (victimDistance > radiusSquared && attackerDistance > radiusSquared)
                    continue;
            }

            var candidate = new CombatThreatContext(signal, threatSource);
            if (!output.TryGetValue(signal.AttackerId, out CombatThreatContext current) ||
                ShouldReplaceThreat(current, candidate))
                output[signal.AttackerId] = candidate;
        }
    }

    /// <summary>验证威胁关系本身，不在这里执行目标阵营判断。</summary>
    private static bool IsUsableThreatSignal(
        Actor actor,
        CombatThreatSignal signal,
        bool allowPersonalHostility,
        double now)
    {
        if (signal == null ||
            signal.Attacker.isRekt() ||
            signal.Victim.isRekt() ||
            now - signal.LastThreatAt > TacticalCombatSettings.ThreatLifetime)
            return false;
        if (signal.Victim != actor && signal.Victim.kingdom != actor.kingdom) return false;
        return allowPersonalHostility || IsGroupHostileTarget(actor, signal.Attacker);
    }

    /// <summary>个人威胁优先于战斗群组和近邻，同来源时保留更严重或更新的记录。</summary>
    private static bool ShouldReplaceThreat(
        CombatThreatContext current,
        CombatThreatContext candidate)
    {
        int currentPriority = ResolveThreatSourcePriority(current.Source);
        int candidatePriority = ResolveThreatSourcePriority(candidate.Source);
        if (currentPriority != candidatePriority) return candidatePriority < currentPriority;
        if (!Mathf.Approximately(current.Signal.Severity, candidate.Signal.Severity))
            return candidate.Signal.Severity > current.Signal.Severity;
        return candidate.Signal.LastThreatAt > current.Signal.LastThreatAt;
    }

    /// <summary>返回越小越优先的威胁来源顺序。</summary>
    private static int ResolveThreatSourcePriority(CombatThreatSource source)
    {
        return source switch
        {
            CombatThreatSource.Personal => 0,
            CombatThreatSource.Group => 1,
            CombatThreatSource.NearbyAlly => 2,
            _ => 3
        };
    }

    /// <summary>选择最应被保留在友军快照中的受援者。</summary>
    private static long ResolvePreferredThreatenedAllyId(
        IReadOnlyDictionary<long, CombatThreatContext> threats,
        long actorId)
    {
        long result = 0;
        float severity = float.MinValue;
        double time = double.MinValue;
        foreach (CombatThreatContext context in threats.Values)
        {
            CombatThreatSignal signal = context.Signal;
            if (signal.VictimId == actorId) continue;
            if (signal.Severity < severity ||
                Mathf.Approximately(signal.Severity, severity) && signal.LastThreatAt <= time)
                continue;
            result = signal.VictimId;
            severity = signal.Severity;
            time = signal.LastThreatAt;
        }

        return result;
    }

    private static List<BaseSimObject> CollectEnemyObjects(
        Actor actor,
        CombatActorRuntime runtime,
        CombatGroupRuntime armyRuntime,
        IReadOnlyDictionary<long, CombatThreatContext> threatContexts,
        CombatDirective directive,
        int cap,
        double now,
        IReadOnlyList<BaseSimObject> primaryCandidates,
        out int scannedCandidates,
        out HashSet<long> visibleEnemyIds)
    {
        var selected = new List<EnemyCandidateEntry>(cap);
        scannedCandidates = 0;
        AddEnemyCandidate(
            actor,
            actor.attack_target,
            runtime,
            armyRuntime,
            threatContexts,
            now,
            explicitlyVisible: false,
            cap,
            selected,
            ref scannedCandidates);

        foreach (CombatThreatContext context in threatContexts.Values)
        {
            AddEnemyCandidate(
                actor,
                context.Signal.Attacker,
                runtime,
                armyRuntime,
                threatContexts,
                now,
                explicitlyVisible: false,
                cap,
                selected,
                ref scannedCandidates);
        }

        if (runtime.ReportedContact is { } report && ReportedFor(runtime, report.TargetId, now) != null)
            AddEnemyCandidate(actor, report.TargetObject, runtime, armyRuntime, threatContexts, now,
                explicitlyVisible: false, cap, selected, ref scannedCandidates);

        IReadOnlyList<BaseSimObject> primary = primaryCandidates ??
                                               EnemiesFinder.findEnemiesFrom(
                                                       actor.current_tile,
                                                       actor.kingdom)
                                                   .list;
        for (int i = 0; i < primary.Count; i++)
        {
            AddEnemyCandidate(
                actor,
                primary[i],
                runtime,
                armyRuntime,
                threatContexts,
                now,
                explicitlyVisible: true,
                cap,
                selected,
                ref scannedCandidates);
        }

        foreach (long targetId in actor._aggression_targets)
        {
            AddEnemyCandidate(
                actor,
                World.world.units.get(targetId),
                runtime,
                armyRuntime,
                threatContexts,
                now,
                explicitlyVisible: false,
                cap,
                selected,
                ref scannedCandidates);
        }

        foreach (long attackerId in runtime.RecentAttackers.Keys)
        {
            AddEnemyCandidate(
                actor,
                World.world.units.get(attackerId),
                runtime,
                armyRuntime,
                threatContexts,
                now,
                explicitlyVisible: false,
                cap,
                selected,
                ref scannedCandidates);
        }

        if (armyRuntime != null &&
            directive is CombatDirective.Attack or CombatDirective.Protect)
        {
            foreach (CombatObservation observation in armyRuntime.SharedObservations.Values)
            {
                if (observation.Confidence <= 0.05f ||
                    now - observation.LastLocationAt >
                    TacticalCombatSettings.TacticalLocationLifetime)
                    continue;
                AddEnemyCandidate(
                    actor,
                    observation.TargetObject,
                    runtime,
                    armyRuntime,
                    threatContexts,
                    now,
                    explicitlyVisible: false,
                    cap,
                    selected,
                    ref scannedCandidates);
            }
        }

        var result = new List<BaseSimObject>(selected.Count);
        visibleEnemyIds = new HashSet<long>();
        for (int i = 0; i < selected.Count; i++)
        {
            EnemyCandidateEntry entry = selected[i];
            result.Add(entry.Object);
            if (entry.Visible) visibleEnemyIds.Add(entry.Id);
        }

        return result;
    }

    /// <summary>返回有界选择时允许角色掌握的目标位置，避免不可见目标按实时坐标获得优先级。</summary>
    private static Vector2 ResolveKnownPosition(
        BaseSimObject target,
        bool visible,
        CombatActorRuntime runtime,
        CombatGroupRuntime armyRuntime, double now)
    {
        long targetId = target.getID();
        if (visible) return target.current_position;
        if (ReportedFor(runtime, targetId, now) is { } report) return report.LastPosition;
        if (runtime.Observations.TryGetValue(targetId, out CombatObservation personal))
            return personal.LastPosition;
        if (armyRuntime != null &&
            armyRuntime.SharedObservations.TryGetValue(targetId, out CombatObservation shared))
            return shared.LastPosition;
        return target.current_position;
    }

    /// <summary>按原版最终攻击资格验证候选目标，并插入固定容量的优先队列。</summary>
    private static void AddEnemyCandidate(
        Actor actor,
        BaseSimObject candidate,
        CombatActorRuntime runtime,
        CombatGroupRuntime armyRuntime,
        IReadOnlyDictionary<long, CombatThreatContext> threatContexts,
        double now,
        bool explicitlyVisible,
        int cap,
        List<EnemyCandidateEntry> output,
        ref int scannedCandidates)
    {
        scannedCandidates++;
        if (!CanEngageTarget(actor, candidate)) return;
        long id = candidate.getID();
        if (runtime.IgnoreCurrentTargetUntil > now &&
            runtime.IgnoredTargetId == id)
            return;
        if (actor.shouldIgnoreTarget(candidate)) return;

        bool visible = explicitlyVisible || IsInsideSightChunks(actor, candidate);
        bool hasThreat = threatContexts.TryGetValue(id, out CombatThreatContext threat);
        bool current = !actor.attack_target.isRekt() && actor.attack_target.getID() == id;
        bool recent = runtime.RecentAttackers.ContainsKey(id);
        int priority = current
            ? 0
            : hasThreat
                ? 1 + ResolveThreatSourcePriority(threat.Source)
                : recent
                    ? 5
                    : 6;
        float severity = hasThreat ? threat.Signal.Severity : 0f;
        Vector2 knownPosition = hasThreat && !visible
            ? threat.Signal.AttackerPosition
            : ResolveKnownPosition(candidate, visible, runtime, armyRuntime, now);
        var entry = new EnemyCandidateEntry(
            candidate,
            id,
            visible,
            priority,
            severity,
            Toolbox.SquaredDistVec2Float(actor.current_position, knownPosition));

        for (int i = 0; i < output.Count; i++)
        {
            if (output[i].Id != id) continue;
            EnemyCandidateEntry previous = output[i];
            entry.Visible |= previous.Visible;
            output.RemoveAt(i);
            break;
        }

        InsertEnemyCandidate(output, entry, cap);
    }

    /// <summary>按优先来源、严重度与距离将候选插入至最多 cap 项的有序列表。</summary>
    private static void InsertEnemyCandidate(
        List<EnemyCandidateEntry> output,
        EnemyCandidateEntry candidate,
        int cap)
    {
        int index = 0;
        while (index < output.Count && CompareEnemyCandidates(output[index], candidate) <= 0)
            index++;
        if (index >= cap) return;
        output.Insert(index, candidate);
        if (output.Count > cap) output.RemoveAt(output.Count - 1);
    }

    /// <summary>比较两个候选；返回负数表示 left 应排在 right 前面。</summary>
    private static int CompareEnemyCandidates(
        EnemyCandidateEntry left,
        EnemyCandidateEntry right)
    {
        int priority = left.Priority.CompareTo(right.Priority);
        if (priority != 0) return priority;
        int severity = right.Severity.CompareTo(left.Severity);
        if (severity != 0) return severity;
        int distance = left.DistanceSquared.CompareTo(right.DistanceSquared);
        if (distance != 0) return distance;
        return left.Id.CompareTo(right.Id);
    }

    /// <summary>判断候选是否位于原版单位区块视野内。</summary>
    private static bool IsInsideSightChunks(Actor actor, BaseSimObject candidate)
    {
        if (actor.current_tile == null || candidate.current_tile == null) return false;
        int range = SimGlobals.m.unit_chunk_sight_range;
        return Math.Abs(actor.current_tile.chunk.x - candidate.current_tile.chunk.x) <= range &&
               Math.Abs(actor.current_tile.chunk.y - candidate.current_tile.chunk.y) <= range;
    }

    private static CombatantSnapshot[] BuildEnemySnapshots(
        Actor actor,
        CombatActorRuntime runtime,
        CombatGroupRuntime armyRuntime,
        IReadOnlyList<BaseSimObject> enemies,
        ISet<long> visibleEnemyIds,
        IReadOnlyDictionary<long, CombatThreatContext> threatContexts,
        IReadOnlyList<CombatObstacleSnapshot> obstacles,
        double now)
    {
        var result = new CombatantSnapshot[enemies.Count];
        for (int i = 0; i < enemies.Count; i++)
        {
            BaseSimObject enemy = enemies[i];
            bool visible = visibleEnemyIds.Contains(enemy.getID());
            bool hasThreat = threatContexts.TryGetValue(
                enemy.getID(),
                out CombatThreatContext threatContext);
            CombatObservation observation = !visible && !hasThreat ? ReportedFor(runtime, enemy.getID(), now) : null;
            observation ??= visible || !hasThreat
                ? CombatObservationService.ResolveKnown(
                    runtime,
                    armyRuntime,
                    actor,
                    enemy,
                    now,
                    visible)
                : null;
            Vector2 knownPosition = visible
                ? enemy.current_position
                : hasThreat
                    ? threatContext.Signal.AttackerPosition
                    : observation.LastPosition;
            float healthRatio = visible
                ? ResolveHealthRatio(enemy)
                : hasThreat
                    ? threatContext.Signal.AttackerHealthRatio
                    : observation.LastHealthRatio;
            float estimatedPower = hasThreat && !visible
                ? threatContext.Signal.AttackerPower
                : observation.EstimatedPower;
            float confidence = hasThreat && !visible
                ? threatContext.Signal.Confidence
                : observation.Confidence;
            float size = hasThreat && !visible
                ? threatContext.Signal.AttackerSize
                : observation.LastSize;
            bool airborne = hasThreat && !visible
                ? threatContext.Signal.AttackerAirborne
                : observation.LastAirborne;
            bool attackingPlanner = visible &&
                                    enemy.isActor() &&
                                    enemy.a.has_attack_target &&
                                    enemy.a.attack_target == actor;
            result[i] = new CombatantSnapshot(
                enemy,
                i,
                enemy.getID(),
                knownPosition,
                healthRatio,
                estimatedPower,
                confidence,
                size,
                enemy.isActor(),
                airborne,
                runtime.RecentAttackers.TryGetValue(enemy.getID(), out double attackedAt) &&
                now - attackedAt <= TacticalCombatSettings.TacticalLocationLifetime,
                attackingPlanner,
                !CombatPlanner.IsShotBlocked(
                    actor.current_position,
                    knownPosition,
                    obstacles),
                hasThreat ? threatContext.Signal.VictimId : 0,
                hasThreat ? threatContext.Signal.VictimPosition : default,
                hasThreat ? threatContext.Signal.Severity : 0f,
                hasThreat ? threatContext.Source : CombatThreatSource.None);
        }

        return result;
    }

    /// <summary>从同阵营区块列表中保留最近的固定数量友军，避免密集战场构造并排序完整列表。</summary>
    private static void CollectNearbyCombatAllies(
        Actor actor,
        ListPool<Actor> output,
        int cap,
        long preferredThreatenedAllyId,
        out int scannedCandidates)
    {
        scannedCandidates = 0;
        if (cap <= 0 || actor.current_tile == null || actor.kingdom == null) return;
        float radiusSquared = TacticalCombatSettings.LocalCombatRadius *
                              TacticalCombatSettings.LocalCombatRadius;
        int chunkRange = CombatNumeric.CeilToInt(
            TacticalCombatSettings.LocalCombatRadius / MapChunkTileSize);
        MapChunk origin = actor.current_tile.chunk;
        long kingdomId = actor.kingdom.id;
        Actor preferred = null;
        for (int y = origin.y - chunkRange; y <= origin.y + chunkRange; y++)
        {
            for (int x = origin.x - chunkRange; x <= origin.x + chunkRange; x++)
            {
                MapChunk chunk = World.world.map_chunk_manager.get(x, y);
                if (chunk == null || !chunk.objects.kingdoms.Contains(kingdomId)) continue;
                List<Actor> units = chunk.objects.getUnits(kingdomId);
                for (int i = 0; i < units.Count; i++)
                {
                    Actor candidate = units[i];
                    scannedCandidates++;
                    if (!IsEligibleNearbyAlly(actor, candidate, radiusSquared)) continue;
                    if (candidate.getID() == preferredThreatenedAllyId) preferred = candidate;
                    InsertNearbyAlly(actor, candidate, output, cap);
                }
            }
        }

        if (preferred == null) return;
        for (int i = 0; i < output.Count; i++)
        {
            if (output[i] == preferred) return;
        }

        if (output.Count >= cap) output.RemoveAt(output.Count - 1);
        InsertNearbyAlly(actor, preferred, output, cap);
    }

    /// <summary>判断角色是否能够作为当前规划者的局部战斗友军。</summary>
    private static bool IsEligibleNearbyAlly(
        Actor actor,
        Actor candidate,
        float radiusSquared)
    {
        return !candidate.isRekt() &&
               candidate != actor &&
               candidate.current_tile != null &&
               !candidate.asset.skip_fight_logic &&
               !candidate.is_unconscious &&
               candidate.isAllowedToLookForEnemies() &&
               Toolbox.SquaredDistVec2Float(
                   actor.current_position,
                   candidate.current_position) <= radiusSquared;
    }

    /// <summary>按距离插入固定容量的友军列表。</summary>
    private static void InsertNearbyAlly(
        Actor actor,
        Actor candidate,
        ListPool<Actor> output,
        int cap)
    {
        float distance = Toolbox.SquaredDistVec2Float(
            actor.current_position,
            candidate.current_position);
        int index = 0;
        while (index < output.Count)
        {
            if (output[index] == candidate) return;
            float currentDistance = Toolbox.SquaredDistVec2Float(
                actor.current_position,
                output[index].current_position);
            if (distance < currentDistance) break;
            index++;
        }

        if (index >= cap) return;
        output.Insert(index, candidate);
        if (output.Count > cap) output.RemoveAt(output.Count - 1);
    }

    /// <summary>将已经完成有界选择的局部友军冻结为规划快照。</summary>
    private static CombatantSnapshot[] BuildAllySnapshots(
        Actor actor,
        IReadOnlyList<Actor> nearby)
    {
        int count = nearby.Count;
        if (count <= 0) return Array.Empty<CombatantSnapshot>();
        var result = new CombatantSnapshot[count];
        for (int i = 0; i < count; i++)
        {
            Actor ally = nearby[i];
            result[i] = new CombatantSnapshot(
                ally,
                -1,
                ally.getID(),
                ally.current_position,
                ResolveHealthRatio(ally),
                ResolveActualPower(ally),
                1f,
                ally.stats[S.size],
                true,
                ally.isFlying(),
                false,
                false,
                true);
        }

        return result;
    }

    /// <summary>
    /// 根据最近四名友军的距离估算队形凝聚度。只看最近成员，避免远处同阵营单位让已经成形的小队反复集结。
    /// </summary>
    /// <summary>只用同一场地中最近看见的脚点预判追击，换敌后重选侧向。</summary>
    internal static void ReadFootwork(CombatPlanningSnapshot snapshot, CombatActorRuntime runtime,
        CombatantSnapshot committedEnemy, CombatActionCandidate[] actionArray, double now, bool visible, bool hasRoutes)
    {
        if (snapshot.PreferTechniques && visible)
        {
            if (runtime.ObservedId == committedEnemy.Id && now > runtime.ObservedAt && now - runtime.ObservedAt < .8d)
                snapshot.TargetLead = Vector2.ClampMagnitude((committedEnemy.Position - runtime.ObservedFoot) *
                    (.32f / (float)(now - runtime.ObservedAt)), 2.7f);
            if (runtime.ObservedId != committedEnemy.Id || now >= runtime.FlankUntil)
            {
                runtime.Flank = 0f;
                runtime.FlankUntil = now + 1.2d;
            }
            snapshot.Flank = runtime.Flank;
            runtime.ObservedAt = now;
            runtime.ObservedFoot = committedEnemy.Position;
            runtime.ObservedId = committedEnemy.Id;
        }
        if (snapshot.PreferTechniques && hasRoutes)
        {
            // 施放或受击时可选攻击暂时为空，保留上一拍有效的交战距离。
            snapshot.ManeuverRange = runtime.ManeuverRange;
            foreach (var action in actionArray)
                if (action.IsTechnique && action.Profile.HasPurpose(CombatActionPurpose.Offense | CombatActionPurpose.Control) &&
                    action.Profile.PreferredRange > 1f && !action.ContactTechnique)
                {
                    runtime.ManeuverRange = snapshot.ManeuverRange = Mathf.Clamp(action.Profile.PreferredRange, 3f, 6f);
                    break;
                }
            if (snapshot.ManeuverRange < 2f) snapshot.ManeuverRange = 3f;
        }
    }

    /// <summary>两种场地提交走位前都记住绕行方向。</summary>
    internal static void RememberFlank(CombatActorRuntime runtime, CombatPlan plan, Vector2 foot)
    {
        Vector2 toward = (plan.PrimaryEnemy.Position - foot).normalized;
        float lateral = Vector2.Dot(plan.Position.Position - foot, new Vector2(-toward.y, toward.x));
        if (Mathf.Abs(lateral) > .6f) runtime.Flank = Mathf.Sign(lateral);
    }

    internal static float ResolveFormationCohesion(
        Vector2 position,
        IReadOnlyList<CombatantSnapshot> allies)
    {
        if (allies.Count == 0) return 1f;
        int count = Math.Min(4, allies.Count);
        float cohesion = 0f;
        for (int i = 0; i < count; i++)
        {
            float distance = Vector2.Distance(position, allies[i].Position);
            cohesion += 1f - Mathf.InverseLerp(3f, 12f, distance);
        }

        return Mathf.Clamp01(cohesion / count);
    }

    private static Actor ResolvePreferredAlly(
        IReadOnlyList<CombatantSnapshot> allies,
        long threatenedAllyId)
    {
        Actor result = null;
        float health = 1f;
        for (int i = 0; i < allies.Count; i++)
        {
            if (threatenedAllyId != 0 && allies[i].Id == threatenedAllyId)
                return allies[i].Object.a;
            if (!allies[i].IsActor || allies[i].HealthRatio >= health) continue;
            result = allies[i].Object.a;
            health = allies[i].HealthRatio;
        }

        return result;
    }

    /// <summary>保留关键用途，再轮换剩余可用能力，避免已学法术被候选上限长期排除。</summary>
    /// <param name="actions">本轮实际收集的能力。</param>
    /// <param name="cap">单次规划的候选上限。</param>
    /// <param name="offset">此人的轮换位置，只在主线程收集时推进。</param>
    private static CombatActionCandidate[] LimitActions(
        IList<CombatActionCandidate> actions,
        int cap,
        ref int offset)
    {
        if (actions.Count == 0 || cap <= 0) return Array.Empty<CombatActionCandidate>();
        var ordered = new CombatActionCandidate[actions.Count];
        for (int i = 0; i < actions.Count; i++) ordered[i] = actions[i];
        Array.Sort(ordered, (left, right) =>
        {
            int readiness = right.IsReady.CompareTo(left.IsReady);
            if (readiness != 0) return readiness;
            float leftValue = left.Profile.Power + left.Profile.Control + left.Profile.Utility +
                              left.Profile.BaseWeight * 0.1f;
            float rightValue = right.Profile.Power + right.Profile.Control + right.Profile.Utility +
                               right.Profile.BaseWeight * 0.1f;
            int value = rightValue.CompareTo(leftValue);
            if (value != 0) return value;
            int provider = string.CompareOrdinal(left.Key.ProviderId, right.Key.ProviderId);
            if (provider != 0) return provider;
            int source = left.Key.SourcePid.CompareTo(right.Key.SourcePid);
            return source != 0 ? source : string.CompareOrdinal(left.Key.EntryId, right.Key.EntryId);
        });
        if (ordered.Length <= cap) return ordered;

        var selected = new List<CombatActionCandidate>(cap);
        for (int i = 0; i < ordered.Length && selected.Count < cap; i++)
        {
            if (ordered[i].Key.ProviderId == PhysicalCombatActionProvider.ProviderId)
                selected.Add(ordered[i]);
        }

        // 先保留近战和各用途，防止大量攻击法术挤掉真正的身体动作与防护。
        AddBestAction(ordered, selected, cap, action => action.IsCloseAttack);
        AddBestAction(
            ordered,
            selected,
            cap,
            candidate => candidate.Profile.HasPurpose(CombatActionPurpose.Mobility));
        AddBestAction(
            ordered,
            selected,
            cap,
            candidate => candidate.Profile.HasPurpose(CombatActionPurpose.Defense));
        AddBestAction(
            ordered,
            selected,
            cap,
            candidate => candidate.Profile.HasPurpose(CombatActionPurpose.Support));
        AddBestAction(
            ordered,
            selected,
            cap,
            candidate => candidate.Profile.HasPurpose(CombatActionPurpose.Control));
        // 一半位置维持优先选择，另一半在当前可用能力之间轮换。
        for (int i = 0; i < ordered.Length && selected.Count < cap / 2; i++)
        {
            if (ordered[i].IsReady && !selected.Contains(ordered[i])) selected.Add(ordered[i]);
        }

        int start = offset % ordered.Length;
        for (int inspected = 0; inspected < ordered.Length && selected.Count < cap; inspected++)
        {
            int index = (start + inspected) % ordered.Length;
            offset = (index + 1) % ordered.Length;
            if (ordered[index].IsReady && !selected.Contains(ordered[index])) selected.Add(ordered[index]);
        }

        // 冷却中的能力仍可用于保持距离及职责，实际执行始终重新检查条件。
        for (int i = 0; i < ordered.Length && selected.Count < cap; i++)
        {
            if (!selected.Contains(ordered[i])) selected.Add(ordered[i]);
        }

        return selected.ToArray();
    }

    /// <summary>为动作上限保留一种战术用途，避免高评分法术把近战或保命动作全部挤出。</summary>
    private static void AddBestAction(
        IReadOnlyList<CombatActionCandidate> ordered,
        ICollection<CombatActionCandidate> selected,
        int cap,
        Func<CombatActionCandidate, bool> predicate)
    {
        if (selected.Count >= cap) return;
        for (int i = 0; i < ordered.Count; i++)
        {
            CombatActionCandidate candidate = ordered[i];
            if (!predicate(candidate) || selected.Contains(candidate)) continue;
            selected.Add(candidate);
            return;
        }
    }

    /// <summary>两侧、截击和脱围点只依赖战场快照。由所在世界筛选可达性和占位。</summary>
    internal static void SampleFootwork(Vector2 from, Vector2 enemyPosition, Vector2 targetLead,
        IReadOnlyList<CombatActionCandidate> actions, IReadOnlyList<CombatantSnapshot> enemies, Action<Vector2> add)
    {
        Vector2 ahead = enemyPosition + targetLead;
        float range = float.MaxValue;
        foreach (var action in actions)
            if (action.IsTechnique && action.Profile.BaseWeight > 0f && action.Profile.TargetMode != ActiveAbilityTargetMode.Self)
                range = Mathf.Min(range, action.Profile.PreferredRange);
        range = Mathf.Clamp(range, 1.2f, 6f);
        Vector2 forward = (enemyPosition - from).normalized;
        Vector2 side = new(-forward.y, forward.x);
        add(ahead - forward * (.55f * range) + side * range);
        add(ahead - forward * (.55f * range) - side * range);
        add(ahead - forward * range);
        add(from + side * 3.5f);
        add(from - side * 3.5f);
        if (enemies.Count >= 3)
        {
            Vector2 pressure = default;
            foreach (var enemy in enemies)
            {
                Vector2 offset = enemy.Position - from;
                pressure += offset / Mathf.Max(1f, offset.sqrMagnitude);
            }
            add(from - pressure.normalized * 5f);
            add(ahead + forward * 3.5f);
        }
    }

    private static CombatPositionCandidate[] BuildPositionCandidates(
        Actor actor,
        CombatantSnapshot primaryEnemy,
        IReadOnlyList<CombatantSnapshot> allies,
        IReadOnlyList<CombatantSnapshot> enemies,
        IReadOnlyList<CombatActionCandidate> actions,
        IReadOnlyList<CombatObstacleSnapshot> obstacles,
        Vector2 engagementBearing,
        int cap,
        bool techniqueFootwork,
        Vector2 targetLead,
        CombatDirective directive,
        bool armyRouted)
    {
        if (primaryEnemy.Object.isRekt()) return Array.Empty<CombatPositionCandidate>();

        var result = new List<CombatPositionCandidate>(cap);
        var seen = new HashSet<int>();
        AddPositionCandidate(
            actor,
            actor.current_tile,
            CombatPositionRole.Tactical,
            primaryEnemy,
            allies,
            enemies,
            obstacles,
            seen,
            result);
        bool retreatFirst = armyRouted || directive == CombatDirective.Retreat;
        if (retreatFirst &&
            actor.city != null &&
            result.Count < cap)
        {
            AddPositionCandidate(
                actor,
                Content.Autonomy.SettlementWatch.Withdraw(actor)
                    ? Content.Autonomy.SettlementWatch.Retreat(actor)
                    : actor.city.getTile(),
                CombatPositionRole.CityRetreat,
                primaryEnemy,
                allies,
                enemies,
                obstacles,
                seen,
                result);
        }

        if (techniqueFootwork && !retreatFirst)
        {
            // 在同一个候选预算内试两翼、截击点和脱围方向。保持原来的地块和障碍筛选。
            SampleFootwork(actor.current_position, primaryEnemy.Position, targetLead, actions, enemies, AddFlank);
            void AddFlank(Vector2 point)
            {
                if (result.Count >= cap) return;
                AddPositionCandidate(actor, World.world.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)),
                    CombatPositionRole.Tactical, primaryEnemy, allies, enemies, obstacles, seen, result);
            }
        }
        float[] preferredRanges = ResolvePositionRanges(actions);
        if (!retreatFirst)
        {
            AddRangePositionCandidates(
                actor,
                primaryEnemy,
                allies,
                enemies,
                obstacles,
                preferredRanges,
                engagementBearing,
                [0f],
                cap,
                seen,
                result);
        }

        AddAssistancePositionCandidates(
            actor,
            primaryEnemy,
            allies,
            enemies,
            obstacles,
            cap,
            seen,
            result);
        AddSafePositionCandidates(
            actor,
            primaryEnemy,
            allies,
            enemies,
            obstacles,
            cap,
            seen,
            result);
        if (allies.Count > 0 && result.Count < cap)
        {
            Vector2 center = Vector2.zero;
            for (int i = 0; i < allies.Count; i++) center += allies[i].Position;
            center /= allies.Count;
            AddPositionCandidate(
                actor,
                ResolveRallySlotTile(actor, center, 2.25f),
                CombatPositionRole.AllyRally,
                primaryEnemy,
                allies,
                enemies,
                obstacles,
                seen,
                result);
        }

        if (result.Count < cap)
        {
            Actor captain = ResolveCombatGroupLeader(actor);
            if (!captain.isRekt())
            {
                AddPositionCandidate(
                    actor,
                    captain == actor
                        ? actor.current_tile
                        : ResolveRallySlotTile(actor, captain.current_position, 2.5f),
                    CombatPositionRole.CaptainRally,
                    primaryEnemy,
                    allies,
                    enemies,
                    obstacles,
                    seen,
                    result);
            }
        }

        if (retreatFirst)
        {
            AddRangePositionCandidates(
                actor,
                primaryEnemy,
                allies,
                enemies,
                obstacles,
                preferredRanges,
                engagementBearing,
                [0f],
                cap,
                seen,
                result);
        }

        float[] flankAngles = cap >= 16
            ? [45f, -45f, 90f, -90f, 180f]
            : [60f, -60f, 180f];
        AddRangePositionCandidates(
            actor,
            primaryEnemy,
            allies,
            enemies,
            obstacles,
            preferredRanges,
            engagementBearing,
            flankAngles,
            cap,
            seen,
            result);
        return result.ToArray();
    }

    /// <summary>围绕受袭友军生成援助槽位和攻击者方向上的插入槽位。</summary>
    private static void AddAssistancePositionCandidates(
        Actor actor,
        CombatantSnapshot threat,
        IReadOnlyList<CombatantSnapshot> allies,
        IReadOnlyList<CombatantSnapshot> enemies,
        IReadOnlyList<CombatObstacleSnapshot> obstacles,
        int cap,
        ISet<int> seen,
        ICollection<CombatPositionCandidate> output)
    {
        if (threat.ThreatenedAllyId == 0 ||
            threat.ThreatenedAllyId == actor.getID() ||
            output.Count >= cap)
            return;

        Vector2 threatenedPosition = threat.ThreatenedAllyPosition;
        for (int i = 0; i < allies.Count; i++)
        {
            if (allies[i].Id != threat.ThreatenedAllyId) continue;
            threatenedPosition = allies[i].Position;
            break;
        }

        AddPositionCandidate(
            actor,
            ResolveRallySlotTile(actor, threatenedPosition, 2f),
            CombatPositionRole.AssistRally,
            threat,
            allies,
            enemies,
            obstacles,
            seen,
            output,
            threat.ThreatenedAllyId);
        if (output.Count >= cap) return;

        Vector2 direction = threat.Position - threatenedPosition;
        if (direction.sqrMagnitude < 0.01f) direction = Vector2.right;
        else direction.Normalize();
        Vector2 interpose = threatenedPosition + direction * 2f;
        AddPositionCandidate(
            actor,
            World.world.GetTile(
                CombatNumeric.RoundToInt(interpose.x),
                CombatNumeric.RoundToInt(interpose.y)),
            CombatPositionRole.Interpose,
            threat,
            allies,
            enemies,
            obstacles,
            seen,
            output,
            threat.ThreatenedAllyId);
    }

    /// <summary>
    /// 在集结中心周围为角色分配稳定槽位，避免所有成员反复寻路到同一个地块。
    /// 槽位只由角色 ID 决定，同一次战斗中不会随规划轮次抖动。
    /// </summary>
    private static WorldTile ResolveRallySlotTile(Actor actor, Vector2 center, float baseRadius)
    {
        ulong hash = ResolveFormationHash(actor.getID());
        int slot = (int)(hash % 16UL);
        int ring = (int)((hash >> 8) % 3UL);
        float angle = slot * 22.5f + ring * 7.5f;
        float radius = baseRadius + ring * 1.25f;
        Vector2 position = center + Toolbox.rotateVector(Vector2.right, angle) * radius;
        return World.world.GetTile(
            CombatNumeric.RoundToInt(position.x),
            CombatNumeric.RoundToInt(position.y));
    }

    /// <summary>生成只依赖角色 ID 的稳定编队散列。</summary>
    private static ulong ResolveFormationHash(long actorId)
    {
        ulong hash = unchecked((ulong)actorId);
        hash ^= hash >> 30;
        hash *= 0xBF58476D1CE4E5B9UL;
        hash ^= hash >> 27;
        return hash;
    }

    /// <summary>
    /// 从可用攻击动作中提取近、中、远三个代表距离，保证混合近战施法者两种站位都有候选点。
    /// </summary>
    private static float[] ResolvePositionRanges(IReadOnlyList<CombatActionCandidate> actions)
    {
        float min = float.MaxValue;
        float max = 0f;
        for (int i = 0; i < actions.Count; i++)
        {
            CombatActionProfile profile = actions[i].Profile;
            if (!profile.HasPurpose(CombatActionPurpose.Offense) &&
                !profile.HasPurpose(CombatActionPurpose.Control))
                continue;
            float range = Mathf.Clamp(profile.PreferredRange, 1.5f, 20f);
            min = Mathf.Min(min, range);
            max = Mathf.Max(max, range);
        }

        if (min == float.MaxValue) return [1.5f];
        if (max - min < 1.5f) return [max];
        float middle = Mathf.Lerp(min, max, 0.5f);
        return max - min >= 4f
            ? [min, max, middle]
            : [min, max];
    }

    /// <summary>在每个角度批次内优先覆盖全部代表距离，使小候选上限下仍有近战和远程站位。</summary>
    private static void AddRangePositionCandidates(
        Actor actor,
        CombatantSnapshot primary,
        IReadOnlyList<CombatantSnapshot> allies,
        IReadOnlyList<CombatantSnapshot> enemies,
        IReadOnlyList<CombatObstacleSnapshot> obstacles,
        IReadOnlyList<float> ranges,
        Vector2 radial,
        IReadOnlyList<float> angles,
        int cap,
        ISet<int> seen,
        ICollection<CombatPositionCandidate> output)
    {
        for (int angleIndex = 0; angleIndex < angles.Count && output.Count < cap; angleIndex++)
        {
            Vector2 direction = Toolbox.rotateVector(radial, angles[angleIndex]);
            for (int rangeIndex = 0; rangeIndex < ranges.Count && output.Count < cap; rangeIndex++)
            {
                Vector2 position = primary.Position + direction * ranges[rangeIndex];
                AddPositionCandidate(
                    actor,
                    World.world.GetTile(
                        CombatNumeric.RoundToInt(position.x),
                        CombatNumeric.RoundToInt(position.y)),
                    CombatPositionRole.Tactical,
                    primary,
                    allies,
                    enemies,
                    obstacles,
                    seen,
                    output);
            }
        }
    }

    /// <summary>
    /// 从局部敌群质心反方向采样安全点，使近战单位也能产生有意义的脱离距离。
    /// </summary>
    private static void AddSafePositionCandidates(
        Actor actor,
        CombatantSnapshot primary,
        IReadOnlyList<CombatantSnapshot> allies,
        IReadOnlyList<CombatantSnapshot> enemies,
        IReadOnlyList<CombatObstacleSnapshot> obstacles,
        int cap,
        ISet<int> seen,
        ICollection<CombatPositionCandidate> output)
    {
        Vector2 enemyCenter = Vector2.zero;
        float totalWeight = 0f;
        for (int i = 0; i < enemies.Count; i++)
        {
            float weight = Mathf.Max(0.1f, enemies[i].EstimatedPower);
            enemyCenter += enemies[i].Position * weight;
            totalWeight += weight;
        }

        if (totalWeight > 0f) enemyCenter /= totalWeight;
        else enemyCenter = primary.Position;

        Vector2 away = actor.current_position - enemyCenter;
        if (away.sqrMagnitude < 0.01f) away = Vector2.right;
        away.Normalize();
        float distance = cap >= 16 ? 12f : 8f;
        float[] angles = [-40f, 0f, 40f];
        for (int i = 0; i < angles.Length && output.Count < cap; i++)
        {
            Vector2 direction = Toolbox.rotateVector(away, angles[i]);
            Vector2 position = actor.current_position + direction * distance;
            AddPositionCandidate(
                actor,
                World.world.GetTile(CombatNumeric.RoundToInt(position.x), CombatNumeric.RoundToInt(position.y)),
                CombatPositionRole.Safe,
                primary,
                allies,
                enemies,
                obstacles,
                seen,
                output);
        }
    }

    private static void AddPositionCandidate(
        Actor actor,
        WorldTile tile,
        CombatPositionRole role,
        CombatantSnapshot primary,
        IReadOnlyList<CombatantSnapshot> allies,
        IReadOnlyList<CombatantSnapshot> enemies,
        IReadOnlyList<CombatObstacleSnapshot> obstacles,
        ISet<int> seen,
        ICollection<CombatPositionCandidate> output,
        long relatedAllyId = 0)
    {
        if (tile == null || tile.Type == null) return;
        int key = unchecked(tile.x * 397 ^ tile.y);
        if (!seen.Add(key)) return;
        if (!actor.isFlying())
        {
            if (tile.Type.block || !tile.isSameIsland(actor.current_tile)) return;
            if (actor.isWaterCreature() != tile.is_liquid && !actor.asset.force_land_creature) return;
        }

        Vector2 position = tile.posV;
        if (!actor.isFlying() &&
            IsGroundPathBlocked(actor.current_position, position, obstacles))
            return;
        float enemyPressure = 0f;
        for (int i = 0; i < enemies.Count; i++)
        {
            float distance = Vector2.Distance(position, enemies[i].Position);
            enemyPressure += enemies[i].EstimatedPower / Mathf.Max(1f, distance);
        }

        float allySupport = 0f;
        float crowding = 0f;
        float actorSize = Mathf.Max(0f, actor.stats[S.size]);
        for (int i = 0; i < allies.Count; i++)
        {
            float distance = Vector2.Distance(position, allies[i].Position);
            allySupport += allies[i].EstimatedPower / Mathf.Max(1f, distance);
            float personalSpace = Mathf.Clamp(
                1.75f + (actorSize + allies[i].Size) * 0.25f,
                1.75f,
                4f);
            crowding += 1f - Mathf.Clamp01(distance / personalSpace);
        }

        ulong clearShotMask = 0UL;
        for (int i = 0; i < enemies.Count && i < 64; i++)
        {
            if (CombatPlanner.IsShotBlocked(position, enemies[i].Position, obstacles))
                continue;
            clearShotMask |= 1UL << i;
        }

        output.Add(new CombatPositionCandidate(
            tile,
            role,
            position,
            enemyPressure,
            allySupport,
            crowding,
            clearShotMask,
            relatedAllyId,
            tile == actor.current_tile,
            FieldRisk?.Invoke(actor, tile == actor.current_tile ? actor.current_position : position) ?? 0f));
    }

    /// <summary>判断候选移动线段是否穿过会真实阻挡该角色的敌对墙体。</summary>
    private static bool IsGroundPathBlocked(
        Vector2 start,
        Vector2 end,
        IReadOnlyList<CombatObstacleSnapshot> obstacles)
    {
        for (int i = 0; i < obstacles.Count; i++)
        {
            CombatObstacleSnapshot obstacle = obstacles[i];
            if (!obstacle.IsHostile ||
                obstacle.Durability <= 0f ||
                obstacle.Kind != SkillImpactKind.Wall)
                continue;
            // 轨迹保存的方向就是墙的长轴，与碰撞体、外观保持一致。
            Vector2 half = obstacle.Direction * (obstacle.Length * 0.5f);
            if (CombatGeometry.SegmentDistanceSquared(
                    start,
                    end,
                    obstacle.Position - half,
                    obstacle.Position + half) <= obstacle.Width * obstacle.Width)
                return true;
        }

        return false;
    }

    private static CombatGroupRuntime ResolveGroupState(Actor actor, double now)
    {
        if (!TryResolveCombatGroup(actor, out CombatGroupKey key, out ICombatGroupProvider provider))
            return null;
        CombatGroupRuntime runtime = GetOrCreateGroupState(key, provider);
        if (now - runtime.AggregateUpdatedAt <
            TacticalCombatSettings.GroupAggregateRefreshInterval)
            return runtime;
        runtime.AggregateUpdatedAt = now;
        int alive = 0;
        int engaged = 0;
        using var units = new ListPool<Actor>();
        provider.CollectMembers(key, units);
        for (int i = 0; i < units.Count; i++)
        {
            Actor member = units[i];
            if (member.isRekt()) continue;
            alive++;
            if (ActorStates.TryGetValue(member.getID(), out CombatActorRuntime memberRuntime) &&
                memberRuntime.IsEngaged)
                engaged++;
        }

        runtime.AliveMemberCount = alive;
        runtime.EngagedMemberCount = engaged;
        runtime.PeakMemberCount = Math.Max(runtime.PeakMemberCount, alive);
        float casualties = runtime.PeakMemberCount <= 0
            ? 0f
            : 1f - alive / (float)runtime.PeakMemberCount;
        double elapsed = runtime.LastUpdatedAt <= 0d
            ? 0d
            : Math.Max(0d, now - runtime.LastUpdatedAt);
        runtime.LastUpdatedAt = now;
        float newCasualties = Mathf.Max(0f, casualties - runtime.LastCasualtyRatio);
        runtime.LastCasualtyRatio = casualties;
        RemoveExpiredOutcomeReports(runtime, now);
        if (provider.UsesRoutMechanics)
        {
            runtime.Morale = Mathf.Clamp01(
                runtime.Morale +
                (runtime.OutcomeReports.Count == 0 ? (float)elapsed * 0.005f : 0f) -
                newCasualties * 1.2f);
        }
        else
        {
            runtime.Morale = 1f;
            runtime.Routed = false;
            runtime.OutcomeReports.Clear();
        }

        CombatObservationService.RemoveExpired(runtime.SharedObservations, now);
        RemoveExpiredThreats(runtime.SharedThreats, now);
        Actor captain = provider.ResolveLeader(key);
        long captainId = captain.isRekt() ? 0 : captain.getID();
        if (provider.UsesRoutMechanics &&
            runtime.LastCaptainId != 0 &&
            runtime.LastCaptainId != captainId &&
            runtime.RecordedLostCaptainId != runtime.LastCaptainId)
        {
            Actor previousCaptain = World.world.units.get(runtime.LastCaptainId);
            if (previousCaptain.isRekt())
            {
                runtime.RecordedLostCaptainId = runtime.LastCaptainId;
                runtime.LastCaptainLossAt = now;
                runtime.Morale = Mathf.Clamp01(runtime.Morale - 0.2f);
            }
        }

        if (captainId != 0) runtime.LastCaptainId = captainId;
        return runtime;
    }

    /// <summary>移除不再代表当前局部战况的成员报告。</summary>
    private static void RemoveExpiredOutcomeReports(
        CombatGroupRuntime runtime,
        double now)
    {
        using var stale = new ListPool<long>();
        foreach (KeyValuePair<long, CombatOutcomeReport> pair in runtime.OutcomeReports)
        {
            if (now - pair.Value.ReportedAt > TacticalCombatSettings.ArmyRoutReportLifetime)
                stale.Add(pair.Key);
        }

        for (int i = 0; i < stale.Count; i++) runtime.OutcomeReports.Remove(stale[i]);
    }

    private static CombatDirective ResolveDirective(
        Actor actor,
        CombatGroupRuntime armyRuntime,
        double now)
    {
        if (armyRuntime == null && Content.Autonomy.SettlementWatch.Withdraw(actor) && CanRetreat(actor))
            return CombatDirective.Retreat;
        if (armyRuntime == null) return CombatDirective.Attack;
        if (armyRuntime.Routed) return CombatDirective.Retreat;
        if (armyRuntime.DirectiveExpiresAt > now) return armyRuntime.Directive;
        armyRuntime.Directive = armyRuntime.Provider.ResolveDefaultDirective(
            armyRuntime.GroupKey,
            actor);
        armyRuntime.DirectiveExpiresAt = now + 1d;
        return armyRuntime.Directive;
    }

    private static bool UpdateArmyRout(
        Actor actor,
        CombatOutcomeEstimate outcome,
        bool noEnemies)
    {
        if (!TryGetExistingGroupState(actor, out CombatGroupRuntime armyRuntime) ||
            !armyRuntime.Provider.UsesRoutMechanics)
            return false;
        double now = CurrentTime;
        bool routedBefore = armyRuntime.Routed;

        if (noEnemies)
        {
            armyRuntime.OutcomeReports.Remove(actor.getID());
        }
        else
        {
            if (!armyRuntime.OutcomeReports.TryGetValue(
                    actor.getID(),
                    out CombatOutcomeReport report))
            {
                report = new CombatOutcomeReport();
                armyRuntime.OutcomeReports.Add(actor.getID(), report);
            }

            report.StrengthRatio = outcome.StrengthRatio;
            report.Survival = outcome.Survival;
            report.ReportedAt = now;
        }

        if (armyRuntime.RoutEvaluatedAt == now) return false;
        armyRuntime.RoutEvaluatedAt = now;
        armyRuntime = ResolveGroupState(actor, now);
        RemoveExpiredOutcomeReports(armyRuntime, now);

        int alive = armyRuntime.AliveMemberCount;
        int engaged = armyRuntime.EngagedMemberCount;
        float casualties = armyRuntime.PeakMemberCount <= 0
            ? 0f
            : 1f - alive / (float)armyRuntime.PeakMemberCount;
        int reportCount = armyRuntime.OutcomeReports.Count;
        int requiredReports = Math.Min(
            8,
            Math.Max(2, CombatNumeric.CeilToInt(Mathf.Max(engaged, reportCount) * 0.35f)));
        int unfavorableReports = 0;
        foreach (CombatOutcomeReport report in armyRuntime.OutcomeReports.Values)
        {
            if (report.StrengthRatio < TacticalCombatSettings.ArmyRoutLocalRatio)
                unfavorableReports++;
        }

        bool consensus = reportCount >= requiredReports &&
                         unfavorableReports >= CombatNumeric.CeilToInt(
                             reportCount * TacticalCombatSettings.ArmyRoutConsensusRatio);
        bool routePressure = !armyRuntime.Routed &&
                             casualties >= TacticalCombatSettings.ArmyRoutMinimumCasualtyRatio &&
                             armyRuntime.Morale <= TacticalCombatSettings.ArmyRoutMorale &&
                             consensus;
        if (routePressure)
        {
            if (armyRuntime.RoutPressureSince <= 0d)
                armyRuntime.RoutPressureSince = now;
        }
        else
        {
            armyRuntime.RoutPressureSince = 0d;
        }

        if (!armyRuntime.Routed &&
            armyRuntime.RoutPressureSince > 0d &&
            now - armyRuntime.RoutPressureSince >=
            TacticalCombatSettings.ArmyRoutConsensusDuration)
        {
            armyRuntime.Routed = true;
            armyRuntime.RoutPressureSince = 0d;
            CombatDiagnostics.RecordArmyRout(
                armyRuntime.GroupKey.OwnerId,
                armyRuntime.Morale,
                casualties,
                unfavorableReports,
                reportCount,
                requiredReports);
            armyRuntime.Directive = CombatDirective.Retreat;
            armyRuntime.DirectiveExpiresAt = double.MaxValue;
            RequestGroupReplan(
                armyRuntime,
                clearPlans: true,
                stopMovement: true);
        }

        if (!armyRuntime.Routed) return routedBefore != armyRuntime.Routed;
        bool armySafe = armyRuntime.OutcomeReports.Count == 0;
        if (armySafe)
        {
            if (armyRuntime.SafeSince <= 0d)
            {
                armyRuntime.SafeSince = now;
                armyRuntime.LastRoutRecoveryAt = now;
            }

            double elapsed = Math.Max(0d, now - armyRuntime.LastRoutRecoveryAt);
            armyRuntime.LastRoutRecoveryAt = now;
            armyRuntime.Morale = Mathf.Clamp01(
                armyRuntime.Morale + (float)elapsed * 0.04f);
        }
        else
        {
            armyRuntime.SafeSince = 0d;
            armyRuntime.LastRoutRecoveryAt = now;
        }

        if (armyRuntime.SafeSince > 0d &&
            now - armyRuntime.SafeSince >= 5d &&
            armyRuntime.Morale >= TacticalCombatSettings.ArmyRecoverMorale)
        {
            armyRuntime.Routed = false;
            armyRuntime.RoutPressureSince = 0d;
            armyRuntime.Directive = CombatDirective.Hold;
            armyRuntime.DirectiveExpiresAt = now + 1d;
            armyRuntime.SafeSince = 0d;
            RequestGroupReplan(
                armyRuntime,
                clearPlans: false,
                stopMovement: false);
        }

        return routedBefore != armyRuntime.Routed;
    }

    /// <summary>使战斗群组全部成员的异步快照失效，并按指令需要终止旧动作计划。</summary>
    private static void RequestGroupReplan(
        CombatGroupRuntime group,
        bool clearPlans,
        bool stopMovement)
    {
        if (group == null || group.Provider == null) return;
        using var members = new ListPool<Actor>();
        group.Provider.CollectMembers(group.GroupKey, members);
        for (int i = 0; i < members.Count; i++)
        {
            Actor member = members[i];
            if (member.isRekt() ||
                !ActorStates.TryGetValue(member.getID(), out CombatActorRuntime runtime))
                continue;
            if (clearPlans) runtime.Plan = null;
            if (stopMovement)
                CombatMovementService.Clear(
                    member,
                    runtime,
                    stopMovement: true,
                    clearBearing: false);
            RequestMovementRefresh(runtime, clearBearing: false);
        }
    }

    private static void UpdateProgress(
        Actor actor,
        BaseSimObject target,
        CombatActorRuntime runtime)
    {
        double now = CurrentTime;
        float targetDistance = Vector2.Distance(actor.current_position, target.current_position);
        if (runtime.LastProgressAt <= 0d ||
            runtime.LastProgressTargetId != target.getID())
        {
            runtime.LastProgressAt = now;
            runtime.LastProgressPosition = actor.current_position;
            runtime.LastProgressTargetId = target.getID();
            runtime.LastProgressTargetDistance = targetDistance;
            runtime.LastProgressGoalTile = runtime.Movement.GoalTile;
            runtime.TargetPathFailures = 0;
            return;
        }

        WorldTile progressGoal = runtime.Movement.GoalTile;
        bool goalChanged = progressGoal != runtime.LastProgressGoalTile;
        if (goalChanged)
        {
            runtime.LastProgressGoalTile = progressGoal;
            runtime.LastProgressPosition = actor.current_position;
        }

        bool moved = !goalChanged &&
                     Vector2.Distance(runtime.LastProgressPosition, actor.current_position) >= 0.4f;
        bool progressed = false;
        if (moved)
        {
            CombatIntent intent = runtime.Plan?.Intent ?? CombatIntent.None;
            if (intent == CombatIntent.Disengage)
            {
                progressed = targetDistance >= runtime.LastProgressTargetDistance + 0.2f;
            }
            else if (intent is CombatIntent.Regroup or CombatIntent.Protect)
            {
                if (progressGoal != null)
                {
                    float oldGoalDistance = Vector2.Distance(
                        runtime.LastProgressPosition,
                        progressGoal.posV);
                    float newGoalDistance = Vector2.Distance(
                        actor.current_position,
                        progressGoal.posV);
                    progressed = newGoalDistance + 0.2f <= oldGoalDistance ||
                                 newGoalDistance < 0.75f;
                }
            }
            else if (runtime.StanceProfile.HasValue)
            {
                float preferred = runtime.StanceProfile.Value.PreferredRange;
                float oldError = Mathf.Abs(runtime.LastProgressTargetDistance - preferred);
                float newError = Mathf.Abs(targetDistance - preferred);
                progressed = newError + 0.2f <= oldError ||
                             targetDistance >= runtime.StanceProfile.Value.MinRange &&
                             targetDistance <= runtime.StanceProfile.Value.MaxRange + target.stats[S.size];
            }
            else
            {
                progressed = targetDistance + 0.2f <= runtime.LastProgressTargetDistance;
            }
        }

        if (progressed)
        {
            runtime.LastProgressAt = now;
            runtime.LastProgressPosition = actor.current_position;
            runtime.LastProgressTargetDistance = targetDistance;
            runtime.LastProgressGoalTile = progressGoal;
            runtime.TargetPathFailures = 0;
            return;
        }

        bool highFidelity = IsHighFidelity(actor);
        float timeout = highFidelity
            ? TacticalCombatSettings.NoProgressHighFidelitySeconds
            : TacticalCombatSettings.NoProgressLowFidelitySeconds;
        if (now - runtime.LastProgressAt < CombatNumeric.ToDouble(timeout)) return;
        runtime.TargetPathFailures++;
        runtime.LastProgressAt = now;
        if (runtime.TargetPathFailures >= 3)
        {
            runtime.IgnoredTargetId = target.getID();
            runtime.IgnoreCurrentTargetUntil = now + 3d;
            runtime.Plan = null;
            Watch(actor, runtime, 0);
            ClearStance(runtime);
            actor.clearAttackTarget();
            CombatMovementService.Clear(
                actor,
                runtime,
                stopMovement: true,
                clearBearing: true);
            runtime.TargetPathFailures = 0;
        }

        RequestMovementRefresh(runtime, clearBearing: false);
    }

    /// <summary>只索引正在执行的目标，索引中不保留原版人物引用。</summary>
    private static readonly Dictionary<long, HashSet<long>> watchers = new();

    private static void Watch(Actor actor, CombatActorRuntime runtime, long target)
    {
        if (runtime.CurrentTargetId == target) return;
        if (runtime.CurrentTargetId != 0 && watchers.TryGetValue(runtime.CurrentTargetId, out var old))
        {
            old.Remove(actor.id);
            if (old.Count == 0) watchers.Remove(runtime.CurrentTargetId);
        }
        runtime.CurrentTargetId = target;
        if (target == 0) return;
        if (!watchers.TryGetValue(target, out var set)) watchers.Add(target, set = new HashSet<long>());
        set.Add(actor.id);
    }

    /// <summary>只让正在追踪该目标的计划失效。下一正式执行点复核真实位置和身份。</summary>
    internal static void WakeObservers(long target)
    {
        if (!watchers.TryGetValue(target, out var set)) return;
        foreach (long id in set)
            if (ActorStates.TryGetValue(id, out var state) && state.CurrentTargetId == target)
                RequestDecisionRefresh(state);
    }

    private static void ImportExternalTarget(Actor actor, CombatActorRuntime runtime)
    {
        if (actor.attack_target.isRekt())
        {
            if (runtime.CurrentTargetId == 0) return;
            runtime.Plan = null;
            Watch(actor, runtime, 0);
            ClearStance(runtime);
            runtime.ExternalTargetDirty = true;
            runtime.NextPlanAt = 0d;
            runtime.NextActionAttemptAt = 0d;
            CombatMovementService.Invalidate(runtime, clearBearing: true);
            return;
        }

        long targetId = actor.attack_target.getID();
        if (runtime.Plan?.HasEnemy == true &&
            runtime.Plan.PrimaryEnemy.Id == targetId)
            return;
        if (runtime.StanceTargetId != targetId) ClearStance(runtime);
        Watch(actor, runtime, targetId);
        runtime.ExternalTargetDirty = true;
        runtime.NextPlanAt = 0d;
        runtime.NextActionAttemptAt = 0d;
        CombatMovementService.Invalidate(runtime, clearBearing: true);
        if (runtime.IgnoredTargetId == targetId)
        {
            runtime.IgnoredTargetId = 0;
            runtime.IgnoreCurrentTargetUntil = 0d;
        }
    }

    /// <summary>玩法指定的个人对手仍需通过可攻击、视野和寻路检查。只在主线程读取。</summary>
    internal static Func<Actor, Actor> PriorityOpponent;

    /// <summary>外部追击也遵守寻路连续失败后的短暂退让，不反复重置失败计时。</summary>
    internal static bool TargetDeferred(Actor actor, Actor target) => actor.shouldIgnoreTarget(target) ||
        ActorStates.TryGetValue(actor.getID(), out var state) && state.IgnoredTargetId == target.id &&
        state.IgnoreCurrentTargetUntil > CurrentTime;

    /// <summary>交战计划短暂失效时，正在追击的角色也不接受普通工作。</summary>
    internal static bool ReservesAction(Actor actor) => !actor.isInWaterAndCantAttack() &&
        (IsEngaged(actor) || ShouldTakeOver(actor) && actor.isAllowedToLookForEnemies() &&
            PriorityOpponent?.Invoke(actor) != null);

    /// <summary>独立修炼体系可按自己的境界启用高阶出招。</summary>
    internal static Predicate<ActorExtend> AdditionalTechniquePreference;

    /// <summary>已由前招结果打开的短接续窗可以在普通出招前尝试正式受理。</summary>
    internal static Predicate<ActorExtend> TryLinkedTechnique;
    internal static Func<ActorExtend, float> WeaponDistance;

    /// <summary>达到战力或各自修炼门槛后，才在人物交战中优先使用招式。</summary>
    internal static bool PrefersTechniques(ActorExtend caster, BaseSimObject enemy) =>
        enemy is Actor && (caster.GetPowerLevel() >= 3f || AdditionalTechniquePreference?.Invoke(caster) == true);

    /// <summary>普通战术、即时攻击和回手共用同一份实际出手记录。</summary>
    internal static void RecordTechnique(Actor actor, CombatActionKey key) =>
        GetOrCreateActorState(actor).Techniques.Record(key, CurrentTime);

    private static void UpdateStance(CombatActorRuntime runtime, CombatPlan plan)
    {
        if (!plan.PositioningProfile.HasValue || !plan.PositioningActionKey.HasValue)
        {
            ClearStance(runtime);
            return;
        }

        bool changed = runtime.StanceTargetId != plan.PrimaryEnemy.Id ||
                       !runtime.StanceActionKey.HasValue ||
                       runtime.StanceActionKey.Value != plan.PositioningActionKey.Value;
        runtime.StanceTargetId = plan.PrimaryEnemy.Id;
        runtime.StanceActionKey = plan.PositioningActionKey;
        runtime.StanceProfile = plan.PositioningProfile;
        if (changed) CombatDiagnostics.RecordStanceSwitch();
    }

    private static void ClearStance(CombatActorRuntime runtime)
    {
        runtime.StanceTargetId = 0;
        runtime.StanceActionKey = null;
        runtime.StanceProfile = null;
    }

    /// <summary>只清除战斗接管的移动。已有的渡水路线和其他系统接管的行程继续执行。</summary>
    private static void LeaveCombatInWater(Actor actor)
    {
        ReleaseActorTakeover(actor);
        actor.clearAttackTarget();
        if (!actor.current_tile.Type.ocean || actor.isInStablePlace() || actor.asset.is_boat ||
            actor.isInsideSomething() || actor.is_moving || actor.isUsingPath() ||
            !actor.asset.has_ai_system || actor.is_ai_frozen || actor._has_status_possessed ||
            CombatControl.BlocksMovement(actor) || Core.ActorAI.MainWorldActorTasks.Instance.Owns(actor)) return;

        WorldTile shore = FindNearbyShore(actor.current_tile);
        // 路径先于日常任务推进，保留求食任务可避免饥饿反复打断短途游泳。
        if (shore == null || !actor.hasTask() || !actor.ai.task.diet)
            actor.setTask("swim_to_island", pClean: true, pCleanJob: true);
        if (shore != null && actor.goTo(shore, pPathOnWater: true) == ExecuteEvent.False && actor.ai.task.diet)
            actor.setTask("swim_to_island", pClean: true, pCleanJob: true);
    }

    /// <summary>脱战时沿相连水面找最近的安全岸格。十二步内无岸则交给原版跨海寻岛。</summary>
    private static WorldTile FindNearbyShore(WorldTile start)
    {
        const int maxSteps = 12;
        var seen = new HashSet<WorldTile> { start };
        var water = new Queue<WorldTile>();
        water.Enqueue(start);
        for (int step = 0; step < maxSteps && water.Count > 0; step++)
        {
            for (int remaining = water.Count; remaining > 0; remaining--)
            {
                foreach (WorldTile tile in water.Dequeue().neighbours)
                {
                    if (tile == null || !seen.Add(tile)) continue;
                    var type = tile.Type;
                    if (type.block || type.wall || type.lava || type.damage_units || tile.isOnFire()) continue;
                    if (type.ocean) water.Enqueue(tile);
                    else if (type.ground && !type.liquid) return tile;
                }
            }
        }
        return null;
    }

    private static void LeaveCombat(Actor actor, CombatActorRuntime runtime)
    {
        runtime.Plan = null;
        runtime.IsEngaged = false;
        runtime.Techniques = default;
        Watch(actor, runtime, 0);
        ClearStance(runtime);
        runtime.NextActionAttemptAt = 0d;
        ResetDisplayedActivity(runtime);
        CombatMovementService.Clear(
            actor,
            runtime,
            stopMovement: true,
            clearBearing: true);
        if (!actor.attack_target.isRekt()) actor.clearAttackTarget();
        actor.beh_actor_target = null;
    }

    /// <summary>分别解析移动状态和动作阶段，供任务栏组合展示。</summary>
    private static CombatActivityPresentation ResolveDisplayedActivity(
        Actor actor,
        CombatActorRuntime runtime,
        double now)
    {
        CombatActivityMovement movement = ResolveMovementActivity(actor, runtime);
        CombatActivityAction action = CombatActivityAction.None;
        if (runtime.ActionPresentationUntil > now)
        {
            action = ResolveActionActivity(runtime.ActiveActionUse, preparing: false);
        }
        else if (actor.attack_timer > 0f)
        {
            action = CombatActivityAction.Ready;
        }
        else if (runtime.Plan?.PrimaryAction != null)
        {
            action = ResolveActionActivity(runtime.Plan.PrimaryActionUse, preparing: true);
        }
        else if (runtime.Plan?.HasEnemy == true &&
                 movement is not (CombatActivityMovement.Retreat or CombatActivityMovement.Observe))
        {
            action = CombatActivityAction.Ready;
        }

        return new CombatActivityPresentation(movement, action);
    }

    /// <summary>从实际路径订单和计划意图解析移动或站位状态。</summary>
    private static CombatActivityMovement ResolveMovementActivity(
        Actor actor,
        CombatActorRuntime runtime)
    {
        if (runtime.LostContactSince > 0d && runtime.Plan?.HasEnemy != true)
            return CombatActivityMovement.Observe;
        if (actor.is_moving || actor.isUsingPath())
        {
            return runtime.Movement.Kind switch
            {
                CombatMovementKind.Advance => CombatActivityMovement.Advance,
                CombatMovementKind.Reposition => CombatActivityMovement.Reposition,
                CombatMovementKind.Regroup => CombatActivityMovement.Regroup,
                CombatMovementKind.Retreat => CombatActivityMovement.Retreat,
                CombatMovementKind.Assist => CombatActivityMovement.Assist,
                CombatMovementKind.Protect => CombatActivityMovement.Protect,
                _ => CombatActivityMovement.Reposition
            };
        }

        return runtime.Plan?.Intent switch
        {
            CombatIntent.Hold => CombatActivityMovement.Hold,
            CombatIntent.Reposition => CombatActivityMovement.Reposition,
            CombatIntent.Assist => CombatActivityMovement.Assist,
            CombatIntent.Protect => CombatActivityMovement.Protect,
            CombatIntent.Regroup => CombatActivityMovement.Regroup,
            CombatIntent.Disengage => CombatActivityMovement.Retreat,
            CombatIntent.None => CombatActivityMovement.Observe,
            _ => CombatActivityMovement.None
        };
    }

    /// <summary>根据本轮选择的单值用途区分准备阶段和实际启动阶段。</summary>
    private static CombatActivityAction ResolveActionActivity(
        CombatActionUse use,
        bool preparing)
    {
        return use switch
        {
            CombatActionUse.Defense => preparing
                ? CombatActivityAction.PrepareDefense
                : CombatActivityAction.Defend,
            CombatActionUse.Support => preparing
                ? CombatActivityAction.PrepareSupport
                : CombatActivityAction.Support,
            CombatActionUse.Control => preparing
                ? CombatActivityAction.PrepareControl
                : CombatActivityAction.Control,
            CombatActionUse.Offense => preparing
                ? CombatActivityAction.PrepareAttack
                : CombatActivityAction.Attack,
            _ => CombatActivityAction.None
        };
    }

    /// <summary>切换展示活动时记录独立计时起点。</summary>
    private static void SetDisplayedActivity(
        CombatActorRuntime runtime,
        CombatActivityPresentation activity,
        double now)
    {
        if (runtime.DisplayedActivity == activity) return;
        runtime.DisplayedActivity = activity;
        runtime.DisplayedActivityStartedAt = now;
    }

    /// <summary>角色离开战术交战时清除仅供界面使用的活动状态。</summary>
    private static void ResetDisplayedActivity(CombatActorRuntime runtime)
    {
        runtime.ActiveActionUse = CombatActionUse.None;
        runtime.ActionPresentationUntil = 0d;
        runtime.LostContactSince = 0d;
        runtime.DisplayedActivity = default;
        runtime.DisplayedActivityStartedAt = 0d;
    }

    /// <summary>判断目标当前能否受到角色攻击，不推断双方敌对关系。</summary>
    internal static bool CanDamageTarget(Actor actor, BaseSimObject target)
    {
        return !actor.isRekt() &&
               !target.isRekt() &&
               target != actor &&
               YuanshenTravelService.CanTargetSoulCarrier(actor, target) &&
               actor.canAttackTarget(
                   target,
                   pCheckForFactions: true,
                   pAttackBuildings: actor.asset.can_attack_buildings);
    }

    /// <summary>判断目标能否作为个人战术敌人继续追击。</summary>
    internal static bool CanEngageTarget(Actor actor, BaseSimObject target)
    {
        if (!CanDamageTarget(actor, target) ||
            !SkillTargetRelationResolver.HasHostileRelation(actor, target))
            return false;
        if (target.isActor() &&
            !actor.hasStatusTantrum() &&
            !actor.areFoes(target) &&
            target.a.is_unconscious)
            return false;

        float distance = actor.distanceToObjectTarget(target);
        if (distance > 50f) return false;
        return distance <= 20f || !target.isActor() || !target.a.isTask("run_away");
    }

    /// <summary>判断目标能否传播给战斗群组；个人仇恨不传播，发狂目标仍视为群组敌人。</summary>
    internal static bool IsGroupHostileTarget(Actor actor, BaseSimObject target)
    {
        return SkillTargetRelationResolver.IsSharedHostile(actor, target);
    }

    private static bool HasValidHostileBindings(CombatPlan plan)
    {
        for (int i = 0; i < plan.ActionSequence.Length; i++)
        {
            CombatPlannedAction action = plan.ActionSequence[i];
            if (action.Use is not (CombatActionUse.Offense or CombatActionUse.Control) ||
                action.Candidate.Profile.TargetMode ==
                ActiveAbilityTargetMode.Self)
                continue;
            if (action.Target.Id != plan.PrimaryEnemy.Id) return false;
        }

        return true;
    }

    private static BaseSimObject ResolveActionTarget(
        Actor actor,
        CombatPlan plan,
        in CombatPlannedAction plannedAction)
    {
        CombatActionCandidate candidate = plannedAction.Candidate;
        if (candidate.Profile.TargetMode ==
            ActiveAbilityTargetMode.Self)
            return actor;
        if (plannedAction.Target.Object != null &&
            !plannedAction.Target.Object.isRekt())
            return plannedAction.Target.Object;
        if (plannedAction.Use is CombatActionUse.Defense or CombatActionUse.Support)
            return actor;
        return plan.PrimaryEnemy.Object;
    }

    private static bool IsWithinImmediateActionRange(
        Actor actor,
        BaseSimObject enemy,
        BaseSimObject actionTarget,
        CombatActionCandidate candidate)
    {
        CombatActionProfile profile = candidate.Profile;
        bool selfCenteredHostile = actionTarget == actor;
        if (!selfCenteredHostile)
            return IsWithinActionRange(actor, actionTarget, profile);
        float effectRange = Mathf.Max(profile.MaxRange, profile.EffectRadius) + enemy.stats[S.size];
        return Vector2.Distance(actor.current_position, enemy.current_position) <= effectRange;
    }

    private static bool IsWithinPlannedActionRange(
        Actor actor,
        CombatPlan plan,
        in CombatPlannedAction plannedAction,
        BaseSimObject actionTarget)
    {
        CombatActionProfile profile = plannedAction.Candidate.Profile;
        bool selfCenteredHostile =
            actionTarget == actor &&
            plannedAction.Use is CombatActionUse.Offense or CombatActionUse.Control;
        if (!selfCenteredHostile)
            return IsWithinActionRange(actor, actionTarget, profile);

        BaseSimObject enemy = plan.PrimaryEnemy.Object;
        float effectRange = Mathf.Max(profile.MaxRange, profile.EffectRadius) + enemy.stats[S.size];
        return Vector2.Distance(actor.current_position, enemy.current_position) <= effectRange;
    }

    private static bool IsWithinActionRange(
        Actor actor,
        BaseSimObject target,
        CombatActionProfile profile)
    {
        if (target == actor) return true;
        float distance = Vector2.Distance(actor.current_position, target.current_position);
        float maxRange = profile.MaxRange + target.stats[S.size];
        return distance >= profile.MinRange && distance <= maxRange;
    }

    private static float ResolveActualPower(Actor actor)
    {
        return CombatObservationService.ResolveKnownPower(actor);
    }

    private static float ResolveHealthRatio(BaseSimObject obj)
    {
        return obj.isRekt()
            ? 0f
            : Mathf.Clamp01(obj.getHealth() / Mathf.Max(1f, obj.getMaxHealth()));
    }

    internal static bool CanRetreat(Actor actor)
    {
        return !actor.hasTrait("madness") &&
               !actor.hasStatusTantrum() &&
               !actor.hasStatus("possessed");
    }

    private static double ResolvePlanInterval(
        Actor actor,
        bool highFidelity,
        int revision)
    {
        float min = highFidelity ? 0.35f : 1.2f;
        float max = highFidelity ? 0.65f : 2.4f;
        unchecked
        {
            long hash = actor.getID() * 73856093L ^ revision * 19349663L;
            float roll = (hash & 0xFFFF) / 65535f;
            return CombatNumeric.ToDouble(Mathf.Lerp(min, max, roll));
        }
    }

    /// <summary>
    /// 为未能启动的动作提供与技能冷却无关的短退避，避免概率检定被模拟帧率放大。
    /// 退避期间角色仍可按当前计划移动和重新选位。
    /// </summary>
    private static double ResolveActionRetryDelay(Actor actor, int revision)
    {
        bool highFidelity = IsHighFidelity(actor);
        float min = highFidelity ? 0.18f : 0.55f;
        float max = highFidelity ? 0.32f : 0.9f;
        unchecked
        {
            long hash = actor.getID() * 83492791L ^ revision * 2971215073L;
            float roll = (hash & 0xFFFF) / 65535f;
            return CombatNumeric.ToDouble(Mathf.Lerp(min, max, roll));
        }
    }

    /// <summary>
    /// 判断角色是否已经处于需要完整规划的活动状态。仅有过期观察不会让和平角色持续活跃。
    /// </summary>
    private static bool HasActivePlanningReason(
        Actor actor,
        CombatActorRuntime runtime,
        double now)
    {
        if (!actor.attack_target.isRekt() && CanEngageTarget(actor, actor.attack_target))
            return true;
        if (HasValidAggressionTarget(actor)) return true;
        if (runtime != null)
        {
            if (runtime.ExternalTargetDirty || runtime.IsEngaged || runtime.Plan?.HasEnemy == true)
                return true;
            foreach (CombatThreatSignal signal in runtime.IncomingThreats.Values)
            {
                if (!signal.Attacker.isRekt() &&
                    !signal.Victim.isRekt() &&
                    now - signal.LastThreatAt <= TacticalCombatSettings.ThreatLifetime)
                    return true;
            }
        }

        if (!TryGetExistingGroupState(actor, out CombatGroupRuntime armyRuntime))
            return false;
        if (armyRuntime.Routed) return true;
        return armyRuntime.DirectiveExpiresAt > now &&
               (armyRuntime.Directive is CombatDirective.Attack or CombatDirective.Protect) &&
               now - armyRuntime.LatestSharedAwarenessAt <=
               TacticalCombatSettings.TacticalLocationLifetime;
    }

    /// <summary>仅让当前可见或收藏角色使用高频规划；境界和战力不再提高后台刷新频率。</summary>
    private static bool IsHighFidelity(Actor actor)
    {
        return actor.is_visible || actor.isFavorite();
    }

    /// <summary>验证原版强制攻击目标，并在全部失效时一次性清空陈旧 ID。</summary>
    private static bool HasValidAggressionTarget(Actor actor)
    {
        if (actor._aggression_targets.Count == 0) return false;
        foreach (long targetId in actor._aggression_targets)
        {
            BaseSimObject target = World.world.units.get(targetId);
            if (CanEngageTarget(actor, target) && !actor.shouldIgnoreTarget(target))
                return true;
        }

        actor._aggression_targets.Clear();
        return false;
    }

    /// <summary>为和平状态生成稳定的角色级探测抖动，避免整批单位同时扫描敌人。</summary>
    private static float ResolveDormantProbeInterval(Actor actor)
    {
        unchecked
        {
            long hash = actor.getID() * 1103515245L + 12345L;
            float roll = (hash & 0xFFFF) / 65535f;
            bool highFidelity = IsHighFidelity(actor);
            return Mathf.Lerp(
                highFidelity
                    ? TacticalCombatSettings.VisibleDormantProbeMinInterval
                    : TacticalCombatSettings.BackgroundDormantProbeMinInterval,
                highFidelity
                    ? TacticalCombatSettings.VisibleDormantProbeMaxInterval
                    : TacticalCombatSettings.BackgroundDormantProbeMaxInterval,
                roll);
        }
    }

    /// <summary>只在性能采样期间读取高精度计时器。</summary>
    private static long StartPlanningMeasurement()
    {
        return SimulationTickBenchmark.IsCapturing
            ? Stopwatch.GetTimestamp()
            : 0L;
    }

    /// <summary>向 b3 分阶段性能统计写入耗时与扫描数量。</summary>
    private static void RecordPlanningMeasurement(
        string id,
        long startedAt,
        int counter)
    {
        if (startedAt == 0L) return;
        double seconds = CombatNumeric.TicksToSeconds(
            Stopwatch.GetTimestamp() - startedAt,
            Stopwatch.Frequency);
        SimulationTickBenchmark.RecordCombatPlanningDetailMetric(id, seconds, counter);
    }

    private static void RequestDecisionRefresh(CombatActorRuntime runtime)
    {
        runtime.NextPlanAt = 0d;
        runtime.TouchRevision();
        CombatDiagnostics.RecordReplan();
    }

    /// <summary>使移动订单失效并立即请求新决策；新计划提交前不会主动截断旧路径。</summary>
    private static void RequestMovementRefresh(
        CombatActorRuntime runtime,
        bool clearBearing)
    {
        CombatMovementService.Invalidate(runtime, clearBearing);
        RequestDecisionRefresh(runtime);
    }

    private static void RemoveExpiredRuntimeEntries(
        CombatActorRuntime runtime,
        double now)
    {
        CombatObservationService.RemoveExpired(runtime.Observations, now);
        RemoveExpiredThreats(runtime.IncomingThreats, now);
        if (runtime.IgnoreCurrentTargetUntil <= now)
        {
            runtime.IgnoredTargetId = 0;
            runtime.IgnoreCurrentTargetUntil = 0d;
        }

        if (runtime.RecentAttackers.Count == 0 && runtime.Cooldowns.Count == 0) return;
        using var staleAttackers = new ListPool<long>();
        foreach (KeyValuePair<long, double> pair in runtime.RecentAttackers)
        {
            if (now - pair.Value > TacticalCombatSettings.TacticalLocationLifetime)
                staleAttackers.Add(pair.Key);
        }

        for (int i = 0; i < staleAttackers.Count; i++)
            runtime.RecentAttackers.Remove(staleAttackers[i]);

        using var staleCooldowns = new ListPool<CombatActionKey>();
        foreach (KeyValuePair<CombatActionKey, double> pair in runtime.Cooldowns)
        {
            if (pair.Value <= now) staleCooldowns.Add(pair.Key);
        }

        for (int i = 0; i < staleCooldowns.Count; i++)
            runtime.Cooldowns.Remove(staleCooldowns[i]);
    }

    /// <summary>移除超过响应窗口或任一参与者已经失效的威胁。</summary>
    private static void RemoveExpiredThreats(
        IDictionary<CombatThreatKey, CombatThreatSignal> threats,
        double now)
    {
        if (threats.Count == 0) return;
        using var stale = new ListPool<CombatThreatKey>();
        foreach (KeyValuePair<CombatThreatKey, CombatThreatSignal> pair in threats)
        {
            CombatThreatSignal signal = pair.Value;
            if (signal.Attacker.isRekt() ||
                signal.Victim.isRekt() ||
                now - signal.LastThreatAt > TacticalCombatSettings.ThreatLifetime)
                stale.Add(pair.Key);
        }

        for (int i = 0; i < stale.Count; i++) threats.Remove(stale[i]);
    }

    /// <summary>在没有持续威胁时缓慢恢复个人士气，避免一次受创永久改变后续所有战斗。</summary>
    private static void RecoverActorMorale(CombatActorRuntime runtime, double now)
    {
        double elapsed = runtime.LastMoraleUpdateAt <= 0d
            ? 0d
            : Math.Max(0d, now - runtime.LastMoraleUpdateAt);
        runtime.LastMoraleUpdateAt = now;
        if (runtime.RecentAttackers.Count == 0)
            runtime.Morale = Mathf.Clamp01(runtime.Morale + (float)elapsed * 0.02f);
    }

    /// <summary>定期回收长期没有任何成员参与规划的战斗群组运行时。</summary>
    private static void CleanupStaleGroupStates(double now)
    {
        if (now < nextGlobalCleanupAt) return;
        nextGlobalCleanupAt = now + Math.Max(5d, TimeScales.SecPerYear);
        double lifetime = Math.Max(30d, TimeScales.SecPerYear * 20d);
        using var stale = new ListPool<CombatGroupKey>();
        foreach (KeyValuePair<CombatGroupKey, CombatGroupRuntime> pair in GroupStates)
        {
            if (now - pair.Value.LastUpdatedAt > lifetime) stale.Add(pair.Key);
        }

        for (int i = 0; i < stale.Count; i++) GroupStates.Remove(stale[i]);
    }

    /// <summary>
    /// 将一次真实敌对行为记录到受害者侧，并仅把公开敌人或发狂目标发布给受害者所属战斗群组。
    /// </summary>
    private static void RecordIncomingThreat(
        Actor attacker,
        Actor victim,
        CombatActorRuntime victimRuntime,
        CombatObservation observation,
        float severity,
        double now)
    {
        Content.Autonomy.SettlementWatch.Attacked(attacker, victim);
        victimRuntime.RecentAttackers[attacker.getID()] = now;
        CombatThreatSignal personal = UpsertThreatSignal(
            victimRuntime.IncomingThreats,
            attacker,
            victim,
            observation,
            severity,
            now,
            TacticalCombatSettings.PersonalThreatLimit);
        CombatGroupRuntime sharedGroup = null;
        CombatGroupKey groupKey = default;
        ICombatGroupProvider groupProvider = null;
        if (IsGroupHostileTarget(victim, attacker) &&
            TryResolveCombatGroup(
                victim,
                out groupKey,
                out groupProvider))
        {
            sharedGroup = GetOrCreateGroupState(groupKey, groupProvider);
            UpsertThreatSignal(
                sharedGroup.SharedThreats,
                attacker,
                victim,
                observation,
                personal.Severity,
                now,
                TacticalCombatSettings.GroupThreatLimit);
            sharedGroup.LatestSharedAwarenessAt = now;
        }

        CombatSpatialAwarenessIndex.Publish(personal, now, groupProvider, groupKey);
        victimRuntime.LostContactSince = 0d;
        RequestDecisionRefresh(victimRuntime);
        CombatDiagnostics.RecordThreatSignal();
    }

    /// <summary>
    /// 由区块威胁索引唤醒附近友军。没有战斗运行时的角色只重置轻量探测计时，不会因此分配字典。
    /// </summary>
    internal static void WakeForNearbyThreat(Actor actor)
    {
        if (actor.isRekt()) return;
        actor._timeout_targets = 0f;
        if (!ActorStates.TryGetValue(actor.getID(), out CombatActorRuntime runtime)) return;
        runtime.NextPlanAt = 0d;
        runtime.TouchRevision();
    }

    /// <summary>更新一条威胁并按最旧访问时间维持字典上限。</summary>
    private static CombatThreatSignal UpsertThreatSignal(
        IDictionary<CombatThreatKey, CombatThreatSignal> threats,
        Actor attacker,
        Actor victim,
        CombatObservation observation,
        float severity,
        double now,
        int limit)
    {
        var key = new CombatThreatKey(attacker.getID(), victim.getID());
        if (!threats.TryGetValue(key, out CombatThreatSignal signal))
        {
            signal = new CombatThreatSignal
            {
                Attacker = attacker,
                Victim = victim,
                AttackerId = attacker.getID(),
                VictimId = victim.getID()
            };
            threats.Add(key, signal);
        }

        signal.Attacker = attacker;
        signal.Victim = victim;
        signal.AttackerPosition = observation.LastPosition;
        signal.VictimPosition = victim.current_position;
        signal.AttackerHealthRatio = observation.LastHealthRatio;
        signal.AttackerPower = observation.EstimatedPower;
        signal.AttackerSize = observation.LastSize;
        signal.AttackerAirborne = observation.LastAirborne;
        signal.Confidence = observation.Confidence;
        signal.Severity = Mathf.Max(signal.Severity, Mathf.Clamp01(severity));
        signal.LastThreatAt = now;
        TrimThreats(threats, limit);
        return signal;
    }

    /// <summary>移除威胁字典中最久未更新的记录，保持运行时引用有界。</summary>
    private static void TrimThreats(
        IDictionary<CombatThreatKey, CombatThreatSignal> threats,
        int limit)
    {
        while (threats.Count > limit)
        {
            CombatThreatKey oldestKey = default;
            double oldestTime = double.MaxValue;
            foreach (KeyValuePair<CombatThreatKey, CombatThreatSignal> pair in threats)
            {
                if (pair.Value.LastThreatAt >= oldestTime) continue;
                oldestKey = pair.Key;
                oldestTime = pair.Value.LastThreatAt;
            }

            threats.Remove(oldestKey);
        }
    }

    private static void PublishObservationToGroup(
        Actor actor,
        CombatObservation observation,
        double now)
    {
        if (!IsGroupHostileTarget(actor, observation.TargetObject)) return;
        if (!TryResolveCombatGroup(actor, out CombatGroupKey key, out ICombatGroupProvider provider))
            return;
        CombatGroupRuntime runtime = GetOrCreateGroupState(key, provider);
        CombatObservationService.PublishShared(
            runtime,
            observation,
            now);
        runtime.LatestSharedAwarenessAt = now;
    }

    private static CombatActorRuntime GetOrCreateActorState(Actor actor)
    {
        long id = actor.getID();
        if (ActorStates.TryGetValue(id, out CombatActorRuntime runtime)) return runtime;
        runtime = new CombatActorRuntime
        {
            LastProgressAt = CurrentTime,
            LastProgressPosition = actor.current_position,
            LastMoraleUpdateAt = CurrentTime
        };
        ActorStates.Add(id, runtime);
        return runtime;
    }

    private static CombatGroupRuntime GetOrCreateGroupState(
        in CombatGroupKey key,
        ICombatGroupProvider provider)
    {
        if (GroupStates.TryGetValue(key, out CombatGroupRuntime runtime)) return runtime;
        runtime = new CombatGroupRuntime
        {
            GroupKey = key,
            Provider = provider,
            LastUpdatedAt = CurrentTime,
            Directive = CombatDirective.Hold
        };
        Actor captain = provider.ResolveLeader(key);
        if (!captain.isRekt()) runtime.LastCaptainId = captain.getID();
        GroupStates.Add(key, runtime);
        return runtime;
    }

    /// <summary>按注册优先级解析角色当前使用的战斗群组。</summary>
    internal static bool TryResolveCombatGroup(
        Actor actor,
        out CombatGroupKey key,
        out ICombatGroupProvider provider)
    {
        for (var i = 0; i < GroupProviders.Count; i++)
        {
            ICombatGroupProvider candidate = GroupProviders[i].Provider;
            if (!candidate.TryResolveGroup(actor, out key)) continue;
            provider = candidate;
            return true;
        }

        key = default;
        provider = null;
        return false;
    }

    /// <summary>供空间敌情索引解析角色当前群组，不创建运行时或收集成员。</summary>
    internal static bool TryResolveCombatGroupKey(Actor actor, out CombatGroupKey key)
    {
        return TryResolveCombatGroup(actor, out key, out _);
    }

    /// <summary>只读取已经建立的角色战斗群组运行时。</summary>
    private static bool TryGetExistingGroupState(Actor actor, out CombatGroupRuntime runtime)
    {
        runtime = null;
        return GroupStates.Count != 0 && TryResolveCombatGroup(actor, out CombatGroupKey key, out _) &&
               GroupStates.TryGetValue(key, out runtime);
    }

    /// <summary>解析角色所属战斗群组的集结领导者。</summary>
    private static Actor ResolveCombatGroupLeader(Actor actor)
    {
        return TryResolveCombatGroup(actor, out CombatGroupKey key, out ICombatGroupProvider provider)
            ? provider.ResolveLeader(key)
            : null;
    }

    private static double CurrentTime => World.world?.getCurWorldTime() ?? 0d;

    /// <summary>战斗群组提供者与固定解析优先级。</summary>
    private readonly struct CombatGroupProviderEntry
    {
        /// <summary>创建提供者记录。</summary>
        internal CombatGroupProviderEntry(ICombatGroupProvider provider, int priority)
        {
            Provider = provider;
            Priority = priority;
        }

        internal ICombatGroupProvider Provider { get; }
        internal int Priority { get; }
    }

    /// <summary>保持原版军队语义的内置战斗群组适配器。</summary>
    private sealed class ArmyCombatGroupProvider : ICombatGroupProvider
    {
        internal static ArmyCombatGroupProvider Instance { get; } = new();

        private ArmyCombatGroupProvider()
        {
        }

        /// <inheritdoc />
        public string Id => "worldbox.army";

        /// <inheritdoc />
        public bool TryResolveGroup(Actor actor, out CombatGroupKey key)
        {
            if (actor?.army != null)
            {
                key = new CombatGroupKey(Id, actor.army.id);
                return true;
            }

            key = default;
            return false;
        }

        /// <inheritdoc />
        public void CollectMembers(in CombatGroupKey key, IList<Actor> output)
        {
            Army army = World.world?.armies?.get(key.OwnerId);
            if (army == null) return;
            for (var i = 0; i < army.units.Count; i++) output.Add(army.units[i]);
        }

        /// <inheritdoc />
        public Actor ResolveLeader(in CombatGroupKey key)
        {
            return World.world?.armies?.get(key.OwnerId)?.getCaptain();
        }

        /// <inheritdoc />
        public CombatDirective ResolveDefaultDirective(in CombatGroupKey key, Actor actor)
        {
            return actor.city != null && actor.city.hasAttackZoneOrder()
                ? CombatDirective.Attack
                : CombatDirective.Hold;
        }

        /// <inheritdoc />
        public bool UsesRoutMechanics => true;
    }
}

/// <summary>
/// 协作模拟器在线程间传递的一次规划工作；Plan 只读快照，Commit 只在主线程运行。
/// </summary>
public sealed class CombatPlanningWorkItem
{
    private Actor actor;
    /// <summary>阻止迟到的计划提交给换图后同号或重用的人物。</summary>
    private Performance.SimulationActor receiver;
    private CombatPlanningSnapshot snapshot;
    private CombatPlan plan;

    internal CombatPlanningWorkItem(Actor actor, CombatPlanningSnapshot snapshot)
    {
        this.actor = actor;
        receiver = new Performance.SimulationActor(actor);
        this.snapshot = snapshot;
    }

    /// <summary>在工作线程执行纯数据规划。</summary>
    public void Plan()
    {
        plan = CombatPlanner.Plan(snapshot);
    }

    /// <summary>回到主线程后按版本提交计划。</summary>
    public void Commit()
    {
        if (!receiver.Matches(actor) || actor.id != snapshot.ActorId) return;
        CombatWorldService.Commit(actor, snapshot, plan);
    }

    /// <summary>释放对实时对象和快照的引用，供协作运行器复用数组。</summary>
    public void Reset()
    {
        actor = null;
        receiver = default;
        snapshot = null;
        plan = null;
    }
}
