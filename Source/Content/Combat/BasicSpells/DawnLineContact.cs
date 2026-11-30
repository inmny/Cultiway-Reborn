using System;
using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

internal static partial class DawnLineCast
{

    /// <summary>点选和分派共用是否可以受到曙线治疗的规则。</summary>
    /// <param name="source">施术者。</param><param name="actor">可能受疗的人物。</param>
    /// <param name="kingdom">本次施放所属阵营。</param>
    internal static bool IsInjuredAlly(Actor source, Actor actor, Kingdom kingdom)
    {
        if (actor?.data == null || actor == source || actor.isRekt() || !actor.isAlive() || !actor.hasHealth() ||
            actor.isInsideSomething() || actor.isInMagnet() ||
            !SkillTargetRelationResolver.IsFriendly(source, actor, kingdom)) return false;
        var life = SpringHealCast.ReadLife(actor);
        return life.Current < life.Maximum;
    }

    /// <summary>沿用正式恢复入口并回读实际增加的生命。</summary>
    /// <param name="actor">实际受疗人物。</param>
    /// <param name="scale">本次施放的作用倍率。</param>
    internal static float Restore(Actor actor, float scale)
    {
        var before = SpringHealCast.ReadLife(actor);
        float amount = Mathf.Min(BaseHeal * scale, before.Maximum - before.Current);
        CombatResourceEffects.RestoreHealth(actor, amount);
        return Mathf.Max(0f, SpringHealCast.ReadLife(actor).Current - before.Current);
    }
}

/// <summary>原版曙线的横向光沿，以及两拍之间实际扫到的人物和挡面。</summary>
internal sealed class DawnLineSweep
{
    /// <summary>原术能切断光沿的三种挡面。</summary>
    internal enum Obstruction { Wall, Limit, Barrier }

    /// <summary>相邻两拍的身体边界，用人物数据区分被回收的对象。</summary>
    private Dictionary<long, (ActorData Identity, AbilityCapsule Body)> previousBodies = new(), currentBodies = new();

    /// <summary>取横放的光沿胶囊。</summary>
    /// <param name="centre">光沿中心。</param>
    /// <param name="forward">光沿朝向。</param>
    /// <param name="size">横向、前向和竖向的尺寸倍率。</param>
    internal static AbilityCapsule Head(Vector3 centre, Vector2 forward, Vector3 size)
    {
        float halfSpan = DawnLineCast.HalfSpan * size.x;
        Vector3 side = new(-forward.y * halfSpan, forward.x * halfSpan, 0f);
        return new AbilityCapsule(0, centre - side, centre + side, DawnLineCast.Rim * Mathf.Max(size.y, size.z), null);
    }

    /// <summary>查找挡面之前最早触到的可受光人物，同一时点按人物编号取先后。</summary>
    /// <param name="from">本段起点的光沿。</param><param name="to">本段末端的光沿。</param>
    /// <param name="centre">用于找附近人物的地图位置。</param><param name="radius">本段的查找范围。</param>
    /// <param name="eligible">本次可受光的人物条件。</param><param name="allows">实际触点的地图许可。</param>
    /// <param name="bodyProgress">段末在两拍人物边界之间的比例。</param>
    /// <param name="blockAt">挡面占本段的进度。</param>
    /// <param name="firstAt">最早人物触点占本段的进度。</param><param name="firstPoint">实际人物触点。</param>
    internal Actor FirstReceiver(in AbilityCapsule from, in AbilityCapsule to, Vector2 centre, float radius,
        Func<Actor, bool> eligible, Func<Vector3, bool> allows, float bodyProgress, float blockAt,
        out float firstAt, out Vector3 firstPoint)
    {
        Actor first = null;
        firstAt = float.PositiveInfinity;
        firstPoint = default;
        currentBodies.Clear();
        foreach (Actor actor in CombatTargeting.CandidateChunks(centre, radius))
        {
            if (!eligible(actor)) continue;
            long id = actor.id;
            var body = ActorHitBoundary.Create(SpatialActorPose.Foot(actor), SpatialActorPose.Height(actor), Vector3.zero);
            currentBodies[id] = (actor.data, body);
            AbilityCapsule previous = previousBodies.TryGetValue(id, out var snapshot) && snapshot.Identity == actor.data
                ? snapshot.Body : body;
            AbilityCapsule atEnd = bodyProgress == 1f ? body : previous.At(body, bodyProgress);
            if (!AbilityPairSweep.FindWithin(from, to, previous, atEnd, 0f, Mathf.Min(1f, firstAt), blockAt,
                    out float at, out Vector3 point, out _) || !allows(point) ||
                at == firstAt && first != null && id >= first.id) continue;
            first = actor;
            firstAt = at;
            firstPoint = point;
        }
        (previousBodies, currentBodies) = (currentBodies, previousBodies);
        return first;
    }

    /// <summary>比较光沿扫过的硬地格与正式屏障，返回最早的真实挡点。</summary>
    /// <param name="map">光沿所在的世界。</param><param name="kingdom">施放阵营。</param>
    /// <param name="source">施术者编号。</param><param name="allows">本次允许经过的地格。</param>
    /// <param name="from">本段起点的光沿。</param><param name="to">本段末端的光沿。</param>
    /// <param name="point">实际截住光的位置。</param><param name="obstruction">实际挡面的种类。</param>
    /// <param name="checkCells">是否查询硬地格和许可边界。</param><param name="checkBarrier">是否查询屏障。</param>
    internal static float FirstObstruction(MapBox map, Kingdom kingdom, long source, Func<WorldTile, bool> allows,
        in AbilityCapsule from, in AbilityCapsule to, out Vector3 point, out Obstruction obstruction,
        bool checkCells = true, bool checkBarrier = true)
    {
        Bounds bounds = AbilityContactIndex.Swept(from, to);
        Vector3 lower = bounds.min, upper = bounds.max;
        float first = float.PositiveInfinity;
        point = default;
        obstruction = default;
        for (int row = Mathf.CeilToInt(lower.y) - 1; checkCells && row <= Mathf.FloorToInt(upper.y); row++)
        for (int column = Mathf.CeilToInt(lower.x) - 1; column <= Mathf.FloorToInt(upper.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            bool hard = tile?.Type is not { block: false, wall: false } || tile.top_type?.wall == true;
            if (!hard && allows(tile)) continue;

            Vector3 center = new(column + .5f, row + .5f, bounds.center.z);
            var cell = new AbilityCapsule(0, center, center, 0f, null,
                halfExtents: new Vector3(.5f, .5f, bounds.extents.z + .01f));
            if (!AbilityPairSweep.Find(from, to, cell, cell, out float at, out _, out _) || at >= first) continue;
            first = at;
            AbilityCapsule head = from.At(to, at);
            AbilityBoxContact.Closest(head.A, head.B, center - cell.HalfExtents, center + cell.HalfExtents,
                out _, out point);
            if (at == 0f)
            {
                Vector3 offset = point - center;
                if (Mathf.Abs(offset.x) >= Mathf.Abs(offset.y))
                    point.x = center.x + .5f * Mathf.Sign(offset.x);
                else
                    point.y = center.y + .5f * Mathf.Sign(offset.y);
            }
            obstruction = hard ? Obstruction.Wall : Obstruction.Limit;
        }

        if (checkBarrier && ConstructedAbilityService.TryClipDampenRay(from, to, kingdom, source,
                out float barrierAt, out Vector3 barrier) &&
            barrierAt < first)
        {
            point = barrier;
            obstruction = Obstruction.Barrier;
            return barrierAt;
        }

        return first;
    }
}
