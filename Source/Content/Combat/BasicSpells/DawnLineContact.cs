using System;
using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class DawnLineCast
{
    /// <summary>沿光沿比较前后两拍的实际人物边界。</summary>
    private readonly DawnLineSweep bodies = new();

    /// <summary>光沿的真实横向边界，扫过范围由整条暖金宽面决定。</summary>
    /// <param name="distance">这一拍光沿中心离脚位的距离。</param>
    private AbilityCapsule HeadAt(float distance)
    {
        return DawnLineSweep.Head(Along(distance), forward, Vector3.one);
    }

    /// <summary>先查挡面，再比较在它之前实际碰到的受伤友方，同点按人物编号排定。</summary>
    /// <param name="nextReach">这一段未受阻时的光沿末端距离。</param>
    /// <param name="end">这一段的实际末端时点。</param>
    /// <param name="bodyProgress">末端时点在前后两帧之间的比例。</param>
    private void Sweep(float nextReach, float end, float bodyProgress)
    {
        AbilityCapsule from = HeadAt(reach), to = HeadAt(nextReach);
        float blockAt = DawnLineSweep.FirstObstruction(Map, kingdom, Source.id, Allows, from, to,
            out Vector3 barrierPoint, out DawnLineSweep.Obstruction obstruction);
        Actor first = bodies.FirstReceiver(from, to, origin, Range, CanReceive, AllowsPoint, bodyProgress,
            blockAt, out float firstAt, out Vector3 firstPoint);

        float start = releasedAt + Mathf.Max(0f, reach - StartReach) / Speed;
        if (first != null)
        {
            reach = Mathf.Lerp(reach, nextReach, firstAt);
            Settle(first, firstPoint, Mathf.Lerp(start, end, firstAt));
        }
        else if (blockAt <= 1f)
        {
            reach = Mathf.Lerp(reach, nextReach, blockAt);
            string phase = obstruction switch
            {
                DawnLineSweep.Obstruction.Wall => "曙线墙挡",
                DawnLineSweep.Obstruction.Barrier => "曙线屏障挡",
                _ => "曙线止界",
            };
            Stop(barrierPoint, Mathf.Lerp(start, end, blockAt), phase, EffectEventKind.Clash);
        }
        else
        {
            reach = nextReach;
        }
    }

    /// <summary>检查当前仍可受光的友方，并按正式恢复入口读取其生命缺口。</summary>
    /// <param name="actor">在附近地块索引中找到的人物。</param>
    private bool CanReceive(Actor actor)
    {
        return (receiver == null || receiver == actor && receiverIdentity == actor?.data) &&
            IsInjuredAlly(Source, actor, kingdom) && Allows(actor.current_tile);
    }

    /// <summary>阵位从附近选择还缺生命、在原射程内且允许施术的人物。</summary>
    /// <param name="source">施术者。</param><param name="actor">候选人物。</param>
    /// <param name="aim">阵营和场地限制。</param>
    private static bool CanSelectReceiver(Actor source, Actor actor, ActiveAbilityTarget aim) =>
        IsInjuredAlly(source, actor, aim.AttackKingdom ?? source.kingdom) &&
        (actor.current_position - source.current_position).sqrMagnitude <= Range * Range &&
        actor.current_tile != null && aim.WorldScope?.IsValid() != false &&
        aim.WorldScope?.Allows(AbilityId, actor.current_tile) != false;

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

    /// <summary>在首个触点调用一次正式恢复，实际入账量决定是否展开双片。</summary>
    /// <param name="actor">最先触及的受伤友方。</param>
    /// <param name="point">光沿触到实际身体的位置。</param>
    /// <param name="at">实际接触时点。</param>
    private void Settle(Actor actor, Vector3 point, float at)
    {
        Stop(point, at, "曙线触及", EffectEventKind.Contact, actor.id);
        restored = Restore(actor, order.RuntimeData.ResolveEffectScale());
        if (restored > 0f) ReportResult(SpellResultKind.Healed, point, forward, actor.id, restored, height: point.z);
        Note(restored > 0f ? "曙线实际恢复" : "曙线未恢复", EffectEventKind.WorldResult, point, at, actor.id, restored);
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

    /// <summary>检查实际触点所在的地格。</summary>
    /// <param name="point">真实接触点。</param>
    private bool AllowsPoint(Vector3 point) =>
        Allows(Map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)));

    /// <summary>检查地格存在且本次任务允许在这里作用。</summary>
    /// <param name="tile">人物脚下或实际触点处的地格。</param>
    private bool Allows(WorldTile tile) => tile != null && order.WorldScope?.Allows(AbilityId, tile) != false;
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
