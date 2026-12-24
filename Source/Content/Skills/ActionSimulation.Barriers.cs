using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Modifiers;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills.Utils;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Skills;

/// <summary>将已确认的屏障形状接到旧技能、原版弹丸和人物的真实运动边界。</summary>
public sealed partial class ActionSimulation
{
    /// <summary>只保存已确认姿态，预测及回退期间不发布临时形状。</summary>
    private static List<BarrierContact> barriers => simulation.barriersInWorld;
    private readonly List<BarrierContact> barriersInWorld = new();

    /// <summary>屏障复用共同空间索引，不为每个来袭对象遍历所有施放。</summary>
    private static AbilityContactIndex barrierIndex => simulation.barrierIndexInWorld;
    private readonly AbilityContactIndex barrierIndexInWorld = new();

    /// <summary>发布和查询分别复用缓冲，不逐人物分配形状列表。</summary>
    private static List<AbilityCapsule> barrierShapes => simulation.barrierShapesInWorld;
    private readonly List<AbilityCapsule> barrierShapesInWorld = new();

    /// <summary>当前路径可能接触的实际屏障。</summary>
    [ThreadStatic] private static List<int> barrierCandidates;
    /// <summary>每条查询线程独占去重表。只在发布新姿态时排斥读取。</summary>
    [ThreadStatic] private static AbilityContactIndex.Cursor barrierCursor;
    private static readonly System.Threading.ReaderWriterLockSlim barrierGate = new(System.Threading.LockRecursionPolicy.SupportsRecursion);
    /// <summary>整轮只读的地面屏障外接范围。可能相交时仍在提交处复核敌我及真实形状。</summary>
    private sealed class GroundEnvelope(Bounds bounds)
    {
        internal readonly Bounds Bounds = bounds;
        internal bool Overlaps(Vector2 a, Vector2 b, float radius)
        {
            Vector3 min = Bounds.min, max = Bounds.max;
            return Mathf.Min(a.x, b.x) <= max.x + radius && Mathf.Max(a.x, b.x) >= min.x - radius &&
                   Mathf.Min(a.y, b.y) <= max.y + radius && Mathf.Max(a.y, b.y) >= min.y - radius;
        }
    }
    private static volatile GroundEnvelope groundPublished;

    private static void ClearBarriers()
    {
        barrierGate.EnterWriteLock();
        try
        {
            groundPublished = null;
            barrierIndex.Clear();
            barriers.Clear();
            barrierShapes.Clear();
        }
        finally { barrierGate.ExitWriteLock(); }
    }

    /// <summary>原版弹丸在出生和反弹时保留真实来源编号，不让对象池换人改变个人敌意。</summary>
    private static readonly ConditionalWeakTable<Projectile, ProjectileSource> projectileSources = new();

    /// <summary>弹丸不长期持有人物对象。</summary>
    private sealed class ProjectileSource
    {
        /// <summary>实际出生或反弹时的来源人物，非人物为零。</summary>
        internal long ActorId;
    }

    /// <summary>在原版确定实际来源后记录，后续只读取该次来源身份。</summary>
    /// <param name="projectile">本次实际弹丸。</param><param name="source">本次原版来源。</param>
    internal static void RememberProjectile(Projectile projectile, BaseSimObject source) =>
        projectileSources.GetValue(projectile, _ => new ProjectileSource()).ActorId = source?.isActor() == true ? source.getID() : 0;

    /// <summary>真实屏障姿态及其稳定运行归属。</summary>
    private readonly struct BarrierContact
    {
        /// <summary>所属施放。</summary>
        internal readonly RunningCast Running;
        /// <summary>已确认的真实形状。</summary>
        internal readonly AbilityCapsule Shape;
        /// <summary>保留已确认姿态，不复制可回退的容量。</summary>
        /// <param name="running">所属施放。</param><param name="shape">实际形状。</param>
        internal BarrierContact(RunningCast running, AbilityCapsule shape) { Running = running; Shape = shape; }
    }

