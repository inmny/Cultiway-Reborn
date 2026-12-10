using Cultiway.Content.Combat;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Skills;
using Cultiway.Core.Components;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Spells;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using NeoModLoader.General;
using strings;
using UnityEngine;

namespace Cultiway.Content.Artifacts;

/// <summary>
/// 分光剑阵的统一执行会话。一个会话调度全部剑影，每道剑影由独立 SkillEntity 渲染并参与标准扫掠碰撞。
/// </summary>
internal static class ArtifactSwordArrayExecution
{
    internal const int MaxBladeCount = 96;

    private const int MaxLaunchesPerUpdate = 4;
    private const float InFlightRatio = 0.5f;
    private const float TraversalSpeed = 36f;
    private const float MinimumTraversalDuration = 0.28f;
    private const float MaximumTraversalDuration = 0.68f;
    private const float RingAngularSpeed = 18f;
    private const float RingFollowResponse = 11f;
    private const float NoTargetRetryInterval = 0.18f;

    /// <summary>剑影保留可辨认的器身，绘制与碰撞使用同一比例。</summary>
    internal const float BladeSizeRatio = 0.65f;

    internal static bool Initialize(
        Entity execution,
        Actor owner,
        Entity artifact,
        int bladeCount,
        float attackRange,
        float duration)
    {
        if (!ArtifactAppearanceRenderer.TryGetProjectionGeometry(artifact, out var geometry)) return false;
        int count = Mathf.Clamp(bladeCount, 8, MaxBladeCount);
        float resolvedDuration = Mathf.Max(3f, duration);
        float formationDuration = Mathf.Min(.78f, resolvedDuration * .12f);
        float now = (float)World.world.getCurWorldTime();
        float worldSize = ArtifactManifestationTools.ResolveActiveWorldSize(artifact, owner);
        float bladeSize = Mathf.Max(worldSize * BladeSizeRatio, Mathf.Min(3f, BattleSpellScale.Resolve(owner.GetExtend()) * .3f));
        Vector3 origin = ResolveArtifactPosition(artifact, owner);
        SkillContext bladeContext = execution.GetComponent<SkillContext>();
        ArtifactSwordArrayBladeState[] blades = new ArtifactSwordArrayBladeState[count];
        var pose = ArtifactAppearanceRenderer.Project(in geometry, origin, Vector2.down, 0f, bladeSize, 0f);
        var body = geometry.Contact(pose);
        Color tint = ArtifactAbilityVisuals.ResolveTheme(artifact, ArtifactAbilities.SplittingSwordArray.visual).primary;

        for (int i = 0; i < count; i++)
        {
            Entity bladeEntity = ArtifactSkillExecutions.SwordArrayBlade.NewEntity();
            bladeEntity.GetComponent<SkillContext>() = bladeContext;
            bladeEntity.GetComponent<Position>().value = origin;
            bladeEntity.GetComponent<ColliderSphere>().Radius = geometry.Radius * pose.Scale.y;
            bladeEntity.AddComponent(new ArtifactSpatialProjection { Pose = pose, Tint = tint });
            bladeEntity.AddComponent(body);
            if (!SkillExecutionLifecycle.TryBindSpawnedBody(execution, bladeEntity, "blade"))
            {
                ModClass.I.CommandBuffer.AddTag<TagRecycle>(bladeEntity.Id);
                return false;
            }
            blades[i] = new ArtifactSwordArrayBladeState
            {
                entity = bladeEntity,
                slot_index = i,
                phase = ArtifactSwordArrayBladePhase.Forming,
                position = origin,
                direction = Vector2.down,
                phase_origin = origin,
                phase_started_at = now,
                phase_duration = formationDuration,
            };
        }

        execution.GetComponent<ArtifactSwordArrayExecutionState>() = new ArtifactSwordArrayExecutionState
        {
            blades = blades,
            artifact = artifact,
            target_in_flight = Mathf.CeilToInt(count * InFlightRatio),
            started_at = now,
            duration = resolvedDuration,
            formation_duration = formationDuration,
            collapse_duration = Mathf.Min(.5f, resolvedDuration * .08f),
            cadence = new SpellReleaseCadence(now + formationDuration),
            attack_range = attackRange,
            ring_angle = 90f,
            angular_speed = RingAngularSpeed,
            geometry = geometry,
            slot_order = new int[count],
            blade_size = bladeSize,
        };
        execution.GetComponent<Position>().value = SpatialActorPose.Foot(owner);
        return true;
    }

