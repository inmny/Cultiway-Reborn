using Cultiway.Content.Combat;
using Cultiway.Content.Components;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using strings;
using UnityEngine;

namespace Cultiway.Content.Artifacts;

/// <summary>
/// 借用法宝真实本体发动空间攻击的共用飞行。确认后由法宝飞行系统写入被借用的原件。
/// </summary>
internal static partial class ArtifactSpatialAttackExecution
{
    /// <summary>执行层统一调校倍率，使已经生成的法器无需重组能力参数也能获得新的运动手感。</summary>
    internal const float BaseSpeedMultiplier = 1.4f;
    internal const float TurnRateMultiplier = 2.5f;
    internal const float LaunchSpeedRatio = 0.7f;

    private const float ReacquireInterval = 0.12f;
    private const float PursuitMinSpeedRatio = LaunchSpeedRatio;
    private const float PursuitMaxSpeedRatio = 2.5f;
    private const float CruiseSpeedRatio = 1.05f;
    private const float ReturnSpeedRatio = 1.5f;
    private const float AfterimageSpeedPerLayer = 11f;
    private static readonly ArtifactSpatialTargeting Targeting = new();

    /// <summary>沿用原追踪与收势规则，保留本轮飞行前态，供实际扫掠及屏障确认。</summary>
    /// <param name="execution">实际原件飞行会话。</param>
    /// <param name="deltaTime">本轮消耗的世界秒数。</param>
    /// <param name="body">仍由本次会话控制的原件。</param>
    internal static bool Advance(Entity execution, float deltaTime, float worldTime, out Entity body)
    {
        body = default;
        if (execution.IsNull || execution.GetComponent<SkillExecution>().end_requested ||
            ModClass.I.Game.IsPaused()) return false;
        ref SkillContext context = ref execution.GetComponent<SkillContext>();
        if (!TryResolveOwnerAndBody(ref context, execution, out Actor owner, out body))
        {
            SkillExecutionLifecycle.RequestEnd(execution);
            return false;
        }

        ref Position position = ref execution.GetComponent<Position>();
        ref Rotation rotation = ref execution.GetComponent<Rotation>();
        execution.GetComponent<PrevPosition>() = new PrevPosition { Value = position.v2, Height = position.z };
        ref ArtifactSpatialAttackMotion motion = ref execution.GetComponent<ArtifactSpatialAttackMotion>();

        if (worldTime < motion.started_at) return false;
        deltaTime = Mathf.Min(deltaTime, worldTime - motion.started_at);
        bool projected = motion.ring_slot != 0;
        ref ArtifactManifestation manifestation = ref body.GetComponent<ArtifactManifestation>();
        if (!projected)
        {
            manifestation.visible = owner.is_visible;
            if (motion.spatial_model && motion.phase != ArtifactSpatialAttackPhase.Returning)
                ExpandBlade(body, owner, ref motion, deltaTime);
        }

        if (motion.phase != ArtifactSpatialAttackPhase.Returning && !IsOperating(owner, body, motion.mode))
        {
            BeginReturning(ref context, ref motion, execution);
        }

        if (motion.mode == ArtifactSpatialAttackMode.StrikeAndReturn &&
            motion.phase == ArtifactSpatialAttackPhase.Pursuing &&
            worldTime >= motion.return_at)
        {
            BeginReturning(ref context, ref motion, execution);
        }

        // 离手当拍停在真实出手点，下一次更新才扫出第一段有效刃路。
        if (motion.release_pending && motion.phase == ArtifactSpatialAttackPhase.Pursuing)
        {
            motion.release_pending = false;
            execution.GetComponent<ColliderConfig>().Enabled = true;
        }
        switch (motion.phase)
        {
            case ArtifactSpatialAttackPhase.Opening:
                UpdateOpening(ref context, owner, execution, ref motion, ref position, ref rotation, deltaTime, worldTime);
                break;
            case ArtifactSpatialAttackPhase.Pursuing:
                UpdatePursuing(
                    ref context,
                    owner,
                    execution,
                    ref motion,
                    ref position,
                    ref rotation,
                    deltaTime,
                    worldTime);
                break;
            case ArtifactSpatialAttackPhase.Piercing:
                UpdatePiercing(
                    ref context,
                    owner,
                    execution,
                    ref motion,
                    ref position,
                    ref rotation,
                    deltaTime,
                    worldTime);
                break;
            case ArtifactSpatialAttackPhase.Cruising:
                UpdateCruising(ref context, owner, ref motion, ref position, ref rotation, deltaTime, worldTime);
                break;
            case ArtifactSpatialAttackPhase.Returning:
                if (projected)
                    ReturnProjection(owner, execution, ref motion, ref position, deltaTime);
                else if (motion.spatial_model)
                    ReturnToFollower(owner, body, execution, ref motion, ref position, ref rotation, deltaTime);
                else
                    UpdateReturning(owner, execution, ref motion, ref position, ref rotation, deltaTime);
                break;
        }

        if (execution.GetComponent<SkillExecution>().end_requested) return false;
        if (projected) UpdateProjection(execution, in motion, position.value, rotation);
        else if (motion.spatial_model) UpdateBlade(execution, body, in motion, position.value, rotation);
        else UpdateAfterimage(execution, motion.current_speed);
        if (motion.phase == ArtifactSpatialAttackPhase.Opening && motion.opening_ring != null && motion.spatial_model &&
            motion.opening_age >= SpellRingFormation.FormSeconds && execution.TryGetComponent(out ColliderSweptBody edge))
        {
            motion.opening_guard ??= new PreparedProjectileGuard(owner, context.ResolveAttackKingdom() ?? owner.kingdom, 48f,
                (point, travel, force) => ArtifactCombatDrawing.Flying(execution)?.Block(point,
                    ((Vector2)travel).normalized, force, travel.normalized, SpellEventKind.Intercepted));
            motion.opening_guard.Place(edge.After(1f));
        }
        if (motion.release_pending)
            ArtifactCombatDrawing.ReleaseBlade(execution, motion.direction);
        return true;
    }