    /// <summary>在新施放受理和共同步开始、结束时发布；不在预测的临时姿态中调用。</summary>
    private static void PublishBarriers()
    {
        // 原版受力会在多个工作线程同时查询，索引的去重标记、候选列表与发布的屏障必须处于同一轮。
        if (barriers.Count == 0 && !casts.Exists(static c => c.Cast.Plan.HasBarrier)) return;
        barrierGate.EnterWriteLock();
        try
        {
            Bounds? ground = null;
            barriers.Clear(); barrierIndex.Clear();
            foreach (RunningCast running in casts)
            {
                if (!running.Cast.Plan.HasBarrier || running.Cast.Finished || running.Replaced) continue;
                barrierShapes.Clear(); running.Cast.AppendContacts(barrierShapes);
                foreach (AbilityCapsule shape in barrierShapes)
                {
                    if (running.Cast.Role(shape.Node) != ConstructionContactRole.Barrier) continue;
                    Bounds bounds = AbilityContactIndex.Swept(shape, shape);
                    if (running.Cast.Plan.Nodes[shape.Node].BlocksGroundActors)
                    {
                        var combined = ground ?? bounds;
                        combined.Encapsulate(bounds);
                        ground = combined;
                    }
                    barriers.Add(new BarrierContact(running, shape));
                    barrierIndex.Add(bounds);
                }
            }
            if (!ground.HasValue) groundPublished = null;
            else if (groundPublished == null || !groundPublished.Bounds.Equals(ground.Value))
                groundPublished = new GroundEnvelope(ground.Value);
        }
        finally { barrierGate.ExitWriteLock(); }
    }

    /// <summary>筛去已结束、被替换或已耗尽的屏障，容量直接读取当前确认值。</summary>
    /// <param name="barrier">发布的稳定姿态。</param>
    private static bool BarrierLive(in BarrierContact barrier) => !barrier.Running.Cast.Finished &&
        !barrier.Running.Replaced && barrier.Running.Cast.RemainingForce(barrier.Shape.Node) > 0f;

    /// <summary>是否存在实际需要阻止敌人地面移动的屏障。</summary>
    bool ISkillBarrierBridge.HasGroundBarriers => groundPublished != null;

    /// <summary>真器和剑影的同一次扫掠只消费最先挡到的屏障。</summary>
    internal readonly struct BladeBarrier(float fraction, Vector3 point, Vector3 inward, float strength, System.Action settle,
        SpellEventKind kind = SpellEventKind.Intercepted)
    {
        internal readonly float Fraction = fraction, Strength = strength;
        internal readonly Vector3 Point = point, Inward = inward;
        internal readonly SpellEventKind Kind = kind;
        internal void Confirm() => settle?.Invoke();
    }

    private static bool HasBladeBarriers => barriers.Count != 0 || WorldSpellCast.HasActive;

    /// <summary>编排只借这次查询估计路线，真实消费仍由飞行接触确认。</summary>
    internal static bool HasBladeBarrier(Actor attacker, Vector3 start, Vector3 end, float radius)
    {
        if (WorldSpellCast.FindFlightWall(new SpellFlightSegment(start, end), radius) <= 1f) return true;
        if (!HasBladeBarriers) return false;
        Vector3 from = BarrierWorldPoint(start), to = BarrierWorldPoint(end);
        return FindBarrier(new AbilityCapsule(0, from, from, radius, null),
                   new AbilityCapsule(0, to, to, radius, null), attacker.kingdom, attacker.id, attacker,
                   false, out _, out _, out _, out _) ||
               WorldSpellCast.FindBarrier(attacker, attacker.id, attacker.kingdom, start, end, radius, out _);
    }

