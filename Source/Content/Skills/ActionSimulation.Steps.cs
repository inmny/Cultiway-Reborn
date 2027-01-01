using System.Linq;
using System;
using System.Collections.Generic;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Combat;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Content.KnightCombat;
using Cultiway.Core.Performance;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.Combat;
using Cultiway.Core.Combat.Tactical;
using Cultiway.Core.EventSystem.Systems;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Visuals.Forms;
using Cultiway.Core.Visuals.ActorActions;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Skills;

/// <summary>不同施放在共同时间段预测，回到最早接触处确认变化，再处理余下时间。</summary>
public sealed partial class ActionSimulation : ICooperativeSystemStep
{
    /// <summary>初始化的实际系统，供静态施放及切世界入口重置同一采集历史。</summary>
    private static ActionSimulation simulation;

    /// <summary>形体之间真正吸收或抵消后发布。</summary>
    public static event Action<ConstructedClash> ClashConfirmed;

    /// <summary>每个执行者只保留自身世界上一轮的真实演员，切换地图时随执行者清空。</summary>
    private readonly ActorMotionHistory history = new();
    /// <summary>原版可能在同一个地图对象上重载世界，须同时核对世界代次。</summary>
    private MapBox sampledWorld;
    /// <summary>最近一次建立前态的世界代次。</summary>
    private long sampledGeneration;

    /// <summary>本轮全部真实身体，与数值空间索引顺序一致。</summary>
    private readonly List<ActorMotion> actors = new();

    /// <summary>按稳定编号取得共同时间的实际身体。</summary>
    private readonly Dictionary<long, int> actorIndices = new();

    /// <summary>本轮实际身体动作，空间筛选包含其全部重心位移。</summary>
    private readonly Dictionary<long, RunningCast> bodyCasts = new();

    /// <summary>身体扫过范围的空间筛选，本轮采集一次。</summary>
    private readonly AbilityContactIndex actorIndex = new(reuseCellCandidates: true);

    /// <summary>同一次候选查询内，各形体共用实际人物的前后受击边界。</summary>
    private (long Evaluation, Vector3 StartFoot, Vector3 EndFoot, AbilityCapsule Start, AbilityCapsule End, AbilitySweepRange Range)[] actorBoundaries =
        Array.Empty<(long, Vector3, Vector3, AbilityCapsule, AbilityCapsule, AbilitySweepRange)>();

    /// <summary>共同数值步的全部生成作用形状。</summary>
    private readonly List<ShapeMotion> shapes = new();
    private readonly List<AbilitySweepRange> shapeRanges = new();

    /// <summary>当前形体的空间索引，按实际路径及高度筛选。</summary>
    private readonly AbilityContactIndex shapeIndex = new(reuseCellCandidates: true);

    /// <summary>只有同一施放的同一部位时，其各作用面不会互相敌对、淬灭或传热。</summary>
    private bool singleActingNode;
    /// <summary>纯身体间只有格挡面和控制关系可以拦截，映像查询只涉及真实映像部位。</summary>
    private bool hasImages;
    /// <summary>诊断时对同一输入重做数值求交，不重复向世界提交。</summary>
    internal static bool VerifyPredictions { get; set; }

    /// <summary>复用的空间查询结果。</summary>
    private readonly List<int> nearby = new();
    /// <summary>只读复验共用索引与独立查询游标的输出顺序。</summary>
    private readonly List<int> referenceActors = new();
    // 只在同一轮预测内预取人物候选。反击、击退、移动和回退后从新形状重算。
    private readonly List<AbilityContactIndex.Cursor> actorCursors = new();
    private readonly List<List<int>> actorCandidates = new();

    private bool PrepareActorCandidates()
    {
        const int grain = 32;
        if (shapes.Count < 128 || actors.Count < 64 || (long)shapes.Count * actors.Count > 1000000) return false;
        actorIndex.Publish();
        int lanes = (shapes.Count + grain - 1) / grain;
        while (actorCursors.Count < lanes) actorCursors.Add(new AbilityContactIndex.Cursor());
        while (actorCandidates.Count < shapes.Count) actorCandidates.Add(new List<int>());
        AbilityBatch.RunIndependent(lanes, shapes.Count, lane =>
        {
            int end = Math.Min(shapes.Count, (lane + 1) * grain);
            for (int i = lane * grain; i < end; i++)
                actorIndex.QueryRange(shapes[i].Bounds, actorCandidates[i], 0, actorCursors[lane]);
        });
        return true;
    }

    /// <summary>共同数值步中实际需要推进的施放。</summary>
    private readonly List<RunningCast> active = new();

    /// <summary>采集后才能提交的纯数值输入，预测及接触后重新推进均复用。</summary>
    private readonly List<AbilityStep> steps = new();

    /// <summary>拨压目标在来源本步姿态完成后取得实际接触点，第二批仍只提交纯数值工作。</summary>
    private readonly List<(RunningCast Running, AbilityInputs Input, BodyFrame Body)> weaponFollowers = new();

    /// <summary>存在真实火体时才为无攻击水体建立反应形状。</summary>
    private static bool includeReactiveMaterials;

    /// <summary>普通批次的并行下限。工作量过小或施放太少时，派发工具的开销可能超过计算本身。</summary>
    private const int MinimumParallelWork = 256, MinimumParallelCasts = 8;

    /// <summary>少数昂贵施放也可并行，例如同时推进两片大范围材料。</summary>
    private const int HeavyParallelWork = 1024;

    /// <summary>生成形状的每项工作比完整推进轻，使用更高门槛抵消派发的成本。</summary>
    private const int MinimumParallelContactWork = 4096;

    /// <summary>上轮实际采集的世界时间。</summary>
    private double sampledAt;

    /// <summary>本轮完整推进的世界时间。</summary>
    private double sampleUntil;
    /// <summary>只在形状可能扫到真实拐点时截短本步。</summary>
    private double nextTurn;

    /// <summary>本轮已经完整确认的共同时间，世界材料不得抢先推进到未来。</summary>
    internal static double ConfirmedWorldTime => simulation?.timeline.Confirmed ?? 0d;

    /// <summary>本轮共同模拟，可由现有调度跨帧继续，不丢弃接触或世界时间。</summary>
    private IEnumerator<bool> pending;

    /// <summary>供现有帧耗时记录识别当前阶段。</summary>
    string ICooperativeSystemStep.CooperativePhaseName => "constructed.contact";

    /// <summary>按现有主线程调度完成一个共同数值步，不在此等待工作线程。</summary>
    bool ICooperativeSystemStep.StepCooperatively() => StepSimulation();

    /// <summary>沿用普通系统调用时完整完成本轮，正式调度则从协作入口逐步调用。</summary>
    protected override void OnUpdateGroup()
    {
        while (!StepSimulation())
        {
        }
    }

    /// <summary>推进到下一个完整接触边界，保留世界及系统之间的先后关系。</summary>
    private bool StepSimulation()
    {
        IEnumerator<bool> current = pending ??= Simulate();
        if (current.MoveNext()) return false;
        current.Dispose();
        if (ReferenceEquals(pending, current)) pending = null;
        return true;
    }

    /// <summary>先采集、再共同预测及确认，最后发布完整结果；绘制不会推进。</summary>
    private IEnumerator<bool> Simulate()
    {
        SkillStudy.ProcessCreation();
        ProcessWorldNeeds();
        visuals.Clear();
        long generation = worldGeneration;
        double now = World.world.getCurWorldTime();
        ConstructedActorImpulse.ValidateBodies();
        Rect? moving = ConstructedActorImpulse.ActiveBounds();
        if (casts.Count > 0 || moving.HasValue) CaptureTerrain(moving, moving.HasValue);
        if (casts.Count > 0 && !HasBodyFlights && !moving.HasValue && WorldMaterialService.Count == 0 &&
            casts.TrueForAll(running => running.StandingWorldCondition))
        {
            AdvanceStandingConditions(now);
            if (generation != worldGeneration) yield break;
        }
        else if (casts.Count > 0 || HasBodyFlights)
        {
            bool terrainOnly = !HasBodyFlights && !moving.HasValue && WorldMaterialService.Count == 0 &&
                               casts.TrueForAll(running => running.TerrainOnlyProcess);
            if (terrainOnly)
            {
                ClearActorSamples();
                RetireFrostProbes(now);
            }
            else CaptureActors(now);
            double clock = BodyFlightClock(now);
            // 无碰撞的持续条件以自己的绝对截止时间取样，途中查询以 IsLive(作用时刻) 为准。
            foreach (RunningCast running in casts)
                if (!running.StandingWorldCondition) clock = Math.Min(clock, running.LastWorldTime);
            ShapeMotion? stationaryWorldPath = null;
            float stationaryWorldStep = 0f;
            while (clock < now)
            {
                // 世界效果的实际回调可能开始其他施放。先恢复身体采集，再推进它的接触。
                if (terrainOnly && (HasBodyFlights || ConstructedActorImpulse.ActiveBounds().HasValue ||
                                    WorldMaterialService.Count != 0 || casts.Exists(running => !running.TerrainOnlyProcess)))
                {
                    CaptureActors(now);
                    terrainOnly = false;
                }
                RefreshChangedActors(clock);
                UpdateBodyConnections(clock);
                ConstructedActorImpulse.ValidateBodies();
                if (generation != worldGeneration) yield break;
                float remaining = (float)(now - clock);
                float step = BodyFlightStep(clock, remaining);
                using (FrameWorkTrace.Measure("combat", "predict.boundary"))
                {
                    active.Clear();
                    quiet.Clear();
                    foreach (RunningCast running in casts)
                    {
                        if (running.StandingWorldCondition) continue;
                        ValidateSource(running);
                        UpdateSupportGrips(running, clock);
                        if (running.Cast.Finished) continue;
                        if (running.LastWorldTime > clock)
                        {
                            step = Mathf.Min(step, (float)(running.LastWorldTime - clock));
                            continue;
                        }

                        step = CheckRequiredLift(running, step);
                        if (!terrainNeedsRefresh && ScheduleQuiet(running, remaining, ref step)) continue;
                        active.Add(running);
                        step = Mathf.Min(step, BodyConnectionStep(running, running.Cast.NextStep(step)));
                    }
                }

                // 极短的姿态边界仍须跨过共同世界时钟能表示的最小间隔。
                if (clock + step <= clock)
                    step = Mathf.Min((float)(now - clock), .000001f);

                if (active.Count == 0 && !HasBodyFlights && (quiet.Count == 0 ||
                    WorldMaterialService.Count == 0 && !ConstructedActorImpulse.ActiveBounds().HasValue && passiveWeaponBodies.Count == 0))
                {
                    clock += step;
                    ConfirmQuiet(clock, step);
                    continue;
                }

                if (terrainNeedsRefresh)
                {
                    AdvanceAll(clock, 0f, true);
                    terrainNeedsRefresh = false;
                    stationaryWorldPath = null;
                }

                ContactChoice? hit = null;
                if (terrainOnly && stationaryWorldPath is { } path && stationaryWorldStep == step &&
                    CanReuseStationaryWorldPath(path))
                    hit = FindStationaryWorldContact(path, step);

                float advance = 0f;
                if (!hit.HasValue)
                {
                    stationaryWorldPath = null;
                    PublishBarriers();
                    advance = AbilityBatch.Predict(new WorldPrediction(this), clock, ref step, out hit);

                    if (terrainOnly && hit is { Fraction: 0f, Tile: not null, WorldEffect: 0 } contact &&
                        shapes.Count == 1 && CanReuseStationaryWorldPath(contact.Left))
                    {
                        stationaryWorldPath = contact.Left;
                        stationaryWorldStep = step;
                    }
                }

                clock += advance;
                ConfirmQuiet(clock, advance);
                foreach (RunningCast running in active) running.LastWorldTime = clock;
                foreach (RunningCast running in active) PublishBodyMovement(running);
                CommitBodyCarrying(clock);
                CommitPassiveWeapons(clock);
                CommitBodyFlights(clock);
                ConstructedActorImpulse.CommitRadial(clock);
                if (generation != worldGeneration) yield break;
                foreach (RunningCast running in active)
                {
                    ConfirmLegacyGroundTravel(running, generation);
                    if (generation != worldGeneration) yield break;
                }
                if (hit.HasValue && hit.Value.WorldRecord > 0)
                {
                    using (var materials = WorldMaterialService.AdvanceTo(clock))
                        while (materials.MoveNext())
                        {
                            if (generation != worldGeneration) yield break;
                            yield return false;
                        }

                    if (generation != worldGeneration) yield break;
                    ValidateSource(hit.Value.Left.Running);
                }

                if (hit is { } candidate)
                {
                    ScheduleContact(candidate, clock, generation);
                    PixelWorldCast.Main.AdvanceTo(clock);
                }

                if (generation != worldGeneration) yield break;
                UpdateBodyConnections(clock);
                if (generation != worldGeneration) yield break;
                foreach (RunningCast running in active)
                    if (running.WorldScope != null || running.Replaced)
                        ValidateSource(running);
                ConfirmRadialMotions(clock);
                if (generation != worldGeneration) yield break;
                for (int i = 0; i < active.Count; i++)
                {
                    RunningCast running = active[i];
                    UpdateSupportGrips(running, clock);
                    if (generation != worldGeneration) yield break;
                    if (running.Cast.Plan.ShadowHoldNode >= 0) AdvanceShadowHold(running, clock);
                    if (generation != worldGeneration) yield break;
                    if (running.MirrorCracks != null) AdvanceMirrorCracks(running, clock, generation);
                    if (generation != worldGeneration) yield break;
                    if (running.ActorTransferHolds?.Count > 0) ConfirmActorTransferHolds(running, clock, generation);
                    if (generation != worldGeneration) yield break;
                    ConfirmEnclosures(running, clock);
                    if (generation != worldGeneration) yield break;
                    PublishActionEvents(running);
                    if (generation != worldGeneration) yield break;
                }

                if (WorldMaterialService.Count > 0)
                    using (var materials = WorldMaterialService.AdvanceTo(clock))
                        while (materials.MoveNext())
                        {
                            if (generation != worldGeneration) yield break;
                            yield return false;
                        }

                foreach (RunningCast running in active)
                {
                    if (running.Replaced || running.WorldScope != null && running.Cast.Phase == AbilityCastPhase.Interrupted) continue;
                    if (running.Cast.Plan.ArtifactTransferSteps.Length != 0) ConfirmArtifactTransfers(running, clock);
                    ConfirmInventory(running, clock);
                    if (generation != worldGeneration) yield break;
                    if (running.Cast.Plan.DirectSignalSteps.Length != 0) ConfirmDirectSignals(running, clock);
                    if (generation != worldGeneration) yield break;
                    ConfirmArtifactAreaPulse(running);
                    if (generation != worldGeneration) yield break;
                    ConfirmRecovery(running);
                    if (generation != worldGeneration) yield break;
                    ConfirmWorldMaterial(running, clock);
                    if (generation != worldGeneration) yield break;
                    ConfirmMaterialVortices(running, clock);
                    if (generation != worldGeneration) yield break;
                    ConfirmWeaponChambers(running, clock);
                }

                if (generation != worldGeneration) yield break;
                RefreshChangedActors(clock);
                if (terrainNeedsRefresh)
                {
                    AdvanceAll(clock, 0f, true);
                    terrainNeedsRefresh = false;
                    stationaryWorldPath = null;
                }

                foreach (RunningCast running in active)
                    if (running.BodyControlled && !running.Cast.ControlsBody)
                        ReleaseBody(running);
                yield return false;
            }

            RefreshChangedActors(now);
            RememberActors(now);
            foreach (RunningCast condition in casts)
                if (condition.StandingWorldCondition) SampleCondition(condition, now);
        }

        foreach (var running in casts)
        {
            ConfirmBurnProgress(running, now);
            if (generation != worldGeneration) yield break;
        }

        for (int index = casts.Count - 1; index >= 0; index--)
        {
            RunningCast running = casts[index];
            ValidateSource(running);
            if (running.WorldCondition is { } condition && !condition.IsLive(now)) RemoveWorldCondition(running);
            PublishActionEvents(running);
            if (generation != worldGeneration) yield break;
            if (running.Cast.Finished)
            {
                ConfirmArtifactAreaPulse(running);
                if (generation != worldGeneration) yield break;
                Finish(index, running);
                if (generation != worldGeneration) yield break;
                continue;
            }

            if (!contactDebugOnlyShapes || running.Id != contactDebugCast)
            {
                int firstVisual = visuals.Count;
                AppendArtifactAreaVisuals(running);
                if (running.Cast.Plan.LandscapeNodes.Length > 0) AppendLandscapeSlices(running);
                if (running.Cast.Plan.MaterialVortexNodes.Length > 0) AppendMaterialVortices(running);
                if (running.Cast.Plan.MirrorNodes.Length > 0) AppendMirrorImages(running, now);
                AppendSpatialViews(running, now);
                AppendSoulPact(running, now);
                AppendWorldCondition(running.WorldCondition, now);
                for (int visual = firstVisual; visual < visuals.Count; visual++)
                {
                    var form = new FormVisualInstance(running.Id, visuals[visual]);
                    Sprite sprite = running.Cast.Plan.UsesHeldWeapon ? running.Body?.HeldAppearance(form.Resource) : null;
                    visuals[visual] = sprite == null ? form : new FormVisualInstance(sprite, in form);
                }
            }
            if (!running.BodyControlled) continue;
            BodyPose pose = running.Cast.BodyPose.Value;
            if (running.Cast.Plan.Body.ControlsStance)
            {
                running.Source.lookTowardsPosition(running.Source.current_position + (Vector2)pose.Forward);
            }

            running.Body.WeaponReleased = running.Cast.Plan.UsesHeldWeapon && !running.Cast.IsInputAttached;
            running.Body.AppendVisuals(running.Source, in pose, visuals, terrain);
        }

        UpdateRestoredConditions(now);
        AppendSteamVisuals(now);
        AppendConductionVisuals(now);
        AppendFrostCoatings(now);
        AppendTerrainChanges(now);
        AppendWorldUtilityVisuals(now);
        AppendShadows(now);
        AppendShadowHolds(now);
        AppendFallingMirrors(now);
        AppendContactVolumes(now);
        AppendMediumLinks(now);
        timeline.Publish(SimulationTime.WorldKey, now);
        PublishBarriers();
        PixelWorldCast.Main.CompleteAt(now);
        if (generation != worldGeneration) yield break;
        PublishPresentation(now);
        if (casts.Count == 0 && !HasBodyFlights) ResetSimulation();
    }