    /// <summary>剑影只在本次生成它的根执行仍有效时存在及参与接触。</summary>
    internal static bool IsActiveBlade(Entity blade) => !blade.Tags.Has<TagRecycle>() &&
        blade.TryGetComponent(out SkillExecutionBodyLease lease) &&
        lease.execution.IsAvailable() && !lease.execution.GetComponent<SkillExecution>().end_requested;

    /// <summary>主动收阵即时停伤，保持原会话到剑影实际收束完毕。</summary>
    internal static bool TryRecall(Entity execution)
    {
        if (!execution.IsAvailable() || execution.GetComponent<SkillExecution>().end_requested) return false;
        ref var state = ref execution.GetComponent<ArtifactSwordArrayExecutionState>();
        if (state.recalled || state.collapsing) return false;
        float elapsed = (float)World.world.getCurWorldTime() - state.started_at;
        if (elapsed >= state.duration - state.collapse_duration) return false;
        state.recalled = true;
        state.duration = elapsed + state.collapse_duration;
        DisableBladeColliders(ref state);
        return true;
    }

    /// <summary>推进阵体及剑影，并说明本轮是否留下可接触的刃面。</summary>
    /// <param name="execution">原法宝已经受理的剑阵。</param>
    /// <param name="deltaTime">本轮消耗的世界秒数。</param>
    internal static bool Advance(Entity execution, float deltaTime)
    {
        if (ModClass.I.Game.IsPaused()) return false;
        ref SkillContext context = ref execution.GetComponent<SkillContext>();

        ref ArtifactSwordArrayExecutionState state = ref execution.GetComponent<ArtifactSwordArrayExecutionState>();
        if (execution.GetComponent<SkillExecution>().end_requested)
        {
            DisableBladeColliders(ref state);
            return false;
        }

        Actor owner = context.SourceObj?.a;
        if (owner == null || owner.isRekt() || owner.id != context.SourceId ||
            !state.artifact.IsAvailable() || !ArtifactEquipmentTools.IsArtifactEquipped(owner.GetExtend(), state.artifact))
        {
            DisableBladeColliders(ref state);
            SkillExecutionLifecycle.RequestEnd(execution);
            return false;
        }

        float now = (float)World.world.getCurWorldTime();
        float elapsed = now - state.started_at;
        execution.GetComponent<Position>().value = SpatialActorPose.Foot(owner);
        if (elapsed >= state.duration)
        {
            DisableBladeColliders(ref state);
            SkillExecutionLifecycle.RequestEnd(execution);
            return false;
        }

        float collapseStart = state.duration - state.collapse_duration;
        if (elapsed >= collapseStart)
        {
            float collapse = Mathf.Clamp01((elapsed - collapseStart) / state.collapse_duration);
            UpdateCollapse(owner, ref state, collapse);
            SyncBladeEntities(ref state, now, deltaTime, 1f - collapse);
            return false;
        }

        float actorScale = ResolveFormationScale(owner);
        float ringHeight = owner.position_height + SpatialActorPose.Height(owner) * .6f;
        if (elapsed >= state.formation_duration)
        {
            state.ring_angle = Mathf.Repeat(
                state.ring_angle + state.angular_speed * Mathf.Max(0f, deltaTime),
                360f);
        }

        for (int i = 0; i < state.blades.Length; i++)
        {
            ref ArtifactSwordArrayBladeState blade = ref state.blades[i];
            blade.swept_this_step = blade.phase == ArtifactSwordArrayBladePhase.Traversing;
            switch (blade.phase)
            {
                case ArtifactSwordArrayBladePhase.Forming:
                    UpdateForming(ref blade, ResolveRingPosition(owner.current_position, ringHeight, blade.slot_index,
                        state.blades.Length, state.blades.Length, actorScale, state.ring_angle), now, i);
                    break;
                case ArtifactSwordArrayBladePhase.Traversing:
                    UpdateTraversing(owner.current_position, ref state, i, ringHeight, now);
                    break;
                case ArtifactSwordArrayBladePhase.Returning:
                    UpdateReturning(owner.current_position, ref state, i, actorScale, ringHeight, now);
                    break;
            }
        }

        UpdateArrayedBlades(owner.current_position, ref state, actorScale, ringHeight, deltaTime, now);
        float launchStopAt = state.started_at + collapseStart - MaximumTraversalDuration;
        if (elapsed >= state.formation_duration && now < launchStopAt && state.cadence.Due(now))
            LaunchDueBlades(owner, ref state, actorScale, now);

        SyncBladeEntities(ref state, now, deltaTime, 1f);
        return true;
    }