    /// <summary>追踪、穿阵和回手均从共同扫掠取实际接触，只有出击规则决定命中后如何继续。</summary>
    internal static void ConfirmContact(Entity execution, in WorldObjectContact hit)
    {
        if (!execution.GetComponent<ColliderConfig>().Enabled) return;
        BaseSimObject target = hit.Target;
        if (target == null || target.isRekt()) return;
        ref SkillContext context = ref execution.GetComponent<SkillContext>();
        Actor owner = context.SourceObj?.a;
        if (owner == null || owner.isRekt() || owner.id != context.SourceId) return;
        long key = SkillHitMemory.Key(target);

        if (execution.TryGetComponent(out ArtifactBladePassage passage))
        {
            if (passage.Returning || !target.isActor() || !owner.canAttackTarget(target.a) ||
                !execution.GetComponent<SkillHitMemory>().TargetIds.Add(key)) return;
            var root = execution.GetComponent<SkillExecutionBodyLease>().execution;
            if (root.IsNull || root.GetComponent<SkillExecution>().end_requested) return;
            SettleContact(execution, root, ref context, hit, passage.Direction);
            return;
        }

        if (!TryResolveOwnerAndBody(ref context, execution, out _, out _)) return;
        ref ArtifactSpatialAttackMotion motion = ref execution.GetComponent<ArtifactSpatialAttackMotion>();
        if (!ArtifactSpatialTargeting.IsValidTarget(owner, target, motion.control_range, context.ResolveAttackKingdom()) ||
            !motion.hit_target_keys.Add(key)) return;

        bool completesStrike = motion.mode == ArtifactSpatialAttackMode.ContinuousHunt ||
                               context.TargetObj != null && SkillHitMemory.Key(context.TargetObj) == key;
        SettleContact(execution, motion.opening_ring?.Root ?? execution, ref context, hit, motion.direction);
        if (motion.impact_force > 0f && target.isActor())
            CombatForceEffects.ApplyRadialForce(owner, target.a, owner.current_position, motion.impact_force, pull: false);
        if (!completesStrike) return;

        motion.last_target_key = key;
        motion.has_last_target = true;
        motion.repeat_ready_at = (float)World.world.getCurWorldTime() + motion.repeat_cooldown;
        motion.pierce_remaining = Mathf.Max(motion.pierce_remaining, motion.pierce_distance + target.stats[S.size]);
        motion.phase = ArtifactSpatialAttackPhase.Piercing;
    }

