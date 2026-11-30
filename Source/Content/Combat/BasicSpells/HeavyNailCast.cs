using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在一名近处敌人的脚前斜磕一次铁钉，回读实际扣掉的普通体力。</summary>
/// <param name="order">点选人物、攻击阵营和本次地块许可。</param>
/// <param name="target">已通过受理检查的原版人物。</param>
/// <param name="pinGait">实扣体力后是否再拖慢对方步子。</param>
/// <param name="appearance">本阵位的巨相尺寸和成形用时。</param>
internal static class HeavyNailCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.HeavyNail", "element_root/iron",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>基础法术的编号、灵力代价和最远点选距离。</summary>
    internal const string AbilityId = "basic.heavy_nail";
    internal const float Cost = 4f, Range = 3f;

    /// <summary>一次磕击最多扣掉的普通体力。</summary>
    internal const int MaxStaminaLoss = 8;

    /// <summary>发力、触脚及两种收势所用的世界秒数。</summary>
    internal const float ReleaseAt = .13f, ContactAt = .24f;
    internal const float FinishAfter = .24f, EmptyAfter = .16f;
    internal const float GrandFinishAfter = .62f;

    /// <summary>支付前拒绝零体力、非敌、超距和不在许可地块内的目标。</summary>
    /// <param name="caster">准备施放的人物。</param>
    /// <param name="request">本次点选请求。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget request) =>
        CanReach(caster, request) && request.Object.a.getStamina() > 0;

    internal static bool CanReach(Actor caster, in ActiveAbilityTarget request) =>
        caster?.data != null && request.Object is Actor { data: not null } receiver &&
        IsInRange(caster, receiver) &&
        SkillTargetRelationResolver.IsHostile(caster, receiver, request.AttackKingdom) &&
        Allows(World.world, request, receiver.current_position);

    internal static bool Mirrors(Actor actor, Vector2 direction) =>
        Mathf.Abs(direction.x) > .05f ? direction.x < 0f : !actor.flip;

    internal static Vector3 StrikeFoot(Vector3 foot, bool mirror) =>
        foot + new Vector3(mirror ? .23f : -.23f, -.19f, 0f);

    internal static bool TryBlock(MapBox map, ConstructionWorldScope scope, Kingdom kingdom, long source,
        Vector3 from, Vector3 to, out Vector3 touch)
    {
        Vector3 low = Vector3.Min(from, to), high = Vector3.Max(from, to);
        var ray = new AbilityCapsule(0, from, to, 0f, null);
        float halfHeight = (high.z - low.z) * .5f + .5f;
        float nearest = float.PositiveInfinity;
        touch = to;
        for (int row = Mathf.CeilToInt(low.y) - 1; row <= Mathf.FloorToInt(high.y); row++)
        for (int column = Mathf.CeilToInt(low.x) - 1; column <= Mathf.FloorToInt(high.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (tile?.Type is { block: false, wall: false } && tile.top_type?.wall != true &&
                scope?.Allows(AbilityId, tile) != false)
                continue;

            Vector3 center = new(column + .5f, row + .5f, (high.z + low.z) * .5f);
            var wall = new AbilityCapsule(0, center, center, 0f, null, halfExtents: new Vector3(.5f, .5f, halfHeight));
            if (!AbilityPairSweep.RayEntry(ray, wall, out float distance, out Vector3 surface, out _) ||
                distance >= nearest) continue;
            nearest = distance;
            touch = surface;
        }

        if (ConstructedAbilityService.TryClipSweepRay(from, touch, kingdom, source, out float fraction))
        {
            touch = Vector3.Lerp(from, touch, fraction);
            return true;
        }
        return nearest < float.PositiveInfinity;
    }

    internal static int DrainStamina(Actor actor)
    {
        int before = actor.getStamina();
        actor.spendStamina(Mathf.Min(MaxStaminaLoss, before));
        return Mathf.Max(0, before - actor.getStamina());
    }

    /// <summary>以两个人物的实际水平位置量点选距离。</summary>
    /// <param name="caster">施术者。</param>
    /// <param name="receiver">受术者。</param>
    private static bool IsInRange(Actor caster, Actor receiver) =>
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range;

    /// <summary>受理时核对原版地图和本次许可。</summary>
    /// <param name="map">本次使用的地图。</param>
    /// <param name="request">携带地块许可的点选。</param>
    /// <param name="at">目标的实际水平位置。</param>
    private static bool Allows(MapBox map, in ActiveAbilityTarget request, Vector2 at) =>
        map?.GetTile(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.y)) is { } tile &&
        request.WorldScope?.IsValid() != false && request.WorldScope?.Allows(AbilityId, tile) != false;
}