    /// <summary>纯条件由世界时钟直接维持；出现接触对象时仍走共同的条目顺序。</summary>
    /// <param name="now">本轮真实世界时间。</param>
    private void AdvanceStandingConditions(double now)
    {
        // 停止采集时丢弃历史；以后回到共同计算不能把这段时间当成本帧的人物扫掠。
        ClearActorSamples();
        history.Clear();
        sampledAt = now;
        RetireFrostProbes(now);
        foreach (RunningCast running in casts) SampleCondition(running, now);
    }

    /// <summary>条件不占用其它战场的小步。无论有无其它法体，按各自受理时间取样一次。</summary>
    private static void SampleCondition(RunningCast running, double now)
    {
        ValidateSource(running);
        double end = running.StartedAt + running.Cast.Plan.Lifetime;
        double until = Math.Min(now, end);
        if (running.Cast.Finished || until <= running.LastWorldTime) return;
        running.Cast.AdvanceConditionClock(until >= end ? running.Cast.Plan.Lifetime : until - running.StartedAt);
        running.LastWorldTime = until;
        FrameWorkTrace.Count("front.condition");
    }

    /// <summary>停止读取旧身体样本；需要重新进入共同计算时再采集。</summary>
    private void ClearActorSamples()
    {
        MovementTurns.Main.Clear();
        actorsSampled = false;
        changedActors.Clear();
        actors.Clear();
        actorIndices.Clear();
        actorIndex.Clear();
        bodyCasts.Clear();
    }

    /// <summary>人物失效或身体被真正中断时解除对应控制，不让池中重用对象继续施法。</summary>
    /// <param name="running">本次施放。</param>
    private static void ValidateSource(RunningCast running)
    {
        if (running.Replaced)
        {
            running.Cast.Cancel();
            ReleaseBody(running);
            return;
        }
        // 已确认的自然结束不再被来源后来失效改写成中断。
        if (running.Cast.Finished) { ReleaseActorTransferHolds(running); return; }
        if (running.FormationTarget.TracksTarget &&
            (running.Target == null || running.Target.data?.id != running.TargetId ||
             !running.Target.isAlive() || !running.Target.hasHealth()))
        {
            running.Cast.Cancel();
            return;
        }
        if (running.ActorTransferHolds?.Count > 0 && !ActorTransferSourceLive(running)) ReleaseActorTransferHolds(running);
        ValidateCorrespondences(running);
        if (running.Inventory != null && !running.Inventory.IsValid)
        {
            running.Cast.Cancel(); running.Inventory.Dispose(); ReleaseBody(running); return;
        }
        if (running.Carrier != null && (!running.Cast.IsInputAttached || !running.Carrier.IsValid))
        {
            bool lost = running.Cast.IsInputAttached;
            running.Carrier.Dispose(); running.Carrier = null;
            if (lost)
            {
                running.Cast.EndNode(0, true);
                running.Cast.InterruptBody();
                ReleaseBody(running);
                if (running.Cast.Finished) running.Cast.Cancel();
            }
        }
        if (running.WorldScope != null && !running.WorldScope.IsValid())
        {
            running.Cast.Cancel();
            ReleaseBody(running);
            return;
        }

        bool sourceLive = running.InitialOwner.WorldSource || running.InitialOwner.IsLive,
            spatialLive = running.InitialOwner.WorldSource || running.SpatialSourceLive;
        if (running.Cast.Plan.UsesHeldWeapon && (!sourceLive || !spatialLive || !running.Body.IsWeaponCurrent(running.Source)))
        {
            running.Cast.Cancel();
            ReleaseBody(running);
            return;
        }
        running.InitialOwner.RefreshRelations();
        if (!sourceLive)
        {
            running.Cast.InterruptBody();
            ReleaseBody(running);
        }

        if (!sourceLive || !spatialLive || running.HasTransfers)
        {
            for (int i = 0; i < running.Owners.Length; i++)
            {
                CastAuthority owner = running.Owner(i);
                owner.RefreshRelations();
                bool live = owner.WorldSource || owner.IsLive &&
                    (owner.SharesPlacement(running.InitialOwner) ? spatialLive : owner.SpatialLive);
                if (!live && !running.Cast.CanContinueWithoutSource(i))
                    running.Cast.EndNode(i, true);
            }

            if (running.Cast.Finished) running.Cast.Cancel();
        }

        if (!sourceLive) return;
        if (running.CastStillValid?.Invoke() == false)
        {
            running.Cast.Cancel();
            ReleaseBody(running);
            return;
        }
        if (running.BodyControlled && (!running.Body.IsValid(running.Source) || running.Source.isFlying() ||
                                       running.Source.under_forces ||
                                       running.Movement?.OwnsPosition == false ||
                                       (running.Cast.BodyResult != BodyActionResult.Interrupted || running.BodyReactionUntil < LogicTime) &&
                                       (running.BodyLease?.Interrupted == true || CombatControl.Incapacitated(running.Source) ||
                                        running.Source.stats.hasTag("frozen_ai") || running.Source.stats.hasTag("immovable"))))
        {
            if (running.Practice) running.Cast.Cancel();
            else running.Cast.InterruptBody();
            ReleaseBody(running);
            return;
        }

        if (running.BodyControlled && running.Movement?.LostSupport(simulation.terrain) == true)
        {
            if (running.Practice)
            {
                running.Cast.Cancel();
                ReleaseBody(running);
                return;
            }
            ReleaseBodyConnection(running, "SupportLost", fade: false);
            if (!RespondToBodyResult(running, BodyActionResult.SupportLost))
            {
                // 未指定恢复时也保留已确认世界高度；由原受力正常下落，不贴回新地面。
                PublishBodyPosition(running.Source, running.Movement.Root);
                running.Movement.AcceptHeight(running.Source.position_height);
                running.Cast.InterruptBody();
                ReleaseBody(running);
            }
        }
    }

    // 同一轮纯读取期间没有人物回调。每种动画只从 Unity 取一次站立帧名称。
    private readonly Dictionary<AnimationContainerUnit, AnimationFrameData> standingFrames = new();

    private float CaptureHeight(Actor actor)
    {
        var container = actor.animation_container;
        if (container?.has_idle != true || container.idle.frames.Length == 0)
            return SpatialActorPose.Height(actor);
        if (!standingFrames.TryGetValue(container, out var frame))
        {
            if (!container.dict_frame_data.TryGetValue(container.idle.frames[0].name, out frame))
                return SpatialActorPose.Height(actor);
            standingFrames.Add(container, frame);
        }
        return SpatialActorPose.Height(frame, actor.actor_scale);
    }

    /// <summary>读取立即登记的实际人物字典，包含尚未并入原版队列及分区的新生人物。</summary>
    /// <param name="now">本轮世界时间。</param>
    private void CaptureActors(double now)
    {
        using var observation = FrameWorkTrace.Measure("combat", "actors.capture");
        BindSampleWorld();
        actorsSampled = true;
        changedActors.Clear();
        sampleUntil = now;
        int written = 0;
        if (World.world.units.dict.Count >= 1024 && casts.Count <= 16) actorIndex.BeginLocal();
        else actorIndex.BeginRefit();
        bodyCasts.Clear();
        foreach (RunningCast running in casts)
            if (running.BodyControlled && running.Cast.Plan.Body.ControlsStance)
                bodyCasts[running.SourceId] = running;
        foreach (Actor actor in World.world.units.dict.Values)
        {
            if (actor.isRekt() || !actor.isAlive() || !actor.hasHealth()) continue;
            Vector3 foot = SpatialActorPose.Foot(actor);
            float height = CaptureHeight(actor);
            bool known = history.Read(actor, written, out var prior);
            Vector3 previous = known ? prior.Foot : foot;
            Vector3 current = WorldFoot(actor, foot);
            Vector3 from = previous.Equals(foot) ? current : WorldFoot(actor, previous);
            bodyCasts.TryGetValue(actor.id, out RunningCast body);
            var turns = known ? MovementTurns.Main.Read(actor, from, now) : null;
            var motion = new ActorMotion(actor, actor.id, from, current, known ? prior.Height : height, height, body, turns);
            // 相同位置的编号继续占原槽。重排时只移除尚未在前方重新登记的旧编号。
            if (written == actors.Count)
            {
                actorIndices[actor.id] = written;
                actors.Add(motion);
            }
            else
            {
                if (actors[written].Id != actor.id)
                {
                    ForgetActorSlot(written);
                    actorIndices[actor.id] = written;
                }
                actors[written] = motion;
            }
            written++;
        }
        standingFrames.Clear();
        for (int i = written; i < actors.Count; i++) ForgetActorSlot(i);
        if (written < actors.Count) actors.RemoveRange(written, actors.Count - written);
        if (actors.Count >= 1024 && Config.parallel_jobs_updater)
        {
            if (actorBounds.Length < actors.Count) Array.Resize(ref actorBounds, Math.Max(actors.Count, actorBounds.Length * 2));
            SimulationRange.Run(actors.Count, 256, ComputeActorBounds);
            for (int i = 0; i < actors.Count; i++) actorIndex.Refit(i, actorBounds[i]);
        }
        else
        {
            for (int i = 0; i < actors.Count; i++) actorIndex.Refit(i, actors[i].SweptBounds());
        }
        actorIndex.EndRefit(actors.Count);
        FrameWorkTrace.Count("actor.samples", actors.Count);

        RetireFrostProbes(now);
        CaptureBodySurfaces(now);
    }

    private Bounds[] actorBounds = Array.Empty<Bounds>();

    /// <summary>工作线程只读取本次采集的端点、体高、拐点和预先量出的活动范围。</summary>
    private void ComputeActorBounds(int index) => actorBounds[index] = actors[index].SweptBounds();

    /// <summary>若该人物已被移到前一槽，保留它的新下标。</summary>
    private void ForgetActorSlot(int slot)
    {
        long id = actors[slot].Id;
        if (actorIndices.TryGetValue(id, out int current) && current == slot) actorIndices.Remove(id);
    }

    /// <summary>从新的世界开始，拒绝使用其他地图或上一代同号人物的历史。</summary>
    private void BindSampleWorld()
    {
        standingFrames.Clear();
        history.Bind(SimulationTime.WorldKey);
        if (ReferenceEquals(sampledWorld, World.world) && sampledGeneration == worldGeneration) return;
        ClearActorSamples();
        history.Clear();
        sampledWorld = World.world;
        sampledGeneration = worldGeneration;
    }

    /// <summary>保存真实帧末位置，下轮在共同时间内插；首个施放也先留存实际前态。</summary>
    /// <param name="now">真实世界时间。</param>
    private void RememberActors(double now)
    {
        BindSampleWorld();
        actorsSampled = false;
        changedActors.Clear();
        int count = 0;
        foreach (Actor actor in World.world.units.dict.Values)
        {
            if (actor.isRekt() || !actor.isAlive()) continue;
            float height = CaptureHeight(actor);
            history.Put(count++, new ActorMotionHistory.Sample(actor.id, actor.data, SpatialActorPose.Foot(actor), height));
        }
        standingFrames.Clear();
        history.Finish(count);
        MovementTurns.Main.Begin(SimulationTime.WorldKey, now);
        sampledAt = now;
    }

    /// <summary>换世界或没有活动施放时不保留上个世界的人物对象及运动历史。</summary>
    /// <param name="cancel">换世界时丢弃尚未完成的旧世界模拟。</param>
    private void ResetSimulation(bool cancel = false)
    {
        if (cancel)
        {
            sampledWorld = null;
            pending?.Dispose();
            pending = null;
            ArtifactBellWard.Clear();
            actorBoundaries = Array.Empty<(long, Vector3, Vector3, AbilityCapsule, AbilityCapsule, AbilitySweepRange)>();
        }

        MovementTurns.Main.Clear();
        bellWards.Clear();
        ClearBarriers();
        confirmingContact = false;
        actorsSampled = false;
        changedActors.Clear();
        history.Clear();
        actors.Clear();
        actorIndices.Clear();
        bodyCasts.Clear();
        actorIndex.Clear();
        shapes.Clear();
        shapeRanges.Clear();
        shapeIndex.Clear();
        nearby.Clear();
        active.Clear();
        quiet.Clear();
        steps.Clear();
        weaponFollowers.Clear();
        weaponsBefore.Clear();
        actingSurfaces.Clear();
        actingSurfacesFrom = actingSurfacesTo = 0d;
        sampledAt = sampleUntil = 0d;
        contactIntervals.Clear();
        correspondenceStarts.Clear();
        correspondenceStartIndex.Clear();
        correspondenceCandidates.Clear();
        bodyCorrespondenceCandidates.Clear();
        contactSweeps.Clear();
        contactSweepTargets.Clear();
        simultaneous.Clear();
        synchronizeAt = null;
        claimedActors.Clear();
    }

    /// <summary>保存前态，再用同一段时间预测所有施放；不在预测阶段造成伤害。</summary>
    /// <param name="clock">共同起点。</param>
    /// <param name="step">共同步长。</param>
    private void Predict(double clock, float step)
    {
        using var observation = FrameWorkTrace.Measure("combat", "predict");
        FrameWorkTrace.Count("prediction.casts", active.Count);
        shapes.Clear();
        shapeRanges.Clear();
        shapeIndex.Clear();
        weaponsBefore.Clear();
        hasBodyGuardShapes = false;
        includeReactiveMaterials = WorldMaterialService.HasHeat;
        foreach (RunningCast running in active)
            for (int node = 0; node < running.Cast.Plan.FormCount; node++)
                if (running.Cast.Matter(node).Id == "fire" && running.Cast.RemainingForce(node) > 0 ||
                    running.Cast.Burning(node).Heat > 0)
                {
                    includeReactiveMaterials = true;
                    break;
                }

        using (FrameWorkTrace.Measure("combat", "predict.body"))
        {
            foreach (RunningCast running in active)
            {
                running.BeforeTorso = running.BodyControlled && !running.Cast.Plan.Body.Strike.HasValue ? running.Cast.BodyPose.Value.Torso : Vector3.zero;
                running.BeforeJoint = running.BodyControlled && running.Cast.Plan.Body.Part.IsJoint ? running.Cast.BodyPose.Value.Joint : null;
                if (running.BodyControlled && (running.Cast.Plan.Body.WeaponObstacle || running.Cast.Plan.Body.WeaponGround) && !running.Practice &&
                    !running.Body.WeaponInConstruction && running.Cast.BodyResult == null &&
                    running.Cast.Age < running.Cast.Plan.Body.ActiveUntil)
                    weaponsBefore.Add((running, running.Cast.BodyPose.Value));
                if (running.BodyControlled && running.BodyGuardRemaining > 0f)
                    running.BeforeGuardNormal = running.Body.GuardNormal(running.Cast.BodyPose.Value);
            }
        }

        SavePredictionStarts(step);
        foreach (RunningCast running in active)
            if (!running.Practice && running.BodyControlled)
                CollectBodyContacts(running.Body, running.Cast, running.Before, false);

        IndexCorrespondenceStarts();
        foreach (RunningCast running in active) RefreshReentry(running, clock);

        CaptureActingSurfaces(clock, true);
        AdvanceAll(clock + step, step, collectAfter: true);
        CaptureActingSurfaces(clock + step, false);
        using (FrameWorkTrace.Measure("combat", "predict.paths"))
        {
            foreach (RunningCast running in active)
            {
                if (running.PredictedPaths != null)
                    foreach (AbilityPredictionPaths.Path path in running.PredictedPaths.Paths)
                        AddShapeMotion(running, path);
                if (running.Practice || !running.BodyControlled) continue;
                int firstBody = running.After.Count;
                CollectBodyContacts(running.Body, running.Cast, running.After, true);
                bool indexed = false;
                for (int i = firstBody; i < running.After.Count; i++)
                {
                    AbilityCapsule shape = running.After[i];
                    bool continuous = ReadContactStart(running.Before, i, shape, ref indexed, out AbilityCapsule from);
                    AddShapeMotion(running, new AbilityPredictionPaths.Path(running.Cast, continuous ? from : shape,
                        shape, continuous));
                    hasBodyGuardShapes |= running.BodyGuardRemaining > 0f;
                }
            }
            singleActingNode = shapes.Count > 0;
            for (int i = 1; i < shapes.Count && singleActingNode; i++)
                singleActingNode = shapes[i].Running == shapes[0].Running && shapes[i].To.Node == shapes[0].To.Node;
            hasImages = false;
            bool needIndex = hasBodyGuardShapes || includeReactiveMaterials;
            for (int i = 0; i < shapes.Count; i++)
            {
                var shape = shapes[i];
                if (shape.To.Node < 0) continue;
                needIndex = true;
                hasImages |= shape.Running.Cast.Plan.HasCorrespondences;
            }
            if (!singleActingNode && needIndex)
                foreach (ShapeMotion shape in shapes) shapeIndex.Add(shape.Bounds);
            FrameWorkTrace.Count("prediction.shapes", shapes.Count);
        }
    }

