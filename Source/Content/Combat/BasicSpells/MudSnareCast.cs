using Cultiway.Core.Combat;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using PixelFx;
using strings;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>低送一块黏泥，只对点选敌人的实际脚点结算一次减速。</summary>
internal static class MudSnareCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.MudSnare", "element_root/earth",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Control,
    };

    /// <summary>基础法术编号、灵力消耗与最远脚距。</summary>
    internal const string AbilityId = "basic.mud_snare";
    internal const float Cost = 4f, Range = 3f;

    /// <summary>收泥、送出与原有减速的时长，按世界秒计算。</summary>
    internal const float Windup = .14f, Travel = .24f, SlowDuration = 1f;

    /// <summary>减速保留踏步能力；泥块的半径用于沿途查挡。</summary>
    private const float MovePenalty = -.35f;
    internal const float MudRadius = .39f;

    /// <summary>泥丝最多牵连的脚距和时间，从实际减速时点量起。</summary>
    internal const float ThreadReach = .72f, ThreadHold = .22f;

    /// <summary>受理时要求敌人有实地脚点且在射程内，沿途障碍留到泥块实际抵达时检查。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="order">选中的敌人和任务限制。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget order) =>
        World.world is { } map && source?.data != null && order.Object is Actor target && IsGrounded(map, target) &&
        SkillTargetRelationResolver.IsHostile(source, target, order.AttackKingdom) &&
        InReach(map, source, target, order);

    internal static Vector3 ReadClodStart(Vector3 foot, Vector2 forward, float distance, float load) =>
        foot + (Vector3)(forward * Mathf.Min(distance * .45f, Mathf.Lerp(.27f, .39f, load))) +
        Vector3.forward * Mathf.Lerp(.16f, .22f, load);

    internal static float FirstBlock(MapBox map, Actor source, in ActiveAbilityTarget order, Kingdom kingdom,
        Vector3 from, Vector3 to, float radius, bool planar)
    {
        float first = float.PositiveInfinity;
        int left = Mathf.CeilToInt(Mathf.Min(from.x, to.x) - radius) - 1;
        int right = Mathf.FloorToInt(Mathf.Max(from.x, to.x) + radius);
        int bottom = Mathf.CeilToInt(Mathf.Min(from.y, to.y) - radius) - 1;
        int top = Mathf.FloorToInt(Mathf.Max(from.y, to.y) + radius);
        Vector3 start = planar ? (Vector3)(Vector2)from : from, end = planar ? (Vector3)(Vector2)to : to;
        var before = new AbilityCapsule(0, start, start, radius, null);
        var after = new AbilityCapsule(0, end, end, radius, null);
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            WorldTile tile = map.GetTile(column, row);
            bool permitted = tile != null && order.WorldScope?.Allows(AbilityId, tile) != false;
            if (tile?.Type is { block: false, wall: false, mountains: false } &&
                tile.top_type?.wall != true && tile.building?.isAlive() != true && permitted) continue;

            float low = planar ? -.5f : Mathf.Min(from.z, to.z) - radius - 1f;
            float high = planar ? .5f : Mathf.Max(from.z, to.z) + radius + 1f;
            if (!planar && permitted)
            {
                Vector2? height = tile.top_type?.wall == true ? ConstructedAbilityService.BodyWallHeights?.Invoke(tile) : null;
                float floor = ConstructedAbilityService.BodyTerrain?.Sample(column + .5f, row + .5f) ?? 0f;
                low = height?.x ?? floor;
                high = height?.y ?? low + Mathf.Max(tile.Type.block_height, tile.top_type?.block_height ?? 0f,
                    tile.building?.isAlive() == true ? 1f : .15f);
            }
            Vector3 centre = new(column + .5f, row + .5f, (low + high) * .5f);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null,
                halfExtents: new Vector3(.5f, .5f, (high - low) * .5f));
            if (AbilityPairSweep.Find(before, after, cell, cell, out float at, out _, out _))
                first = Mathf.Min(first, at);
        }

        float open = Mathf.Min(1f, first);
        if (open > 0f && ConstructedAbilityService.TryClipSweepRay(from, Vector3.Lerp(from, to, open),
                kingdom, source.id, out float fraction))
            first = open * fraction;
        return first;
    }

    internal static StatusReceipt ApplySlow(Actor target, Actor source, float power) =>
        CombatStatusEffects.ApplyContactStatusValues(target, StatusEffects.Slow, SlowDuration,
            source, power, ConstructionStatusApplication.Stack, new BaseStats { [S.multiplier_speed] = MovePenalty });

    /// <summary>检查射程时使用双方的实际脚位，同时核对任务许可。</summary>
    /// <param name="map">当前地图。</param>
    /// <param name="source">施术者。</param>
    /// <param name="target">本次点选的人物。</param>
    /// <param name="order">正式请求中的任务限制。</param>
    private static bool InReach(MapBox map, Actor source, Actor target, in ActiveAbilityTarget order) =>
        (target.current_position - source.current_position).sqrMagnitude <= Range * Range &&
        TileAt(map, target.current_position) is { } tile &&
        (order.WorldScope == null || order.WorldScope.IsValid() && order.WorldScope.Allows(AbilityId, tile));

    /// <summary>确认这一拍脚点仍在实地，排除游泳、飞行、抛离地面与乘船的人物。</summary>
    /// <param name="map">当前地图。</param>
    /// <param name="actor">实际目标。</param>
    internal static bool IsGrounded(MapBox map, Actor actor) =>
        actor?.data != null && actor.asset?.is_boat == false && actor.isAlive() && !actor.isInAir() &&
        !actor.isFlying() && actor.position_height <= .001f && !actor.isInsideSomething() &&
        !actor.isAffectedByLiquid() && TileAt(map, actor.current_position)?.Type is { ground: true, liquid: false };

    /// <summary>从实际坐标找所在格。</summary>
    /// <param name="map">当前地图。</param>
    /// <param name="point">世界平面位置。</param>
    private static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
}
