using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using PixelFx;
using strings;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>破线碰到点选敌人的身体时，只拆掉受理时锁定的一份护身。</summary>
internal static class FrayWardCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FrayWard", "element_root/entropy",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>集中登记使用的编号、灵力消耗与点选距离。</summary>
    internal const string AbilityId = "basic.fray_ward";
    internal const float Cost = 4f, Range = 3.5f;

    /// <summary>聚丝、送出和拆片的世界秒数，以及线头的实际长度与半宽。</summary>
    internal const float Gather = .10f, Travel = .29f, Recoil = .22f, EdgeLength = .22f, EdgeRadius = .048f;

    /// <summary>巨相的断丝收尾留出时间，方便从固定远景看清两道裂片。</summary>
    internal const float GrandRecoil = .95f;

    /// <summary>供集中登记在支付前检查点选条件。</summary>
    /// <param name="source">准备施放的人物。</param>
    /// <param name="target">点选对象与任务许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) => !SelectGuard(source, target).IsNull;

    /// <summary>从原有状态顺序中选第一份仍在提供护甲的护身。</summary>
    /// <param name="source">准备施放的人物。</param>
    /// <param name="target">点选对象与世界许可。</param>
    internal static Entity SelectGuard(Actor source, in ActiveAbilityTarget target)
    {
        if (target.Object is not Actor actor || !CanReach(source, actor, target)) return default;
        foreach (var relation in actor.GetExtend().E.GetRelations<StatusRelation>())
            if (IsActiveGuard(relation.status) && ArmorOf(relation.status) > 0f)
                return relation.status;
        return default;
    }

    /// <summary>人物必须可攻击，且当前脚位仍在本次射程和许可内。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="actor">点选的人物。</param>
    /// <param name="target">本次使用的敌我关系与地图边界。</param>
    internal static bool CanReach(Actor source, Actor actor, in ActiveAbilityTarget target) =>
        source?.data != null && actor.data != null && actor.hasHealth() &&
        SkillTargetRelationResolver.IsHostile(source, actor, target.AttackKingdom) &&
        (actor.current_position - source.current_position).sqrMagnitude <= Range * Range &&
        actor.current_tile is { } tile && (target.WorldScope is not { } scope ||
            scope.IsValid() && scope.Allows(AbilityId, tile));

    /// <summary>判断该实体仍是未到期、未回收的一份护身。</summary>
    /// <param name="status">待核对的原状态实体。</param>
    private static bool IsActiveGuard(Entity status) =>
        !status.IsNull && !status.Tags.Has<TagRecycle>() &&
        status.GetComponent<StatusComponent>().Type == StatusEffects.GuardBlessing &&
        status.GetComponent<AliveTimer>().value < status.GetComponent<AliveTimeLimit>().value;

    /// <summary>按人物合并属性时使用的来源读取实际护甲加值。</summary>
    /// <param name="status">已经确认类型的护身实体。</param>
    private static float ArmorOf(Entity status)
    {
        if (status.TryGetComponent(out StatusOverwriteStats overwrite))
            return overwrite.stats?[S.armor] ?? 0f;
        float multiplier = status.TryGetComponent(out StatusStatsMultiplier value) ? value.Value : 1f;
        return (StatusEffects.GuardBlessing.stats?[S.armor] ?? 0f) * multiplier;
    }

    /// <summary>读取共用祝福机制留下的强度。</summary>
    /// <param name="status">已经确认类型的护身实体。</param>
    private static float PotencyOf(Entity status) =>
        status.TryGetComponent(out StatusPotency potency) ? potency.Value : 0f;

    internal sealed class GuardSnapshot(Entity guard)
    {
        private readonly StatusComponent initial = guard.GetComponent<StatusComponent>();
        private readonly float duration = guard.GetComponent<AliveTimeLimit>().value;
        private readonly float potency = PotencyOf(guard);
        private float seenAge = guard.GetComponent<AliveTimer>().value;

        internal float Armor { get; } = ArmorOf(guard);
        internal float Remaining => duration - seenAge;

        internal string InvalidReason(Actor recipient)
        {
            if (!IsActiveGuard(guard)) return "乱线原护身已到期或回收";
            var header = guard.GetComponent<StatusComponent>();
            float age = guard.GetComponent<AliveTimer>().value;
            if (age < seenAge || guard.GetComponent<AliveTimeLimit>().value != duration)
                return "乱线原护身计时已改动";
            if (header.Source != initial.Source || header.SourceActorId != initial.SourceActorId ||
                header.SourcePowerLevel != initial.SourcePowerLevel)
                return "乱线原护身来源已改动";
            if (ArmorOf(guard) != Armor || PotencyOf(guard) != potency)
                return "乱线原护身数值已改动";
            seenAge = age;
            foreach (var relation in recipient.GetExtend().E.GetRelations<StatusRelation>())
                if (relation.status == guard) return null;
            return "乱线原护身已离开目标";
        }

        internal bool Remove(Actor recipient)
        {
            if (InvalidReason(recipient) != null) return false;
            recipient.GetExtend().RemoveSharedStatus(guard);
            if (guard.GetIncomingLinks<StatusRelation>().Count == 0)
                ModClass.I.CommandBuffer.AddTag<TagRecycle>(guard.Id);
            return true;
        }
    }

    /// <summary>前端短线带着真实宽度向前，尾端不越过实际出手点。</summary>
    /// <param name="head">该拍真实线头的位置。</param>
    internal static AbilityCapsule EdgeAt(Vector3 origin, Vector3 head, float scale)
    {
        Vector3 span = head - origin;
        Vector3 heel = head - span.normalized * Mathf.Min(EdgeLength * scale, span.magnitude);
        return new AbilityCapsule(0, heel, head, EdgeRadius * scale, null);
    }

    /// <summary>比较原版硬墙、任务边界和真实屏障，取当拍的第一个挡面。</summary>
    /// <param name="from">上一拍已经走到的线段。</param>
    /// <param name="to">这一拍预计到达的线段。</param>
    /// <param name="point">先碰到的表面位置。</param>
    /// <param name="reason">实录中的真实阻挡原因。</param>
    internal static float FirstBlock(MapBox map, ConstructionWorldScope scope, Kingdom kingdom, long source,
        in AbilityCapsule from, in AbilityCapsule to, out Vector3 point, out string reason)
    {
        Bounds sweep = AbilityContactIndex.Swept(from, to);
        float first = float.PositiveInfinity;
        point = default;
        reason = null;
        for (int row = Mathf.CeilToInt(sweep.min.y) - 1; row <= Mathf.FloorToInt(sweep.max.y); row++)
        for (int column = Mathf.CeilToInt(sweep.min.x) - 1; column <= Mathf.FloorToInt(sweep.max.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            bool wall = tile?.Type is not { block: false, wall: false } || tile.top_type?.wall == true;
            if (!wall && scope?.Allows(AbilityId, tile) != false) continue;
            Vector3 centre = new(column + .5f, row + .5f, sweep.center.z);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null,
                halfExtents: new Vector3(.5f, .5f, sweep.extents.z + .01f));
            if (!AbilityPairSweep.Find(from, to, cell, cell, out float at, out Vector3 surface, out _) ||
                at >= first) continue;
            first = at;
            point = new Vector3(Mathf.Clamp(surface.x, column, column + 1f),
                Mathf.Clamp(surface.y, row, row + 1f), surface.z);
            reason = wall ? "乱线墙挡" : "乱线止界";
        }

        if (ConstructedAbilityService.TryClipDampenRay(from, to, kingdom, source,
                out float barrierAt, out Vector3 barrier) && barrierAt < first)
        {
            point = barrier;
            reason = "乱线屏障挡";
            return barrierAt;
        }
        return first;
    }
}