    private void AddShapeMotion(RunningCast running, in AbilityPredictionPaths.Path path)
    {
        shapes.Add(new ShapeMotion(running, path.From, path.To, path.Continuous, path.Bounds, path.Speed));
        shapeRanges.Add(path.Range);
    }

    /// <summary>在同一姿态下配对身体或预估形状，沿用工作批次查询原编号的顺序。</summary>
    private bool ReadContactStart(List<AbilityCapsule> before, int slot, in AbilityCapsule shape, ref bool indexed,
        out AbilityCapsule from) => AbilityPredictionPaths.ReadStart(before, slot, shape, ref indexed, out from);

    /// <summary>在主线程取得共同时间的连接及目标，之后只提交纯数值批次。</summary>
    /// <param name="time">共同末端时间。</param>
    /// <param name="step">本次真实推进量。</param>
    /// <param name="refresh">外部事实改变后只重新采样，不推进或扫过瞬移路径。</param>
    /// <param name="collectAfter">共同预测同时采集各施放独占的末端形状。</param>
    private void AdvanceAll(double time, float step, bool refresh = false, bool collectAfter = false, bool replay = false)
    {
        using var observation = FrameWorkTrace.Measure("combat", "advance");
        steps.Clear();
        weaponFollowers.Clear();
        int work = 0, clocks = 0;
        foreach (RunningCast running in active)
        {
            if (replay && running.IndependentPose) continue;
            if (refresh && !terrainNeedsRefresh && !changedActors.ContainsKey(running.SourceId) &&
                !changedActors.ContainsKey(running.TargetId) && !changedActors.ContainsKey(running.SpatialSourceId) &&
                !(running.WeaponConstraint?.Active == true &&
                  changedActors.ContainsKey(running.WeaponConstraint.Owner.SourceId))) continue;
            Vector3 foot = running.LastSourceFoot;
            float height = running.LastSourceHeight;
            if (running.TrackSource != null)
            {
                if (running.TrackSource() is { } point)
                {
                    foot = point;
                    foot.z += terrain?.Sample(foot.x, foot.y) ?? 0f;
                }
            }
            else if (running.SpatialSourceLive && actorIndices.TryGetValue(running.SpatialSourceId, out int sourceIndex))
                Sample(actors[sourceIndex], time, out foot, out height);
            running.LastSourceFoot = foot;
            running.LastSourceHeight = height;
            running.InitialOwner.LastFoot = foot;
            if (running.Target?.data?.id == running.TargetId && running.Target.isAlive() &&
                running.Target.hasHealth() &&
                actorIndices.TryGetValue(running.TargetId, out int targetIndex))
            {
                Sample(actors[targetIndex], time, out Vector3 target, out float targetHeight);
                running.LastTargetFoot = target;
                running.LastTarget = target + Vector3.forward * targetHeight * .5f;
            }

            BodyLocomotion.Pose? movement = running.Movement != null && running.BodyControlled
                ? running.Movement.Sample((float)(time - running.StartedAt), height, terrain)
                : null;
            // 地面候选已无法保持真实骨长或承托时，先退出旧动作，不能把无效足面送去结算和绘制。
            if (movement?.Support.Joint?.Supported == false)
            {
                running.Cast.InterruptBody();
                ReleaseBody(running);
                movement = null;
                StartingPose(running.Source, out foot, out height);
                running.LastSourceFoot = foot;
                running.LastSourceHeight = height;
            }
            if (movement.HasValue) running.Cast.SetBodyResponseDelay(movement.Value.ResponseDelay);
            BodySupportPose? support = movement?.Support;
            if (running.BodyControlled) running.Body.SupportOffset = RidingSystem.Offset(running.Source, height);
            BodyFrame? body = running.BodyControlled ? running.Body.Frame(foot, height, support) : null;
            bool followsWeapon = body.HasValue && running.WeaponConstraint?.Active == true &&
                                 running.WeaponConstraint.Relation.Kind == BodyRelationKind.Deflect;
            if (body.HasValue && !followsWeapon) body = ApplyBodyConnection(running, body.Value, time);
            if (running.Carrier != null) running.CarrierPose = running.Carrier.Pose;
            var input = new AbilityInputs(foot, running.LastTargetFoot, running.Direction, height, running.CarrierPose);
            if (!refresh && running.Cast.AnalyticStep && body.HasValue)
            {
                running.After.Clear();
                running.Cast.UpdateBody(body.Value);
                running.Cast.UpdateInputs(in input);
                if (step > 0f)
                {
                    if (running.Cast.AdvanceStrike(step)) FrameWorkTrace.Count("prediction.reused");
                    if (VerifyPredictions)
                    {
                        running.Cast.VerifyStrike(step, running.LastTarget);
                        FrameWorkTrace.Count("verify.pose");
                    }
                }
                clocks++;
                continue;
            }
            if (running.HasTransfers)
                for (int i = 0; i < running.Owners.Length; i++)
                {
                    CastAuthority owner = running.Owner(i);
                    if (ReferenceEquals(owner, running.InitialOwner) ||
                        owner.Target?.data?.id != owner.TargetId || !owner.Target.isAlive() ||
                        !owner.Target.hasHealth() ||
                        !actorIndices.TryGetValue(owner.TargetId, out int aimIndex)) continue;
                    Sample(actors[aimIndex], time, out Vector3 aim, out float aimHeight);
                    running.Cast.SetTarget(i, aim + Vector3.forward * aimHeight * .5f);
                }

            if (followsWeapon) weaponFollowers.Add((running, input, body.Value));
            else AddStep(running, input, body);
        }

        if (clocks > 0) FrameWorkTrace.Count("prediction.clocks", clocks);
        if (steps.Count > 0) AbilityBatch.Advance(steps, UseAdvanceWorkers(work), work);
        if (weaponFollowers.Count > 0)
        {
            steps.Clear();
            work = 0;
            foreach (var follower in weaponFollowers)
            {
                BodyFrame body = ApplyBodyConnection(follower.Running, follower.Body, time);
                AddStep(follower.Running, follower.Input, body);
            }
            AbilityBatch.Advance(steps, UseAdvanceWorkers(work), work);
        }
        PredictPassiveWeapons(time);
        PredictBodyCarrying(time);
        PredictBodyFlights(time);

        void AddStep(RunningCast running, in AbilityInputs inputs, BodyFrame? body)
        {
            var item = new AbilityStep(running.Cast, inputs, body, running.LastTarget, step, refresh);
            if (collectAfter)
                item = item.Collect(running.Before, running.After, ref running.PredictedPaths, includeReactiveMaterials);
            steps.Add(item);
            // 关节解算和支撑也计入批次估算，解析式姿态保持轻量。
            work += item.WorkSize;
            if (body.HasValue && running.Cast.Plan.Body.Strike == null) work += 8;
        }
    }

    /// <summary>中等批次需要足够多的独立施放，少量重型施放沿用原门槛。</summary>
    /// <param name="work">已采集的本批总工作量。</param>
    private bool UseAdvanceWorkers(int work) => steps.Count >= 2 &&
        (work >= HeavyParallelWork || steps.Count >= MinimumParallelCasts && work >= MinimumParallelWork);

    /// <summary>按采集时间内插原版已完成的位移，新生人物以前后同一姿态参与。</summary>
    /// <param name="motion">采集到的真实人物。</param>
    /// <param name="time">本次共同时间。</param>
    /// <param name="foot">该时点脚下。</param>
    /// <param name="height">该时点体高。</param>
    private void Sample(in ActorMotion motion, double time, out Vector3 foot, out float height)
    {
        float at = sampleUntil > sampledAt
            ? Mathf.Clamp01((float)((time - sampledAt) / (sampleUntil - sampledAt)))
            : 1f;
        foot = Vector3.Lerp(motion.From, motion.To, at);
        height = Mathf.Lerp(motion.FromHeight, motion.Height, at);
        if (motion.Turns != null)
        {
            Vector2 xy = motion.Turns.At(sampledAt, sampleUntil, motion.To, time);
            foot.x = xy.x;
            foot.y = xy.y;
        }
        if (ConstructedActorImpulse.TryRadialFoot(motion.Id, time, out Vector3 radialFoot))
        { foot = radialFoot; return; }
        if (ConstructedActorImpulse.TryBody(motion.Id, out var flying))
        { foot = flying.At(time).Foot; return; }
        BodyConnection carrying = Carrying(motion.Id);
        if (carrying != null)
        {
            foot = ConnectionSurface(carrying, time).Foot;
            return;
        }
        if (motion.Body?.BodyControlled == true && motion.Body.Movement != null)
        {
            float age = (float)(time - motion.Body.StartedAt);
            foot = motion.Body.Movement.Sample(age, height, terrain).Root;
        }
    }

    /// <summary>仅将已经确认的动作位置及高度交给实际人物，预测和回退不改变游戏对象。</summary>
    /// <param name="running">本步已经确认的施放。</param>
    private static void PublishBodyMovement(RunningCast running)
    {
        if (!running.BodyControlled || running.Movement == null) return;
        Actor actor = running.Source;
        if (actor.data?.id != running.SourceId || !actor.isAlive() || actor.under_forces) return;
        BodyLocomotion.Pose pose = running.Movement.Commit((float)(running.LastWorldTime - running.StartedAt),
            running.LastSourceHeight, simulation.terrain);
        PublishBodyPosition(actor, pose.Root);
        if (running.SpellResult != null && running.Movement.TakeArrival())
            PublishSpellResult(running, Core.Skills.Spells.SpellEventKind.Arrived, pose.Root, actor.id);
    }

    /// <summary>在实际接触处理之后、起跳之前确认是否还可以跟上被挑起的目标。</summary>
    private static float CheckRequiredLift(RunningCast running, float step)
    {
        if (!running.BodyControlled) return step;
        return CheckRequiredLift(running.Cast, running.Movement, step, ref running.CheckedTargetLift,
            running.ConfirmedTargetLift && running.Target?.data?.id == running.TargetId && running.Target.isAlive());
    }

    /// <summary>各场地在同一时点消费挑起回执。落空或目标已离场时只走收势。</summary>
    /// <param name="cast">本次动作。</param><param name="movement">已执行的脚步。</param>
    /// <param name="step">当前步长。</param><param name="checkedLift">是否已确认。</param><param name="lifted">原敌是否被挑起且仍在场。</param>
    internal static float CheckRequiredLift(AbilityCast cast, BodyLocomotion movement, float step, ref bool checkedLift, bool lifted)
    {
        if (checkedLift || cast.Plan.Body.RequireLiftAt <= 0f) return step;
        float remains = cast.Plan.Body.RequireLiftAt - cast.Age;
        if (remains > .000005f) return Mathf.Min(step, remains);
        checkedLift = true;
        if (!lifted && !cast.BodyResult.HasValue) RespondToBodyResult(cast, movement, BodyActionResult.Missed);
        return step;
    }

    /// <summary>真实结果同时切换姿态和已经确认的运动，旧步法不能继续补走。</summary>
    /// <param name="running">已经结算接触的施放。</param><param name="result">实际攻击结果。</param>
    private static bool RespondToBodyResult(RunningCast running, BodyActionResult result) =>
        RespondToBodyResult(running.Cast, running.Movement, result);

    /// <summary>身体切换到结果动作时，脚步必须同时接续该段。重复中断不能重置进度。</summary>
    internal static bool RespondToBodyResult(AbilityCast cast, BodyLocomotion movement, BodyActionResult result)
    {
        bool continuing = result == BodyActionResult.Interrupted && cast.BodyResult == result;
        if (!cast.RespondToBodyResult(result)) return false;
        if (!continuing) movement?.BeginResponse(cast.BodyResponse.Value);
        return true;
    }

    /// <summary>已经确认的来源或目标共同根点，使用同一原版位置及高度入口。</summary>
    /// <param name="actor">实际人物。</param><param name="root">含共同地表的世界根点。</param>
    private static void PublishBodyPosition(Actor actor, Vector3 root)
    {
        float height = Mathf.Max(0f, root.z - (simulation.terrain?.Sample(root.x, root.y) ?? 0f));
        bool landed = actor.position_height > 0f && height == 0f;
        actor.stopMovement();
        actor.current_position = root;
        actor.setCurrentTile(World.world.GetTileSimple((int)root.x, (int)root.y));
        actor.dirty_current_tile = true;
        actor.position_height = height;
        actor.checkIsInLiquid();
        if (landed) actor.stopForce();
        actor.updatePos();
    }

    /// <summary>在同一批保存各施放的数值前态并采集生成形状。身体和索引仍由主线程读取。</summary>
    /// <param name="step">当前共同时间段。</param>
    private void SavePredictionStarts(float step)
    {
        using var observation = FrameWorkTrace.Measure("combat", "predict.before");
        int work = 0;
        foreach (RunningCast running in active)
            if (running.Cast.Plan.FormCount > 0) work += running.Cast.Plan.WorkSize;

        bool includeMaterials = includeReactiveMaterials;
        if (work < MinimumParallelContactWork || active.Count < 2)
        {
            for (int i = 0; i < active.Count; i++) Collect(i);
        }
        else AbilityBatch.RunIndependent(active.Count, work, Collect);

        void Collect(int index)
        {
            RunningCast running = active[index];
            running.Cast.SavePrediction(step, running.BodyControlled && running.WeaponConstraint == null &&
                running.Carrier == null && !running.HasTransfers);
            running.Before.Clear();
            running.Cast.AppendPredictionContacts(running.Before, false, includeMaterials);
        }
    }

    /// <summary>调试显示需要相同姿态下的生成形状和实际身体。</summary>
    /// <param name="running">当前调试施放。</param>
    /// <param name="output">当前调试结果列表。</param>
    /// <param name="includeEnd">是否保留最后有效路径。</param>
    private static void Collect(RunningCast running, List<AbilityCapsule> output, bool includeEnd)
    {
        output.Clear();
        running.Cast.AppendContacts(output, includeEnd, includeReactiveMaterials);
        if (!running.Practice && running.BodyControlled)
            CollectBodyContacts(running.Body, running.Cast, output, includeEnd);
    }

    /// <summary>实际施放和城市工作预估复用同一个身体作用面。</summary>
    internal static void CollectBodyContacts(BodyActionBinding body, AbilityCast cast, List<AbilityCapsule> output, bool includeEnd)
    {
        if (!cast.BodyShapeContactEnabled(includeEnd)) return;
        int first = output.Count;
        body.AppendContactShapes(cast.BodyPose.Value, output, includeEnd);
        for (int i = first; i < output.Count; i++)
        {
            AbilityCapsule shape = output[i];
            output[i] = new AbilityCapsule(shape.Node, shape.A, shape.B, shape.Radius, shape.Matter, shape.Shape,
                cast.BodyContactRevision, shape.Material, shape.HalfExtents, shape.Until, shape.Prism, shape.SweepPose);
        }
    }

    /// <summary>携带环境或兵器相抵的关节短段可能偏离整段弦线，重新查找实际成立的接触再确认。</summary>
    /// <param name="clock">同一已确认起点。</param><param name="step">可确认的实际短段。</param>
    /// <param name="hit">短段重新计算后仍成立的最早接触。</param>
    private void RefineBodyContact(double clock, ref float step, ref ContactChoice? hit)
    {
        // 当前时点已经成立的接触没有可缩短的前段；零段会丢失来向，不重复预测它。
        while (hit.HasValue && hit.Value.Fraction > 0f && hit.Value.Fraction < 1f)
        {
            ContactChoice candidate = hit.Value;
            bool environment = candidate.Environment.HasValue && candidate.Flight == null;
            bool weapon = candidate.BodyRelation >= 0 &&
                          candidate.Left.Running.Cast.Plan.Body.Construction.Relations[candidate.BodyRelation].Kind is BodyRelationKind.Brace or BodyRelationKind.Deflect or BodyRelationKind.Disarm &&
                          candidate.Left.Running.Cast.Plan.Body.Construction.Relations[candidate.BodyRelation].To.Part == "item";
            if (!environment && !weapon) break;
            float shorter = step * candidate.Fraction;
            // 不能再分时保留当前扫掠得出的触点。退回同一姿态会丢掉来向，下一轮又尝试同一小步。
            if (shorter >= step || clock + shorter <= clock || !candidate.Left.Running.Cast.CanRefinePose(shorter) ||
                (step - shorter) <= Mathf.Max(step * .00001f, .00000001f)) break;
            RestorePrediction();
            step = shorter;
            Predict(clock, step);
            hit = FindFirst(clock, step);
        }
    }

    /// <summary>主图保留地形、运动转折和独立岛的快速定位，回退与重新推进的顺序由构造批次控制。</summary>
    private readonly struct WorldPrediction(ActionSimulation service) : IAbilityPrediction<ContactChoice>
    {
        public ContactChoice? Sample(double clock, ref float step, out double turn)
        {
            service.Predict(clock, step);
            service.nextTurn = double.PositiveInfinity;
            var hit = service.FindFirst(clock, step);
            service.RefineBodyContact(clock, ref step, ref hit);
            turn = service.nextTurn;
            if (AbilityBatch.TurnWithin(clock, turn, step)) return hit;
            if (FrameWorkTrace.PathPredicted is { } observer)
                foreach (var shape in service.shapes)
                    observer(clock, step, step * (hit?.Fraction ?? 1f), shape.From.A, shape.From.B, shape.To.A, shape.To.B,
                        shape.To.Radius, shape.To.IsBox || shape.To.Prism != null);
            return hit;
        }

        public float Fraction(in ContactChoice contact) => contact.Fraction;
        public void Restore(float advance, ContactChoice? contact) => service.RestorePrediction(advance, contact);
        public void Replay(double until, float advance) => service.AdvanceAll(until, advance, replay: true);
    }