    private static void SettleContact(Entity flight, Entity root, ref SkillContext context,
        in WorldObjectContact hit, Vector2 direction)
    {
        var drawing = ArtifactCombatDrawing.Flying(flight);
        SkillHitResolver.HitArtifact(flight.GetComponent<SkillEntity>().Asset, ref context, flight, hit.Target,
            ArtifactSpellFollow.ObserveBlade(root, direction, hit, drawing), hit.Point,
            contactOwnsFeedback: drawing != null);
    }

    /// <summary>沿共同扫掠停回真实挡点所在姿态；投射载体各自决定回手还是归阵。</summary>
    internal static void Block(Entity flight, in ConstructedAbilityService.BladeBarrier hit)
    {
        if (!flight.GetComponent<ColliderConfig>().Enabled) return;
        bool passage = flight.TryGetComponent(out ArtifactBladePassage path);
        Vector2 direction = passage ? path.Direction : flight.GetComponent<ArtifactSpatialAttackMotion>().direction;
        Vector3 inward = hit.Inward.sqrMagnitude > .001f ? hit.Inward : (Vector3)direction;
        Vector3 offset = -inward * .08f;
        bool modeled = flight.HasComponent<ColliderSweptBody>();
        var stopped = modeled ? flight.GetComponent<ColliderSweptBody>().StopAt(hit.Fraction, offset) : default;
        Vector3 stop = modeled ? stopped.Position : hit.Point + offset;
        if (flight.TryGetComponent(out ArtifactSpatialProjection projection))
        {
            // 尾迹与停在挡点的器身共用这一次位置修正。
            projection.Pose = modeled ? stopped : projection.Pose.At(stop);
            projection.LeavesWake = false;
            flight.GetComponent<ArtifactSpatialProjection>() = projection;
        }
        flight.GetComponent<Position>().value = stop;
        ArtifactCombatDrawing.Flying(flight)?.Block(hit.Point, direction, hit.Strength, inward, hit.Kind);
        if (passage)
            ReturnPassage(flight, stop, flight.GetComponent<SkillContext>().SourceObj.current_position, direction);
        else
        {
            if (SkillExecutionLifecycle.TryGetPrimaryBody(flight, out Entity item) && !flight.HasComponent<ArtifactSpatialProjection>())
                item.GetComponent<Position>().value = stop;
            if (!TryRecall(flight)) SkillExecutionLifecycle.RequestEnd(flight);
        }
        // 屏障自己确认防守归属与消耗，被挡的攻击不会提交挡实接续。
        hit.Confirm();
    }

    internal static Vector3 OpeningAnchor(Actor owner) => SpatialActorPose.Foot(owner) +
        Vector3.forward * Mathf.Clamp(SpatialActorPose.Height(owner) * .82f, .65f, 1.65f);

