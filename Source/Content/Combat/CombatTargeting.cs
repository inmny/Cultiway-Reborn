using System;
using System.Collections.Generic;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Effects;
using UnityEngine;

namespace Cultiway.Content.Combat;

/// <summary>内容系统共用的目标枚举与空间筛选原语。</summary>
public static class CombatTargeting
{
    /// <summary>用当前敌意选敌，来源离场后只沿用冻结的敌国及已指定目标。</summary>
    internal readonly struct CastEnemies(long source, Kingdom kingdom, long named = 0)
    {
        internal bool Matches(Actor target)
        {
            if (target == null || target.isRekt() || !target.isAlive() || target.id == source) return false;
            Actor actor = source == 0 ? null : World.world.units.get(source);
            if (actor?.isAlive() == true) return SkillTargetRelationResolver.IsHostile(actor, target, kingdom);
            return (target.id == named || kingdom?.isEnemy(target.kingdom) == true) &&
                target.asset.can_be_killed_by_stuff && !target.isInsideSomething() && !target.isInMagnet() &&
                target.ai.action?.special_prevent_can_be_attacked != true;
        }
    }

    /// <summary>按统一圆形范围与敌我规则取得原版候选。调用后先采集，再执行有副作用的工作。</summary>
    internal static IEnumerable<Actor> EnemiesAround(Vector2 centre, float radius, CastEnemies enemies)
    {
        float squared = radius * radius;
        foreach (Actor target in CandidateChunks(centre, radius))
            if (enemies.Matches(target) && (target.current_position - centre).sqrMagnitude <= squared)
                yield return target;
    }

    /// <summary>按地块索引取候选。碰撞查询保留体型较大且中心在作用范围外的人物。</summary>
    internal static IEnumerable<Actor> CandidateChunks(Vector2 centre, float radius)
    {
        WorldTile tile = World.world.GetTileSimple(Mathf.FloorToInt(centre.x), Mathf.FloorToInt(centre.y));
        return tile == null ? Array.Empty<Actor>() : Finder.getUnitsFromChunk(tile, 1 + Mathf.CeilToInt(radius / 16f));
    }

    /// <summary>已经采集的人物编号、体高与碰撞范围。空间计算不再读取人物对象。</summary>
    internal readonly struct TargetBody(long id, float height, AbilityCapsule boundary)
    {
        internal readonly long Id = id;
        internal readonly float Height = height;
        internal readonly AbilityCapsule Boundary = boundary;
    }

    /// <summary>按实际空间和敌我关系采集能够参与飞行物扫掠的人物。</summary>
    internal static void CaptureBodies(Vector2 centre, float radius, CastEnemies enemies,
        HashSet<long> excluded, List<TargetBody> result)
    {
        result.Clear();
        foreach (Actor actor in CandidateChunks(centre, radius))
        {
            if (!enemies.Matches(actor) || excluded.Contains(actor.id)) continue;
            float height = SpatialActorPose.Height(actor);
            Vector2 pos = actor.current_position;
            result.Add(new TargetBody(actor.id, height,
                ActorHitBoundary.Create(new Vector3(pos.x, pos.y, actor.position_height), height, RidingSystem.Offset(actor, height))));
        }
    }

    /// <summary>只用已采集的数字求最早碰触，同点按人物编号固定顺序。</summary>
    internal static TargetBody FirstContact(in AbilityCapsule from, in AbilityCapsule to,
        IReadOnlyList<TargetBody> targets, out float closest)
    {
        closest = 1f;
        TargetBody winner = default;
        foreach (TargetBody target in targets)
        {
            if (!AbilityPairSweep.Find(from, to, target.Boundary, target.Boundary, out float at, out _, out _) ||
                at > closest || at == closest && winner.Id != 0 && target.Id >= winner.Id) continue;
            winner = target;
            closest = at;
        }
        return winner;
    }
    /// <summary>相对于能力来源的目标阵营关系。</summary>
    public enum TargetDisposition
    {
        /// <summary>不限制阵营关系。</summary>
        Any,

        /// <summary>只选择来源可以攻击的目标。</summary>
        Hostile,

        /// <summary>只选择来源自身或同一王国的目标。</summary>
        Friendly,
    }