    /// <summary>发生更早接触时撤回全部数值前态，尚未确认的变化不会进入世界。</summary>
    private void RestorePrediction(float advance = 0f, ContactChoice? contact = null)
    {
        using var observation = FrameWorkTrace.Measure("combat", "predict.restore");
        int restored = 0, independent = 0;
        foreach (RunningCast running in active)
        {
            running.IndependentPose = contact.HasValue && CanSeek(running, contact.Value);
            if (running.IndependentPose)
            {
                running.Cast.SeekPrediction(advance);
                if (VerifyPredictions && advance > 0f) running.Cast.VerifyStrike(advance, running.LastTarget);
                independent++;
                continue;
            }
            if (!running.Cast.AnalyticStep) restored++;
            running.Cast.RestoreStep();
        }
        FrameWorkTrace.Count("prediction.restored", restored);
        FrameWorkTrace.Count("prediction.rewound", active.Count - restored - independent);
        FrameWorkTrace.Count("island.seek", independent);
    }

    /// <summary>按实际空间筛选，再比较相撞和人物接触的共同首次时点。</summary>
    /// <param name="clock">共同起点。</param>
    /// <param name="step">共同步长。</param>
    private ContactChoice? FindFirst(double clock, float step)
    {
        using var observation = FrameWorkTrace.Measure("combat", "find.contact");
        ContactChoice? first = null;
        OpenInterval(clock, step);
        // 小规模选择直接检查。地块与人物很多时，单一形状也可能形成满块。
        bool batchSweeps = shapes.Count >= 16 || actors.Count >= 32 ||
                           shapes.Exists(shape => shape.Running.Cast.Plan.HasWorldEffects || shape.Running.Cast.Plan.HasWorldContactEvents);
        Action<ContactChoice> consider = Consider;
        Action<ContactSweep, ContactSweepTarget> queue = Queue;
        contactEvaluation++;
        BeginBuildingColumns();
        if (actorBoundaries.Length < actors.Count)
            Array.Resize(ref actorBoundaries, Math.Max(actors.Count, actorBoundaries.Length * 2));
        CaptureBellWards(clock, step);
        FindWeaponObstacles(step, Include);
        bool prefetched = PrepareActorCandidates();
        int partEnd = 0;
        for (int index = 0; index < shapes.Count; index++)
        {
            ShapeMotion shape = shapes[index];
            RunningCast running = shape.Running;
            CastAuthority owner = running.Owner(shape.To.Node);
            CompiledForm form = shape.To.Node < 0 ? null : running.Cast.Plan.Nodes[shape.To.Node];
            bool canTouch = TouchPath(shape, step, out float touchFrom);
            if (canTouch && (running.Cast.Plan.HasWorldEffects || running.Cast.Plan.HasWorldContactEvents))
            {
                if (shape.To.Node < 0 && running.Cast.ContactScopeChanged(shape.To.Node))
                {
                    FindWorldContacts(shape, step, Include, running.Cast.PreviousBodyStage, oldScope: true, queue: queue);
                    FindWorldContacts(shape, step, Include, running.Cast.BodyStage, endpointOnly: true, queue: queue);
                }
                else FindWorldContacts(shape, step, Include, queue: queue);
            }
            bool powered = shape.To.Node < 0 || running.Cast.ContactSweepForce(shape.To.Node) > 0f;
            bool fire = powered && shape.To.Material?.Id == "fire" && shape.To.Material.State == "energy";
            ConstructionContactRole role = running.Cast.Role(shape.To.Node);
            bool ordinary = powered && form?.IgnoreFormClashes != true && role != ConstructionContactRole.Decoration;
            bool thermalSource = fire || shape.To.Node >= 0 && running.Cast.Burning(shape.To.Node).Heat > 0;
            bool attackWindow = role == ConstructionContactRole.Attack ||
                shape.To.Node < 0 && running.Cast.ContactScopeChanged(-1) &&
                running.Cast.Plan.Body.Stages[running.Cast.PreviousBodyStage].Attacks;
            bool attack = canTouch && ordinary && attackWindow;
            if (canTouch && ordinary && running.BuildingContact != null &&
                (shape.To.Node >= 0 || running.BuildingContact.BodyWeapon && running.Body.Weapon != null &&
                 running.WeaponConstraint?.Active != true && !(running.Connection?.Active == true && running.Connection.WeaponOnly)))
                FindLegacyBuildingContacts(shape, owner, step, Include, touchFrom, first?.Fraction ?? 1f);
            if (hasImages && shape.To.Node < 0 && attack) FindBodyCorrespondences(shape, clock, step, touchFrom, Include);
            if (attack && hasBodyGuardShapes)
                FindBodyGuards(shape, step, touchFrom, Include);
            if (canTouch && powered) FindBellWards(shape, form, owner, touchFrom, step, Include);
            if (shape.To.Node >= 0 && (ordinary || thermalSource))
            {
                if (!singleActingNode)
                {
                    // 普通交锋只从编号靠前的一侧发现。有方向的水火、传热仍查两侧。
                    if (thermalSource) shapeIndex.Query(shape.Bounds, nearby);
                    else
                    {
                        int firstCandidate = index + 1;
                        if (form.Correspondence == null)
                        {
                            if (index >= partEnd) partEnd = EndOfContactPart(in shape, firstCandidate);
                            firstCandidate = partEnd;
                        }
                        shapeIndex.QueryFrom(shape.Bounds, nearby, firstCandidate);
                    }
                    foreach (int other in nearby)
                    {
                        if (other == index) continue;
                        ShapeMotion right = shapes[other];
                        if (right.To.Node < 0) continue;
                        bool quench = fire && AbilityQuenching.Matches(shape.To.Material, right.To.Material);
                        ThermalReaction reaction = thermalSource ? ThermalPair(shape, right) : ThermalReaction.None;
                        if (!quench && reaction == ThermalReaction.None &&
                            (other <= index || !ordinary || IsQuenching(shape, right) ||
                             ThermalPair(right, shape) != ThermalReaction.None ||
                             right.Running.Cast.ContactSweepForce(right.To.Node) <= 0f ||
                             right.Running.Cast.Plan.Nodes[right.To.Node].IgnoreFormClashes ||
                             right.Running.Cast.Role(right.To.Node) == ConstructionContactRole.Decoration ||
                             role == ConstructionContactRole.Barrier &&
                             right.Running.Cast.Role(right.To.Node) == ConstructionContactRole.Barrier)) continue;
                        CastAuthority rightOwner = right.Running.Owner(right.To.Node);
                        bool requiresCorrespondence = !quench && reaction == ThermalReaction.None &&
                            !owner.IsHostileTo(rightOwner) && !rightOwner.IsHostileTo(owner);
                        float leftFromTime = float.PositiveInfinity, rightFromTime = float.PositiveInfinity;
                        float leftUntil = 0f, rightUntil = 0f;
                        if (requiresCorrespondence)
                        {
                            if (form.Correspondence == null &&
                                right.Running.Cast.Plan.Nodes[right.To.Node].Correspondence == null) continue;
                            bool rightImage = CorrespondenceRange(shape, right, out rightFromTime, out rightUntil);
                            bool leftImage = CorrespondenceRange(right, shape, out leftFromTime, out leftUntil);
                            if (!rightImage && !leftImage) continue;
                            if (!rightImage) rightFromTime = float.PositiveInfinity;
                            if (!leftImage) leftFromTime = float.PositiveInfinity;
                        }
                        bool continuous = shape.Continuous && right.Continuous &&
                                          (reaction != ThermalReaction.Ignite || running.Cast.StartHeat(shape.To.Node) > 0);
                        if (continuous && !requiresCorrespondence && !shapeRanges[index].MayMeet(shapeRanges[other])) continue;
                        float sweepFrom = continuous ? (requiresCorrespondence ? Mathf.Min(leftFromTime, rightFromTime) : 0f) : 1f;
                        AbilityCapsule leftFrom = !continuous ? shape.To : sweepFrom == 0f ? shape.From : Slice(shape.From, shape.To, sweepFrom),
                            rightFrom = !continuous ? right.To : sweepFrom == 0f ? right.From : Slice(right.From, right.To, sweepFrom);
                        float leftSpeed = sweepFrom == 0f ? shape.Speed : float.NaN;
                        float rightSpeed = sweepFrom == 0f ? right.Speed : float.NaN;
                        if (!requiresCorrespondence)
                        {
                            Queue(new ContactSweep(leftFrom, shape.To, rightFrom, right.To, sweepFrom,
                                    leftSpeed: leftSpeed, rightSpeed: rightSpeed),
                                new ContactSweepTarget(shape, right, quenching: quench, reaction: reaction));
                            continue;
                        }
                        if (AbilityPairSweep.FindMeasured(leftFrom, shape.To, rightFrom, right.To, sweepFrom,
                                first?.Fraction ?? 1f, float.PositiveInfinity, leftSpeed, rightSpeed,
                                out float at, out Vector3 point, out Vector3 normal))
                        {
                            float fraction = Mathf.Lerp(sweepFrom, 1f, at);
                            if (requiresCorrespondence && !(fraction >= leftFromTime && fraction < leftUntil) &&
                                !(fraction >= rightFromTime && fraction < rightUntil)) continue;
                            Include(new ContactChoice(shape, default, right, fraction, point, normal, step, quench, reaction: reaction));
                        }
                    }

                }
                if (thermalSource) FindWorldThermal(shape, queue);
                if (fire)
                {
                    WorldMaterialService.QueryQuenchingWater(shape.Bounds, quenchingWater);
                    foreach (var water in quenchingWater)
                        Queue(new ContactSweep(shape.Continuous ? shape.From : shape.To, shape.To, water.Shape,
                                water.Shape, shape.Continuous ? 0f : 1f, leftSpeed: shape.Continuous ? shape.Speed : float.NaN),
                            new ContactSweepTarget(shape, quenching: true, worldRecord: water.Record, worldShape: water.Shape));
                }
            }

            if (!powered || !(shape.To.Node < 0 ? attackWindow : running.Cast.AffectsActors(shape.To.Node)) ||
                shape.To.Node >= 0 && running.Cast.Plan.Nodes[shape.To.Node].MirrorStrike) continue;
            // 已被真实器物接触抵住的兵器不能仅因进入伤害时段而穿透补伤；独立法术和其他肢体继续运行。
            if (shape.To.Node < 0 && (running.WeaponConstraint?.Active == true ||
                                    running.Connection?.Active == true && running.Connection.WeaponOnly)) continue;
            float groundRadius = form?.GroundCircleRadius > 0f && shape.To.Shape >= 0 &&
                                 shape.To.Shape < form.Resource.Contacts.Length
                ? form.GroundCircleRadius : 0f;
            if (groundRadius > 0f)
            {
                // 实际圆面被拆成多块实体轮廓；人物在定时点只查询一次完整圆面。
                if (shape.To.Shape != 0) continue;
                var extent = shape.Bounds.extents;
                float scale = Mathf.Max(shape.From.Prism.OutlineScale, shape.To.Prism.OutlineScale);
                if (form.GroundCircleAddsTargetSize)
                {
                    nearby.Clear();
                    if (actorIndices.TryGetValue(owner.TargetId, out int designated)) nearby.Add(designated);
                }
                else if (running.ArtifactArea?.Waves?.AtNode(shape.To.Node) is { } fan)
                    actorIndex.QueryPlane(fan.Mouth, fan.FrontAtAge(running.Cast.Age - fan.Delay) + .1f, nearby);
                else actorIndex.QueryPlane(shape.Bounds.center, Mathf.Max(extent.x, extent.y) + groundRadius * scale, nearby);
            }
            else if (prefetched)
            {
                nearby.Clear();
                nearby.AddRange(actorCandidates[index]);
            }
            else actorIndex.QuerySerial(shape.Bounds, nearby, running.ActorCursor);
            if (VerifyPredictions && groundRadius <= 0f)
            {
                actorIndex.Query(shape.Bounds, referenceActors);
                if (!nearby.SequenceEqual(referenceActors)) throw new InvalidOperationException("人物候选顺序不一致");
                FrameWorkTrace.Count("verify.index");
            }
            FrameWorkTrace.Count("contact.candidates", nearby.Count);
            // 双方关系只查询已选目标；长尾等真实表面可能超出原版人物粗筛球。
            if (shape.To.Node < 0 && running.Cast.Plan.Body.Construction.HasControlRelations &&
                actorIndices.TryGetValue(running.TargetId, out int selected) && !nearby.Contains(selected))
                nearby.Add(selected);
            bool changed = running.Cast.ContactScopeChanged(shape.To.Node);
            foreach (int id in nearby)
            {
                ActorMotion actor = actors[id];
                if (actor.Turns != null) nextTurn = actor.Turns.Next(clock, nextTurn);
                if (actor.Actor.data?.id != actor.Id || !actor.Actor.isAlive() || !actor.Actor.hasHealth()) continue;
                if ((form?.GroundActorsOnly ?? running.Cast.Plan.Body.GroundActorsOnly) && actor.Actor.isFlying()) continue;
                if (shape.To.Node < 0)
                {
                    // 双方关系仍按原整身资料选择目标，阶段覆盖只改变该次攻击作用。
                    if (running.TargetId == actor.Id && running.Cast.Plan.Body.Construction.HasControlRelations &&
                        owner.Matches((running.Cast.Plan.Body.Impact ?? running.Cast.Plan.Impact).Targets, actor.Actor))
                        FindBodyConnections(shape, actor, clock, step, Include);
                    if (!canTouch) continue;
                }

                if (changed) AtStage(running.Cast.PreviousBodyStage, true, false);
                AtStage(running.Cast.BodyStage, false, changed);

                // 边界前保留旧作用的最后路径；新作用只接受真实边界处的接触，不能向过去借路径。
                /// <summary>按实际实例确认同一几何路径，跨界时分别检查旧段和新起点。</summary>
                /// <param name="stage">实际作用实例。</param><param name="oldScope">只接受边界前的旧作用。</param>
                /// <param name="endpointOnly">只接受新边界起点。</param>
                void AtStage(int stage, bool oldScope, bool endpointOnly)
                {
                    if (shape.To.Node < 0 && !running.Cast.Plan.Body.Stages[stage].Attacks) return;
                    CompiledConstructionImpact effect = running.Cast.ImpactAtStage(shape.To.Node, stage);
                    if (effect.SelectedTargetOnly && owner.TargetId != actor.Id) return;
                    // 原范围法相对所有接触者提交脚下地块作用，人物收益和伤害在确认后按原关系分配。
                    bool explicitReaction = running.ExplicitReactionTarget && actor.Id == running.TargetId;
                    bool matches = running.ArtifactArea is { } area
                        ? MatchesArtifactArea(owner, actor.Actor, area)
                        : explicitReaction || running.FormationArea.HasValue || owner.Matches(effect.Targets, actor.Actor);
                    if (!matches ||
                        effect.Perception == ConstructionPerception.Observe && BlocksPerception(actor.Actor) ||
                        !running.Cast.ContactInterval(shape.To.Node, stage, out float from, out float until)) return;

                    ref var boundary = ref actorBoundaries[id];
                    if (boundary.Evaluation != contactEvaluation)
                    {
                        Sample(actor, clock, out Vector3 startFoot, out float fromHeight);
                        Sample(actor, clock + step, out Vector3 endFoot, out float toHeight);
                        bool pose = actor.Body?.BodyControlled == true;
                        AbilityCapsule start = ActorHitBoundary.Create(startFoot, fromHeight,
                            pose ? actor.Body.BeforeTorso : actor.Seat);
                        AbilityCapsule end = ActorHitBoundary.Create(endFoot, toHeight,
                            pose ? actor.Body.Cast.BodyPose.Value.Torso : actor.Seat);
                        boundary = (contactEvaluation, startFoot, endFoot, start, end, AbilitySweepRange.FromAxes(start, end));
                    }
                    Vector3 fromFoot = boundary.StartFoot, toFoot = boundary.EndFoot;
                    AbilityCapsule b0 = boundary.Start, b1 = boundary.End;
                    int node = shape.To.Node;
                    if (node == 0 && owner.TargetId == 0 && running.BuildingContact is { ChainStartRadius: > 0f } chain &&
                        Vector2.Distance(running.LastTargetFoot, toFoot) > chain.ChainStartRadius + b1.Radius) return;
                    float originalUntil = float.PositiveInfinity;
                    if (node >= 0 && running.Cast.Plan.Nodes[node].Correspondence?.OriginalContactOnly == true)
                    {
                        if (!owner.IsLive || CorrespondenceReceiver(running, node, current: false) != actor.Actor ||
                            !running.Cast.CorrespondenceInterval(node, out float originalFrom, out originalUntil)) return;
                        from = Mathf.Max(from, originalFrom);
                        until = Mathf.Min(until, originalUntil);
                    }
                    from = Mathf.Max(from, touchFrom);
                    float earliest = Mathf.Max(from, ContactFraction(shape, actor, b0, b1, step, stage, from));
                    if (earliest > 1f || earliest > until) return;
                    bool pulse = running.Cast.Plan.ContactPolicies[running.Cast.ContactGroup(shape.To.Node)].Mode == ConstructionContactMode.Pulse;
                    if (pulse && (!shape.Continuous || endpointOnly) && earliest < 1f - .000001f) return;
                    if (!shape.Continuous || endpointOnly) earliest = 1f;
                    BodySurfacePose buried = null;
                    if (groundRadius <= 0f && effect.FrostCoating == null)
                    {
                        TryShadowBurialPose(actor.Id, out _, out buried);
                        // 普通线性路径或一个实际取样点可共用整步范围；截短重建的转动仍精确求交。
                        if (node >= 0 && buried == null && (pulse || earliest == 1f || float.IsNaN(shape.Speed)) &&
                            !shapeRanges[index].MayMeetWithin(boundary.Range, earliest, pulse ? earliest : until)) return;
                    }
                    AbilityCapsule a0 = Slice(shape.From, shape.To, earliest), target0 = Slice(b0, b1, earliest);
                    float at; Vector3 point, normal;
                    BodySurfaceBinding frost = null;
                    BodySurfacePose frostPose = null;
                    BodySurfaceAnchor frostAnchor = default;
                    if (groundRadius > 0f)
                    {
                        if (running.ArtifactArea?.Waves?.AtNode(node) is { } sector)
                        {
                            if (!sector.SweepFoot(fromFoot, toFoot, running.Cast.Age - sector.Delay - step, step, earliest, until,
                                    contactEvaluation, out float arrival, out Vector3 foot)) return;
                            Vector3 outward = ((Vector2)(foot - sector.Mouth)).normalized;
                            Include(new ContactChoice(shape, actor, null, arrival, foot, outward, step,
                                actorShape: Slice(b0, b1, arrival)));
                            return;
                        }
                        Vector3 groundFoot = Vector3.Lerp(fromFoot, toFoot, earliest);
                        Vector2 offset = groundFoot - a0.A;
                        float radius = groundRadius * a0.Prism.OutlineScale;
                        if (form.GroundCircleAddsTargetSize) radius += actor.Actor.stats[strings.S.size];
                        if (offset.sqrMagnitude > radius * radius) return;
                        at = 0f;
                        point = new Vector3(groundFoot.x, groundFoot.y, a0.A.z);
                        normal = offset.sqrMagnitude > 0f ? (Vector3)offset.normalized : Vector3.forward;
                    }
                    else if (effect.FrostCoating != null)
                    {
                        double start = clock + step * earliest;
                        if (!FindFrostSurface(actor, effect.FrostCoating, a0, pulse ? a0 : shape.To, start,
                                pulse ? start : clock + step, out at, out point, out normal, out frost,
                                out frostPose, out frostAnchor)) return;
                    }
                    else if (buried != null)
                    {
                        if (!BodySurfacePose.Find(buried, buried, a0, pulse ? a0 : shape.To, "surface",
                                out at, out var anchor, out normal)) return;
                        point = anchor.Point(buried);
                    }
                    else if (shape.To.Node < 0 && running.Cast.Plan.Body?.Part.IsJoint == true)
                    {
                        BodySurfacePose end = running.Cast.BodyPose.Value.Joint.Contact;
                        BodySurfacePose start = BodySurfacePose.Lerp(running.BeforeJoint.Contact, end, earliest);
                        if (pulse) end = start;
                        if (!BodySurfacePose.Find(start, end, target0, pulse ? target0 : b1, "surface", out at, out var anchor, out normal)) return;
                        point = anchor.Point(BodySurfacePose.Lerp(start, end, at)); normal = -normal;
                    }
                    else
                    {
                        Queue(new ContactSweep(a0, pulse ? a0 : shape.To, target0, pulse ? target0 : b1, earliest,
                                until, oldScope ? Mathf.Min(1f, originalUntil) : originalUntil),
                            new ContactSweepTarget(shape, actor: actor, actorStart: b0, actorEnd: b1));
                        return;
                    }
                    float fraction = Mathf.Lerp(earliest, 1f, at);
                    if (fraction > until || fraction >= originalUntil || oldScope && fraction >= 1f) return;
                    Include(new ContactChoice(shape, actor, null, fraction, point, normal, step,
                        bodySurface: frostPose, bodyAnchor: frostAnchor, actorShape: Slice(b0, b1, fraction),
                        frostBinding: frost, frostRule: effect.FrostCoating));
                }
            }
        }

        FindCarryingContacts(clock, step, Include);
        FindBodyFlightContacts(clock, step, Include);
        if (WorldMaterialService.HasHeat) FindWorldHeatSources(queue);
        CollectContactSweeps(step, ref first, consider);
        return SelectRayContact(first);

        void Queue(ContactSweep sweep, ContactSweepTarget target)
        {
            if (!batchSweeps)
            {
                if (sweep.Find(first?.Fraction ?? 1f) is { } hit) Consider(target.Resolve(hit, step));
                return;
            }
            contactSweeps.Add(sweep);
            contactSweepTargets.Add(target);
            if (contactSweeps.Count == ContactSweepBlock) CollectContactSweeps(step, ref first, consider);
        }

        void Include(ContactChoice value)
        {
            // 特殊形状已在主线程完成检查。先收齐它之前发现的普通候选。
            if (contactSweeps.Count > 0) CollectContactSweeps(step, ref first, consider);
            Consider(value);
        }

        void Consider(ContactChoice value)
        {
            if (value.Environment.HasValue)
            {
                if (value.Fraction == 0f) collectSimultaneous = false;
                if (!first.HasValue || ContactChoice.Compare(value, first.Value) < 0) first = value;
                return;
            }
            // 预测边界可能正好是普通接触结束；即使为控制保留了形状，也不能在终点多结算一次。
            if (value.Fraction == 1f &&
                (value.BodyRelation < 0 && value.Left.To.Node < 0 && !TouchesAtEnd(value.Left) ||
                 value.BodyGuardFacing != Vector3.zero && !TouchesAtEnd(value.Right.Value))) return;
            if (value.Fraction > value.Left.To.Until ||
                value.Right.HasValue && value.Fraction > value.Right.Value.To.Until) return;
            if (!value.Left.Running.Cast.CanSweepAt(value.Left.To.Node, value.Fraction) ||
                value.Right.HasValue &&
                !value.Right.Value.Running.Cast.CanSweepAt(value.Right.Value.To.Node, value.Fraction)) return;
            ObserveCandidate(value);
            if (value.LeftRayLength >= 0f || value.RightRayLength >= 0f)
            {
                rayContacts.Add(value);
                return;
            }
            if (!first.HasValue || ContactChoice.Compare(value, first.Value) < 0) first = value;
        }
    }