    private static void UpdateOpening(ref SkillContext context, Actor owner, Entity execution,
        ref ArtifactSpatialAttackMotion motion, ref Position position, ref Rotation rotation, float deltaTime, double now)
    {
        if (owner.isInMagnet() || Core.Combat.CombatControl.BlocksCast(owner))
        {
            BeginReturning(ref context, ref motion, execution);
            Core.Combat.CombatControl.Trace(owner, null, "OpeningRecalled", motion.opening_age);
            return;
        }
        Vector3 anchor = OpeningAnchor(owner);
        if (motion.opening_ring is { } ring)
        {
            motion.opening_age = ring.Age(now);
            SpellLaunchPose pose = ring.Sample(anchor, motion.start_offset, motion.opening_age, motion.ring_slot);
            position.value = pose.Position;
            Kingdom kingdom = context.ResolveAttackKingdom();
            bool canRelease = ring.Due(motion.ring_slot, now);
            bool valid = ArtifactSpatialTargeting.IsValidTarget(owner, context.TargetObj, motion.control_range, kingdom);
            if (!valid && canRelease)
            {
                context.TargetObj = ring.Retarget(owner, position.v2, kingdom, in motion, now);
                valid = context.TargetObj != null;
                if (valid) context.TargetPos = context.TargetObj.GetSimPos();
            }
            motion.direction = valid
                ? ArtifactSpatialMotionTools.DirectionTo(position.v2, context.TargetObj.current_position, motion.opening_forward)
                : pose.Facing(motion.opening_forward);
            context.TargetDir = motion.direction;
            rotation.z = Mathf.Atan2(motion.direction.y, motion.direction.x) * Mathf.Rad2Deg - 90f;
            rotation.x = -8f;
            if (!canRelease) return;
            if (!valid || ConstructedAbilityService.HasBladeBarrier(owner, anchor, position.value,
                execution.GetComponent<ColliderSphere>().Radius))
            {
                BeginReturning(ref context, ref motion, execution);
                return;
            }
            if (motion.opening_guard is { } guard)
            {
                context.Strength *= guard.Remaining;
                guard.Dispose();
                motion.opening_guard = null;
            }
            motion.return_at = (float)now + 1.4f;
            motion.phase = ArtifactSpatialAttackPhase.Pursuing;
            motion.release_pending = true;
            return;
        }
        if (!ArtifactSpatialTargeting.IsValidTarget(owner, context.TargetObj, motion.control_range,
                context.ResolveAttackKingdom()))
        {
            BeginReturning(ref context, ref motion, execution);
            return;
        }
        motion.opening_age += deltaTime;
        SpellLaunchPose opening = motion.opening.Sample(anchor, anchor + motion.start_offset, motion.opening_forward,
            motion.opening_age, motion.orbit_sign);
        position.value = opening.Position;
        motion.direction = opening.Facing(motion.opening_forward);
        context.TargetDir = motion.direction;
        rotation.z = Mathf.Atan2(motion.direction.y, motion.direction.x) * Mathf.Rad2Deg - 90f;
        rotation.x = Mathf.Atan2(opening.Velocity.z, Mathf.Max(.01f, ((Vector2)opening.Velocity).magnitude)) * Mathf.Rad2Deg;
        if (motion.opening_age < motion.opening.Seconds) return;
        motion.current_speed = ((Vector2)opening.Velocity).magnitude;
        motion.phase = ArtifactSpatialAttackPhase.Pursuing;
        motion.release_pending = true;
    }

    private static void UpdatePursuing(
        ref SkillContext context,
        Actor owner,
        Entity execution,
        ref ArtifactSpatialAttackMotion motion,
        ref Position position,
        ref Rotation rotation,
        float deltaTime,
        float worldTime)
    {
        BaseSimObject target = context.TargetObj;
        if (!ArtifactSpatialTargeting.IsValidTarget(
                owner, target, motion.control_range, context.ResolveAttackKingdom()))
        {
            if (motion.mode == ArtifactSpatialAttackMode.StrikeAndReturn)
            {
                BeginReturning(ref context, ref motion, execution);
                return;
            }
            if (!TryAcquireTarget(ref context, owner, ref motion, position.v2, worldTime))
            {
                motion.phase = ArtifactSpatialAttackPhase.Cruising;
                motion.reacquire_in = ReacquireInterval;
                UpdateCruising(ref context, owner, ref motion, ref position, ref rotation, deltaTime, worldTime);
                return;
            }
            target = context.TargetObj;
        }

        context.TargetPos = target.GetSimPos();
        context.TargetDir = Pursue(ref motion, ref position, ref rotation, target.current_position,
            motion.spatial_model ? TargetHeight(target) : 0f, deltaTime);
    }

