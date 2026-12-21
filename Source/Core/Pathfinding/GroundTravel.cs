using System;
using Cultiway.Core.Combat;
using Cultiway.Utils;
using UnityEngine;

namespace Cultiway.Core.Pathfinding;

/// <summary>任务对途中损伤的取舍。许可、实际扣血和致命代价独立检查。</summary>
internal enum TravelIntent : byte
{
    Normal,
    Cautious,
    Urgent
}

/// <summary>一次出发的地表移动与受伤条件。寻路线程不读取原版人物和世界。</summary>
internal readonly struct GroundTravel
{
    /// <summary>原版地块受击冷却，按游戏时间计。</summary>
    internal const float HitInterval = .3f;
    /// <summary>人物当前任务对步速的倍率。</summary>
    private readonly float taskSpeed;
    /// <summary>所属模拟的移动时间倍率。</summary>
    private readonly float unitSpeed;
    /// <summary>本次出发已具备的地形适应能力。</summary>
    private readonly string[] adaptations;
    /// <summary>原版生物是否忽略脚下地形的速度变化。</summary>
    private readonly bool ignoreSpeed;
    /// <summary>无来源地形伤害与人物的实际境界差。</summary>
    private readonly float gap;
    /// <summary>原版地形伤害经当前抗性后的比例。</summary>
    private readonly float passRatio;
    /// <summary>无敌状态下不计地形损伤。</summary>
    private readonly bool invulnerable;
    /// <summary>本次任务的风险偏好。</summary>
    internal readonly TravelIntent Intent;

    /// <summary>已发生的地块伤害影响下一步首击时刻。</summary>
    internal readonly float HitDelay;

    /// <summary>在所属世界提交，只读取当前人物的数值。</summary>
    internal GroundTravel(ActorExtend owner, PathNavigationGrid grid)
    {
        Actor actor = owner.Base;
        var task = actor.hasTask() ? actor.ai.task : null;
        taskSpeed = task?.speed_multiplier ?? 1f;
        unitSpeed = SimGlobals.m.unit_speed_multiplier;
        ignoreSpeed = actor.asset.ignore_tile_speed_multiplier || actor.isFlying() || actor.isWaterCreature();
        adaptations = ignoreSpeed ? null : grid?.AdaptationsFor(actor);
        gap = owner.GetPowerLevel() - SourcelessDamageLevels.GetLevel(AttackType.Fire);
        var element = EnumUtils.DamageCompositionFromDamageType(AttackType.Fire);
        passRatio = ActorExtend.GetDamageReductionPassRatio(owner.s_armor, ref element, null);
        invulnerable = actor.is_invincible || actor.hasStatus("invincible");
        double last = Math.Max(owner.LastTerrainHit, actor._last_color_effect_timestamp);
        HitDelay = Mathf.Clamp(HitInterval - World.world.getRealTimeElapsedSince(last), 0f, HitInterval);
        bool urgent = actor.has_attack_target || task is { in_combat: true } or { is_fireman: true } or { move_from_block: true };
        Intent = actor.getHealth() < actor.getMaxHealth() * .3f ? TravelIntent.Cautious :
            urgent ? TravelIntent.Urgent : TravelIntent.Normal;
    }

    /// <summary>沿用同一次出发的条件，后续分段从前段末的受击时钟开始。</summary>
    internal GroundTravel(GroundTravel previous, float hitDelay)
    {
        this = previous;
        HitDelay = hitDelay;
    }

    /// <summary>判断同目标的旧指令和同起点的共享解是否仍适用。</summary>
    internal bool Matches(GroundTravel other) => taskSpeed == other.taskSpeed && unitSpeed == other.unitSpeed &&
        ignoreSpeed == other.ignoreSpeed && gap == other.gap && passRatio == other.passRatio &&
        invulnerable == other.invulnerable && Intent == other.Intent && HitDelay == other.HitDelay &&
        (adaptations == other.adaptations || adaptations != null && other.adaptations != null &&
         System.Linq.Enumerable.SequenceEqual(adaptations, other.adaptations));

    /// <summary>通行者拥有适应标签时按平地走，其余地形使用资产倍率。</summary>
    internal static float Multiplier(float scale, bool adapted) => adapted ? 1f : Mathf.Max(.05f, scale);

    /// <summary>原版已排除飞行、水生和忽略地形的生物。</summary>
    internal static float WalkMultiplier(TileTypeBase tile, Actor actor) => Multiplier(tile.walk_multiplier,
        !string.IsNullOrEmpty(tile.ignore_walk_multiplier_if_tag) && actor.hasTag(tile.ignore_walk_multiplier_if_tag));

    /// <summary>遵循原版先套用任务和地形、保底，再换算为每秒格数的顺序。洞天传入自身的步速。</summary>
    internal float Speed(float baseSpeed, float scale, string adaptation)
    {
        if (unitSpeed == 0) return baseSpeed * Multiplier(scale, false);
        bool adapted = ignoreSpeed || adaptation != null && adaptations != null && Array.IndexOf(adaptations, adaptation) >= 0;
        return Mathf.Max(.4f, baseSpeed * Multiplier(scale, adapted) * taskSpeed) * unitSpeed;
    }

    /// <summary>按每次伤害独立算压制和取整。只读静态防御，不提前消耗护盾或抽取随机数。</summary>
    internal int LossPerHit(float damage)
    {
        if (invulnerable || damage <= 0) return 0;
        float reduced = ActorExtend.ApplyPowerSuppression(damage, gap);
        if (reduced >= 1f) reduced = ActorExtend.ApplyResistance(reduced, passRatio);
        return (int)ActorExtend.ApplyMinimumDamage(reduced, ActorExtend.ShouldApplyMinimumDamage(damage, gap));
    }

    /// <summary>左闭右开的停留时段，边界上的下一击归下一格。</summary>
    internal static int Hits(float seconds, float delay) =>
        seconds <= delay ? 0 : Mathf.CeilToInt((seconds - delay) / HitInterval);

    /// <summary>同样的伤势在余血不足时更昂贵。</summary>
    internal float Risk(float loss, float health, float weight)
    {
        float caution = Intent switch { TravelIntent.Cautious => 2f, TravelIntent.Urgent => .5f, _ => 1f };
        return weight * caution * loss / Mathf.Max(1f, health);
    }
}