    /// <summary>同一无映照部位的同质形状归属相同，彼此既不交锋也不发生材料反应。</summary>
    /// <param name="shape">本次查询的实际形状。</param><param name="first">后一个形状的编号。</param>
    private int EndOfContactPart(in ShapeMotion shape, int first)
    {
        while (first < shapes.Count)
        {
            ShapeMotion next = shapes[first];
            if (next.Running != shape.Running || next.To.Node != shape.To.Node ||
                !ReferenceEquals(next.To.Material, shape.To.Material)) break;
            first++;
        }
        return first;
    }

    /// <summary>共同预测已按关系标记切段：内部可扫掠，边界新开的表面只接受末端接触。</summary>
    /// <param name="shape">粗筛保留的共用形状。</param><param name="step">本段共同消耗的世界秒数。</param><param name="from">普通接触可用的路径起点。</param>
    private static bool TouchPath(in ShapeMotion shape, float step, out float from)
    {
        from = 0f;
        if (shape.To.Node >= 0) return true;
        float mid = shape.Running.Cast.Age - step * .5f;
        if (shape.Continuous && step > 0f && shape.Running.Cast.BodyContactDuringStep(mid) &&
            shape.Running.Body.UsesTouchShape(shape.To.Shape, mid)) return true;
        from = 1f;
        return TouchesAtEnd(shape);
    }

    /// <summary>在同一预测终点核对普通接触，结束标记不属于该窗口。</summary>
    /// <param name="shape">实际作用面。</param>
    private static bool TouchesAtEnd(in ShapeMotion shape) => shape.Running.Cast.BodyContactEnabled &&
        shape.Running.Body.UsesTouchShape(shape.To.Shape, shape.Running.Cast.Age);

    /// <summary>预测收敛后才入队。与法体、器身同刻时先处理防面，零时重算沿用同一个时钟。</summary>
    private void ScheduleContact(ContactChoice hit, double at, long generation)
    {
        var order = hit.Right.HasValue || !hit.BellWard.IsNull || hit.Environment.HasValue
            ? ContactTimeline.Order.Surface : ContactTimeline.Order.Contact;
        timeline.Schedule(at, order, hit.Left.Running?.Id ?? 0, hit.Left.To.Node, () =>
        {
            if (generation != worldGeneration) return;
            contactTime = at;
            confirmingContact = true;
            try
            {
                Resolve(hit);
                ConfirmIndependent(hit, generation);
            }
            finally { confirmingContact = false; }
        });
    }