    /// <summary>对与实际剑影相交的对象结算本次出阵接触。</summary>
    /// <param name="blade">实际相交的剑影实体。</param>
    /// <param name="hit">共同几何已确认的人物和实际触点。</param>
    internal static void ConfirmContact(Entity blade, in WorldObjectContact hit)
    {
        BaseSimObject target = hit.Target;
        if (blade.IsNull || !IsActiveBlade(blade) || !blade.GetComponent<ColliderConfig>().Enabled ||
            target == null || target.isRekt() || !target.isActor()) return;
        if (!blade.GetComponent<SkillHitMemory>().TargetIds.Add(ArtifactSpatialTargeting.GetTargetKey(target))) return;
        ref SkillContext context = ref blade.GetComponent<SkillContext>();
        if (context.SourceObj == null || !context.SourceObj.isActor() || context.SourceObj.isRekt()) return;

        Actor owner = context.SourceObj.a;
        if (owner.id != context.SourceId || !owner.canAttackTarget(target.a)) return;
        var bladeEdge = blade.GetComponent<ColliderSweptBody>().After(1f);
        Vector2 forward = bladeEdge.B - bladeEdge.A;
        SkillHitResolver.HitArtifact(
            ArtifactSkillExecutions.SwordArrayBlade,
            ref context,
            blade,
            target,
            ArtifactSpellFollow.ObserveBlade(blade.GetComponent<SkillExecutionBodyLease>().execution,
                forward.normalized, hit, ArtifactCombatDrawing.ArrayBlade(blade)), hit.Point);
    }

    private static void UpdateForming(
        ref ArtifactSwordArrayBladeState blade,
        Vector3 ringPosition,
        float now,
        int bladeIndex)
    {
        float stagger = bladeIndex % 8 * 0.012f;
        float progress = Mathf.Clamp01(
            (now - blade.phase_started_at - stagger) / Mathf.Max(0.01f, blade.phase_duration - stagger));
        float eased = 1f - Mathf.Pow(1f - progress, 3f);
        blade.position = Vector3.LerpUnclamped(blade.phase_origin, ringPosition, eased);
        if (progress < 1f) return;
        blade.phase = ArtifactSwordArrayBladePhase.Arrayed;
        blade.phase_started_at = now;
    }

    private static void UpdateArrayedBlades(Vector2 center, ref ArtifactSwordArrayExecutionState state,
        float actorScale, float ringHeight, float deltaTime, float now)
    {
        int[] slots = state.slot_order;
        int visible = 0;
        for (int i = 0; i < state.blades.Length; i++)
        {
            var blade = state.blades[i];
            slots[blade.slot_index] = i;
            if (blade.phase == ArtifactSwordArrayBladePhase.Arrayed) visible++;
        }

        float follow = 1f - Mathf.Exp(-RingFollowResponse * Mathf.Max(0f, deltaTime));
        int rank = 0;
        foreach (int index in slots)
        {
            ref var blade = ref state.blades[index];
            if (blade.phase != ArtifactSwordArrayBladePhase.Arrayed) continue;
            Vector3 destination = ResolveRingPosition(center, ringHeight, rank++, visible, state.blades.Length, actorScale, state.ring_angle);
            if (blade.phase_started_at < now) blade.position = Vector3.LerpUnclamped(blade.position, destination, follow);
        }
    }