    internal static bool FindBladeBarrier(Entity entity, out BladeBarrier hit)
    {
        hit = default;
        if (!entity.GetComponent<ColliderConfig>().Enabled) return false;
        SkillContext context = entity.GetComponent<SkillContext>();
        Actor attacker = context.SourceObj?.isActor() == true ? context.SourceObj.a : null;
        long sourceId = attacker != null ? context.SourceId : 0;
        Kingdom kingdom = context.ResolveAttackKingdom();
        AbilityCapsule start, end;
        bool modeled = entity.TryGetComponent(out ColliderSweptBody swept);
        if (modeled)
        {
            float scale = SkillEffectRadius.Resolve(entity, 1f);
            start = swept.Before(scale);
            end = swept.After(scale);
        }
        else
        {
            if (!entity.TryGetComponent(out ColliderSphere sphere)) return false;
            Vector3 to = entity.GetComponent<Position>().value;
            Vector3 from = entity.TryGetComponent(out PrevPosition previous)
                ? new Vector3(previous.Value.x, previous.Value.y, previous.Height) : to;
            Vector3 direction = to - from;
            float ahead = 0f, behind = 0f;
            if (entity.TryGetComponent(out ColliderLinearExtent extent))
            {
                if (extent.UseEntityRotation) direction = entity.GetComponent<Rotation>().value;
                ahead = Mathf.Max(0f, extent.Forward);
                behind = Mathf.Max(0f, extent.Backward);
            }
            direction = direction.sqrMagnitude > .000001f ? direction.normalized : Vector3.right;
            float radius = SkillEffectRadius.Resolve(entity, sphere.Radius);
            start = new AbilityCapsule(0, from - direction * behind, from + direction * ahead, radius, null);
            end = new AbilityCapsule(0, to - direction * behind, to + direction * ahead, radius, null);
        }
        BarrierContact wall = default;
        Vector3 point = default, normal = default;
        float first = float.PositiveInfinity;
        bool hasBarriers = HasBladeBarriers;
        bool oldWall = false;
        if (hasBarriers)
        {
            var a = new AbilityCapsule(0, BarrierWorldPoint(start.A), BarrierWorldPoint(start.B), start.Radius, null);
            var b = new AbilityCapsule(0, BarrierWorldPoint(end.A), BarrierWorldPoint(end.B), end.Radius, null);
            oldWall = FindBarrier(a, b, kingdom, sourceId, attacker, false, out wall, out float fraction,
                out point, out normal);
            if (oldWall) first = fraction;
        }
        WorldSpellCast.BarrierHit newWall = default;
        BladeBarrier? terrain = null;
        float strength = context.Strength * context.EffectScale;
        int steps = modeled ? swept.ArcSteps(end.Radius) : 1;
        for (int step = 0; step < steps && step / (float)steps < first; step++)
        for (int index = 0; index < 3; index++)
        {
            float part = index * .5f;
            Vector3 from = Vector3.Lerp(start.A, start.B, part), to = Vector3.Lerp(end.A, end.B, part);
            if (steps > 1)
            {
                from = swept.PointAt(part, step / (float)steps);
                to = swept.PointAt(part, (step + 1f) / steps);
            }
            var path = new SpellFlightSegment(from, to);
            if (modeled)
            {
                float wallAt = WorldSpellCast.FindFlightWall(path, end.Radius);
                if ((step + wallAt) / steps < first)
                {
                    first = (step + wallAt) / steps;
                    terrain = new BladeBarrier(first, path.At(wallAt), (to - from).normalized, strength,
                        null, SpellEventKind.Obstacle);
                    newWall = default;
                }
            }
            if (!hasBarriers || !WorldSpellCast.FindBarrier(attacker, sourceId, kingdom, from, to, end.Radius, out var candidate) ||
                (step + candidate.Fraction) / steps >= first) continue;
            first = (step + candidate.Fraction) / steps;
            newWall = candidate;
            terrain = null;
        }
        if (terrain is { } obstacle)
        {
            hit = obstacle;
            return true;
        }
        if (newWall.Part != null)
        {
            hit = new BladeBarrier(first, newWall.Point, newWall.Inward, strength, () => newWall.Confirm(strength));
            return true;
        }
        if (!oldWall) return false;
        Vector3 visual = point;
        visual.z -= simulation?.terrain?.Sample(point.x, point.y) ?? 0f;
        hit = new BladeBarrier(first, visual, -normal, strength, () => ConsumeBarrier(wall, strength, point));
        return true;
    }