    /// <summary>只在回到真实接触时点后修改状态及游戏，随后重新查询余段。</summary>
    /// <param name="hit">共同时间最早的真实接触。</param>
    private static void Resolve(in ContactChoice hit)
    {
        using var timing = FrameWorkTrace.Measure("combat", "resolve.contact");
        if (hit.Flight != null)
        {
            ConstructedActorImpulse.ContactBody(hit.Flight, hit.Environment.Value, simulation.contactTime);
            return;
        }
        ValidateSource(hit.Left.Running);
        if (hit.Left.Running.Replaced) return;
        if (hit.Right.HasValue)
        {
            ValidateSource(hit.Right.Value.Running);
            if (hit.Right.Value.Running.Replaced) return;
        }
        if (hit.Environment.HasValue)
        {
            if (hit.HeldWeaponObstacle)
            {
                ResolveWeaponObstacle(hit);
                return;
            }
            RunningCast carrier = hit.Left.Running;
            if (carrier.Connection?.Active == true)
            {
                BodyConnection connection = carrier.Connection;
                double time = simulation.contactTime;
                connection.EnvironmentContact = hit.Environment.Value;
                ReleaseBodyConnection(carrier, hit.Environment.Value.Reason, fade: false, time: time);
                ResolveBodyImpact(connection.ImpactSource, hit.Environment.Value,
                    connection.Motion.Matrix.MultiplyPoint3x4(connection.Geometry.Center),
                    connection.LinearVelocity, connection.AngularVelocity, time);
            }
            return;
        }
        if (hit.BodyRelation >= 0)
        {
            ResolveBodyConnection(hit);
            return;
        }

        if (hit.Building != null)
        {
            ResolveLegacyBuildingContact(hit);
            return;
        }

        if (hit.Tile != null)
        {
            ResolveWorldContact(hit);
            return;
        }

        if (hit.Quenching)
        {
            ResolveQuenching(hit);
            return;
        }

        if (hit.Reaction != ThermalReaction.None)
        {
            ResolveThermal(hit);
            return;
        }

        RunningCast running = hit.Left.Running;
        int node = hit.Left.To.Node;
        if (hit.BodyGuardFacing != Vector3.zero)
        {
            ResolveBodyGuard(hit);
            return;
        }
        if (!hit.BellWard.IsNull)
        {
            simulation.ResolveBellWard(hit);
            return;
        }
        if (hit.Right.HasValue)
        {
            if (node < 0 || hit.Right.Value.To.Node < 0)
            {
                ResolveBodyCorrespondence(hit);
                return;
            }
            if (TryReflect(in hit)) return;
            ShapeMotion right = hit.Right.Value;
            Actor leftReceiver = CorrespondenceReceiver(running, node);
            Actor rightReceiver = CorrespondenceReceiver(right.Running, right.To.Node);
            long leftOwner = running.Owner(node).Id, rightOwner = right.Running.Owner(right.To.Node).Id;
            float leftBefore = running.Cast.RemainingForce(node), rightBefore = right.Running.Cast.RemainingForce(right.To.Node);
            float absorbed = Mathf.Min(leftBefore, rightBefore);
            ConstructionContactRole leftRole = running.Cast.Role(node), rightRole = right.Running.Cast.Role(right.To.Node);
            bool leftSurface = leftRole == ConstructionContactRole.Barrier ||
                rightRole != ConstructionContactRole.Barrier && leftBefore <= rightBefore;
            AbilityMatter contactSurface = leftSurface ? running.Cast.Matter(node) : right.Running.Cast.Matter(right.To.Node);
            if (hit.LeftRayLength >= 0f && absorbed >= running.Cast.RemainingForce(node))
                running.Cast.ClipRay(node, hit.LeftRayLength);
            if (hit.RightRayLength >= 0f && absorbed >= right.Running.Cast.RemainingForce(right.To.Node))
                right.Running.Cast.ClipRay(right.To.Node, hit.RightRayLength);
            if (node < 0) ConfirmBodyFeedback(running, hit.Point);
            if (right.To.Node < 0) ConfirmBodyFeedback(right.Running, hit.Point);
            running.Cast.ConfirmClash(node, hit.Point, absorbed);
            right.Running.Cast.ConfirmClash(right.To.Node, hit.Point, absorbed);
            running.Cast.ConsumeForce(node, absorbed);
            right.Running.Cast.ConsumeForce(right.To.Node, absorbed);
            float leftAfter = running.Cast.RemainingForce(node), rightAfter = right.Running.Cast.RemainingForce(right.To.Node);
            long clashGeneration = worldGeneration;
            ApplyCorrespondence(right, hit.Left, leftReceiver, absorbed, hit.Point);
            if (clashGeneration != worldGeneration) return;
            ApplyCorrespondence(hit.Left, right, rightReceiver, absorbed, hit.Point);
            if (clashGeneration != worldGeneration) return;
            CombatContactFeedback.Clash(hit.Point, hit.Normal, contactSurface, leftSurface ? leftBefore - leftAfter : rightBefore - rightAfter,
                leftSurface ? leftAfter : rightAfter);
            ClashConfirmed?.Invoke(new ConstructedClash(running.Id, right.Running.Id, leftOwner, rightOwner,
                node, right.To.Node, hit.Point, hit.Normal, LogicTime, running.Cast.Age, right.Running.Cast.Age, absorbed,
                leftAfter, rightAfter, running.SourceId, right.Running.SourceId, leftBefore - leftAfter,
                rightBefore - rightAfter, ContactPartPresent(running, node), ContactPartPresent(right.Running, right.To.Node),
                leftRole, rightRole));
            return;
        }

        long contactGeneration = worldGeneration;
        if (node >= 0 && running.Cast.Plan.Nodes[node].SupportGrip != null && !running.Cast.HasGripSupport(node)) return;
        ActorMotion actor = hit.Actor;
        if (actor.Actor.data?.id != actor.Id || !actor.Actor.isAlive() || !actor.Actor.hasHealth()) return;
        CompiledForm form = node < 0 ? null : running.Cast.Plan.Nodes[node];
        if ((form?.GroundActorsOnly ?? running.Cast.Plan.Body.GroundActorsOnly) && actor.Actor.isFlying()) return;
        simulation.Sample(actor, simulation.contactTime, out Vector3 spreadCenter, out _);
        CastAuthority contactOwner = running.Owner(node);
        if (node >= 0 && running.Cast.Plan.Nodes[node].Correspondence?.OriginalContactOnly == true &&
            (!contactOwner.IsLive || CorrespondenceReceiver(running, node) != actor.Actor)) return;
        int reflections = running.Cast.Reflections(node);
        var contactWave = running.ArtifactArea?.Waves?.AtNode(node);
        if (contactWave != null)
        {
            contactWave.Coverage.RecordFrontContact(hit.Point);
            contactWave.Advance(running.Cast.Age - contactWave.Delay, simulation.contactTime);
        }
        ContactMemory memory = RememberContact(running, node, actor.Id);
        int number = memory.Count, stage = running.Cast.UsesBodyWindow(node) ? running.Cast.BodyStage : -1;
        AbilityMatter beforeMatter = node < 0 ? null : running.Cast.Matter(node);
        CompiledConstructionImpact impact = running.Cast.Impact(node);
        float strength = node < 0 ? running.Cast.BodyStrikeScale(running.Cast.BodyStage) :
            running.Cast.ContactAttenuation(node, hit.Left.To.Shape);
        int healthBefore = actor.Actor.data.health;
        if (node >= 0 && running.GroundContact != null)
        {
            ConfirmLegacyGroundContact(running.GroundContact, spreadCenter, contactOwner, contactGeneration);
            if (contactGeneration != worldGeneration) return;
        }
        DamageSettlement primaryDamage = default;
        DamageObservation observation = null;
        float? bodyDamageMultiplier = null;
        float damageScale = ContactDamageScale(impact, actor.Actor);
        // 明确发力继承接触前的运动；原版同次命中附带的击退不再重复计入。
        Vector3? priorVelocity = impact.Impulse.HasValue ? ConstructedActorImpulse.Velocity(actor.Actor) : null;
        ForceReceiver? forceReceiver = impact.Impulse.HasValue ? new ForceReceiver(actor.Actor) : null;
        ApplyAttackState result = ApplyAttackState.Hit;
        Vector3 effectCenter = impact.ForceAfterDamage ? running.Cast.ContactOrigin(node) : default;
        if ((node < 0 || form.BorrowedWeaponDamage) && damageScale > 0f)
        {
            var owner = running.Source.GetExtend();
            observation = ObserveQueuedContact(running, node, contactOwner.Id, actor.Actor, actor.Id,
                number, LogicTime, impact, strength, effectCenter, spreadCenter, forceReceiver, stage, reflections,
                hit.Point, hit.Normal);
            float multiplier = running.Power * damageScale * strength;
            bodyDamageMultiplier = multiplier;
            // 每个实际动作阶段已有独立限额，上一击的闪动不应吞掉后续段。
            bool skipIfShaking = running.Cast.BodyStage == 0;
            CombatExchange exchange = running.Exchange;
            using var incoming = new CombatImmediateActionService.IncomingStrike(
                exchange != null && exchange.Stage == stage && exchange.ObserverId == actor.Id ? exchange : null,
                observation, LogicTime);
            AttackDataResult strike = running.Body.Weapon == null
                ? KnightWeaponStrikeResolver.StrikeUnarmed(owner, actor.Actor, null, multiplier,
                    observer: observation, damageOrigin: contactOwner.Damage.DamageOrigin, skipIfShaking: skipIfShaking)
                : KnightWeaponStrikeResolver.StrikeBorrowed(owner, running.Body.Weapon, actor.Actor,
                    multiplier, observer: observation, damageOrigin: contactOwner.Damage.DamageOrigin,
                    skipIfShaking: skipIfShaking);
            result = strike.state;
            if (exchange != null && exchange.Stage == stage && result is ApplyAttackState.Block or ApplyAttackState.Deflect)
                exchange.Result |= CombatExchangeResult.Blocked;
        }
        else if (node >= 0 && damageScale > 0f)
        {
            var damage = contactOwner.Damage;
            damage.TargetID = actor.Id;
            (damage.Damage, damage.Element) = NodeDamage(running.Cast, node, impact, damageScale, strength);
            damage.ContactSound = CombatContactFeedback.SoundFor(beforeMatter);
            Vector3 point = hit.Point;
            point.z -= simulation.terrain?.Sample(point.x, point.y) ?? 0f;
            damage.ContactPoint = point;
            damage.UsesDefenseSurface = UsesBellSurface(hit.Left, form, impact);
            damage.ContactOwnsFeedback = true;
            primaryDamage = GetHitEventSystem.Resolve(damage);
        }
        if (contactGeneration != worldGeneration) return;
        if (observation is { Pending: false }) primaryDamage += observation.Result;
        bool damageForce = false;
        Vector3 damageVelocity = primaryDamage.HealthLost > 0
            ? ApplyDamageEffects(running, node, actor.Actor, actor.Id, impact, strength,
                effectCenter, spreadCenter, LogicTime, priorVelocity, forceReceiver, out damageForce) : default;
        if (contactGeneration != worldGeneration) return;
        ApplyRestoration(running, node, actor.Actor, impact.Restoration, strength);
        ConstructedTargetResponse response = running.FormationArea is { } formation
            ? ApplyFormationAreaContact(running, node, actor.Actor, formation)
            : running.ArtifactArea is { } area
            ? ApplyArtifactAreaContact(running, node, actor.Actor, hit.Point, area)
            : running.FormationTarget.Effect != FormationTargetEffect.None
            ? ApplyFormationTargetContact(running, contactOwner, actor.Actor, actor.Id, running.FormationTarget, primaryDamage)
            : ApplyTargetResponse(running, node, actor.Actor, actor.Id, impact, result,
                priorVelocity: priorVelocity, forceReceiver: forceReceiver,
                strength: strength, settled: primaryDamage, contact: hit.Point);
        if (contactGeneration != worldGeneration) return;
        if (result == ApplyAttackState.Hit && impact.Perception != ConstructionPerception.None &&
            actor.Actor.data?.id == actor.Id && actor.Actor.isAlive())
            ConfirmPerception(contactOwner, actor.Actor, spreadCenter, impact.Perception, simulation.contactTime);
        if (result == ApplyAttackState.Hit && impact.WakanTransfer > 0f &&
            actor.Actor.data?.id == actor.Id && actor.Actor.isAlive() && actor.Actor.hasHealth() &&
            (response.Damage.ShieldAbsorbed <= 0f || response.Damage.HealthLost > 0))
            TransferContactWakan(contactOwner, actor.Actor, impact.WakanTransfer * strength, impact.WakanTransferMode);
        if (contactGeneration != worldGeneration) return;
        if (result == ApplyAttackState.Hit && node >= 0 && running.Cast.Plan.Nodes[node].Correspondence?.ShowBody == true &&
            (response.ForceApplied || response.StaggerSeconds > 0f || response.BindSeconds > 0f) &&
            CorrespondenceReceiver(running, node) == actor.Actor)
            ShowShadow(running, node, actor.Actor);
        if (result == ApplyAttackState.Hit && hit.FrostBinding != null)
            ConfirmFrostCoating(hit, hit.FrostRule);
        if (result == ApplyAttackState.Hit)
            ApplyContactSpreads(running, node, actor.Id, impact, spreadCenter, simulation.contactTime, strength,
                groundPlane: running.FormationTarget.UsesPlanarSpread);
        if (contactGeneration != worldGeneration) return;
        if (node >= 0 && result == ApplyAttackState.Hit && running.Cast.Plan.ActorTransferSteps.Length != 0)
            ResolveActorTransfer(running, node, actor.Actor, actor.Id, contactGeneration);
        if (contactGeneration != worldGeneration) return;
        if (result == ApplyAttackState.Hit) ConfirmSupportGrip(hit);
        if (contactGeneration != worldGeneration) return;
        running.Cast.ConfirmContact(node, 1f, hit.Point, actor.Id,
            hit.LeftRayLength >= 0f ? hit.LeftRayLength : null);
        simulation.SelectContactTargets(running, node, spreadCenter);
        if (node < 0) ConfirmBodyFeedback(running, hit.Point);
        if (running.Cast.UsesBodyWindow(node) && result == ApplyAttackState.Hit) RespondToBodyResult(running, BodyActionResult.Contact);
        else if (running.Cast.UsesBodyWindow(node) && result is ApplyAttackState.Block or ApplyAttackState.Deflect)
            RespondToBodyResult(running, BodyActionResult.Blocked);
        EndExhaustedContactGroup(running, node);
        AbilityMatter afterMatter = node < 0 ? null : running.Cast.Matter(node);
        int? healthAfter = actor.Actor.data?.id == actor.Id ? actor.Actor.data.health : null;
        bool forceApplied = response.ForceApplied || damageForce;
        running.ConfirmTargetLift(actor.Id, forceApplied, response.VelocityChange + damageVelocity);
        if (healthAfter.HasValue && actor.Actor.isAlive())
        {
            if (result is ApplyAttackState.Block or ApplyAttackState.Deflect)
                ActorActions.Pulse(actor.Actor, ActorReactionKind.Guard, hit.Normal, LogicTime);
            else if (result == ApplyAttackState.Hit && !forceApplied)
            {
                // 原次运动已经显示时只回报损耗。站在原地的人允许同一份扣血修正这一拍硬直。
                DamageObservation pending = observation is { Pending: true } ? observation : null;
                if (pending != null) pending.ContactDamage = response.Damage;
                if (response.Damage.SettledCount > 0)
                    ActorActions.ShowDamage(actor.Actor, response.Damage, hit.Normal, LogicTime, pending);
                else if (response.StaggerSeconds > 0f)
                    ActorActions.Pulse(actor.Actor, ActorReactionKind.Stagger, hit.Normal, LogicTime,
                        Mathf.Clamp(response.StaggerSeconds / .3f, .35f, 1f), pending);
                else if (!impact.ForceAfterDamage && (impact.Force != 0f || impact.Launch || impact.Impulse?.sqrMagnitude > 0f))
                    ActorActions.Pulse(actor.Actor, ActorReactionKind.Resisted, hit.Normal, LogicTime, pending: pending);
                else if (pending != null) ActorActions.WaitForDamage(actor.Actor, pending);
            }
        }
        if (contactWave != null)
        {
            if (response.Damage.HealthLost > 0)
                ConfirmSectorResult(running, node, ArtifactSectorHit.Damage, hit.Point, actor.Id, response.Damage.HealthLost,
                    spellResult: contactOwner.Id == running.SourceId && result == ApplyAttackState.Hit
                        ? Core.Skills.Spells.SpellEventKind.Damage : null);
            if (response.ForceApplied)
                ConfirmSectorResult(running, node, ArtifactSectorHit.Force, hit.Point, actor.Id, response.VelocityChange.magnitude,
                    ((Vector2)response.VelocityChange).normalized);
        }
        if (running.ArtifactArea?.Drawing is { } drawing)
        {
            ConfirmArtifactGround(running);
            Vector3 point = hit.Point;
            point.z -= simulation.terrain?.Sample(point.x, point.y) ?? 0f;
            Vector2 forward = running.Direction;
            var settled = new Core.Skills.Spells.SpellEvent(Core.Skills.Spells.SpellEventKind.Damage,
                point, actor.Id, response.Damage.HealthLost, forward);
            drawing.Settled(settled, response.Damage, response.ForceApplied);
            if (settled.Amount > 0 && contactOwner.Id == running.SourceId && result == ApplyAttackState.Hit)
                running.SpellResult?.Invoke(settled, forward);
        }
        else if (running.SpellResult != null && contactOwner.Id == running.SourceId && result == ApplyAttackState.Hit)
        {
            PublishSpellResult(running, Core.Skills.Spells.SpellEventKind.Actor, hit.Point, actor.Id);
            if (observation?.Pending != true && response.Damage.HealthLost > 0)
                PublishSpellResult(running, Core.Skills.Spells.SpellEventKind.Damage, hit.Point, actor.Id,
                    response.Damage.HealthLost, velocity: response.ForceApplied ? response.VelocityChange : default);
        }
        ContactConfirmed?.Invoke(new ConstructedContact(running.Id, running.Cast.Plan.Id, contactOwner.Id, actor.Id,
            node, hit.Point, hit.Normal, LogicTime, running.Cast.Age, result, ContactPartPresent(running, node),
            running.Cast.UsesBodyWindow(node) ? running.Cast.BodyResult : null, response.Damage,
            observation?.Pending == true, healthBefore, healthAfter, running.SourceId, reflections,
            number, running.GroupHits[running.Cast.ContactGroup(node)], beforeMatter?.Id, beforeMatter?.State,
            afterMatter?.Id, afterMatter?.State,
            impact.DamageScale > 0f || response.AdditionalDamageAttempted, response.VelocityChange + damageVelocity, forceApplied, response.StaggerSeconds,
            response.BindSeconds, response.StrainSeconds, response.ExposureSeconds, bodyDamageMultiplier, stage));

    }

    /// <summary>实际扣血触发该接触保存的状态、推拉与范围作用。</summary>
    /// <param name="running">实际施放。</param><param name="node">接触部位。</param>
    /// <param name="target">原受击人物。</param><param name="targetId">受击时身份。</param>
    /// <param name="impact">受击时的作用。</param><param name="strength">受击时的实际强度。</param>
    /// <param name="effectCenter">实际接触的形体中心。</param>
    /// <param name="spreadCenter">命中时被击者所在的范围作用中心。</param>
    /// <param name="time">确认伤害的共同时间。</param>
    /// <param name="priorVelocity">同次原版命中产生受力之前的速度。</param>
    /// <param name="forceReceiver">同次接触中采集的承力身体。</param>
    private static Vector3 ApplyDamageEffects(RunningCast running, int node, Actor target, long targetId,
        CompiledConstructionImpact impact, float strength, Vector3 effectCenter, Vector3 spreadCenter, double time,
        Vector3? priorVelocity, ForceReceiver? forceReceiver, out bool applied, DamageObservation queued = null)
    {
        applied = false;
        Vector3 velocity = default;
        long generation = worldGeneration;
        if ((impact.HasStatusesAfterDamage || impact.ForceAfterDamage) &&
            target.data?.id == targetId && target.isAlive() && target.hasHealth())
        {
            if (impact.ForceAfterDamage)
            {
                velocity = ApplyContactForce(running, node, target, impact, ApplyAttackState.Hit, out applied,
                    effectCenter, priorVelocity, forceReceiver, strength, queued: queued);
                if (applied && !impact.Impulse.HasValue) InterruptContactBody(target);
            }
            if (impact.HasStatusesAfterDamage && generation == worldGeneration && target.data?.id == targetId &&
                target.isAlive() && target.hasHealth())
                ApplyStatuses(running, node, target, impact.Statuses, strength, afterDamage: true);
        }
        if (impact.HasSpreadsAfterDamage && generation == worldGeneration)
            ApplyContactSpreads(running, node, targetId, impact, spreadCenter, time, strength, afterDamage: true);
        return velocity;
    }

    /// <summary>是否仍留下真实部位；存在的部位也可能已没有攻击余力。</summary>
    /// <param name="running">实际施放。</param><param name="node">实际部位，负一为身体。</param>
    private static bool ContactPartPresent(RunningCast running, int node) =>
        node < 0 ? running.BodyControlled : running.Cast.IsNodePresent(node);

    /// <summary>已确认接触复用共享恢复规则；可按接触余力恢复当前控制人物，不重新读取攻击力。</summary>
    /// <param name="running">实际施放。</param><param name="node">实际部位。</param>
    /// <param name="target">已确认的人物。</param><param name="effect">可选恢复资料。</param>
    /// <param name="attenuation">接触位置给出的实际传播衰减。</param>
    /// <param name="forceBasis">实际映像交锋消耗，省略时读取原部位作用量。</param>
    private static void ApplyRestoration(RunningCast running, int node, Actor target, CompiledConstructionRestoration effect,
        float attenuation = 1f, float? forceBasis = null)
    {
        if (effect == null) return;
        CastAuthority owner = running.Owner(node);
        if (effect.Target == ConstructionRestorationTarget.Controller)
        {
            if (!owner.IsLive) return;
            target = owner.Actor;
        }
        StatusReceipt removed = default;
        if (effect.RemovedStatus != null && (!effect.RemovalOwnSourceOnly || owner.IsLive))
            removed = CombatStatusEffects.RemoveStatusResult(target, effect.RemovedStatus,
                effect.RemovalOwnSourceOnly ? owner.Actor : null, effect.RemovalMaximum);
        float amount = effect.Health + Mathf.RoundToInt((forceBasis ?? (node < 0 ? running.Power : running.Cast.RemainingForce(node))) * attenuation * effect.HealthPerForce);
        if (amount > 0f) CombatResourceEffects.RestoreHealth(target, amount);
        if (effect.HealthPerSecond > 0f && target.data.health < target.getMaxHealth() && owner.IsLive)
            CombatStatusEffects.ApplyStrongestTickingStatus(target, StatusEffects.Rejuvenating, effect.Duration,
                effect.HealthPerSecond, effect.HealthPerSecond, owner.Damage.Element, owner.Actor);
        if (effect.CleanseCount > 0)
            removed = CombatStatusEffects.MergeRemovals(removed, CombatStatusEffects.CleanseResult(target, effect.CleanseCount));
        PublishStatusResult(running, owner, removed, BodyFoot(target));
    }

    /// <summary>在已确认接触处计算目标比例并沿用共享状态规则，不创建第二套状态更新。</summary>
    /// <param name="running">实际施放。</param><param name="node">实际部位。</param>
    /// <param name="target">已确认的人物。</param><param name="effects">已编译属性状态。</param>
    /// <param name="attenuation">真实接触位置或传播路程给出的本体强度倍率。</param>
    /// <param name="forceBasis">实际映像交锋消耗，省略时读取原部位作用量。</param>
    /// <param name="afterDamage">此时已经确认本次本体伤害扣血。</param>
    private static void ApplyStatuses(RunningCast running, int node, Actor target, IReadOnlyList<CompiledConstructionStatus> effects,
        float attenuation = 1f, float? forceBasis = null, bool afterDamage = false)
    {
        if (effects.Count == 0) return;
        CastAuthority owner = running.Owner(node);
        if (!owner.IsLive) return;
        foreach (CompiledConstructionStatus effect in effects)
            if (effect.AfterDamage == afterDamage)
            {
                var applied = ApplyStatus(target, owner, effect, attenuation,
                    effect.Tick == null ? 0f : forceBasis ?? (node < 0 ? running.Power : running.Cast.RemainingForce(node)));
                PublishStatusResult(running, owner, applied, BodyFoot(target));
            }
    }

    /// <summary>受击者所属阵营决定周围是否有援手。倍率来自构造部件。</summary>
    internal static float ContactDamageScale(CompiledConstructionImpact impact, Actor target,
        Core.SubWorlds.Runtime.SubWorldCombat space = null, Core.SubWorlds.Runtime.SubWorldCombat.Fighter body = null)
    {
        if (impact.IsolatedDamageMultiplier <= 0f) return impact.DamageScale;
        bool isolated = space == null ? CombatTargeting.IsIsolated(target, impact.IsolationRadius) :
            !space.Fighters.Any(other => other != body && other.Alive && other.Allied(body) &&
                Vector2.Distance(other.Foot, body.Foot) <= impact.IsolationRadius);
        return impact.DamageScale * (isolated ? impact.IsolatedDamageMultiplier : 1f);
    }

    /// <summary>按接触时刻的实际材料和余力取伤害，避免用整招强度覆盖每个部件。</summary>
    internal static (float Amount, Core.ElementComposition Element) NodeDamage(AbilityCast cast, int node,
        CompiledConstructionImpact impact, float damageScale, float strength) =>
        (cast.DamageForce(node) * damageScale * strength,
            cast.FixedDamageElement(node, impact) ?? Composition(cast.Matter(node).DamageKind));

    /// <summary>起势或接触共用同一状态结算，返回实际成功施加的对象。</summary>
    /// <param name="target">实际接受者。</param><param name="owner">当前归属人物。</param>
    /// <param name="effect">已编译状态。</param><param name="attenuation">接触或传播的实际衰减。</param>
    /// <param name="forceBasis">用于周期伤害的实际作用量。</param>
    private static StatusReceipt ApplyStatus(Actor target, CastAuthority owner, CompiledConstructionStatus effect,
        float attenuation, float forceBasis)
    {
        return ApplyDeclaredStatus(target, owner.Actor, owner.Damage.AttackerPowerLevel ?? 0f, effect, attenuation, forceBasis);
    }

