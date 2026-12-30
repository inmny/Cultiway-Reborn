using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using ai;
using ai.behaviours;
using Cultiway.Core.BuildingComponents;
using Cultiway.Content.Systems.Logic;
using Cultiway.Core.Libraries;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.Combat.Tactical;
using Cultiway.Core.Performance;
using Cultiway.Utils.Extension;
using HarmonyLib;
using life.taxi;
using strings;
using tools;
using UnityEngine;
using SkillManager = Cultiway.Core.Skills.SkillRuntime;

namespace Cultiway.Patch
{
    internal static partial class PatchAboutPathfinding
    {
        private const float DiagonalTileDistance = 1.41421356237f;
        private const float CalibrationRepeatCooldownSeconds = 0.25f;
        private const string SocializeGoToTargetTaskId = "socialize_go_to_target";
        private const PathTileFlags RuntimeTileFlags = PathTileFlags.HasType | PathTileFlags.Block |
                                                       PathTileFlags.Lava | PathTileFlags.Ocean |
                                                       PathTileFlags.Liquid | PathTileFlags.DamageUnits |
                                                       PathTileFlags.Navigable | PathTileFlags.Fire | PathTileFlags.Road;
        private static readonly ConcurrentDictionary<long, CalibrationState> CalibrationStates = new();