    /// <summary>将相对地表的旧对象坐标换算到共同世界高度。</summary>
    /// <param name="point">原版位置及离地高度。</param>
    private static Vector3 BarrierWorldPoint(Vector3 point)
    {
        point.z += simulation?.terrain?.Sample(point.x, point.y) ?? 0f;
        return point;
    }

    /// <summary>原版弹丸在本步原伤害及落点回调之前确认真实撞点。</summary>
    /// <param name="projectile">实际弹丸。</param><param name="from">原版本步前态。</param>
    /// <param name="to">采用原积分规则算出的本步后态。</param><param name="hit">应写回原弹丸的相对地表撞点。</param>
    internal static bool InterceptProjectile(Projectile projectile, Vector3 from, Vector3 to, out Vector3 hit)
    {
        hit = default;
        if (barriers.Count == 0 && !WorldSpellCast.HasActive && !PreparedProjectileGuard.HasActive ||
            !projectile.canBeCollided()) return false;
        Vector3 start = BarrierWorldPoint(from), end = BarrierWorldPoint(to);
        float radius = Mathf.Max(0f, projectile.asset.size);
        var a = new AbilityCapsule(0, start, start, radius, null);
        var b = new AbilityCapsule(0, end, end, radius, null);
        long sourceId = projectileSources.TryGetValue(projectile, out ProjectileSource source) ? source.ActorId : 0;
        bool ordinary = WaterVeilCast.AcceptsProjectile(projectile);
        bool hasWall = FindBarrier(a, b, projectile.kingdom, sourceId, null, false, out BarrierContact wall,
            out float fraction, out Vector3 point, out _, ordinary);
        Vector3 stop = hasWall ? Vector3.Lerp(from, to, fraction) : to;
        WorldSpellCast.BarrierHit v4Hit = default;
        bool hasV4 = ordinary && WorldSpellCast.FindBarrier(projectile, sourceId, from, stop, out v4Hit);
        if (hasV4) stop = v4Hit.Point;
        float force = Mathf.Max(1f, projectile.asset.mass * 10f);
        if (ordinary && PreparedProjectileGuard.Find(from, stop, radius, projectile.kingdom, sourceId, force, 1f,
                out _, out hit, out var guard))
        {
            guard();
            return true;
        }
        if (hasV4)
        {
            hit = stop;
            v4Hit.ConfirmProjectile(projectile, force);
            return true;
        }
        if (!hasWall) return false;
        hit = Vector3.Lerp(start, end, fraction);
        hit.z -= simulation?.terrain?.Sample(hit.x, hit.y) ?? 0f;
        ConsumeBarrier(wall, force, point);
        if (wall.Running.Cast.Plan.Id == WaterVeilCast.BarrierId) PublishActionEvents(wall.Running);
        return true;
    }

