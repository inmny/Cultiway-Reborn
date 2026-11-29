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
    /// <summary>保留相邻两帧的身体边界，用原版人物数据区分回收的对象。</summary>
    private Dictionary<long, (ActorData Identity, AbilityCapsule Body)> previousBodies = new(), currentBodies = new();

    /// <summary>光沿的真实横向边界，扫过范围由整条暖金宽面决定。</summary>
    /// <param name="distance">这一拍光沿中心离脚位的距离。</param>
    private AbilityCapsule HeadAt(float distance)
    {
        Vector3 center = Along(distance);
        Vector3 side = new(-forward.y * HalfSpan, forward.x * HalfSpan, 0f);
        return new AbilityCapsule(0, center - side, center + side, Rim, null);
    }

    /// <summary>先查挡面，再比较在它之前实际碰到的受伤友方，同点按人物编号排定。</summary>
    /// <param name="nextReach">这一段未受阻时的光沿末端距离。</param>
    /// <param name="end">这一段的实际末端时点。</param>
    /// <param name="bodyProgress">末端时点在前后两帧之间的比例。</param>
    private void Sweep(float nextReach, float end, float bodyProgress)
    {
        AbilityCapsule from = HeadAt(reach), to = HeadAt(nextReach);
        float blockAt = FirstObstruction(from, to, out Vector3 barrierPoint, out string obstruction);
        Actor first = null;
        Vector3 firstPoint = default;
        float firstAt = float.PositiveInfinity;
        currentBodies.Clear();
        if (TileAt(origin) is { } tile)
        {
            int chunkRadius = 1 + Mathf.CeilToInt(Range / 16f);
            foreach (Actor actor in Finder.getUnitsFromChunk(tile, chunkRadius))
            {
                if (!CanReceive(actor)) continue;
                long id = actor.id;
                var body = ActorHitBoundary.Create(SpatialActorPose.Foot(actor), SpatialActorPose.Height(actor), Vector3.zero);
                currentBodies[id] = (actor.data, body);
                AbilityCapsule previous = previousBodies.TryGetValue(id, out var snapshot) && snapshot.Identity == actor.data
                    ? snapshot.Body : body;
                AbilityCapsule atEnd = bodyProgress == 1f ? body : previous.At(body, bodyProgress);
                if (!AbilityPairSweep.FindWithin(from, to, previous, atEnd, 0f, Mathf.Min(1f, firstAt), blockAt,
                        out float at, out Vector3 point, out _) || !Allows(TileAt(point)) ||
                    at == firstAt && first != null && id >= first.id) continue;
                first = actor;
                firstAt = at;
                firstPoint = point;
            }
        }

        (previousBodies, currentBodies) = (currentBodies, previousBodies);
        float start = releasedAt + Mathf.Max(0f, reach - StartReach) / Speed;
        if (first != null)
        {
            reach = Mathf.Lerp(reach, nextReach, firstAt);
            Settle(first, firstPoint, Mathf.Lerp(start, end, firstAt));
        }
        else if (blockAt <= 1f)
        {
            reach = Mathf.Lerp(reach, nextReach, blockAt);
            Stop(barrierPoint, Mathf.Lerp(start, end, blockAt), obstruction, EffectEventKind.Clash);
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
    private static bool IsInjuredAlly(Actor source, Actor actor, Kingdom kingdom)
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
        var before = SpringHealCast.ReadLife(actor);
        float amount = Mathf.Min(BaseHeal * order.RuntimeData.ResolveEffectScale(), before.Maximum - before.Current);
        CombatResourceEffects.RestoreHealth(actor, amount);
        restored = Mathf.Max(0f, SpringHealCast.ReadLife(actor).Current - before.Current);
        if (restored > 0f) ReportResult(SpellResultKind.Healed, point, forward, actor.id, restored, height: point.z);
        Note(restored > 0f ? "曙线实际恢复" : "曙线未恢复", EffectEventKind.WorldResult, point, at, actor.id, restored);
    }

    /// <summary>比较光沿扫过的硬地格与正式屏障，返回最早的真实挡点。</summary>
    /// <param name="from">本段起点的光沿。</param><param name="to">本段末端的光沿。</param>
    /// <param name="point">实际截住光的位置。</param><param name="phase">对应的挡面事件。</param>
    private float FirstObstruction(in AbilityCapsule from, in AbilityCapsule to, out Vector3 point, out string phase)
    {
        Bounds bounds = AbilityContactIndex.Swept(from, to);
        Vector3 lower = bounds.min, upper = bounds.max;
        float first = float.PositiveInfinity;
        point = default;
        phase = null;
        for (int row = Mathf.CeilToInt(lower.y) - 1; row <= Mathf.FloorToInt(upper.y); row++)
        for (int column = Mathf.CeilToInt(lower.x) - 1; column <= Mathf.FloorToInt(upper.x); column++)
        {
            WorldTile tile = Map.GetTile(column, row);
            bool hard = tile?.Type is not { block: false, wall: false } || tile.top_type?.wall == true;
            if (!hard && Allows(tile)) continue;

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
            phase = hard ? "曙线墙挡" : "曙线止界";
        }

        if (ConstructedAbilityService.TryClipDampenRay(from, to, kingdom, Source.id, out float barrierAt, out Vector3 barrier) &&
            barrierAt < first)
        {
            point = barrier;
            phase = "曙线屏障挡";
            return barrierAt;
        }

        return first;
    }

    /// <summary>从实际地图坐标取得地格。</summary>
    /// <param name="point">待检查的实际位置。</param>
    private WorldTile TileAt(Vector2 point) => Map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>检查地格存在且本次任务允许在这里作用。</summary>
    /// <param name="tile">人物脚下或实际触点处的地格。</param>
    private bool Allows(WorldTile tile) => tile != null && order.WorldScope?.Allows(AbilityId, tile) != false;
}