    /// <summary>实战与内景用相同的状态模板、比例属性、持续伤害和强弱替换规则。</summary>
    internal static StatusReceipt ApplyDeclaredStatus(Actor target, Actor source, float power,
        CompiledConstructionStatus effect, float attenuation, float forceBasis)
    {
        if (!effect.Asset.AllowsConstructionApplication) return default;
        BaseStats stats = null;
        if (effect.Stats != null)
        {
            stats = new BaseStats();
            foreach (var pair in effect.Stats) stats[pair.Key] = pair.Value;
        }
        if (effect.TargetStatRatios?.Count > 0)
        {
            // 未指定固定表时保留模板标记，明确固定值则与比例相加。
            stats ??= (BaseStats)effect.Asset.stats.Clone();
            foreach (var pair in effect.TargetStatRatios)
            {
                float fixedValue = effect.Stats != null && effect.Stats.TryGetValue(pair.Key, out float value) ? value : 0f;
                stats[pair.Key] = fixedValue + Mathf.Max(0f, target.stats[pair.Key]) * pair.Value;
            }
            if (!stats.hasStats() && !stats.hasTags() && effect.Tick == null &&
                (effect.Application != ConstructionStatusApplication.Refresh ||
                 !CombatStatusEffects.TryGetStatus(target, effect.Asset, null, out _))) return default;
        }

        StatusReceipt applied;
        if (effect.Application == ConstructionStatusApplication.Strongest)
        {
            applied = CombatStatusEffects.ApplyStrongestStats(target, effect.Asset, effect.Duration, effect.Potency,
                source, stats);
        }
        else
        {
            float tickValue = effect.Tick == null ? 0f : forceBasis * attenuation * effect.Tick.ForcePerSecond;
            if (effect.Tick != null && tickValue <= 0f) return default;
            applied = CombatStatusEffects.ApplyStatusDeclaration(target, effect, source, power, stats, tickValue);
        }
        if (applied.Changed)
        {
            Entity status = applied.Instance;
            if (effect.WaitForDuration)
            {
                status.AddComponent(new Core.Components.StatusActionWait());
                target.stopMovement();
            }
            else status.RemoveComponent<Core.Components.StatusActionWait>();
        }
        return applied;
    }

    /// <summary>直接接触和真实水路等传播都从这一入口应用目标响应。</summary>
    /// <param name="running">真实施放。</param><param name="node">作用部位。</param><param name="target">实际目标。</param>
    /// <param name="targetId">伤害回调之前确认的人物编号。</param>
    /// <param name="impact">已编译作用。</param><param name="result">真实攻击结果。</param>
    /// <param name="origin">传播时的真实作用面中心，普通接触读取当前部位。</param>
    /// <param name="priorVelocity">直接接触前已有的运动，不包含同次原版自动击退。</param>
    /// <param name="forceReceiver">同次伤害或停顿解除动作之前的承力身体。</param>
    /// <param name="strength">真实介质路程给出的强度倍率，普通接触为一。</param>
    /// <param name="settled">已结算的本体扣血，用于合计追加作用。</param>
    /// <param name="contact">直接相交的形体位置；传播没有形体相交点。</param>
    private static ConstructedTargetResponse ApplyTargetResponse(RunningCast running, int node, Actor target,
        long targetId,
        CompiledConstructionImpact impact, ApplyAttackState result, Vector3? origin = null,
        Vector3? priorVelocity = null, ForceReceiver? forceReceiver = null, float strength = 1f,
        DamageSettlement settled = default, Vector3? contact = null)
    {
        if (target.data?.id != targetId || !target.isAlive() || !target.hasHealth())
            return new ConstructedTargetResponse(targetId, Vector3.zero, false, 0f, 0f, damage: settled);
        long generation = worldGeneration;
        if (result == ApplyAttackState.Hit && impact.ReleaseGrab != ConstructionGrabRelease.None)
        {
            TryReleaseGrab(running, node, target, impact.ReleaseGrab, strength);
            if (generation != worldGeneration || target.data?.id != targetId || !target.isAlive() || !target.hasHealth())
                return new ConstructedTargetResponse(targetId, Vector3.zero, false, 0f, 0f, damage: settled);
        }
        CastAuthority exchangeOwner = running.Owner(node);
        using var opportunity = new Cultiway.Core.FortuneAction.Binding(exchangeOwner.Damage.Opportunity);
        ApplyContactExchange(exchangeOwner.IsLive ? exchangeOwner.Actor : null, target, impact.Exchange, result, strength);
        if (generation != worldGeneration || target.data?.id != targetId || !target.isAlive() || !target.hasHealth())
            return new ConstructedTargetResponse(targetId, Vector3.zero, false, 0f, 0f, damage: settled);
        CompiledConstructionContactOutcome outcome = SelectContactOutcome(impact.RandomContact, result, exchangeOwner.IsLive ? exchangeOwner.Actor : null);
        bool additionalDamage = false;
        if (result == ApplyAttackState.Hit)
        {
            bool valid = ApplyAdditionalDamage(running, node, target, targetId, impact.AdditionalDamage, strength, out bool direct, out _, out var directDamage, contact.HasValue);
            settled += directDamage;
            additionalDamage = direct;
            if (valid && outcome != null)
            {
                valid = ApplyAdditionalDamage(running, node, target, targetId, outcome.Damage, strength, out bool chosen, out _, out var chosenDamage, contact.HasValue);
                settled += chosenDamage;
                additionalDamage |= chosen;
            }
            if (!valid) return new ConstructedTargetResponse(targetId, Vector3.zero, false, 0f, 0f, additionalDamage: additionalDamage, damage: settled);
        }
        ApplyStatuses(running, node, target, impact.Statuses, strength);
        if (outcome != null)
        {
            ApplyStatuses(running, node, target, outcome.Statuses, strength);
            ApplyRestoration(running, node, target, outcome.Restoration, strength);
        }
        if (result == ApplyAttackState.Hit && impact.Signal != null)
        {
            if (generation == worldGeneration && target.data?.id == targetId && target.isAlive() && target.hasHealth())
                DeliverSignal(running, node, target, impact.Signal, strength);
            if (generation != worldGeneration || target.data?.id != targetId || !target.isAlive() || !target.hasHealth())
                return new ConstructedTargetResponse(targetId, Vector3.zero, false, 0f, 0f, additionalDamage: additionalDamage, damage: settled);
        }
        ConstructedTargetResponse conditional = result == ApplyAttackState.Hit ? ApplyConditionalContacts(running, node, target, targetId,
            impact.ConditionalContacts, origin, strength, contact.HasValue) : default;
        additionalDamage |= conditional.AdditionalDamageAttempted;
        settled += conditional.Damage;
        if (generation != worldGeneration || target.data?.id != targetId || !target.isAlive() || !target.hasHealth())
            return new ConstructedTargetResponse(targetId, conditional.VelocityChange, conditional.ForceApplied, 0f, 0f, additionalDamage: additionalDamage, damage: settled);
        if (!ApplyInventoryAging(running, node, target, impact.InventoryAging, result, strength) ||
            !ApplyEquipmentErosion(running, node, target, impact.EquipmentErosion, result, strength, contact) ||
            !ApplyEquipmentRepair(running, node, target, impact.EquipmentRepair, result, strength) ||
            !ApplyContactAging(running, node, target, impact.AgeYears, result, strength))
            return new ConstructedTargetResponse(targetId, conditional.VelocityChange, conditional.ForceApplied, 0f, 0f, additionalDamage: additionalDamage, damage: settled);
        ApplyContactReactions(target, impact, running.Owner(node), result, out float stagger, out float bound,
            out float strain, out float exposure, running, contact);
        bool force = false;
        Vector3 velocity = impact.ForceAfterDamage ? Vector3.zero :
            ApplyContactForce(running, node, target, impact, result, out force, origin, priorVelocity, forceReceiver, strength);
        velocity += ApplyContactKnockback(running, node, target, impact.Knockback, result, out bool knocked, origin, strength);
        velocity += conditional.VelocityChange;
        force |= knocked || conditional.ForceApplied;
        if (outcome?.Knockback != null)
        {
            velocity += ApplyContactKnockback(running, node, target, outcome.Knockback, result, out bool chosenForce, origin, strength);
            force |= chosenForce;
        }
        if (force) InterruptContactBody(target);
        else if (stagger > 0f || bound > 0f) InterruptContactBody(target, Mathf.Max(stagger, bound));
        return new ConstructedTargetResponse(targetId, velocity, force, stagger, bound, strain, exposure, additionalDamage, settled);
    }

    /// <summary>先确认共享状态，再限制实际行动；受力仍单独经过原有抗击退规则。</summary>
    /// <param name="target">真正接触的目标。</param><param name="impact">已编译作用。</param>
    /// <param name="owner">当前控制者及保存的境界。</param><param name="result">真实攻击结果。</param>
    /// <param name="stagger">本次受理后的停顿秒数。</param><param name="bound">本次受理后的束缚秒数。</param>
    private static void ApplyContactReactions(Actor target, CompiledConstructionImpact impact, CastAuthority owner,
        ApplyAttackState result, out float stagger, out float bound, out float strain, out float exposure,
        RunningCast running = null, Vector3? point = null)
    {
        stagger = bound = strain = exposure = 0f;
        if (result != ApplyAttackState.Hit || !target.isAlive()) return;
        Actor source = owner.Actor?.data?.id == owner.Id ? owner.Actor : null;
        ContactReactions(target, source, impact, owner.Damage.AttackerPowerLevel,
            out stagger, out bound, out strain, out exposure, running, owner, point);
        if (stagger == 0f && bound == 0f) return;
        target.stopMovement();
        if (bound > 0f) ConstructedActorImpulse.HoldHorizontal(target);
    }

    /// <summary>真实人物状态归本人的状态表。场地只负责停止当前移动与发布本场编号。</summary>
    internal static void ContactReactions(Actor target, Actor source, CompiledConstructionImpact impact,
        float? power, out float stagger, out float bound, out float strain, out float exposure,
        Action<StatusReceipt> report) => ContactReactions(target, source, impact, power,
            out stagger, out bound, out strain, out exposure, null, null, null, report);

    private static void ContactReactions(Actor target, Actor source, CompiledConstructionImpact impact,
        float? power, out float stagger, out float bound, out float strain, out float exposure,
        RunningCast running, CastAuthority owner, Vector3? point, Action<StatusReceipt> report = null)
    {
        stagger = bound = strain = exposure = 0f;
        if (impact.StrainSeconds > 0f)
        {
            var state = CombatStatusEffects.ApplyConfirmedStatus(target, StatusEffects.BodyStrain,
                impact.StrainSeconds, source, power ?? 0f);
            if (!state.IsNull) strain = state.GetComponent<Core.Components.AliveTimeLimit>().value;
        }

        if (impact.ExposureSeconds > 0f)
        {
            var state = CombatStatusEffects.ApplyConfirmedStatus(target, StatusEffects.BodyExposure,
                impact.ExposureSeconds, source, power ?? 0f);
            if (!state.IsNull) exposure = state.GetComponent<Core.Components.AliveTimeLimit>().value;
        }

        if (strain > 0f || exposure > 0f) target.updateStats();
        if (impact.StaggerSeconds > 0f)
        {
            var receipt = CombatStatusEffects.ApplyConfirmedResult(target, StatusEffects.Stagger,
                impact.StaggerSeconds, source, power ?? source?.GetExtend().GetPowerLevel() ?? 0f);
            stagger = receipt.Remaining;
            if (running != null && point.HasValue) PublishStatusResult(running, owner, receipt, point.Value);
            if (receipt.Changed) report?.Invoke(receipt);
        }

        if (impact.BindSeconds > 0f)
        {
            var receipt = CombatStatusEffects.ApplyConfirmedResult(target, StatusEffects.Bound,
                impact.BindSeconds, source, power ?? source?.GetExtend().GetPowerLevel() ?? 0f);
            bound = receipt.Remaining;
            if (running != null && point.HasValue) PublishStatusResult(running, owner, receipt, point.Value);
            if (receipt.Changed) report?.Invoke(receipt);
        }

        if (stagger == 0f && bound == 0f) return;
        target.updateStats();
    }

    /// <summary>先解除旧关系，再让实际停顿或束缚连续收势；强制交接只归还原控制。</summary>
    /// <param name="target">实际受击目标。</param><param name="seconds">实际受理的停顿或束缚，零为强制交接。</param>
    private static void InterruptContactBody(Actor target, float seconds = 0f)
    {
        InterruptBodyConnections(target);
        foreach (RunningCast running in casts)
            if (running.SourceId == target.id && running.BodyControlled)
            {
                if (seconds > 0f && running.Body.IsCurrent(target) && !target.under_forces &&
                    running.Movement?.OwnsPosition != false && RespondToBodyResult(running, BodyActionResult.Interrupted))
                {
                    running.BodyReactionUntil = Math.Max(running.BodyReactionUntil, LogicTime + seconds);
                    continue;
                }
                running.Cast.InterruptBody();
                ReleaseBody(running);
            }
    }

    /// <summary>真实接触后按共同时间位置施力，记录经过境界及抗击退后的速度变化。</summary>
    /// <param name="running">本次真实施放。</param>
    /// <param name="node">实际作用部位。</param>
    /// <param name="target">仍有效的接触人物。</param>
    /// <param name="impact">已经复制的接触作用。</param>
    /// <param name="result">身体攻击的实际格挡等结果。</param>
    /// <param name="applied">实际受力规则是否受理。</param>
    /// <param name="origin">传播时真实作用面的中心。</param>
    /// <param name="priorVelocity">接触前已有的真实运动，空值读取当前受力。</param>
    /// <param name="forceReceiver">受击前的承力姿态。</param>
    /// <param name="strength">实际传播强度，普通形体为一。</param>
    /// <param name="allowRouting">是否允许沿来力规则转交其他人物。</param>
    private static Vector3 ApplyContactForce(RunningCast running, int node, Actor target,
        CompiledConstructionImpact impact, ApplyAttackState result, out bool applied, Vector3? origin = null,
        Vector3? priorVelocity = null, ForceReceiver? forceReceiver = null, float strength = 1f, bool allowRouting = true,
        DamageObservation queued = null)
    {
        applied = false;
        if (impact.Force == 0f && !impact.Launch && !impact.Impulse.HasValue || result != ApplyAttackState.Hit ||
            !target.isAlive())
            return Vector3.zero;
        CastAuthority owner = running.Owner(node);
        Vector2 direction = Vector2.zero;
        if (impact.Force != 0f ||
            impact.Impulse.HasValue && (impact.Impulse.Value.x != 0f || impact.Impulse.Value.y != 0f))
        {
            StartingPose(target, out Vector3 position, out _);
            Vector3 center = impact.Origin == ConstructionForceOrigin.Shape
                ? origin ?? running.Cast.ContactOrigin(node)
                : owner.SourceFoot();
            direction = (Vector2)(position - center);
            if (direction.sqrMagnitude < .000001f) return Vector3.zero;
            direction.Normalize();
        }

        Vector3 before = ConstructedActorImpulse.Velocity(target);
        if (impact.Impulse.HasValue)
        {
            Vector3 change = ContactImpulse(direction, impact.Impulse.Value * strength);
            ForceReceiver receiver = forceReceiver ?? new ForceReceiver(target);
            return allowRouting && (impact.ForceRouting != null || receiver.Response != null)
                ? ApplyRoutedForce(running, node, receiver, impact, change, priorVelocity, out applied, queued)
                : DeliverForce(owner, target, change, impact.SlideSeconds, priorVelocity, out applied, out _, queued);
        }

        if (target.isImmovable()) return Vector3.zero;
        applied = target.GetExtend().TryGetForce(owner.IsLive ? owner.Actor : null, direction.x * impact.Force * strength,
            direction.y * impact.Force * strength, impact.SlideSeconds > 0f ? 0f : impact.Lift * strength,
            owner.Damage.AttackerPowerLevel);
        if (applied)
        {
            Cultiway.Content.Persistence.ActorPositionSaveService.Remember(target.GetExtend());
            ConstructedActorImpulse.BeginCombat(target, impact.SlideSeconds, simulation.terrain);
            ConstructedActorImpulse.ShowReaction(target, queued);
        }

        return applied ? ConstructedActorImpulse.Velocity(target) - before : Vector3.zero;
    }