    /// <summary>法术投射物借用真实的屏障形状及其本次反射额度。</summary>
    internal static bool InterceptSpellProjectile(Vector3 from, Vector3 to, float radius, Kingdom kingdom, long actorId,
        float force, bool canReflect, out FireBarrierHit hit)
    {
        hit = default;
        if (barriers.Count == 0 && !WorldSpellCast.HasActive && Crafting.InscribedDevices.Wards.Count == 0) return false;
        Vector3 start = BarrierWorldPoint(from), end = BarrierWorldPoint(to);
        var a = new AbilityCapsule(0, start, start, radius, null);
        var b = new AbilityCapsule(0, end, end, radius, null);
        bool hasWall = FindBarrier(a, b, kingdom, actorId, null, false, out var wall, out float fraction,
            out Vector3 spot, out Vector3 surface);
        Vector3 boundary = hasWall ? Vector3.Lerp(from, to, fraction) : to;
        Actor attacker = actorId == 0 ? null : World.world.units.get(actorId);
        bool hasV4 = WorldSpellCast.FindBarrier(attacker, actorId, kingdom, from, boundary, radius, out var v4Wall);
        if (hasV4) boundary = v4Wall.Point;
        float limit = 1f;
        if (Crafting.InscribedDevices.FindWard(from, boundary, kingdom, actorId, Mathf.Max(1, force), ref limit,
                out var ward, out var confirm))
        {
            hit = new FireBarrierHit(ward, ward, (from - to).normalized, null, 0);
            confirm();
            return true;
        }
        if (hasV4)
        {
            hit = new FireBarrierHit(boundary, boundary, (from - to).normalized, null, 0);
            v4Wall.Confirm(force);
            return true;
        }
        if (!hasWall) return false;
        int node = wall.Shape.Node;
        Actor defender = wall.Running.Owner(node).Actor;
        bool reflects = canReflect && defender?.isAlive() == true &&
            wall.Running.Cast.Plan.Nodes[node].Interception == ConstructionInterception.Reflect &&
            wall.Running.Cast.RemainingForce(node) >= force &&
            Vector3.Dot(end - start, surface) < -.00001f;
        spot.z -= simulation?.terrain?.Sample(spot.x, spot.y) ?? 0f;
        long returnMirrorCastId = reflects && wall.Running.Cast.Plan.Id == ReturnMirrorCast.BarrierId
            ? wall.Running.Id : 0;
        hit = new FireBarrierHit(boundary, spot, surface, reflects ? defender : null, returnMirrorCastId);
        ConsumeBarrier(wall, force, BarrierWorldPoint(spot));
        return true;
    }

    /// <summary>火球使用原地表高度与独立的反射归属。</summary>
    /// <param name="centre">碰撞时的火球中心。</param>
    /// <param name="point">真实表面触点，包含离地高度。</param>
    /// <param name="normal">触点的表面方向。</param>
    /// <param name="owner">允许反射时的接手人物。</param>
    /// <param name="returnMirrorCastId">实际反射面的返镜施放编号，其他情况为零。</param>
    internal sealed class FireBarrierHit(Vector3 centre, Vector3 point, Vector3 normal, Actor owner, long returnMirrorCastId)
    {
        internal readonly Vector3 Centre = centre, Point = point, Normal = normal;
        internal readonly Actor Owner = owner;
        /// <summary>火球确实转手后才能用此编号通知这次施放收镜。</summary>
        internal readonly long ReturnMirrorCastId = returnMirrorCastId;
    }

    /// <summary>定点放电检查垂直通路上的屏障，返回实际抵达地面的剩余作用量。</summary>
    internal static float ConductOverhead(Vector2 centre, float height, Kingdom kingdom, long actorId,
        float force, Action<Vector3, float> contact, WorldSpellCast origin = null) =>
        ConductAlong(new Vector3(centre.x, centre.y, height), centre, kingdom, actorId, force, contact, origin);

    internal static float ConductAlong(Vector3 from, Vector3 to, Kingdom kingdom, long actorId,
        float force, Action<Vector3, float> contact, WorldSpellCast origin = null)
    {
        while (force > 0f && FindConductionFace(from, to, kingdom, actorId, out ConductionFace face, origin))
        {
            float absorbed = Mathf.Min(force, face.Capacity);
            if (absorbed <= 0f) break;
            face.Confirm(absorbed);
            force -= absorbed;
            contact(face.Point, absorbed);
        }

        return force;
    }

