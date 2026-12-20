using Cultiway.Content.Combat;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core.SubWorlds.Runtime;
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
    internal const int MaxBladeCount = SpellSwarm.MaxParts;

    private const int MaxLaunchesPerUpdate = 4;
    private const float InFlightRatio = 0.5f;
    internal const float TraversalSpeed = 36f;
    private const float MinimumTraversalDuration = 0.28f;
    private const float MaximumTraversalDuration = 0.68f;
    internal const float RingAngularSpeed = 18f;
    private const float RingFollowResponse = 11f;
    private const float NoTargetRetryInterval = 0.18f;

    /// <summary>剑影保留可辨认的器身，绘制与碰撞使用同一比例。</summary>
    internal const float BladeSizeRatio = 0.65f;

    /// <summary>选敌只读本次采集的实际脚点与命中高度。优先目标按各场地已有的威胁顺序排列。</summary>
    private readonly struct Candidate(long id, Vector2 foot, float height)
    {
        internal readonly long Id = id;
        internal readonly Vector2 Foot = foot;
        internal readonly float Height = height;
        internal Vector3 Aim => new(Foot.x, Foot.y, Height);
    }

    /// <summary>实物通过所属实体保存每一段。独立场地借用同一份阵列状态，轨迹留在本场。</summary>
    private readonly struct Space(Actor owner, SubWorldCombat scene, SubWorldCombat.Fighter source,
        ArtifactBladePassage[] passages, int seed)
    {
        internal readonly Actor Owner = owner;
        internal readonly int Seed = seed;
        internal readonly ArtifactBladePassage[] Passages = passages;
        internal Vector2 Center => Owner != null ? Owner.current_position : source.Foot;
        internal void Collect(float range, ListPool<Candidate> result)
        {
            if (Owner != null)
            {
                using ListPool<Actor> targets = new();
                CollectTargets(Owner, range, targets);
                foreach (var target in targets)
                {
                    if (!target.isAlive()) continue;
                    result.Add(new Candidate(target.id, target.current_position,
                        target.position_height + SpatialActorPose.Height(target) * .49f));
                    if (result.Count == 12) break;
                }
                return;
            }
            Vector2 center = Center;
            foreach (var fighter in scene.Fighters)
            {
                if (!fighter.Alive || fighter.Allied(source) || ((Vector2)fighter.Foot - center).sqrMagnitude > range * range) continue;
                result.Add(new Candidate(fighter.Id, fighter.Foot, fighter.Foot.z + fighter.Height * .49f));
            }
            result.Sort((a, b) =>
            {
                int order = (a.Foot - center).sqrMagnitude.CompareTo((b.Foot - center).sqrMagnitude);
                return order != 0 ? order : a.Id.CompareTo(b.Id);
            });
        }

        internal bool Blocked(Vector3 from, Vector3 to, float radius) => Owner != null
            ? ConstructedAbilityService.HasBladeBarrier(Owner, from, to, radius)
            : scene.FirstWall(new SpellFlightSegment(from, to), radius) <= 1 ||
              WorldSpellCast.FindSurface(scene, source, from, to, radius, 1, out _);
    }

    internal static bool Initialize(
        Entity execution,
        Actor owner,
        Entity artifact,
        SpellSwarm formation,
        float attackRange,
        float duration)
    {
        if (!ArtifactAppearanceRenderer.TryGetProjectionGeometry(artifact, out var geometry)) return false;
        int count = formation.Count;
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
            };
        }

        ref var state = ref execution.GetComponent<ArtifactSwordArrayExecutionState>();
        state = Begin(blades, now, duration, formation, attackRange, bladeSize);
        state.artifact = artifact;
        state.geometry = geometry;
        execution.GetComponent<Position>().value = SpatialActorPose.Foot(owner);
        return true;
    }

    internal static ArtifactSwordArrayExecutionState Begin(ArtifactSwordArrayBladeState[] blades, float now,
        float duration, SpellSwarm formation, float attackRange, float bladeSize)
    {
        int count = blades.Length;
        float resolvedDuration = Mathf.Max(3f, duration);
        float formationDuration = .15f + formation.Shift * .001f;
        return new ArtifactSwordArrayExecutionState
        {
            blades = blades,
            target_in_flight = Mathf.CeilToInt(count * InFlightRatio),
            started_at = now,
            duration = resolvedDuration,
            formation_duration = formationDuration,
            formation = formation,
            collapse_duration = Mathf.Min(.5f, resolvedDuration * .08f),
            cadence = new SpellReleaseCadence(now + formationDuration),
            attack_range = attackRange,
            ring_angle = 90f,
            angular_speed = RingAngularSpeed,
            slot_order = new int[count],
            blade_size = bladeSize,
        };
    }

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
    internal static bool Advance(Entity execution, float deltaTime, float now)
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

        float elapsed = now - state.started_at;
        if (elapsed < 0f) return false;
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
        Vector3 anchor = new(owner.current_position.x, owner.current_position.y, ringHeight);
        AdvanceFormation(new Space(owner, null, null, null, state.artifact.Id), ref state, anchor, actorScale, deltaTime, now);
        SyncBladeEntities(ref state, now, deltaTime, 1f);
        return true;
    }

    /// <summary>本地场只传入参演者与自己的轨迹存储，阵位、出剑和归阵全部走正式运动。</summary>
    internal static void AdvanceFormation(SubWorldCombat scene, SubWorldCombat.Fighter source,
        ref ArtifactSwordArrayExecutionState state, ArtifactBladePassage[] passages, float scale)
    {
        var anchor = source.Foot + Vector3.forward * (source.Height * .6f);
        AdvanceFormation(new Space(null, scene, source, passages, (int)source.Id), ref state, anchor,
            scale, scene.Clock.Profile.fixed_step, (float)scene.Time);
    }

    private static void AdvanceFormation(Space space, ref ArtifactSwordArrayExecutionState state, Vector3 anchor,
        float actorScale, float deltaTime, float now)
    {
        float elapsed = now - state.started_at;
        float collapseStart = state.duration - state.collapse_duration;
        if (elapsed >= state.formation_duration)
        {
            state.ring_angle = Mathf.Repeat(
                state.ring_angle + state.angular_speed * Mathf.Max(0f, deltaTime),
                360f);
        }

        for (int i = 0; i < state.blades.Length; i++)
        {
            ref ArtifactSwordArrayBladeState blade = ref state.blades[i];
            if (blade.phase == ArtifactSwordArrayBladePhase.Forming)
            {
                var formation = Ring(ref state, state.blades.Length, actorScale);
                blade.position = state.formation.Join(anchor, blade.phase_origin, blade.slot_index, elapsed,
                    ResolveRingRadius(actorScale, state.blades.Length), formation.Slot(anchor, blade.slot_index));
                if (elapsed < state.formation_duration) continue;
                blade.phase = ArtifactSwordArrayBladePhase.Arrayed;
                blade.phase_started_at = now;
            }
            else if (blade.phase is ArtifactSwordArrayBladePhase.Traversing or ArtifactSwordArrayBladePhase.Returning)
                UpdateSortie(space, ref state, i, anchor, actorScale, now);
        }

        UpdateArrayedBlades(anchor, ref state, actorScale, deltaTime, now);
        float launchStopAt = state.started_at + collapseStart - MaximumTraversalDuration;
        if (elapsed >= state.formation_duration && now < launchStopAt && state.cadence.Due(now))
            LaunchDueBlades(space, ref state, actorScale, now);

    }

    private static void UpdateSortie(Space space, ref ArtifactSwordArrayExecutionState state, int index, Vector3 anchor,
        float actorScale, float now)
    {
        ref var blade = ref state.blades[index];
        ref var passage = ref (space.Passages == null
            ? ref blade.entity.GetComponent<ArtifactBladePassage>() : ref space.Passages[index]);
        int slot = ResolveSlotForDirection(ArtifactSpatialAttackExecution.PassageArrival(passage), state.blades.Length,
            state.ring_angle);
        if (passage.EndOfSweep)
        {
            ReinsertBlade(ref state, index, slot);
            blade.phase = ArtifactSwordArrayBladePhase.Arrayed;
            blade.phase_started_at = now;
            if (space.Passages == null)
            {
                ArtifactCombatDrawing.ArrayBladeReturned(blade.entity, blade.position);
                blade.entity.RemoveComponent<ArtifactBladePassage>();
            }
            else passage = default;
            return;
        }

        if (passage.Returning)
        {
            blade.phase = ArtifactSwordArrayBladePhase.Returning;
            anchor = Ring(ref state, state.blades.Length, actorScale).Slot(anchor, slot);
        }
        blade.position = ArtifactSpatialAttackExecution.AdvancePassage(ref passage, anchor, now);
    }

    private static void UpdateArrayedBlades(Vector3 anchor, ref ArtifactSwordArrayExecutionState state,
        float actorScale, float deltaTime, float now)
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
        var formation = Ring(ref state, visible, actorScale);
        int rank = 0;
        foreach (int index in slots)
        {
            ref var blade = ref state.blades[index];
            if (blade.phase != ArtifactSwordArrayBladePhase.Arrayed) continue;
            Vector3 destination = formation.Slot(anchor, rank++);
            if (blade.phase_started_at < now) blade.position = Vector3.LerpUnclamped(blade.position, destination, follow);
        }
    }

    private static void LaunchDueBlades(Space space, ref ArtifactSwordArrayExecutionState state, float actorScale, float now)
    {
        int inFlight = state.blades.Length - CountArrayedBlades(ref state);
        if (inFlight >= state.target_in_flight)
        {
            state.cadence.Retry(now, ResolveLaunchInterval(space.Seed, ref state, state.cadence.Sequence));
            return;
        }

        using ListPool<Candidate> targets = new();
        space.Collect(state.attack_range, targets);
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
                if (targets[i].Id == blade.target_id) assigned[i]++;
        }

        Vector2 center = space.Center;
        float radius = ResolveRingRadius(actorScale, state.blades.Length);
        int launched = 0;
        while (state.cadence.Due(now) && inFlight < state.target_in_flight && launched < MaxLaunchesPerUpdate)
        {
            if (!TrySelectSortie(space, ref state, targets, assigned, candidateCount, radius, now,
                    out int bladeIndex, out int targetIndex, out Vector2 direction))
            {
                state.cadence.Retry(now, NoTargetRetryInterval);
                return;
            }
            ref var blade = ref state.blades[bladeIndex];
            var target = targets[targetIndex];
            int sequence = state.cadence.Sequence;
            float speed = TraversalSpeed * actorScale * Mathf.Lerp(.84f, 1.18f, Sample01(space.Seed, sequence, 37));
            Vector2 destination = ResolveCircleExit(blade.position, center, direction, radius);
            Vector2 radial = (Vector2)blade.position - center;
            Vector2 departureVelocity = new Vector2(-radial.y, radial.x) * (state.angular_speed * Mathf.Deg2Rad);
            float duration = Mathf.Clamp(Vector2.Distance(blade.position, destination) / speed,
                MinimumTraversalDuration, MaximumTraversalDuration);
            blade.phase = ArtifactSwordArrayBladePhase.Traversing;
            blade.target_id = target.Id;
            var path = ArtifactSpatialAttackExecution.Passage(new SpellFlightSegment(blade.position, destination),
                center, direction, departureVelocity, target.Foot, target.Height, now, duration);
            if (space.Passages == null) ArtifactSpatialAttackExecution.ReleasePassage(blade.entity, path, space.Owner.id, target.Id);
            else space.Passages[bladeIndex] = path;
            state.cadence.Commit(ResolveLaunchInterval(space.Seed, ref state, sequence));
            assigned[targetIndex]++;
            inFlight++;
            launched++;
        }
        if (inFlight >= state.target_in_flight && state.cadence.Due(now))
            state.cadence.Retry(now, ResolveLaunchInterval(space.Seed, ref state, state.cadence.Sequence));
    }

    /// <summary>优先选贯穿角合适、路径畅通的候阵剑，以在途分配和轮换避免扎堆。</summary>
    private static bool TrySelectSortie(Space space, ref ArtifactSwordArrayExecutionState state, ListPool<Candidate> targets,
        ListPool<int> assigned, int count, float radius, float now, out int bladeIndex, out int targetIndex,
        out Vector2 direction)
    {
        using ListPool<int> rejected = new();
        Vector2 center = space.Center;
        int cursor = state.cadence.Sequence % state.blades.Length;
        for (int attempt = 0; attempt < 6; attempt++)
        {
            bladeIndex = targetIndex = -1;
            direction = default;
            float best = float.NegativeInfinity;
            for (int i = 0; i < count; i++)
            {
                var target = targets[i];
                if ((target.Foot - center).sqrMagnitude > radius * radius) continue;
                for (int offset = 0; offset < state.blades.Length; offset++)
                {
                    int index = (cursor + offset) % state.blades.Length;
                    var blade = state.blades[index];
                    if (blade.phase != ArtifactSwordArrayBladePhase.Arrayed || blade.phase_started_at >= now ||
                        rejected.Contains(i * state.blades.Length + index)) continue;
                    Vector2 delta = target.Foot - (Vector2)blade.position;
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
            if (!space.Blocked(chosen.position, targets[targetIndex].Aim, state.blade_size * .10f)) return true;
            rejected.Add(targetIndex * state.blades.Length + bladeIndex);
        }
        bladeIndex = targetIndex = -1;
        direction = default;
        return false;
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
            if (!state.collapsing) blade.phase_origin = blade.entity.GetComponent<Position>().value;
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
            bool active = !state.collapsing && blade.phase == ArtifactSwordArrayBladePhase.Traversing &&
                entity.TryGetComponent(out ArtifactBladePassage passage) && !passage.Returning && passage.Started < now;
            float opacity = blade.phase == ArtifactSwordArrayBladePhase.Forming && !state.collapsing
                ? Mathf.Clamp01((now - state.started_at) / Mathf.Max(.01f, state.formation_duration)) : 1f;
            ArtifactSpatialAttackExecution.WritePassagePose(entity, state.geometry, blade.position, state.blade_size,
                visibility * opacity, deltaTime, active, state.collapsing, blade.phase == ArtifactSwordArrayBladePhase.Arrayed,
                ref blade.direction, ref blade.pitch);
        }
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
        Actor opening = Core.Combat.Tactical.CombatWorldService.Opportunity(owner);
        targets.Sort((left, right) =>
        {
            if (left != right && (left == opening || right == opening)) return left == opening ? -1 : 1;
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

    private static SpellRingFormation Ring(ref ArtifactSwordArrayExecutionState state, int visible, float actorScale) =>
        new(Mathf.Max(1, visible), ResolveRingRadius(actorScale, state.blades.Length), state.ring_angle * Mathf.Deg2Rad, 0f);

    private static int ResolveSlotForDirection(Vector2 direction, int bladeCount, float ringAngle)
    {
        float directionAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        float relativeAngle = Mathf.Repeat(directionAngle - ringAngle, 360f);
        int slot = Mathf.RoundToInt(relativeAngle / 360f * bladeCount);
        return PositiveModulo(slot, bladeCount);
    }

    internal static float ResolveRingRadius(float actorScale, int bladeCount)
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

    private static float ResolveLaunchInterval(int seed, ref ArtifactSwordArrayExecutionState state, int sequence)
    {
        float expectedTraversalDuration = 2f * Mathf.Sqrt(state.blades.Length) / TraversalSpeed;
        float baseInterval = expectedTraversalDuration / Mathf.Max(1, state.target_in_flight);
        float variation = Mathf.Lerp(
            0.62f,
            1.38f,
            Sample01(seed, sequence, 47));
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

}