    /// <summary>枚举圆形范围内满足阵营关系的单位。</summary>
    public static void ForEachActor(
        Actor source,
        Vector2 center,
        float radius,
        TargetDisposition disposition,
        Action<Actor> action)
    {
        if (source == null || source.isRekt() || action == null) return;
        WorldTile tile = World.world.GetTile(Mathf.FloorToInt(center.x), Mathf.FloorToInt(center.y));
        if (tile == null) return;

        float radiusSquared = radius * radius;
        int chunkRadius = Mathf.CeilToInt(radius / 16f) + 1;
        foreach (Actor target in Finder.getUnitsFromChunk(tile, chunkRadius))
        {
            if (target == null || target.isRekt()) continue;
            if (!MatchesDisposition(source, target, disposition)) continue;
            if (Toolbox.SquaredDistVec2Float(center, target.current_position) > radiusSquared) continue;
            action(target);
        }
    }

    /// <summary>沿用内容范围能力的敌我关系，友方使用同一王国和个人敌意。</summary>
    /// <param name="source">实际作用来源。</param><param name="target">真实人物。</param>
    /// <param name="disposition">要求的阵营关系。</param>
    internal static bool MatchesDisposition(Actor source, Actor target, TargetDisposition disposition) =>
        disposition switch
        {
            TargetDisposition.Hostile => SkillTargetRelationResolver.IsHostile(source, target),
            TargetDisposition.Friendly => (target == source || target.kingdom == source.kingdom) &&
                !SkillTargetRelationResolver.HasHostileRelation(source, target),
            _ => true
        };

    /// <summary>枚举圆形范围内来源可以攻击的单位。</summary>
    public static void ForEachHostile(Actor source, Vector2 center, float radius, Action<Actor> action)
    {
        ForEachActor(source, center, radius, TargetDisposition.Hostile, action);
    }

    /// <summary>枚举圆形范围内来源自身和同一王国单位。</summary>
    public static void ForEachFriendly(Actor source, Vector2 center, float radius, Action<Actor> action)
    {
        ForEachActor(source, center, radius, TargetDisposition.Friendly, action);
    }

    /// <summary>按实际空间和友方关系判断受击人物是否孤立。</summary>
    /// <param name="target">需要检查身边友方的真实人物。</param>
    /// <param name="radius">以目标为中心的实际世界距离。</param>
    internal static bool IsIsolated(Actor target, float radius)
    {
        if (target == null || target.isRekt() || target.current_tile == null) return false;
        Vector2 center = target.current_position;
        float radiusSquared = radius * radius;
        int chunkRadius = Mathf.CeilToInt(radius / 16f) + 1;
        foreach (Actor candidate in Finder.getUnitsFromChunk(target.current_tile, chunkRadius))
            if (candidate != target && candidate != null && !candidate.isRekt() &&
                Toolbox.SquaredDistVec2Float(center, candidate.current_position) <= radiusSquared &&
                SkillTargetRelationResolver.IsFriendly(target, candidate)) return false;
        return true;
    }

    /// <summary>按阵营关系枚举敌人，不经过目标可见性判定，供侦破和显形能力使用。</summary>
    public static void ForEachEnemyIncludingConcealed(
        Actor source,
        Vector2 center,
        float radius,
        Action<Actor> action)
    {
        if (source == null || source.isRekt() || action == null) return;
        WorldTile tile = World.world.GetTile(Mathf.FloorToInt(center.x), Mathf.FloorToInt(center.y));
        if (tile == null) return;

        float radiusSquared = radius * radius;
        int chunkRadius = Mathf.CeilToInt(radius / 16f) + 1;
        foreach (Actor target in Finder.getUnitsFromChunk(tile, chunkRadius))
        {
            if (target == null || target.isRekt() || target == source) continue;
            bool hostile = SkillTargetRelationResolver.HasHostileRelation(source, target);
            if (!hostile || Toolbox.SquaredDistVec2Float(center, target.current_position) > radiusSquared) continue;
            action(target);
        }
    }

    /// <summary>枚举给定朝向扇形内满足阵营关系的单位，角度使用完整张角。</summary>
    public static void ForEachActorInSector(
        Actor source,
        Vector2 center,
        Vector2 direction,
        float radius,
        float angle,
        TargetDisposition disposition,
        Action<Actor> action)
    {
        if (direction.sqrMagnitude < 0.0001f) direction = Vector2.up;
        direction.Normalize();
        float minimumDot = Mathf.Cos(Mathf.Clamp(angle, 0f, 360f) * 0.5f * Mathf.Deg2Rad);
        ForEachActor(source, center, radius, disposition, target =>
        {
            Vector2 offset = target.current_position - center;
            if (offset.sqrMagnitude > 0.0001f && Vector2.Dot(direction, offset.normalized) < minimumDot) return;
            action(target);
        });
    }
}