    internal static bool ReadConductionContact(Vector3 from, Vector3 to, Kingdom kingdom, long actorId,
        out float at, out Vector3 point)
    {
        bool found = FindConductionFace(from, to, kingdom, actorId, out ConductionFace face);
        at = face.Fraction;
        point = face.Point;
        return found;
    }

    private static bool FindConductionFace(Vector3 from, Vector3 to, Kingdom kingdom, long actorId,
        out ConductionFace face, WorldSpellCast origin = null)
    {
        if (origin?.Local is { } space)
        {
            bool screened = origin.FindScreen(from, to, 0f, out var wallHit);
            var guard = space.FindGuard(origin.LocalCaster, from, to, 0f, float.MaxValue);
            if (guard is { } block && block.Result.Amount > 0f && (!screened || block.Fraction < wallHit.Fraction))
            {
                face = new ConductionFace(block.Fraction, block.Result.Point, block.Result.Amount, amount =>
                    space.FindGuard(origin.LocalCaster, from, to, 0f, amount)?.Confirm());
                return true;
            }
            face = screened ? new ConductionFace(wallHit.Fraction, wallHit.Point, wallHit.Part.Barrier, wallHit.Confirm) : default;
            return screened;
        }
        Vector3 top = BarrierWorldPoint(from), ground = BarrierWorldPoint(to);
        var start = new AbilityCapsule(0, top, top, 0f, null);
        var end = new AbilityCapsule(0, ground, ground, 0f, null);
        Actor attacker = actorId == 0 ? null : World.world.units.get(actorId);
        bool hasLegacy = FindBarrier(start, end, kingdom, actorId, null, false, out BarrierContact wall,
            out float fraction, out Vector3 point, out _);
        if (WorldSpellCast.FindBarrier(attacker, actorId, kingdom, from, to, 0f, out var newWall) &&
            (!hasLegacy || newWall.Fraction < fraction))
        {
            face = new ConductionFace(newWall.Fraction, newWall.Point, newWall.Part.Barrier, newWall.Confirm);
            return true;
        }
        face = default;
        if (!hasLegacy) return false;
        Vector3 relative = point;
        relative.z -= simulation?.terrain?.Sample(point.x, point.y) ?? 0f;
        face = new ConductionFace(fraction, relative, wall.Running.Cast.RemainingForce(wall.Shape.Node),
            amount => ConsumeBarrier(wall, amount, point));
        return true;
    }

    private readonly struct ConductionFace(float fraction, Vector3 point, float capacity, Action<float> confirm)
    {
        internal readonly float Fraction = fraction, Capacity = capacity;
        internal readonly Vector3 Point = point;
        internal void Confirm(float amount) => confirm(amount);
    }

    /// <summary>人物普通移动按共同实际身体查询；飞行人物不占用地面通行。</summary>
    /// <param name="actor">真实人物。</param><param name="from">前次地图位置。</param><param name="to">本次地图位置。</param>
    Vector2 ISkillBarrierBridge.RestrictGroundActor(Actor actor, Vector2 from, Vector2 to)
    {
        var envelope = groundPublished;
        if (envelope == null) return to;
        float height = SpatialActorPose.Height(actor);
        if (!envelope.Overlaps(from, to, ActorHitBoundary.Radius(height) + .0001f)) return to;
        Vector3 start = BarrierWorldPoint(new Vector3(from.x, from.y, actor.position_height)),
            end = BarrierWorldPoint(new Vector3(to.x, to.y, actor.position_height));
        return GroundMovementAllowed(actor, start, end, height) ? to : from;
    }

    /// <summary>步法及受力位移复用同一真实屏障，仅读取，不在预测中消耗容量。</summary>
    /// <param name="actor">被移动人物。</param><param name="from">绝对世界前态。</param>
    /// <param name="to">绝对世界后态。</param><param name="height">当前实际体高。</param>
    internal static bool GroundMovementAllowed(Actor actor, Vector3 from, Vector3 to, float height)
    {
        if (barriers.Count == 0 || actor.isFlying() || ((Vector2)(to - from)).sqrMagnitude < 1e-12f) return true;
        return !FindBarrier(ActorHitBoundary.Create(from, height, Vector3.zero), ActorHitBoundary.Create(to, height, Vector3.zero),
            null, actor.id, actor, true, out _, out _, out _, out _);
    }