    private static void LaunchDueBlades(Actor owner, ref ArtifactSwordArrayExecutionState state, float actorScale, float now)
    {
        int inFlight = state.blades.Length - CountArrayedBlades(ref state);
        if (inFlight >= state.target_in_flight)
        {
            state.cadence.Retry(now, ResolveLaunchInterval(ref state, state.cadence.Sequence));
            return;
        }

        using ListPool<Actor> targets = new();
        CollectTargets(owner, state.attack_range, targets);
        int candidateCount = Mathf.Min(12, targets.Count);
        if (candidateCount == 0)
        {
            state.cadence.Retry(now, NoTargetRetryInterval);
            return;
        }
        using ListPool<int> assigned = new();
        for (int i = 0; i < candidateCount; i++) assigned.Add(0);
        foreach (var blade in state.blades)
        {
            if (blade.phase != ArtifactSwordArrayBladePhase.Traversing) continue;
            for (int i = 0; i < candidateCount; i++)
                if (targets[i].id == blade.target_id) assigned[i]++;
        }

        Vector2 center = owner.current_position;
        float radius = ResolveRingRadius(actorScale, state.blades.Length);
        int launched = 0;
        while (state.cadence.Due(now) && inFlight < state.target_in_flight && launched < MaxLaunchesPerUpdate)
        {
            if (!TrySelectSortie(owner, ref state, targets, assigned, candidateCount, radius, now,
                    out int bladeIndex, out int targetIndex, out Vector2 direction))
            {
                state.cadence.Retry(now, NoTargetRetryInterval);
                return;
            }
            ref var blade = ref state.blades[bladeIndex];
            Actor target = targets[targetIndex];
            int sequence = state.cadence.Sequence;
            BeginTraversal(ref blade, direction, center, target, actorScale, state.blades.Length, now, state.artifact.Id,
                sequence, state.angular_speed);
            ArtifactCombatDrawing.BeginArrayBlade(blade.entity, owner.id, blade.position, direction, target.id);
            state.cadence.Commit(ResolveLaunchInterval(ref state, sequence));
            assigned[targetIndex]++;
            inFlight++;
            launched++;
        }
        if (inFlight >= state.target_in_flight && state.cadence.Due(now))
            state.cadence.Retry(now, ResolveLaunchInterval(ref state, state.cadence.Sequence));
    }

    /// <summary>优先选贯穿角合适、路径畅通的候阵剑，以在途分配和轮换避免扎堆。</summary>
    private static bool TrySelectSortie(Actor owner, ref ArtifactSwordArrayExecutionState state, ListPool<Actor> targets,
        ListPool<int> assigned, int count, float radius, float now, out int bladeIndex, out int targetIndex,
        out Vector2 direction)
    {
        using ListPool<int> rejected = new();
        Vector2 center = owner.current_position;
        int cursor = state.cadence.Sequence % state.blades.Length;
        for (int attempt = 0; attempt < 6; attempt++)
        {
            bladeIndex = targetIndex = -1;
            direction = default;
            float best = float.NegativeInfinity;
            for (int i = 0; i < count; i++)
            {
                Actor target = targets[i];
                if (!target.isAlive() || (target.current_position - center).sqrMagnitude > radius * radius) continue;
                for (int offset = 0; offset < state.blades.Length; offset++)
                {
                    int index = (cursor + offset) % state.blades.Length;
                    var blade = state.blades[index];
                    if (blade.phase != ArtifactSwordArrayBladePhase.Arrayed || blade.phase_started_at >= now ||
                        rejected.Contains(i * state.blades.Length + index)) continue;
                    Vector2 delta = target.current_position - (Vector2)blade.position;
                    if (delta.sqrMagnitude < .04f) continue;
                    Vector2 toward = delta.normalized;
                    float inward = Vector2.Dot(toward, (center - (Vector2)blade.position).normalized);
                    if (inward < .17f) continue;
                    float score = inward - assigned[i] * .53f - i * .018f - offset * .0016f;
                    if (score <= best) continue;
                    best = score;
                    bladeIndex = index;
                    targetIndex = i;
                    direction = toward;
                }
            }
            if (bladeIndex < 0) return false;
            ref var chosen = ref state.blades[bladeIndex];
            Actor victim = targets[targetIndex];
            Vector3 aim = SpatialActorPose.Foot(victim) + Vector3.forward * (SpatialActorPose.Height(victim) * .49f);
            if (!ConstructedAbilityService.HasBladeBarrier(owner, chosen.position, aim, state.blade_size * .10f)) return true;
            rejected.Add(targetIndex * state.blades.Length + bladeIndex);
        }
        bladeIndex = targetIndex = -1;
        direction = default;
        return false;
    }

