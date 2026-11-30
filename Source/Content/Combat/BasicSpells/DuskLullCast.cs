using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>让一片短暮影只接触指定敌人一次，入睡与醒来均交给原版。</summary>
internal static partial class DuskLullCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.DuskLull", "element_root/entropy",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Control,
    };

    /// <summary>正式施放和实录共用的编号。</summary>
    internal const string AbilityId = "basic.dusk_lull";

    /// <summary>单次灵力消耗与从人物脚位量起的点选距离。</summary>
    internal const float Cost = 4f, Range = 4f;

    /// <summary>聚影、最长行进、落地、空收及原版睡眠的世界秒数。</summary>
    internal const float GatherTime = .13f, FlightLimit = .46f, SettleTime = .23f, FoldTime = .14f, SleepTime = .65f;

    /// <summary>影布前缘每世界秒的移动距离与实际接触半径。</summary>
    internal const float Speed = 12f, EdgeRadius = .07f;

    /// <summary>原版睡眠编号。</summary>
    internal const string SleepId = "sleeping";

    /// <summary>在支付前确认近处接地、清醒且可以进入原版睡眠的敌人。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="order">点选人物及本次施放的许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget order)
    {
        MapBox map = World.world;
        if (map == null || source?.data == null || order.Object is not Actor { data: not null } actor ||
            !SkillTargetRelationResolver.IsHostile(source, actor, order.AttackKingdom) ||
            (actor.current_position - source.current_position).sqrMagnitude > Range * Range ||
            !WallSparkContact.IsGrounded(map, actor) || actor.isLying() || actor.hasStatus(SleepId) ||
            order.WorldScope?.IsValid() == false ||
            order.WorldScope?.Allows(AbilityId, WallSparkContact.TileAt(map, actor.current_position)) == false)
            return false;

        StatusAsset sleep = AssetManager.status.get(SleepId);
        return sleep != null && actor.asset.allowed_status_tiers >= sleep.tier &&
            (!sleep.affects_mind || !actor.hasTag("strong_mind"));
    }

    internal static bool TrySleep(Actor actor) => actor.makeSleep(SleepTime) &&
        actor.getStatusesDict().TryGetValue(SleepId, out Status sleep) &&
        sleep.sim_object == actor && !sleep.is_finished && sleep.getRemainingTime() > 0d;
}