    /// <summary>空间筛选后以真实三维扫掠选择最近一面，不由登记先后决定拦截。</summary>
    /// <param name="from">来袭前态。</param><param name="to">来袭后态。</param><param name="kingdom">来袭阵营。</param>
    /// <param name="actorId">来袭人物稳定编号，非人物为零。</param>
    /// <param name="actor">地面人物，使用真实敌我关系。</param><param name="ground">只选阻挡地面人物的屏障。</param>
    /// <param name="wall">最近屏障。</param><param name="fraction">路径接触比例。</param><param name="point">真实表面撞点。</param>
    /// <param name="surface">撞点朝向来袭方的法线。</param>
    /// <param name="allowWaterVeil">普通弹丸是否能碰到水帘。</param>
    private static bool FindBarrier(in AbilityCapsule from, in AbilityCapsule to, Kingdom kingdom, long actorId, Actor actor,
        bool ground, out BarrierContact wall, out float fraction, out Vector3 point, out Vector3 surface, bool allowWaterVeil = false)
    {
        wall = default; fraction = float.PositiveInfinity; point = default; surface = default;
        // 原版受力会在多个工作线程同时查询，索引的去重标记、候选列表与发布的屏障必须处于同一轮。
        barrierGate.EnterReadLock();
        try
        {
            barrierCandidates ??= new List<int>();
            barrierCursor ??= new AbilityContactIndex.Cursor(false);
            barrierIndex.QueryRange(AbilityContactIndex.Swept(from, to), barrierCandidates, 0, barrierCursor);
            foreach (int candidate in barrierCandidates)
            {
                BarrierContact b = barriers[candidate];
                if (!BarrierLive(b) || ground && !b.Running.Cast.Plan.Nodes[b.Shape.Node].BlocksGroundActors) continue;
                if (!allowWaterVeil && b.Running.Cast.Plan.Id == WaterVeilCast.BarrierId) continue;
                CastAuthority owner = b.Running.Owner(b.Shape.Node);
                bool hostile;
                lock (owner)
                {
                    owner.RefreshRelations();
                    hostile = actor != null && (kingdom == null || kingdom == actor.kingdom)
                        ? owner.Matches(Core.Skills.Usage.SkillUseTargetRelation.Hostile, actor)
                        : owner.IsHostileTo(kingdom, actorId);
                }
                if (!hostile || !AbilityPairSweep.Find(from, to, b.Shape, b.Shape, out float at,
                    out Vector3 contact, out Vector3 normal)) continue;
                // 墙出现在身体边缘时仍允许向外离开，不把人永远锁在起点。
                if (ground && at <= .00001f && Vector3.Dot(to.A - from.A, normal) < -.000001f) continue;
                if (at >= fraction) continue;
                wall = b; fraction = at; point = contact; surface = -normal;
            }
            return !float.IsPositiveInfinity(fraction);
        }
        finally { barrierGate.ExitReadLock(); }
    }

    /// <summary>在真实拦截边界消费容量，下一次预测从已消费的状态起步。</summary>
    /// <param name="wall">已确认的屏障。</param><param name="force">来袭强度。</param><param name="point">实际表面接触。</param>
    private static void ConsumeBarrier(in BarrierContact wall, float force, Vector3 point)
    {
        int node = wall.Shape.Node;
        float absorbed = Mathf.Min(wall.Running.Cast.RemainingForce(node), Mathf.Max(0f, force));
        wall.Running.Cast.ConfirmClash(node, point, absorbed);
        wall.Running.Cast.ConsumeForce(node, absorbed);
        PublishBarriers();
    }
}