    private static void BeginTraversal(
        ref ArtifactSwordArrayBladeState blade,
        Vector2 travelDirection,
        Vector2 ringCenter,
        Actor target,
        float actorScale,
        int bladeCount,
        float now,
        int variationSeed,
        int sequence,
        float angularSpeed)
    {
        float radius = ResolveRingRadius(actorScale, bladeCount);
        Vector2 destination = ResolveCircleExit(
            blade.position,
            ringCenter,
            travelDirection,
            radius);
        float speedVariation = Mathf.Lerp(
            0.84f,
            1.18f,
            Sample01(variationSeed, sequence, 37));
        float distance = Vector2.Distance(blade.position, destination);
        float contact = Vector2.Dot(target.current_position - (Vector2)blade.position, travelDirection) /
            Mathf.Max(.01f, distance);
        blade.contact_height = target.position_height + SpatialActorPose.Height(target) * .49f;
        blade.approach_fraction = Mathf.Clamp(contact, .04f, .18f);
        blade.departure_fraction = Mathf.Clamp(contact, .78f, .95f);

        blade.phase = ArtifactSwordArrayBladePhase.Traversing;
        blade.target_id = target.id;
        blade.phase_origin = blade.position;
        blade.phase_center = ringCenter;
        blade.phase_destination = destination;
        blade.travel_direction = travelDirection;
        blade.phase_started_at = now;
        Vector2 radial = (Vector2)blade.position - ringCenter;
        blade.departure_velocity = new Vector2(-radial.y, radial.x) * (angularSpeed * Mathf.Deg2Rad);
        blade.phase_duration = Mathf.Clamp(
            distance / (TraversalSpeed * actorScale * speedVariation),
            MinimumTraversalDuration,
            MaximumTraversalDuration);
        blade.entity.GetComponent<SkillHitMemory>().TargetIds.Clear();
    }

    private static void UpdateTraversing(
        Vector2 ringCenter,
        ref ArtifactSwordArrayExecutionState state,
        int bladeIndex,
        float ringHeight,
        float now)
    {
        ref ArtifactSwordArrayBladeState blade = ref state.blades[bladeIndex];
        Vector2 centerTranslation = ringCenter - blade.phase_center;
        Vector2 origin = (Vector2)blade.phase_origin + centerTranslation;
        Vector2 destination = blade.phase_destination + centerTranslation;
        float progress = Mathf.Clamp01(
            (now - blade.phase_started_at) / Mathf.Max(.01f, blade.phase_duration));
        Vector2 point = Vector2.LerpUnclamped(origin, destination, progress);
        float opening = Mathf.Min(.14f, blade.approach_fraction * .8f) * blade.phase_duration;
        Vector2 lineVelocity = (destination - origin) / blade.phase_duration;
        point = SpellFlight.Carry(point,
            blade.departure_velocity + lineVelocity * .48f - lineVelocity, progress * blade.phase_duration, opening);
        float height = progress < blade.approach_fraction
            ? Mathf.SmoothStep(blade.phase_origin.z, blade.contact_height, progress / blade.approach_fraction)
            : Mathf.SmoothStep(blade.contact_height, ringHeight,
                (progress - blade.departure_fraction) / (1f - blade.departure_fraction));
        blade.position = new Vector3(point.x, point.y, height);
        if (progress < 1f) return;

        Vector2 arrivalDirection = Normalize(blade.phase_destination - blade.phase_center, blade.travel_direction);
        int destinationSlot = ResolveSlotForDirection(arrivalDirection, state.blades.Length, state.ring_angle);
        ReinsertBlade(ref state, bladeIndex, destinationSlot);
        blade.phase = ArtifactSwordArrayBladePhase.Arrayed;
        blade.phase_started_at = now;
        ArtifactCombatDrawing.ArrayBladeReturned(blade.entity, blade.position);
    }

