using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在锁定的实地撑起斜岩，只对撑足当拍接地的敌人结算一次土伤。</summary>
internal static class PillarFlakeCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.PillarFlake", "element_root/earth",
        Cost, Range, Radius, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>基础法术登记编号。</summary>
    internal const string AbilityId = "basic.pillar_flake";

    /// <summary>灵力费用、最远点选距离及脚点作用半径。距离以地格计。</summary>
    internal const float Cost = 5f, Range = 5f, Radius = .60f;

    /// <summary>距受理开始顶起的时点、顶起所用时间、完整岩片的停顿及碎落时长。</summary>
    internal const float Windup = .20f, RiseFor = .13f, HoldFor = .10f, FallFor = .32f;

    /// <summary>交给常规抗性和护盾处理的基础土伤，以及脚点判定的浮点容差。</summary>
    internal const float BaseDamage = 12f;
    private const float GroundTolerance = .0001f;

    /// <summary>供正式登记在支付之前核对点选。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">原始点选及任务许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) =>
        LockTile(source, target) != null;

    /// <summary>只锁近处开放干地，并沿实际脚下到格心检查墙和屏障。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">实际点选与任务许可。</param>
    private static WorldTile LockTile(Actor source, in ActiveAbilityTarget target)
    {
        MapBox map = World.world;
        if (map == null || source?.data == null || !source.isAlive() || target.Object != null ||
            target.WorldScope?.IsValid() == false) return null;

        Vector2 point = target.Position, foot = SpatialActorPose.Foot(source);
        if (!((point - foot).sqrMagnitude <= Range * Range)) return null;
        WorldTile tile = TileAt(map, point);
        if (!IsDry(tile, target) || (foot - (Vector2)tile.posV3).sqrMagnitude > Range * Range) return null;

        return IsExposed(map, foot, tile.posV3, target, target.AttackKingdom ?? source.kingdom, source.id)
            ? tile : null;
    }

    /// <summary>查当前地表及任务许可。只排除不能起岩的地格，不写入地块。</summary>
    /// <param name="tile">实际脚下或选中的原版格。</param>
    /// <param name="order">本次任务许可。</param>
    internal static bool IsDry(WorldTile tile, in ActiveAbilityTarget order) =>
        !IsBlocked(tile, order) && tile.main_type is { ground: true, liquid: false, lava: false } &&
        tile.Type is { ground: true, liquid: false, lava: false, damage_units: false, walk_multiplier: > 0f };

    /// <summary>原版硬地、建筑及任务禁止格遮挡通路。</summary>
    /// <param name="tile">当前检查的原版格。</param>
    /// <param name="order">本次任务许可。</param>
    private static bool IsBlocked(WorldTile tile, in ActiveAbilityTarget order) =>
        tile == null || tile.Type is { block: true } or { wall: true } or { mountains: true } ||
        tile.top_type is { block: true } or { wall: true } || tile.building?.isAlive() == true ||
        order.WorldScope?.Allows(AbilityId, tile) == false;

    /// <summary>沿地表查实际挡面。用共用扫掠检查硬格，用共用高度入口检查敌方屏障。</summary>
    /// <param name="map">本次施放所在世界。</param>
    /// <param name="from">通路的真实平面起点。</param>
    /// <param name="to">通路的真实平面终点。</param>
    /// <param name="order">本次任务许可。</param>
    /// <param name="kingdom">本次攻击阵营。</param>
    /// <param name="source">施术者编号。</param>
    internal static bool IsExposed(MapBox map, Vector2 from, Vector2 to, in ActiveAbilityTarget order,
        Kingdom kingdom, long source)
    {
        Vector3 start = new(from.x, from.y, .03f), end = new(to.x, to.y, .03f);
        var first = new AbilityCapsule(0, start, start, 0f, null);
        var last = new AbilityCapsule(0, end, end, 0f, null);
        for (int row = Mathf.CeilToInt(Mathf.Min(from.y, to.y)) - 1; row <= Mathf.FloorToInt(Mathf.Max(from.y, to.y)); row++)
        for (int column = Mathf.CeilToInt(Mathf.Min(from.x, to.x)) - 1; column <= Mathf.FloorToInt(Mathf.Max(from.x, to.x)); column++)
        {
            if (!IsBlocked(map.GetTile(column, row), order)) continue;
            Vector3 centre = new(column + .5f, row + .5f, .5f);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: Vector3.one * .5f);
            if (AbilityPairSweep.Find(first, last, cell, cell, out _, out _, out _)) return false;
        }
        return !ConstructedAbilityService.TryClipSweepRay(start, end, kingdom, source, out _);
    }

    /// <summary>从平面坐标读取真正覆盖该点的原版地格。</summary>
    /// <param name="map">施放所在世界。</param>
    /// <param name="point">真实平面位置。</param>
    internal static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    internal static float GroundHeight(Actor actor, Vector3 foot) =>
        Mathf.Max(0f, foot.z) + Mathf.Max(0f, actor.move_jump_offset.y);

    internal static bool HasFooting(Actor actor, float height) =>
        height <= GroundTolerance && !actor.isInAir() && !actor.under_forces && !actor.isAffectedByLiquid();
}