        /**寻路调整方案
        * （1）完全替换原版寻路，调用goTo后会提交一个任务用以多线程寻路，goTo这边的结果始终为成功
        * （2）多线程寻路不要求最优，但省时、流式输出。
        * （3）当调用goTo之后会将生物设置为等待寻路结果的情况，啥事都不干（如果有突发事件则直接打断寻路任务）
        */
        [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.goTo))]
        private static bool goTo_prefix(ref ExecuteEvent __result, Actor __instance, WorldTile pTile,
            bool pPathOnWater = false, bool pWalkOnBlocks = false, bool pWalkOnLava = false,
            int pLimitPathfindingRegions = 0)
        {
            GoToProfiler.CallMeasurement measurement = GoToProfiler.StartCall(__instance);
            //AbortPath(__instance);
            if (__instance?.data == null || pTile == null)
            {
                __result = ExecuteEvent.False;
                measurement.Complete(GoToTraceOutcome.Invalid);
                return false;
            }

            if (__instance.current_tile == pTile)
            {
                long sameTileStartedAt = measurement.StartSegment();
                PathFinder.Instance.Cancel(__instance);
                __instance.clearOldPath();
                __instance.setTileTarget(pTile);
                __instance.moveTo(pTile);
                measurement.CompleteSegment(GoToTraceSegment.SameTile, sameTileStartedAt);
                __result = ExecuteEvent.True;
                measurement.Complete(GoToTraceOutcome.SameTile);
                return false;
            }

            if (Content.RidingSystem.Pairs.ContainsKey(__instance.id) &&
                __instance.GetExtend().TryGetComponent(out Content.Riding ride) && ride.Waterborne)
                pPathOnWater = true;
            long validateStartedAt = measurement.StartSegment();
            bool canAcceptRequest = PathFinder.Instance.CanAcceptRequest(__instance, pTile, out _);
            measurement.CompleteSegment(GoToTraceSegment.Validate, validateStartedAt);
            if (!canAcceptRequest)
            {
                __result = ExecuteEvent.False;
                measurement.Complete(GoToTraceOutcome.Rejected);
                return false;
            }

            long setupStartedAt = measurement.StartSegment();
            __instance.setTileTarget(pTile);
            measurement.CompleteSegment(GoToTraceSegment.Setup, setupStartedAt);

            long requestStartedAt = measurement.StartSegment();
            bool wasMoving = __instance.is_moving;
            MovementMethod travel = Content.Patch.PatchAboutFly.TravelMode(__instance, pTile);
            PathSubmissionResult submission = travel == MovementMethod.Walk
                ? PathFinder.Instance.RequestPathDetailed(__instance, pTile, pPathOnWater, pWalkOnBlocks,
                    pWalkOnLava, pLimitPathfindingRegions)
                : PathFinder.Instance.SubmitDirect(__instance, pTile, travel);
            measurement.CompleteSegment(GoToTraceSegment.Request, requestStartedAt);
            if (submission.Accepted && !wasMoving && submission.Kind != PathSubmissionKind.Reused)
            {
                __instance.next_step_position = __instance.current_tile?.posV3 ?? __instance.next_step_position;
                __instance.setNotMoving();
            }

            __result = submission.Accepted ? ExecuteEvent.True : ExecuteEvent.False;
            measurement.Complete(submission.Accepted ? GoToTraceOutcome.Requested : GoToTraceOutcome.Rejected);
            return false;
        }

        /// <summary>可能沿路加速的步行和可乘马车的旅程使用按时间计价的寻路。</summary>
        /// <param name="pActor">要重新寻路的单位。</param>
        [HarmonyPrefix, HarmonyPatch(typeof(ActorMove), nameof(ActorMove.goTo))]
        private static bool StartNativeSearch(Actor pActor, WorldTile pTileTarget, bool pPathOnLiquid, bool pWalkOnBlocks,
            bool pPathOnLava, int pLimitPathfindingRegions, ref ExecuteEvent __result)
        {
            var from = pActor.current_tile;
            bool useRoad = DebugConfig.isOn(DebugOption.SystemUnitPathfinding) &&
                           from?.Type?.ground == true && pTileTarget?.Type?.ground == true &&
                           from.region?.island != null && from.region.island == pTileTarget.region?.island &&
                           PathNavigationGridService.Current?.HasNearbyRoad(from.tile_id, pTileTarget.tile_id) == true &&
                           RoadTravelSpeed.CanUseRoads(pActor);
            if (useRoad || WagonTransportSystem.CanOfferTrip(pActor, pTileTarget))
            {
                pActor.clearOldPath();
                pActor.split_path = SplitPathStatus.Normal;
                return goTo_prefix(ref __result, pActor, pTileTarget, pPathOnLiquid, pWalkOnBlocks, pPathOnLava,
                    pLimitPathfindingRegions);
            }

            if (PathFinder.Instance.IsActorPathing(pActor))
            {
                PathFinder.Instance.Cancel(pActor);
            }
            return true;
        }

        /// <summary>原版把只有地区名单的空路线算作成功时，交由模组从当前位置重新寻路。</summary>
        /// <param name="pActor">有目的地却没有可走路线的单位。</param>
        /// <param name="pPathOnLiquid">是否允许走水路。</param>
        /// <param name="pWalkOnBlocks">是否允许经过障碍。</param>
        /// <param name="pPathOnLava">是否允许经过岩浆。</param>
        /// <param name="pLimitPathfindingRegions">本次寻路的地区数量限制。</param>
        /// <param name="__result">改用模组寻路后的结果。</param>
        [HarmonyPostfix, HarmonyPatch(typeof(ActorMove), nameof(ActorMove.goTo))]
        private static void RetryEmptyNativePath(Actor pActor, bool pPathOnLiquid, bool pWalkOnBlocks,
            bool pPathOnLava, int pLimitPathfindingRegions, ref ExecuteEvent __result)
        {
            // 直接调用原版寻路的其他模组遇到这类空路线会反复重试。
            if (__result != ExecuteEvent.True || pActor.current_path_global == null || pActor.current_path.Count != 0)
            {
                return;
            }

            pActor.clearOldPath();
            pActor.split_path = SplitPathStatus.Normal;
            goTo_prefix(ref __result, pActor, pActor.tile_target, pPathOnLiquid, pWalkOnBlocks, pPathOnLava,
                pLimitPathfindingRegions);
        }

        [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.updatePathMovement))]
        private static bool updatePathMovement(Actor __instance)
        {
            if (__instance == null)
            {
                return true;
            }

            if (__instance.isFollowingLocalPath() || __instance.current_path_global != null)
            {
                return true;
            }

            TryUpdateCustomPathMovement(__instance, true);
            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool TryUpdateCustomPathMovement(Actor actor, bool handleNoRequest)
        {
            var poll = PathFinder.Instance.OpenReadyCursor(actor, out var cursor);
            return TryHandleCustomPathPoll(actor, poll, ref cursor, handleNoRequest);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool TryHandleCustomPathPoll(
            Actor actor,
            PathPollResult poll,
            ref PathFinder.ReadyPathCursor cursor,
            bool handleNoRequest)
        {
            if (poll.Kind == PathPollKind.StepReady)
            {
                if (!cursor.TryExecuteCurrentStep(actor, HandleStep, out PathProcessResult stepResult))
                {
                    actor.setNotMoving();
                    actor.timer_action = 0.05f;
                    return true;
                }
                switch (stepResult.Kind)
                {
                    case PathProcessKind.Consumed:
                        cursor.Consume();
                        break;
                    case PathProcessKind.Abort:
                        HandlePathFailure(actor, stepResult.FailureReason, true, ref cursor);
                        break;
                    case PathProcessKind.Deferred:
                        actor.timer_action = 1f;
                        actor.setNotMoving();
                        break;
                }

                if (actor.tile_target == null)
                {
                    PathFinder.Instance.Cancel(actor);
                    cursor = default;
                    actor.stopMovement();
                }

                return true;
            }

            if (!handleNoRequest)
            {
                if (poll.Kind == PathPollKind.Completed)
                {
                    bool acknowledged = cursor.Acknowledge();
                    cursor = default;
                    return !acknowledged;
                }

                if (poll.Kind == PathPollKind.Failed)
                {
                    HandlePathFailure(actor, poll.FailureReason, false, ref cursor);
                    return true;
                }

                if (poll.Kind == PathPollKind.Cancelled)
                {
                    bool acknowledged = cursor.Acknowledge();
                    cursor = default;
                    return !acknowledged;
                }

                if (poll.Kind != PathPollKind.Waiting)
                {
                    return false;
                }

                actor.setNotMoving();
                actor.next_step_position = actor.current_tile?.posV3 ?? actor.next_step_position;
                actor.timer_action = 0.05f;
                return true;
            }

            switch (poll.Kind)
            {
                case PathPollKind.Waiting:
                    actor.setNotMoving();
                    actor.next_step_position = actor.current_tile?.posV3 ?? actor.next_step_position;
                    actor.timer_action = 0.05f;
                    return true;
                case PathPollKind.Completed:
                    if (cursor.Acknowledge()) actor.setNotMoving();
                    cursor = default;
                    return true;
                case PathPollKind.Failed:
                    HandlePathFailure(actor, poll.FailureReason, false, ref cursor);
                    return true;
                case PathPollKind.Cancelled:
                    if (cursor.Acknowledge()) actor.setNotMoving();
                    cursor = default;
                    return true;
                case PathPollKind.NoRequest:
                    actor.setNotMoving();
                    actor.timer_action = 1f;
                    return true;
            }

            return true;
        }

        private static bool CanUseFastMoveTo(WorldTile tile)
        {
            return GetFastMoveBlockReason(tile) == SlowMoveReason.None;
        }

        private static SlowMoveReason GetFastMoveBlockReason(WorldTile tile)
        {
            Building building = tile.building;
            if (tile.Type.step_action != null)
            {
                return SlowMoveReason.TileStepAction;
            }

            if (building?.asset == null || !building.asset.flora)
            {
                return SlowMoveReason.None;
            }

            BuildingAsset asset = building.asset;
            switch (asset.flora_type)
            {
                case FloraType.Fungi:
                    return WorldLawLibrary.world_law_exploding_mushrooms.isEnabled()
                        ? SlowMoveReason.FungiLaw
                        : SlowMoveReason.None;
                case FloraType.Plant:
                    if (asset.type == "type_flower" && WorldLawLibrary.world_law_nectar_nap.isEnabled())
                    {
                        return SlowMoveReason.FlowerNectarLaw;
                    }

                    return WorldLawLibrary.world_law_plants_tickles.isEnabled() ||
                           WorldLawLibrary.world_law_root_pranks.isEnabled()
                        ? SlowMoveReason.PlantLaw
                        : SlowMoveReason.None;
                default:
                    return SlowMoveReason.None;
            }
        }

        private static void FastMoveTo(Actor actor, WorldTile tile, bool adjacentStep)
        {
            SetMoveStepTile(actor, tile, adjacentStep);
            actor.next_step_position = new Vector2(tile.posV3.x, tile.posV3.y);
        }

        private static void FastMoveToWithMoveToSideEffects(
            Actor actor,
            WorldTile tile,
            bool adjacentStep)
        {
            if (!actor.has_attack_target &&
                actor.current_tile != null &&
                tile.isOnFire() &&
                !actor.current_tile.isOnFire() &&
                !actor.isImmuneToFire())
            {
                actor.cancelAllBeh();
                return;
            }

            SetMoveStepTile(actor, tile, adjacentStep);
            ApplyStepActionForCurrentTile(actor);

            actor.next_step_position = new Vector2(tile.posV3.x, tile.posV3.y);
        }

        private static void SetMoveStepTile(Actor actor, WorldTile tile, bool adjacentStep)
        {
            float previous = RoadTravelSpeed.SurfaceMultiplier(actor.current_tile?.Type);
            if (!actor._is_moving)
            {
                actor._is_moving = true;
                actor.batch.c_update_movement.Add(actor);
            }

            actor._next_step_tile = tile;
            if (adjacentStep)
            {
                actor.current_tile = tile;
                // 旧指令留下的重定位标记会在慢步走到格界前把所属格改回起点。
                actor.dirty_current_tile = false;
            }
            else if ((float)Toolbox.SquaredDistTile(actor.current_tile, tile) > 4f)
            {
                actor.dirty_current_tile = true;
            }
            else
            {
                actor.current_tile = tile;
            }
            RoadTravelSpeed.RefreshAfterStep(actor, previous);
        }

        private static void ApplyStepActionForCurrentTile(Actor actor)
        {
            var currentTile = actor.current_tile;
            var tileType = currentTile?.Type;
            if (tileType == null)
            {
                return;
            }

            if (tileType.step_action != null && Randy.randomChance(tileType.step_action_chance))
            {
                tileType.step_action(currentTile, actor);
            }

            var building = currentTile.building;
            if (building == null || !building.asset.flora)
            {
                return;
            }

            var buildingAsset = building.asset;
            switch (buildingAsset.flora_type)
            {
                case FloraType.Fungi:
                    if (WorldLawLibrary.world_law_exploding_mushrooms.isEnabled())
                    {
                        MapAction.damageWorld(currentTile, 5, AssetManager.terraform.get("grenade"));
                        EffectsLibrary.spawnAtTileRandomScale("fx_explosion_small", currentTile, 0.1f, 0.15f);
                    }

                    break;
                case FloraType.Plant:
                    if (buildingAsset.type == "type_flower" &&
                        WorldLawLibrary.world_law_nectar_nap.isEnabled() &&
                        Randy.randomChance(0.1f))
                    {
                        actor.makeSleep(10f);
                        break;
                    }

                    if (WorldLawLibrary.world_law_plants_tickles.isEnabled() && Randy.randomChance(0.3f))
                    {
                        actor.tryToGetSurprised(currentTile);
                    }

                    if (WorldLawLibrary.world_law_root_pranks.isEnabled() && Randy.randomChance(0.2f))
                    {
                        actor.makeStunned();
                    }

                    break;
            }
        }

        private static void HandlePathFailure(Actor actor, PathFailureReason reason, bool allowRecovery,
            ref PathFinder.ReadyPathCursor cursor)
        {
            bool recovered = allowRecovery && cursor.ScheduleRecovery(actor, reason);
            if (recovered)
            {
                actor.setNotMoving();
                cursor = default;
                return;
            }

            bool acknowledged = cursor.Acknowledge();
            cursor = default;
            if (!acknowledged) return;
            actor.setNotMoving();
            if (CombatWorldService.ReportPathFailure(actor))
            {
                return;
            }
            actor.cancelAllBeh();
        }

        [HarmonyPostfix, HarmonyPatch(typeof(Actor), nameof(Actor.isUsingPath))]
        private static void isUsingPath_postfix(Actor __instance, ref bool __result)
        {
            if (!__result && __instance?.tile_target != null)
            {
                __result = PathFinder.Instance.IsActorPathing(__instance);
            }
        }

        [HarmonyTranspiler, HarmonyPatch(typeof(Actor), nameof(Actor.u10_checkSmoothMovement))]
        private static IEnumerable<CodeInstruction> u10_checkSmoothMovement_transpiler(IEnumerable<CodeInstruction> codes)
        {
            var checkCalibrate = AccessTools.Method(typeof(Actor), "checkCalibrateTargetPosition");
            var updateMovement = AccessTools.Method(typeof(Actor), "updateMovement", new[] { typeof(float), typeof(float) });
            var checkCalibrateOptimized = AccessTools.Method(typeof(PatchAboutPathfinding),
                nameof(CheckCalibrateTargetPositionOptimized));
            var updateMovementOptimized = AccessTools.Method(typeof(PatchAboutPathfinding),
                nameof(UpdateMovementOptimized));

            foreach (var code in codes)
            {
                if (code.Calls(checkCalibrate))
                {
                    yield return new CodeInstruction(OpCodes.Call, checkCalibrateOptimized).WithLabels(code.labels);
                    continue;
                }

                if (code.Calls(updateMovement))
                {
                    yield return new CodeInstruction(OpCodes.Call, updateMovementOptimized).WithLabels(code.labels);
                    continue;
                }

                yield return code;
            }
        }

        [HarmonyPrefix, HarmonyPatch(typeof(Actor), "updateMovement")]
        private static bool updateMovement_prefix(Actor __instance, float pElapsed, float pWalkedDistance = 0f)
        {
            UpdateMovementOptimized(__instance, pElapsed, pWalkedDistance);
            return false;
        }

        /// <summary>玩家操控的平滑移动也遵守同一原地动作占用。</summary>
        /// <param name="__instance">当前受控角色。</param>
        /// <param name="__result">占用期间没有本次主动移动。</param>
        [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.updatePossessedMovementTowards))]
        private static bool updatePossessedMovementTowards_prefix(Actor __instance, ref float __result)
        {
            if (!CombatWorldService.ShouldPauseMovement(__instance)) return true;
            __result = 0f;
            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void CheckCalibrateTargetPositionOptimized(Actor actor)
        {
            var target = actor.beh_actor_target;
            if (target == null)
            {
                return;
            }

            var action = actor.hasTask() ? actor.ai.action : null;
            if (action == null || !action.calibrate_target_position || actor.hasRangeAttack())
            {
                return;
            }

            var isActorTarget = target.isActor();
            var targetActor = target.a;
            var targetTile = targetActor?.current_tile;
            var tileTarget = actor.tile_target;
            if (!isActorTarget || targetTile == null || tileTarget == null)
            {
                return;
            }

            var dx = targetTile.x - tileTarget.x;
            var dy = targetTile.y - tileTarget.y;
            var maxDist = action.check_actor_target_position_distance;
            if (dx * dx + dy * dy > maxDist * maxDist)
            {
                if (IsSocializeGoToTarget(actor))
                {
                    return;
                }

                if (ShouldSkipRepeatedCalibration(actor, action, targetActor, targetTile))
                {
                    return;
                }

                actor.clearPathForCalibration();
                action.startExecute(actor);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void UpdateMovementOptimized(Actor actor, float elapsed, float walkedDistance)
        {
            if (CombatWorldService.ShouldPauseMovement(actor)) return;

            var barriers = SkillManager.Barriers;
            bool checksWalls = barriers?.HasGroundBarriers == true;
            var movementBudget = actor._current_combined_movement_speed * elapsed;
            var canFlip = actor.asset.can_flip && actor.checkFlip();
            // 大多数步只在同一段内移动。触及端点、起步重合和需要过墙的段继续走完整流程。
            if (!checksWalls && walkedDistance == 0f && movementBudget > 0f)
            {
                Vector2 start = actor.current_position, end = actor.next_step_position;
                float x = end.x - start.x, y = end.y - start.y;
                float squared = x * x + y * y;
                if (squared >= movementBudget * movementBudget && squared > 0f)
                {
                    if (canFlip) actor.setFlip(start.x < end.x);
                    actor.current_position = MoveWithinSegment(start, x, y, movementBudget, squared);
                    return;
                }
            }
            var customPathCursor = default(PathFinder.ReadyPathCursor);
            Vector2 origin = actor.current_position;

            for (int i = 0; i < 256; i++)
            {
                var current = actor.current_position;
                var target = actor.next_step_position;

                if (canFlip)
                {
                    actor.setFlip(current.x < target.x);
                }

                var movementDelta = movementBudget - walkedDistance;
                if (movementDelta < 0f)
                {
                    movementDelta = 0f;
                }

                var dx = target.x - current.x;
                var dy = target.y - current.y;
                var distSq = dx * dx + dy * dy;
                var deltaSq = movementDelta * movementDelta;

                bool reachesTarget = distSq < deltaSq;
                var destination = target;
                if (!reachesTarget)
                {
                    if (movementDelta <= 0f || distSq <= 0f) return;
                    destination = MoveWithinSegment(current, dx, dy, movementDelta, distSq);
                }

                // 普通寻路直达这个入口。每一小段都要在写入位置、消费路径点之前检查墙面。
                if (checksWalls && ClipMovement(actor, barriers, current, destination)) return;

                actor.current_position = destination;
                if (!reachesTarget) return;
                var walked = GetBoundaryWalkedDistance(distSq);

                if (CombatWorldService.TryCompletePendingMovementStop(actor)) return;

                // 原版校位可能改变逻辑格，只有真实走到该格心后才能据此领取下一步。
                var arrived = actor._next_step_tile;
                if (arrived != null && arrived != actor.current_tile && destination == (Vector2)arrived.posV3)
                    actor.setCurrentTile(arrived);
                float previousSpeed = actor._current_combined_movement_speed;
                ContinuePathMovementFromSmooth(actor, ref customPathCursor);

                if (!actor.is_moving)
                {
                    return;
                }

                walkedDistance += walked;
                // 跨格时按已花时间折算剩余步长，不把平地的速度带进慢地形。
                if (previousSpeed != actor._current_combined_movement_speed && previousSpeed > 0f)
                {
                    walkedDistance *= actor._current_combined_movement_speed / previousSpeed;
                    movementBudget = actor._current_combined_movement_speed * elapsed;
                }
                if (walked > 0f && movementBudget > walkedDistance && actor.current_position.Equals(destination))
                    MovementTurns.Main.Corner(actor, origin, elapsed, walkedDistance / movementBudget);
            }
        }

        /// <summary>首段和剩余步长共用相同的浮点顺序。</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Vector2 MoveWithinSegment(Vector2 start, float x, float y, float distance, float squared)
        {
            float scale = distance / Mathf.Sqrt(squared);
            return new Vector2(start.x + x * scale, start.y + y * scale);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float GetBoundaryWalkedDistance(float distSq)
        {
            if (distSq <= 0f)
            {
                return 0f;
            }

            if (distSq > 0.999f && distSq < 1.001f)
            {
                return 1f;
            }

            if (distSq > 1.999f && distSq < 2.001f)
            {
                return DiagonalTileDistance;
            }

            return Mathf.Sqrt(distSq);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void ContinuePathMovementFromSmooth(
            Actor actor,
            ref PathFinder.ReadyPathCursor customPathCursor)
        {
            if (actor.isFollowingLocalPath() || actor.current_path_global != null)
            {
                actor.updatePathMovement();
                return;
            }

            if (actor.tile_target != null)
            {
                PathPollResult poll;
                if (customPathCursor.IsValid)
                {
                    poll = customPathCursor.Poll();
                }
                else
                {
                    poll = PathFinder.Instance.OpenReadyCursor(actor, out customPathCursor);
                }

                if (TryHandleCustomPathPoll(actor, poll, ref customPathCursor, false))
                {
                    return;
                }
            }

            actor.stopMovement();
        }

        [HarmonyPostfix, HarmonyPatch(typeof(MapBox), nameof(MapBox.clearWorld))]
        private static void clearWorld_prefix()
        {
            CalibrationStates.Clear();
        }
        [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.Dispose))]
        private static void Dispose_prefix(Actor __instance)
        {
            if (__instance.data == null) return;
            CalibrationStates.TryRemove(__instance.data.id, out _);
            // 主菜单世界还没有寻路器，清理时不能假定它已就绪
            if (PathFinder.Instance == null) return;
            lock (PathFinder.ActorSyncLock)
            {
                PathFinder.Instance.Cancel(__instance);
            }
        }

        [HarmonyPrefix, HarmonyPatch(typeof(Building), nameof(Building.setState))]
        private static void setState_prefix(Building __instance, BuildingState pState)
        {
            foreach (var portal_asset in ModClass.L.PortalLibrary.list)
            {
                if (portal_asset.Buildings.Contains(__instance.asset))
                {
                    if (pState == BuildingState.Normal)
                    {
                        Portal portal = __instance.GetBuildingComponent<Portal>();
                        if (portal == null)
                        {
                            portal = __instance.addComponent<Portal>();
                            portal.Asset = portal_asset;
                        }
                        PortalRegistry.Instance.RegisterOrUpdate(new PortalDefinition(portal, __instance.id, __instance.getConstructionTile(), 1, 1, new List<PortalConnection>()));
                        portal_asset.RequestRebuildGraph?.Invoke(portal);
                    }
                    else if (pState == BuildingState.Ruins || pState == BuildingState.Removed)
                    {
                        PortalRegistry.Instance.Remove(__instance.id);

                        Portal portal = __instance.GetBuildingComponent<Portal>();
                        if (portal == null)
                        {
                            portal = __instance.addComponent<Portal>();
                            portal.Asset = portal_asset;
                        }
                        portal_asset.RequestRebuildGraph?.Invoke(portal);
                    }
                    break;
                }
            }
        }
        [HarmonyPrefix, HarmonyPatch(typeof(MapChunkManager), nameof(MapChunkManager.updateDirty))]
        private static void updateDirty_prefix(MapChunkManager __instance, ref bool __state)
        {
            __state = false;
            if (!DebugConfig.isOn(DebugOption.SystemUpdateDirtyChunks))
            {
                return;
            }
            if (!__instance.isAllChunksDirty() && World.world.isActionHappening())
            {
                return;
            }
            var dirtyLinks = __instance._dirty_chunks_links;
            var dirtyRegions = __instance._dirty_chunks_regions;
            if ((dirtyLinks == null || dirtyRegions == null) ||
                (dirtyLinks.Count == 0 && dirtyRegions.Count == 0))
            {
                return;
            }
            PathNavigationGridService.MarkTopologyDirty(dirtyRegions);
            PathNavigationGridService.MarkTopologyDirty(dirtyLinks);
            __state = true;
        }
        [HarmonyPostfix, HarmonyPatch(typeof(MapChunkManager), nameof(MapChunkManager.updateDirty))]
        private static void updateDirty_postfix(bool __state)
        {
            if (!__state) return;
            WaterConnectivityUpdater.RequestRebuild();
        }
        [HarmonyPrefix, HarmonyPatch(typeof(Actor), nameof(Actor.u1_checkInside))]
        private static bool u1_checkInside_prefix(Actor __instance)
        {
            // 这里仅同步船内乘客。普通步行者无需查询建筑、附体和小世界归属。
            if (__instance.is_inside_boat)
            {
                Actor actor = __instance.inside_boat?.actor ?? World.world.units.get(__instance.data.transportID);
                if (actor == null)
                {
                    __instance.is_inside_boat = false;
                    return false;
                }
                __instance.setCurrentTilePosition(actor.current_tile);
                __instance.skipUpdates();
            }
            return false;
        }


        private static PathProcessResult HandleStep(Actor actor, PathStep step, PathAccess access)
        {
            if (step.Method is MovementMethod.Flight or MovementMethod.Transport)
            {
                var goal = TileTraversalInfo.ResolveTile(step.TileId);
                if (goal == null || actor.tile_target != goal || Content.Patch.PatchAboutFly.TravelMode(actor, goal) != step.Method)
                    return PathProcessResult.Abort(PathFailureReason.StepBlocked);
                if (step.Method == MovementMethod.Transport)
                {
                    actor.setCurrentTilePosition(goal);
                    actor.stopMovement();
                }
                else
                {
                    if (!Content.Patch.PatchAboutFly.StartCultiwayFlight(actor))
                        return PathProcessResult.Abort(PathFailureReason.StepBlocked);
                    actor.moveTo(goal);
                }
                return PathProcessResult.Consumed();
            }
            if (step.Method == MovementMethod.Portal)
            {
                return HandlePortal(actor, step);
            }

            return step.Method switch
            {
                MovementMethod.Walk => TryMove(actor, step, access),
                MovementMethod.Swim => TryMove(actor, step, access),
                _ => PathProcessResult.Deferred()
            };
        }

        [HarmonyTranspiler, HarmonyPatch(typeof(BehBoatTransportDoLoading), nameof(BehBoatTransportDoLoading.execute))]
        private static IEnumerable<CodeInstruction> BehBoatTransportDoLoading_execute_transpiler(IEnumerable<CodeInstruction> codes)
        {
            var list = codes.ToList();
            
            // 在list中找到这样一个下标i，第i个是ldc.i4.2，第i+1个是callvirt，方法名为setState
            for (int i = 0; i < list.Count - 1; i++)
            {
                var inst = list[i];
                var nextInst = list[i + 1];
                if (inst.opcode == OpCodes.Ldc_I4_2 &&
                    nextInst.opcode == OpCodes.Callvirt &&
                    (nextInst.operand as MethodInfo)?.Name == nameof(TaxiRequest.setState))
                {
                    list.InsertRange(i - 1, new []
                    {
                        new CodeInstruction(OpCodes.Ldarg_1),
                        new CodeInstruction(OpCodes.Ldloc_0),
                        new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(PatchAboutPathfinding), nameof(LoadCommonPassengers))),
                    });
                    break;
                }
            }
            return list;
        }
        private static void LoadCommonPassengers(Actor actor, TaxiRequest request)
        {
            var passengers = request.getActors();
            var boat = request.getBoat();
            using var to_add = new ListPool<Actor>(passengers.Count);
            foreach (var passenger in passengers)
            {
                if (passenger.is_inside_boat) continue;
                passenger.data.transportID = actor.data.id;
                passenger.is_inside_boat = true;
                passenger.inside_boat = boat;
                to_add.Add(passenger);
            }
            foreach (var passenger in to_add)
            {
                boat.addPassenger(passenger);
                ConsumeReadyPortalStep(passenger);
            }
        }

        private static void ConsumeReadyPortalStep(Actor actor)
        {
            if (PathFinder.Instance.PeekReadyStep(actor, out var readyStep).Kind == PathPollKind.StepReady &&
                readyStep.Step.Method == MovementMethod.Portal)
            {
                readyStep.Consume();
            }
        }

        private static PathProcessResult HandlePortal(Actor actor, PathStep step)
        {
            if (step.Entry?.Portal == null || step.Exit?.Portal == null)
            {
                return PathProcessResult.Abort(PathFailureReason.PortalUnavailable);
            }

            var request = PortalManager.GetRequest(actor);
            if (request == null)
            {
                var created = step.Entry.Portal.Asset == global::Cultiway.Content.Portals.TeleportArray
                    ? PortalManager.NewRequest(step.Entry, step.Exit, actor)
                    : PortalManager.NewRequest(step.Entry.Portal, step.Exit.Portal, actor);
                if (!created)
                {
                    return PathProcessResult.Abort(PathFailureReason.PortalUnavailable);
                }

                return PathProcessResult.Deferred();
            }

            return request.IsCompleted()
                ? PathProcessResult.Abort(PathFailureReason.TransportFailed)
                : PathProcessResult.Deferred();
        }
        [HarmonyPrefix, HarmonyPatch(typeof(BehBoatFindRequest), nameof(BehBoatFindRequest.execute))]
        private static bool BehBoatFindRequest_prefix(BehBoatFindRequest __instance, Actor pActor, ref BehResult __result)
        {
            if (Content.Organizations.Registry.Current.Chartered(pActor.id))
            {
                __result = BehResult.Stop;
                return false;
            }
            PortalManager.CancelDriverRequest(pActor);
            if (PortalManager.AssignNewRequestForDriver(pActor, PortalLibrary.Dock))
            {
                __result = __instance.forceTask(pActor, S_Task.boat_transport_go_load, true, false);
                return false;
            }
            return true;
        }
        [HarmonyPrefix, HarmonyPatch(typeof(BehBoatTransportFindTilePickUp), nameof(BehBoatTransportFindTilePickUp.execute))]
        private static bool BehBoatTranportFindTilePickUp_prefix(BehBoatTransportFindTilePickUp __instance, Actor pActor, ref BehResult __result)
        {
            var portal_request = PortalManager.GetRequestForDriver(pActor);
            if (portal_request == null || portal_request.IsCompleted())
            {
                return true;
            }
            if (portal_request.Portals == null || portal_request.Portals.Count < 2)
            {
                portal_request.Cancel();
                __result = BehResult.Stop;
                return false;
            }

            var current_portal = portal_request.Portals[0];
            var dock_building = current_portal?.PortalBuilding;
            var dock_tile = dock_building?.component_docks?.getOceanTileInSameOcean(pActor.current_tile);
            if (dock_tile == null)
            {
                // 如果找不到码头，则放弃这个码头的上客。这个码头的下客挪到下一个码头，并让他们重新寻路（应该是在寻路系统中进行自动纠错）。
                if (portal_request.Portals.Count > 1)
                {
                    if (current_portal?.ToUnload != null)
                    {
                        portal_request.Portals[1].ToUnload.UnionWith(current_portal.ToUnload);
                        portal_request.Portals[1].MergePassengerTilesFrom(current_portal);
                    }
                    portal_request.Portals.RemoveAt(0);

                    __result = BehResult.RepeatStep;
                    return false;
                }

                portal_request.Cancel();
                __result = BehResult.Stop;
                return false;

            }
            pActor.beh_tile_target = dock_tile;
            __instance.boat.passengerWaitCounter = 0;
            __result = BehResult.Continue;
            return false;
        }
        [HarmonyPrefix, HarmonyPatch(typeof(BehBoatTransportDoLoading), nameof(BehBoatTransportDoLoading.execute))]
        private static bool BehBoatTransportDoLoading_prefix(BehBoatTransportDoLoading __instance, Actor pActor, ref BehResult __result)
        {
            var portal_request = PortalManager.GetRequestForDriver(pActor);
            if (portal_request == null || portal_request.IsCompleted())
            {
                return true;
            }
            var continue_loading = true;
            if (__instance.boat.passengerWaitCounter > 4 || __instance.boat.countPassengers() >= 100)
            {
                continue_loading = false;
            }
            else if (portal_request.Portals[0].ToLoad.All(a => __instance.boat.hasPassenger(a)))
            {
                continue_loading = false;
            }
            if (continue_loading)
            {
                foreach (var a in portal_request.Portals[0].ToLoad)
                {
                    __instance.boat.addPassenger(a);
                    ConsumeReadyPortalStep(a);
                }
                portal_request.State = PortalRequestState.WaitingPassengers;
                pActor.timer_action = 12f;
                __instance.boat.passengerWaitCounter++;
                __result = BehResult.RepeatStep;
                return false;
            }
            if (!__instance.boat.hasPassengers())
            {
                PortalManager.CancelDriverRequest(pActor);
                __result = BehResult.Stop;
                return false;
            }
            portal_request.State = PortalRequestState.Driving;
            portal_request.Portals.RemoveAt(0);
            
            return false;
        }
        [HarmonyPrefix, HarmonyPatch(typeof(BehBoatTransportFindTileUnload), nameof(BehBoatTransportFindTileUnload.execute))]
        private static bool BehBoatTransportFindTileUnload_prefix(BehBoatTransportFindTileUnload __instance, Actor pActor, ref BehResult __result)
        {
            var portal_request = PortalManager.GetRequestForDriver(pActor);
            if (portal_request == null || portal_request.IsCompleted())
            {
                return true;
            }
            var current_portal = portal_request.Portals[0];
            var tile = OceanHelper.findTileForBoat(pActor.current_tile, current_portal.PortalTile);
            if (tile == null)
            {
                PortalManager.CancelDriverRequest(pActor);
                __result = BehResult.Stop;
                return false;
            }
            pActor.beh_tile_target = tile;
            __result = BehResult.Continue;
            return false;
        }
        [HarmonyPrefix, HarmonyPatch(typeof(BehBoatTransportUnloadUnits), nameof(BehBoatTransportUnloadUnits.execute))]
        private static bool BehBoatTransportUnloadUnits_prefix(BehBoatTransportUnloadUnits __instance, Actor pActor, ref BehResult __result)
        {
            var portal_request = PortalManager.GetRequestForDriver(pActor);
            if (portal_request == null || portal_request.IsCompleted())
            {
                return true;
            }
            var current_portal = portal_request.Portals[0];
            var unload_tile = current_portal.PortalTile ?? pActor.current_tile;
            var passengers = __instance.boat.getPassengers().ToList();
            if (unload_tile == null || (pActor.current_tile != null &&
                                        Toolbox.SquaredDistTile(unload_tile, pActor.current_tile) > 36))
            {
                unload_tile = pActor.current_tile;
            }
            __instance.boat.unloadPassengers(unload_tile, false);
            foreach (var passenger in passengers)
            {
                if (passenger == null || passenger.isRekt()) continue;
                PathFinder.Instance.Cancel(passenger);
                PathFinder.Instance.TryRequestRecover(passenger, passenger.tile_target ?? unload_tile);
            }
            if (portal_request.Portals.Count == 1)
            {
                portal_request.Cancel();
                __result = BehResult.Continue;
                return false;
            }
            __instance.forceTask(pActor, S_Task.boat_transport_go_load, true, false);
            __result = BehResult.Skip;
            return false;
        }
        [HarmonyPostfix, HarmonyPatch(typeof(MapBox), nameof(MapBox.checkEventUnitsDestroy))]
        private static void checkEventUnitsDestroy_postfix()
        {
            PortalManager.RemoveDeadUnits();
        }
        [HarmonyPostfix, HarmonyPatch(typeof(MapBox), nameof(MapBox.checkEventBuildingsDestroy))]
        private static void checkEventBuildingsDestroy_postfix()
        {
            PortalManager.RemoveDeadBuildings();
        }

        private static PathProcessResult TryMove(Actor actor, PathStep step, PathAccess access)
        {
            if (actor?.data == null || actor.asset == null)
            {
                return PathProcessResult.Abort(PathFailureReason.InvalidActor);
            }

            var currentTile = actor.current_tile;
            if (currentTile == null)
            {
                return PathProcessResult.Abort(PathFailureReason.InvalidStart);
            }

            WorldTile tile = TileTraversalInfo.ResolveTile(step.TileId);
            if (tile == null)
            {
                return PathProcessResult.Abort(PathFailureReason.UnsafeStep);
            }

            var isBoat = actor.asset.is_boat;
            var tileType = tile.Type;
            if (tileType == null)
            {
                return PathProcessResult.Abort(PathFailureReason.UnsafeStep);
            }

            if ((step.Hazards & HazardFlags.Direct) == 0 &&
                (HasPathRelevantTerrainChanged(step, tile) || !ValidEdge(currentTile, tile, access)))
            {
                return PathProcessResult.Abort(PathFailureReason.StepBlocked);
            }

            if (isBoat && !tile.isGoodForBoat() && !RoadTravelSpeed.Underpass(tile))
            {
                actor.callbacks_cancel_path_movement?.Invoke(actor);
                return PathProcessResult.Abort(PathFailureReason.StepBlocked);
            }

            if (tileType.damaged_when_walked)
            {
                currentTile.tryToBreak();
            }

            var adjacentStep = (step.Hazards & HazardFlags.Direct) == 0;
            var plannedFire = (step.Hazards & HazardFlags.Fire) != 0;
            var slowMoveReason = isBoat ? SlowMoveReason.Boat : SlowMoveReason.None;
            var useFastMove = false;
            if (!isBoat)
            {
                if (plannedFire)
                {
                    useFastMove = true;
                }
                else
                {
                    slowMoveReason = GetFastMoveBlockReason(tile);
                    useFastMove = slowMoveReason == SlowMoveReason.None;
                }
            }

            if (useFastMove)
            {
                FastMoveTo(actor, tile, adjacentStep);
            }
            else if (CanReplayMoveToSideEffects(slowMoveReason))
            {
                FastMoveToWithMoveToSideEffects(actor, tile, adjacentStep);
            }
            else
            {
                actor.moveTo(tile);
            }

            if (actor.is_moving && currentTile.Type != tileType &&
                (currentTile.Type.walk_multiplier != tileType.walk_multiplier ||
                 currentTile.Type.ignore_walk_multiplier_if_tag != tileType.ignore_walk_multiplier_if_tag))
                actor.precalcMovementSpeed(true);
            return PathProcessResult.Consumed();
        }

        /// <summary>直接核对当前地形，包含本帧刚封住的斜角。移动中换目标时允许重合首步。</summary>
        private static bool ValidEdge(WorldTile from, WorldTile to, PathAccess access)
        {
            int dx = to.x - from.x, dy = to.y - from.y;
            if (dx < -1 || dx > 1 || dy < -1 || dy > 1) return false;
            if (dx == 0 || dy == 0) return true;
            var map = World.world;
            return access.Allows(PathTileSnapshot.Capture(map.GetTileSimple(to.x, from.y))) &&
                   access.Allows(PathTileSnapshot.Capture(map.GetTileSimple(from.x, to.y)));
        }

        /// <summary>检查路径生成后发生的地形语义变化，变化后的成本与风险交给重新寻路评估。</summary>
        private static bool HasPathRelevantTerrainChanged(PathStep step, WorldTile tile)
        {
            PathTileFlags current = PathTileSnapshot.Capture(tile).Flags & RuntimeTileFlags;
            PathTileFlags planned = step.PlannedTileFlags & RuntimeTileFlags;
            return current != planned;
        }

        private readonly struct PathProcessResult
        {
            private PathProcessResult(PathProcessKind kind, PathFailureReason failureReason)
            {
                Kind = kind;
                FailureReason = failureReason;
            }

            public PathProcessKind Kind { get; }
            public PathFailureReason FailureReason { get; }

            public static PathProcessResult Consumed()
            {
                return new PathProcessResult(PathProcessKind.Consumed, PathFailureReason.None);
            }

            public static PathProcessResult Deferred()
            {
                return new PathProcessResult(PathProcessKind.Deferred, PathFailureReason.None);
            }

            public static PathProcessResult Abort(PathFailureReason reason)
            {
                return new PathProcessResult(PathProcessKind.Abort,
                    reason == PathFailureReason.None ? PathFailureReason.UnsafeStep : reason);
            }
        }

        private enum PathProcessKind
        {
            Consumed,
            Deferred,
            Abort
        }

        private enum SlowMoveReason
        {
            None,
            Boat,
            TileStepAction,
            FungiLaw,
            FlowerNectarLaw,
            PlantLaw,
            Unknown
        }

        private static bool CanReplayMoveToSideEffects(SlowMoveReason reason)
        {
            return reason == SlowMoveReason.TileStepAction ||
                   reason == SlowMoveReason.FungiLaw ||
                   reason == SlowMoveReason.FlowerNectarLaw ||
                   reason == SlowMoveReason.PlantLaw;
        }

        private static bool IsSocializeGoToTarget(Actor actor)
        {
            return actor?.ai?.task?.id == SocializeGoToTargetTaskId;
        }

        private static bool ShouldSkipRepeatedCalibration(
            Actor actor,
            BehaviourActionActor action,
            Actor targetActor,
            WorldTile targetTile)
        {
            if (actor?.data == null || action == null || targetActor?.data == null || targetTile?.data == null)
            {
                return false;
            }

            var actorId = actor.data.id;
            var targetId = targetActor.data.id;
            var targetTileId = targetTile.data.tile_id;
            var now = Time.unscaledTime;
            if (CalibrationStates.TryGetValue(actorId, out var state) &&
                state.TargetId == targetId &&
                ReferenceEquals(state.Action, action) &&
                now < state.NextAllowedTime)
            {
                return true;
            }

            CalibrationStates[actorId] =
                new CalibrationState(targetId, targetTileId, action, now + CalibrationRepeatCooldownSeconds);
            return false;
        }

        private readonly struct CalibrationState
        {
            public CalibrationState(long targetId, int targetTileId, BehaviourActionActor action, float nextAllowedTime)
            {
                TargetId = targetId;
                TargetTileId = targetTileId;
                Action = action;
                NextAllowedTime = nextAllowedTime;
            }

            public long TargetId { get; }
            public int TargetTileId { get; }
            public BehaviourActionActor Action { get; }
            public float NextAllowedTime { get; }
        }

    }
}