    /// <summary>单剑在真实挡点停伤，返到靠近挡点的一侧再重新加入编排。</summary>
    internal static void Block(Entity bladeEntity, in ConstructedAbilityService.BladeBarrier hit)
    {
        if (!IsActiveBlade(bladeEntity)) return;
        Entity execution = bladeEntity.GetComponent<SkillExecutionBodyLease>().execution;
        ref var state = ref execution.GetComponent<ArtifactSwordArrayExecutionState>();
        Actor owner = execution.GetComponent<SkillContext>().SourceObj?.a;
        if (owner == null || !owner.isAlive()) return;
        for (int i = 0; i < state.blades.Length; i++)
        {
            ref var blade = ref state.blades[i];
            if (blade.entity != bladeEntity) continue;
            Vector3 inward = hit.Inward.sqrMagnitude > .001f ? hit.Inward : (Vector3)blade.travel_direction;
            float now = (float)World.world.getCurWorldTime();
            var segment = bladeEntity.GetComponent<ColliderSweptBody>();
            Vector3 previous = (segment.Before(1f).A + segment.Before(1f).B) * .5f;
            Vector3 current = (segment.After(1f).A + segment.After(1f).B) * .5f;
            blade.position += Vector3.Lerp(previous, current, hit.Fraction) - current;
            blade.position -= inward * .08f;
            blade.phase = ArtifactSwordArrayBladePhase.Returning;
            blade.phase_origin = blade.position;
            blade.phase_started_at = now;
            blade.phase_duration = .32f;
            blade.phase_destination = owner.current_position;
            blade.swept_this_step = false;
            WriteBladePose(ref state, ref blade, 1f, false);
            ArtifactCombatDrawing.ArrayBladeBlocked(bladeEntity, hit.Point, blade.travel_direction, hit.Strength, inward);
            break;
        }
    }

    private static void UpdateReturning(Vector2 center, ref ArtifactSwordArrayExecutionState state, int bladeIndex,
        float actorScale, float height, float now)
    {
        ref var blade = ref state.blades[bladeIndex];
        Vector2 radial = Normalize((Vector2)blade.phase_origin - blade.phase_destination, -blade.travel_direction);
        // 归队第一段回到挡点一侧，再从这一侧接回当前阵圈。
        int slot = ResolveSlotForDirection(radial, state.blades.Length, state.ring_angle);
        Vector3 destination = ResolveRingPosition(center, height, slot, state.blades.Length, state.blades.Length, actorScale, state.ring_angle);
        float portion = Mathf.Clamp01((now - blade.phase_started_at) / blade.phase_duration);
        blade.position = Vector3.Lerp(blade.phase_origin, destination, Mathf.SmoothStep(0f, 1f, portion));
        blade.position.z += Mathf.Sin(portion * Mathf.PI) * .58f;
        if (portion < 1f) return;
        ReinsertBlade(ref state, bladeIndex, slot);
        blade.phase = ArtifactSwordArrayBladePhase.Arrayed;
        blade.phase_started_at = now;
        ArtifactCombatDrawing.ArrayBladeReturned(blade.entity, blade.position);
    }

    /// <summary>将横贯圆阵的剑影插入目标侧阵位，并让沿途阵位整体轮换。</summary>
    private static void ReinsertBlade(
        ref ArtifactSwordArrayExecutionState state,
        int bladeIndex,
        int destinationSlot)
    {
        int oldSlot = state.blades[bladeIndex].slot_index;
        if (destinationSlot > oldSlot)
        {
            for (int i = 0; i < state.blades.Length; i++)
            {
                if (i == bladeIndex) continue;
                ref ArtifactSwordArrayBladeState shifted = ref state.blades[i];
                if (shifted.slot_index > oldSlot && shifted.slot_index <= destinationSlot)
                {
                    shifted.slot_index--;
                }
            }
        }
        else if (destinationSlot < oldSlot)
        {
            for (int i = 0; i < state.blades.Length; i++)
            {
                if (i == bladeIndex) continue;
                ref ArtifactSwordArrayBladeState shifted = ref state.blades[i];
                if (shifted.slot_index >= destinationSlot && shifted.slot_index < oldSlot)
                {
                    shifted.slot_index++;
                }
            }
        }

        ref ArtifactSwordArrayBladeState blade = ref state.blades[bladeIndex];
        blade.slot_index = destinationSlot;
    }