    /// <summary>主图、洞天和演武的追剑都按当前夹角加速，靠近目标时约束转弯半径。</summary>
    internal static Vector2 Pursue(ref ArtifactSpatialAttackMotion motion, ref Position position, ref Rotation rotation,
        Vector2 target, float height, float deltaTime)
    {
        Vector2 desired = ArtifactSpatialMotionTools.DirectionTo(position.v2, target, motion.direction);
        float speed = ResolvePursuitSpeed(ref motion, desired, deltaTime);
        if (motion.spatial_model)
        {
            speed = LimitTurnSpeed(speed, motion.turn_rate, Vector2.Distance(position.v2, target));
            motion.current_speed = speed;
            AimHeight(ref position, ref rotation, height, speed, deltaTime);
        }
        ArtifactSpatialMotionTools.Advance(ref position, ref rotation, ref motion.direction, desired, speed, motion.turn_rate, deltaTime);
        return desired;
    }

    private static void UpdatePiercing(
        ref SkillContext context,
        Actor owner,
        Entity execution,
        ref ArtifactSpatialAttackMotion motion,
        ref Position position,
        ref Rotation rotation,
        float deltaTime,
        float worldTime)
    {
        float speed = ApproachSpeed(ref motion, PursuitMaxSpeedRatio, 12f, deltaTime);
        float distance = ArtifactSpatialMotionTools.Advance(
            ref position,
            ref rotation,
            ref motion.direction,
            motion.direction,
            speed,
            0f,
            deltaTime);
        context.TargetDir = motion.direction;
        motion.pierce_remaining -= distance;
        if (motion.pierce_remaining > 0f) return;

        if (motion.mode == ArtifactSpatialAttackMode.StrikeAndReturn)
        {
            BeginReturning(ref context, ref motion, execution);
            return;
        }

        if (!TryAcquireTarget(ref context, owner, ref motion, position.v2, worldTime))
        {
            motion.phase = ArtifactSpatialAttackPhase.Cruising;
            motion.reacquire_in = ReacquireInterval;
        }
    }

    private static void UpdateCruising(
        ref SkillContext context,
        Actor owner,
        ref ArtifactSpatialAttackMotion motion,
        ref Position position,
        ref Rotation rotation,
        float deltaTime,
        float worldTime)
    {
        float orbitRadius = Mathf.Clamp(motion.control_range * 0.45f, 7f, 12f);
        Vector2 desiredDirection = ArtifactSpatialMotionTools.ResolveCruiseDirection(
            owner.current_position,
            position.v2,
            motion.direction,
            orbitRadius,
            motion.orbit_sign);
        float speed = ApproachSpeed(ref motion, CruiseSpeedRatio, 8f, deltaTime);
        if (motion.spatial_model)
            AimHeight(ref position, ref rotation, owner.position_height + .8f, speed, deltaTime);
        ArtifactSpatialMotionTools.Advance(
            ref position,
            ref rotation,
            ref motion.direction,
            desiredDirection,
            speed,
            motion.turn_rate,
            deltaTime);
        context.TargetDir = motion.direction;

        motion.reacquire_in -= deltaTime;
        if (motion.reacquire_in > 0f) return;

        motion.reacquire_in = ReacquireInterval;
        TryAcquireTarget(ref context, owner, ref motion, position.v2, worldTime);
    }

    private static void UpdateReturning(
        Actor owner,
        Entity execution,
        ref ArtifactSpatialAttackMotion motion,
        ref Position position,
        ref Rotation rotation,
        float deltaTime)
    {
        float actorScale = Mathf.Max(owner.stats[S.scale], 0.1f) * 10f;
        Vector2 destination = owner.cur_transform_position + Vector3.up * actorScale * 0.55f;
        Vector2 start = position.v2;
        Vector2 desiredDirection = ArtifactSpatialMotionTools.DirectionTo(start, destination, motion.direction);
        float speed = ApproachSpeed(ref motion, ReturnSpeedRatio, 8f, deltaTime);
        ArtifactSpatialMotionTools.Advance(
            ref position,
            ref rotation,
            ref motion.direction,
            desiredDirection,
            speed,
            motion.turn_rate * 1.5f,
            deltaTime);
        if (!ArtifactSpatialMotionTools.SegmentIntersectsCircle(start, position.v2, destination, 0.18f)) return;

        position.v2 = destination;
        SkillExecutionLifecycle.RequestEnd(execution);
    }