    /// <summary>只含主线程采集值及结果绑定的一个真实人物。</summary>
    private readonly struct ActorMotion
    {
        /// <summary>真实人物及稳定编号。</summary>
        internal readonly Actor Actor;

        /// <summary>对象池重用时仍能核对原人物。</summary>
        internal readonly long Id;

        /// <summary>真实前后脚下位置。</summary>
        internal readonly Vector3 From, To;

        /// <summary>真实前后体高。</summary>
        internal readonly float FromHeight, Height;
        /// <summary>主线程采集一次，供并行包围范围和精确接触共同使用。</summary>
        internal readonly Vector3 Seat;
        internal readonly MovementTurns.Trail Turns;
        private readonly float reach;

        /// <summary>快速识别尺寸及身体资源改变，不在每次位置通知中读取帧资源。</summary>
        internal readonly float NativeScale;

        /// <summary>采集时的实际身体资源。</summary>
        internal readonly AnimationContainerUnit Appearance;

        /// <summary>本轮控制此身体的动作。</summary>
        internal readonly RunningCast Body;

        /// <summary>站立帧与比例同时有效才复用本批身高。无站立帧的人物按当前帧求值。</summary>
        /// <param name="value">需要核对的真实演员。</param>
        internal bool MatchesAppearance(Actor value) => ReferenceEquals(Actor, value) && Id == value.id &&
            NativeScale == value.actor_scale && Appearance?.has_idle == true && Appearance.idle.frames.Length > 0 &&
            ReferenceEquals(Appearance, value.animation_container) && Appearance.dict_frame_data.ContainsKey(Appearance.idle.frames[0].name);

        /// <summary>与同半径双端球的扫掠使用相同容差，省去两份完整法体形状。</summary>
        internal Bounds SweptBounds()
        {
            Vector3 padding = Vector3.one * (reach + .00002f);
            var result = new Bounds();
            result.SetMinMax(Vector3.Min(From, To) - padding, Vector3.Max(From, To) + padding);
            Turns?.Include(ref result, padding);
            return result;
        }

        /// <summary>保存采集结果。</summary>
        /// <param name="actor">实际人物。</param>
        /// <param name="id">稳定编号。</param>
        /// <param name="from">前态脚下。</param>
        /// <param name="to">后态脚下。</param>
        /// <param name="fromHeight">前态体高。</param>
        /// <param name="height">后态体高。</param>
        /// <param name="body">实际身体动作。</param>
        internal ActorMotion(Actor actor, long id, Vector3 from, Vector3 to, float fromHeight, float height,
            RunningCast body, MovementTurns.Trail turns = null)
        {
            Seat = RidingSystem.Offset(actor, height);
            reach = Seat.magnitude + Mathf.Max(height, fromHeight) * (1f + (body?.Cast.Plan.Body.MaximumTorsoOffset ?? 0f) +
                (body?.Cast.Plan.Body.Construction.FootworkTravel ?? 0f));
            Turns = turns;
            Actor = actor;
            Id = id;
            From = from;
            To = to;
            FromHeight = fromHeight;
            Height = height;
            Body = body;
            NativeScale = actor.actor_scale;
            Appearance = actor.animation_container;
        }
    }

    /// <summary>共同时间段内一个实际作用形状的数值前后态。</summary>
    private readonly struct ShapeMotion
    {
        /// <summary>结果确认时绑定的实际施放。</summary>
        internal readonly RunningCast Running;

        /// <summary>同一形状的前后姿态。</summary>
        internal readonly AbilityCapsule From, To;

        /// <summary>是否具有本段有效的前态；刚出现的形状只检查出现时点。</summary>
        internal readonly bool Continuous;

        /// <summary>实际扫掠范围。</summary>
        internal readonly Bounds Bounds;
        /// <summary>扫掠范围已经取得的完整路径速度上界；未测量时为空值。</summary>
        internal readonly float Speed;

        /// <summary>保存数值路径。</summary>
        /// <param name="running">本次施放。</param>
        /// <param name="from">前态。</param>
        /// <param name="to">后态。</param>
        /// <param name="continuous">两端是否均有效。</param>
        internal ShapeMotion(RunningCast running, AbilityCapsule from, AbilityCapsule to, bool continuous) :
            this(running, from, to, continuous, AbilityContactIndex.MeasureSweep(from, to, out float speed), speed) { }

        internal ShapeMotion(RunningCast running, AbilityCapsule from, AbilityCapsule to, bool continuous, Bounds bounds, float speed)
        {
            Running = running;
            From = from;
            To = to;
            Continuous = continuous;
            Bounds = bounds;
            Speed = speed;
        }

        /// <summary>按实际轴段位移及半径变化取得接触表面速度。</summary>
        /// <param name="point">接触位置。</param>
        /// <param name="outward">从表面向外的方向。</param>
        /// <param name="fraction">共同步内接触进度。</param>
        /// <param name="seconds">共同步长。</param>
        internal Vector3 SurfaceVelocity(Vector3 point, Vector3 outward, float fraction, float seconds)
        {
            if (!Continuous || seconds <= 0f) return Vector3.zero;
            var turn = new AbilitySweepTurn(From.SweepPose, To.SweepPose);
            if (To.Prism != null) return From.Prism.VelocityTo(To.Prism, turn, point, fraction) / seconds;
            if (To.IsBox)
            {
                Vector3 half = Vector3.Lerp(From.HalfExtents, To.HalfExtents, fraction),
                    offset = point - Vector3.Lerp(From.A, To.A, fraction);
                for (int i = 0; i < 3; i++)
                    offset[i] = half[i] > .000001f ? Mathf.Clamp(offset[i] / half[i], -1f, 1f) : 0;
                return (To.A - From.A + Vector3.Scale(To.HalfExtents - From.HalfExtents, offset)) / seconds;
            }

            Vector3 a = turn.Point(From.A, To.A, fraction), axis = turn.Point(From.B, To.B, fraction) - a;
            float along = axis.sqrMagnitude > 1e-10f
                ? Mathf.Clamp01(Vector3.Dot(point - a, axis) / axis.sqrMagnitude)
                : 0f;
            return (Vector3.Lerp(turn.Velocity(From.A, To.A, fraction), turn.Velocity(From.B, To.B, fraction), along) + outward * (To.Radius - From.Radius)) / seconds;
        }
    }

    /// <summary>候选共同接触；同一时点先拦截，再按稳定来源及部位确认人物受击。</summary>
    private readonly struct ContactChoice
    {
        /// <summary>双方身体关系序号，负一表示普通接触。</summary>
        internal readonly int BodyRelation;

        /// <summary>身体或持械对真实环境的首次接触，其他候选为空。</summary>
        internal readonly BodySurfaceHit? Environment;

        /// <summary>真实环境碰到的是手中器物，其他环境接触属于携带或离手身体。</summary>
        internal readonly bool HeldWeaponObstacle;

        /// <summary>离手后的实际身体，其他接触为空。</summary>
        internal readonly ConstructedActorImpulse.BodyFlight Flight;

        /// <summary>双方关系实际接触时的目标表面，普通命中为空。</summary>
        internal readonly BodySurfacePose BodySurface;

        /// <summary>实际三角面上的连接位置。</summary>
        internal readonly BodySurfaceAnchor BodyAnchor;

        /// <summary>实际结霜部位所用的原模型，没有结霜规则时为空。</summary>
        internal readonly BodySurfaceBinding FrostBinding;

        /// <summary>实际接触阶段的薄霜规则，跨越招式阶段边界时仍用这次接触的资料。</summary>
        internal readonly CompiledFrostCoating FrostRule;

        /// <summary>左侧实际作用形状。</summary>
        internal readonly ShapeMotion Left;

        /// <summary>人物接触的实际对象。</summary>
        internal readonly ActorMotion Actor;
        internal readonly Entity BellWard;

        /// <summary>原攻击实际碰到的建筑及稳定编号，其他接触为空。</summary>
        internal readonly Building Building;
        internal readonly long BuildingId;

        /// <summary>世界接触的实际地块，其他接触为空。</summary>
        internal readonly WorldTile Tile;

        /// <summary>实际世界操作序号。</summary>
        internal readonly int WorldEffect;

        /// <summary>形体交锋的右侧，人物接触为空。</summary>
        internal readonly ShapeMotion? Right;

        /// <summary>非零表示右侧是真实防御面，方向按接触姿态取样。</summary>
        internal readonly Vector3 BodyGuardFacing;
        /// <summary>格挡真正接住的攻击段，可能在当前预测边界之前。</summary>
        internal readonly int GuardAttackStage;

        /// <summary>明确水火反应优先于同一时点的人物受击。</summary>
        internal readonly bool Quenching;

        /// <summary>明确的点火或燃烧木体冷却，不替换普通交锋。</summary>
        internal readonly ThermalReaction Reaction;

        /// <summary>独立世界主体是本次热源，左侧活动主体接收热量或提供水。</summary>
        internal readonly bool WorldSource;

        /// <summary>独立世界水体编号；活动水体为零。</summary>
        internal readonly long WorldRecord;

        /// <summary>独立水体的实际格子或刚性形状。</summary>
        internal readonly AbilityCapsule WorldShape;

        /// <summary>共同步的首次进度。</summary>
        internal readonly float Fraction;

        /// <summary>共同预测的时长，用于实际表面速度。</summary>
        internal readonly float Seconds;

        /// <summary>实际表面接触点及方向。</summary>
        internal readonly Vector3 Point, Normal;

        /// <summary>双方射线到共同接触面的整体长度，非射线为负。</summary>
        internal readonly float LeftRayLength, RightRayLength;

        /// <summary>保存本次真实接触。</summary>
        /// <param name="left">左作用形状。</param>
        /// <param name="actor">实际人物。</param>
        /// <param name="right">右形状。</param>
        /// <param name="fraction">首次相交进度。</param>
        /// <param name="point">作用面位置。</param>
        /// <param name="normal">作用方向。</param>
        /// <param name="seconds">共同预测时长。</param>
        /// <param name="quenching">是否为优先确认的水火反应。</param>
        /// <param name="worldRecord">独立材料稳定编号，活动水体为零。</param>
        /// <param name="worldShape">独立水体的真实格子或形状。</param>
        /// <param name="reaction">已定义的有限材料反应。</param>
        /// <param name="worldSource">世界主体是否为热源。</param>
        /// <param name="tile">真实地块接触。</param><param name="worldEffect">本作用面的世界操作序号。</param>
        /// <param name="bodyRelation">双方关系序号，负一表示普通命中。</param>
        /// <param name="bodySurface">接触时共同目标表面，普通命中为空。</param>
        /// <param name="bodyAnchor">目标原三角面内的位置。</param>
        /// <param name="environment">身体或持械的实际环境接触。</param>
        /// <param name="heldWeaponObstacle">环境是否挡住手中的实际器物。</param>
        /// <param name="flight">真实离手身体。</param>
        /// <param name="actorShape">同一接触时点的真实人物作用体。</param>
        /// <param name="frostBinding">实际结霜模型。</param>
        /// <param name="frostRule">实际接触的薄霜规则。</param>
        /// <param name="building">本次真实建筑接触。</param>
        internal ContactChoice(ShapeMotion left, ActorMotion actor, ShapeMotion? right, float fraction, Vector3 point,
            Vector3 normal, float seconds, bool quenching = false, long worldRecord = 0,
            AbilityCapsule worldShape = default, ThermalReaction reaction = ThermalReaction.None,
            bool worldSource = false, WorldTile tile = null, int worldEffect = 0, int bodyRelation = -1,
            BodySurfacePose bodySurface = null, BodySurfaceAnchor bodyAnchor = default, BodySurfaceHit? environment = null, ConstructedActorImpulse.BodyFlight flight = null,
            AbilityCapsule actorShape = default, Vector3 bodyGuardFacing = default, BodySurfaceBinding frostBinding = null,
            CompiledFrostCoating frostRule = null, bool heldWeaponObstacle = false, Building building = null,
            Entity bellWard = default, int guardAttackStage = -1)
        {
            BellWard = bellWard;
            BodyGuardFacing = bodyGuardFacing;
            GuardAttackStage = guardAttackStage;
            BodyRelation = bodyRelation;
            Environment = environment;
            HeldWeaponObstacle = heldWeaponObstacle;
            Flight = flight;
            BodySurface = bodySurface;
            BodyAnchor = bodyAnchor;
            FrostBinding = frostBinding;
            FrostRule = frostRule;
            Building = building;
            BuildingId = building?.getID() ?? 0L;
            Tile = tile;
            WorldEffect = worldEffect;
            Quenching = quenching;
            Reaction = reaction;
            WorldSource = worldSource;
            WorldRecord = worldRecord;
            WorldShape = worldShape;
            if (right.HasValue && bodyGuardFacing == Vector3.zero && CompareShape(left, right.Value) > 0)
            {
                Left = right.Value;
                Right = left;
                Normal = -normal;
            }
            else
            {
                Left = left;
                Right = right;
                Normal = normal;
            }

            Actor = actor;
            Fraction = fraction;
            Point = point;
            Seconds = seconds;
            LeftRayLength = RightRayLength = -1f;
            if (environment.HasValue) return;
            bool leftRay = Left.Running.Cast.IsRay(Left.To.Node),
                rightRay = Right.HasValue && Right.Value.Running.Cast.IsRay(Right.Value.To.Node);
            if (!leftRay && !rightRay) return;
            AbilityCapsule leftShape = Slice(Left.From, Left.To, fraction);
            Vector3 actualPoint = Point, actualNormal = Normal;
            if (leftRay)
            {
                if (Right.HasValue)
                    LeftRayLength = RayContact(leftShape, Slice(Right.Value.From, Right.Value.To, fraction), ref actualPoint, ref actualNormal);
                else if (actor.Id != 0 || worldRecord > 0 || building != null)
                    LeftRayLength = RayContact(leftShape, actor.Id != 0 ? actorShape : worldShape, ref actualPoint, ref actualNormal);
                else LeftRayLength = AbilityPairSweep.RayLengthAt(leftShape, actualPoint, actualNormal);
                if (rightRay)
                    RightRayLength = AbilityPairSweep.RayLengthAt(Slice(Right.Value.From, Right.Value.To, fraction), actualPoint, -actualNormal);
            }
            else
            {
                actualNormal = -actualNormal;
                RightRayLength = RayContact(Slice(Right.Value.From, Right.Value.To, fraction), leftShape, ref actualPoint, ref actualNormal);
                actualNormal = -actualNormal;
            }
            Point = actualPoint; Normal = actualNormal;
        }

        /// <summary>共同时间及稳定来源排序，施放列表顺序不决定谁先造成伤害。</summary>
        /// <param name="a">左候选。</param>
        /// <param name="b">右候选。</param>
        internal static int Compare(in ContactChoice a, in ContactChoice b)
        {
            // 同一起点的预测允许有不同结束时间。相同步长直接比较比例，保留极短区间的精度。
            int order = a.Seconds == b.Seconds ? a.Fraction.CompareTo(b.Fraction) :
                ((double)a.Seconds * a.Fraction).CompareTo((double)b.Seconds * b.Fraction);
            if (order != 0) return order;
            order = b.Environment.HasValue.CompareTo(a.Environment.HasValue);
            if (order != 0) return order;
            order = (b.Flight != null).CompareTo(a.Flight != null);
            if (order != 0) return order;
            if (a.Flight != null) return a.Flight.Motion.ActorId.CompareTo(b.Flight.Motion.ActorId);
            int aThermal = a.Quenching || a.Reaction == ThermalReaction.CoolWood ? 3 :
                a.Reaction == ThermalReaction.Ignite ? 2 : 0;
            int bThermal = b.Quenching || b.Reaction == ThermalReaction.CoolWood ? 3 :
                b.Reaction == ThermalReaction.Ignite ? 2 : 0;
            order = bThermal.CompareTo(aThermal);
            if (order != 0) return order;
            order = b.Right.HasValue.CompareTo(a.Right.HasValue);
            if (order != 0) return order;
            order = a.BellWard.IsNull.CompareTo(b.BellWard.IsNull);
            if (order != 0) return order;
            if (!a.BellWard.IsNull && a.BellWard != b.BellWard) return a.BellWard.Id.CompareTo(b.BellWard.Id);
            order = CompareShape(a.Left, b.Left);
            if (order != 0) return order;
            order = a.BodyRelation.CompareTo(b.BodyRelation);
            if (order != 0) return order;
            if (a.WorldRecord > 0 || b.WorldRecord > 0)
            {
                order = a.WorldRecord.CompareTo(b.WorldRecord);
                return order != 0 ? order : a.WorldShape.Shape.CompareTo(b.WorldShape.Shape);
            }

            if (a.Tile != null || b.Tile != null)
            {
                order = (a.Tile != null).CompareTo(b.Tile != null);
                if (order != 0) return order;
                order = a.Tile.pos.y.CompareTo(b.Tile.pos.y);
                if (order != 0) return order;
                order = a.Tile.pos.x.CompareTo(b.Tile.pos.x);
                return order != 0 ? order : a.WorldEffect.CompareTo(b.WorldEffect);
            }

            if (a.Building != null || b.Building != null)
            {
                order = (b.Building != null).CompareTo(a.Building != null);
                return order != 0 ? order : a.BuildingId.CompareTo(b.BuildingId);
            }
            if (a.Right.HasValue) return CompareShape(a.Right.Value, b.Right.Value);
            int node = a.Left.To.Node;
            if (node >= 0 && a.Actor.Id != 0 && b.Actor.Id != 0 &&
                a.Left.Running.Cast.Plan.Nodes[node].PreferWoundedAllies)
            {
                long source = a.Left.Running.Owner(node).Id;
                order = (b.Actor.Id == source).CompareTo(a.Actor.Id == source);
                if (order != 0) return order;
                order = a.Actor.Actor.getHealthRatio().CompareTo(b.Actor.Actor.getHealthRatio());
                if (order != 0) return order;
                Vector2 center = Vector2.Lerp(a.Left.From.A, a.Left.To.A, a.Fraction);
                order = ((Vector2)a.Point - center).sqrMagnitude.CompareTo(((Vector2)b.Point - center).sqrMagnitude);
                if (order != 0) return order;
            }
            return a.Actor.Id.CompareTo(b.Actor.Id);
        }

        /// <summary>形体双方均使用来源、构造、施放和部位的稳定顺序，不受查询插入顺序影响。</summary>
        /// <param name="a">左形状。</param>
        /// <param name="b">右形状。</param>
        private static int CompareShape(in ShapeMotion a, in ShapeMotion b)
        {
            int order = a.Running.SourceId.CompareTo(b.Running.SourceId);
            if (order != 0) return order;
            order = StringComparer.Ordinal.Compare(a.Running.Cast.Plan.Id, b.Running.Cast.Plan.Id);
            if (order != 0) return order;
            order = a.Running.Id.CompareTo(b.Running.Id);
            if (order != 0) return order;
            order = a.To.Node.CompareTo(b.To.Node);
            return order != 0 ? order : a.To.Shape.CompareTo(b.To.Shape);
        }
    }
}