    private static Vector3 ResolveArtifactPosition(Entity artifact, Actor owner) =>
        ArtifactAppearanceRenderer.TryGetSpatialPose(artifact, out var origin) ? origin.Position :
            SpatialActorPose.Foot(owner) + Vector3.forward * (SpatialActorPose.Height(owner) * .55f);

    private static void UpdateCollapse(Actor owner, ref ArtifactSwordArrayExecutionState state, float progress)
    {
        Vector3 destination = ResolveArtifactPosition(state.artifact, owner);
        float portion = Mathf.SmoothStep(0f, 1f, progress);
        for (int i = 0; i < state.blades.Length; i++)
        {
            ref var blade = ref state.blades[i];
            if (!state.collapsing) blade.phase_origin = blade.position;
            blade.position = Vector3.LerpUnclamped(blade.phase_origin, destination, portion);
        }
        state.collapsing = true;
    }

    private static void SyncBladeEntities(ref ArtifactSwordArrayExecutionState state, float now, float deltaTime, float visibility)
    {
        for (int i = 0; i < state.blades.Length; i++)
        {
            ref var blade = ref state.blades[i];
            Entity entity = blade.entity;
            ref Position position = ref entity.GetComponent<Position>();
            Vector3 change = blade.position - position.value;
            Vector2 direction = blade.phase == ArtifactSwordArrayBladePhase.Traversing
                ? Normalize(change, blade.travel_direction) : Vector2.down;
            if (state.collapsing) direction = Normalize(change, blade.direction);
            blade.direction = (Vector2)Vector3.RotateTowards(blade.direction, direction, 1120f * Mathf.Deg2Rad * deltaTime, 0f);
            float slope = Mathf.Atan2(change.z, Mathf.Max(.015f, ((Vector2)change).magnitude)) * Mathf.Rad2Deg;
            float pitch = blade.phase == ArtifactSwordArrayBladePhase.Arrayed && !state.collapsing
                ? -16f : Mathf.Clamp(slope, -52f, 52f);
            blade.pitch = Mathf.MoveTowards(blade.pitch, pitch, 480f * deltaTime);
            float opacity = blade.phase == ArtifactSwordArrayBladePhase.Forming && !state.collapsing
                ? Mathf.Clamp01((now - blade.phase_started_at) / Mathf.Max(.01f, blade.phase_duration)) : 1f;
            WriteBladePose(ref state, ref blade, visibility * opacity, !state.collapsing && blade.swept_this_step);
        }
    }

    private static void WriteBladePose(ref ArtifactSwordArrayExecutionState state, ref ArtifactSwordArrayBladeState blade,
        float opacity, bool active)
    {
        Entity entity = blade.entity;
        entity.GetComponent<Position>().value = blade.position;
        var pose = ArtifactAppearanceRenderer.Project(in state.geometry, blade.position, blade.direction,
            blade.pitch, state.blade_size, opacity);
        ref var projection = ref entity.GetComponent<ArtifactSpatialProjection>();
        projection.Pose = pose;
        projection.LeavesWake = active;
        var contact = state.geometry.Contact(pose);
        ref ColliderConfig collider = ref entity.GetComponent<ColliderConfig>();
        ref ColliderSweptBody swept = ref entity.GetComponent<ColliderSweptBody>();
        if (collider.Enabled && active) swept.Move(contact);
        else swept = contact;
        collider.Enabled = active;
    }

    private static void DisableBladeColliders(ref ArtifactSwordArrayExecutionState state)
    {
        for (int i = 0; i < state.blades.Length; i++)
        {
            state.blades[i].entity.GetComponent<ColliderConfig>().Enabled = false;
        }
    }