    private static float ResolvePursuitSpeed(
        ref ArtifactSpatialAttackMotion motion,
        Vector2 desiredDirection,
        float deltaTime)
    {
        float alignment = Vector2.Dot(motion.direction, desiredDirection);
        float aligned = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.98f, alignment));
        float targetRatio = Mathf.Lerp(PursuitMinSpeedRatio, PursuitMaxSpeedRatio, aligned);
        float response = Mathf.Lerp(12f, 9f, aligned);
        return ApproachSpeed(ref motion, targetRatio, response, deltaTime);
    }

    private static float ApproachSpeed(
        ref ArtifactSpatialAttackMotion motion,
        float targetRatio,
        float response,
        float deltaTime)
    {
        motion.current_speed = Mathf.MoveTowards(
            motion.current_speed,
            motion.speed * targetRatio,
            motion.speed * response * deltaTime);
        return motion.current_speed;
    }

    private static void UpdateAfterimage(Entity execution, float speed)
    {
        ref AnimAfterimage afterimage = ref execution.GetComponent<AnimAfterimage>();
        afterimage.Count = Mathf.Clamp(Mathf.CeilToInt(speed / AfterimageSpeedPerLayer), 2, 7);
    }

    private static bool TryAcquireTarget(
        ref SkillContext context,
        Actor owner,
        ref ArtifactSpatialAttackMotion motion,
        Vector2 executionPosition,
        float worldTime)
    {
        if (!Targeting.TrySelect(
                owner,
                executionPosition,
                ref motion,
                worldTime,
                context.ResolveAttackKingdom(),
                out BaseSimObject target))
        {
            context.TargetObj = null;
            return false;
        }

        context.TargetObj = target;
        context.TargetPos = target.GetSimPos();
        motion.phase = ArtifactSpatialAttackPhase.Pursuing;
        return true;
    }

    private static void BeginReturning(
        ref SkillContext context,
        ref ArtifactSpatialAttackMotion motion,
        Entity execution)
    {
        motion.opening_guard?.Dispose();
        motion.opening_guard = null;
        context.TargetObj = null;
        motion.phase = ArtifactSpatialAttackPhase.Returning;
        motion.return_span = 1f;
        motion.release_pending = false;
        ref ColliderConfig collider = ref execution.GetComponent<ColliderConfig>();
        collider.Enabled = false;
    }

    private static bool TryResolveOwnerAndBody(
        ref SkillContext context,
        Entity execution,
        out Actor owner,
        out Entity body)
    {
        owner = context.SourceObj?.a;
        var ring = execution.GetComponent<ArtifactSpatialAttackMotion>().opening_ring;
        Entity root = ring?.Root ?? execution;
        if (owner == null || owner.isRekt() || owner.id != context.SourceId ||
            !SkillExecutionLifecycle.TryGetPrimaryBody(root, out body) ||
            body.IsNull ||
            !body.HasComponent<ArtifactManifestation>())
        {
            body = default;
            return false;
        }
        return true;
    }

    private static bool IsOperating(
        Actor owner,
        Entity artifact,
        ArtifactSpatialAttackMode mode)
    {
        var relations = owner.GetExtend().E.GetRelations<EquippedArtifactRelation>();
        for (int i = 0; i < relations.Length; i++)
        {
            EquippedArtifactRelation relation = relations[i];
            if (relation.artifact != artifact) continue;
            return mode == ArtifactSpatialAttackMode.StrikeAndReturn
                ? relation.state != ArtifactControlState.Cold
                : relation.state is ArtifactControlState.Operating or ArtifactControlState.Overloaded;
        }
        return false;
    }
}