    private static void CollectTargets(Actor owner, float attackRange, ListPool<Actor> targets)
    {
        CombatTargeting.ForEachHostile(
            owner,
            owner.current_position,
            attackRange,
            targets.Add);
        targets.Sort((left, right) =>
        {
            float leftDistance = Toolbox.SquaredDistVec2Float(owner.current_position, left.current_position);
            float rightDistance = Toolbox.SquaredDistVec2Float(owner.current_position, right.current_position);
            int comparison = leftDistance.CompareTo(rightDistance);
            return comparison != 0 ? comparison : left.data.id.CompareTo(right.data.id);
        });
    }

    private static int CountArrayedBlades(ref ArtifactSwordArrayExecutionState state)
    {
        int count = 0;
        for (int i = 0; i < state.blades.Length; i++)
        {
            if (state.blades[i].phase == ArtifactSwordArrayBladePhase.Arrayed) count++;
        }

        return count;
    }

    private static Vector3 ResolveRingPosition(
        Vector2 center,
        float height,
        int rank,
        int visibleCount,
        int totalCount,
        float actorScale,
        float ringAngle)
    {
        float angle = (ringAngle + rank * 360f / Mathf.Max(1, visibleCount)) * Mathf.Deg2Rad;
        float radius = ResolveRingRadius(actorScale, totalCount);
        Vector2 point = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        return new Vector3(point.x, point.y, height);
    }

    private static int ResolveSlotForDirection(Vector2 direction, int bladeCount, float ringAngle)
    {
        float directionAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        float relativeAngle = Mathf.Repeat(directionAngle - ringAngle, 360f);
        int slot = Mathf.RoundToInt(relativeAngle / 360f * bladeCount);
        return PositiveModulo(slot, bladeCount);
    }

    private static float ResolveRingRadius(float actorScale, int bladeCount)
    {
        return actorScale * Mathf.Sqrt(bladeCount);
    }

    /// <summary>高阶御剑扩大真实阵位和剑影横贯路径，原版与三维读取同一位置。</summary>
    /// <param name="owner">实际御器者。</param>
    private static float ResolveFormationScale(Actor owner) => Mathf.Max(owner.stats[S.scale], .1f) * 10f *
                                                               Mathf.Sqrt(Combat.BattleSpellScale.Resolve(
                                                                   owner.GetExtend()));

    private static int PositiveModulo(int value, int divisor)
    {
        int result = value % divisor;
        return result < 0 ? result + divisor : result;
    }

    private static float ResolveLaunchInterval(ref ArtifactSwordArrayExecutionState state, int sequence)
    {
        float expectedTraversalDuration = 2f * Mathf.Sqrt(state.blades.Length) / TraversalSpeed;
        float baseInterval = expectedTraversalDuration / Mathf.Max(1, state.target_in_flight);
        float variation = Mathf.Lerp(
            0.62f,
            1.38f,
            Sample01(state.artifact.Id, sequence, 47));
        return Mathf.Max(0.006f, baseInterval * variation);
    }

    private static Vector2 ResolveCircleExit(
        Vector2 origin,
        Vector2 center,
        Vector2 direction,
        float radius)
    {
        Vector2 offset = origin - center;
        float projection = Vector2.Dot(offset, direction);
        float discriminant = projection * projection + radius * radius - offset.sqrMagnitude;
        if (discriminant <= 0f) return center + direction * radius;

        float distance = -projection + Mathf.Sqrt(discriminant);
        return distance > 0.01f
            ? origin + direction * distance
            : center + direction * radius;
    }

    private static float Sample01(int seed, int sequence, int salt)
    {
        unchecked
        {
            uint value = (uint)seed;
            value ^= (uint)sequence * 0x9E3779B9u;
            value ^= (uint)salt * 0x85EBCA6Bu;
            value ^= value >> 16;
            value *= 0x7FEB352Du;
            value ^= value >> 15;
            value *= 0x846CA68Bu;
            value ^= value >> 16;
            return (value & 0x00FFFFFFu) / 16777216f;
        }
    }

    private static Vector2 Normalize(Vector2 value, Vector2 fallback)
    {
        if (value.sqrMagnitude > 0.0001f) return value.normalized;
        return fallback.sqrMagnitude > 0.0001f ? fallback.normalized : Vector2.up;
    }
}
